using RotMud.Commands.Comm;
using RotMud.Commands.Interp;
using RotMud.Commands.Verbs;
using RotMud.Core.Domain;
using RotMud.Core.Flags;
using RotMud.Core.Progression;
using RotMud.Core.Serialization;

namespace RotMud.Server.Net;

/// <summary>
/// The half of <c>nanny</c> that puts a character into the world and keeps only one
/// connection per character: <c>check_playing</c>, the takeover question, and the
/// attach path.
/// </summary>
/// <remarks>
/// <para>
/// Ported from <c>ROT1_4Src/src/comm.c:1966</c> (<c>nanny</c>), its <c>check_playing</c>
/// helper, and the <c>CON_BREAK_CONNECT</c> state. Everything here runs on the pulse
/// thread, because attaching a character touches the world and the session index.
/// </para>
/// <para>
/// The creation states live in <c>LoginFlow.Creation.cs</c> and the password states in
/// <c>LoginFlow.cs</c>; this file owns what happens after a document has been verified.
/// </para>
/// </remarks>
public sealed partial class LoginFlow
{
    private const string PleaseAnswerMessage = "Please type Y or N? ";

    /// <summary>
    /// Attaches a loaded document and drops the session into play.
    /// </summary>
    /// <param name="session">Session entering the world.</param>
    /// <param name="save">Document to attach.</param>
    private void EnterWorld(DescriptorData session, CharacterSaveData save)
    {
        bool isNew = session.IsNewCharacter;
        session.IsNewCharacter = false;

        Character character = Attach(save, isNew ? NewbieEquipment.SchoolRoomVnum : 0);
        session.Character = character;
        session.PendingSave = null;
        session.TrySetState(ConnectionState.Playing);
        SendState(session);
        _sessions.BindCharacter(session);

        _writer.WriteLine(session, "Welcome, " + character.Name + ".");

        if (isNew)
        {
            // nanny hands out the pack and the maps, then points a raw recruit at the
            // newbie help entry before the first prompt.
            NewbieEquipment.GiveStartingEquipment(_world, character);
            _executor.Execute(session, "help newbie info");
        }

        // nanny dismisses any of the entering player's own alternate characters that are
        // already in play, so only one of them can hold the world at a time.
        CommandContext arriving = new(character, _world, _sink);
        QuitCommand.DismissDuplicates(arriving);

        // nanny gives a mortal the info line before the look and an immortal only the wiznet
        // line; the wiznet line itself follows the look down the mortal branch.
        if (character.IsImmortal)
        {
            WiznetLines.EnteredWorld(_world, _sink, character);
        }
        else
        {
            Announce.EnteredWorld(arriving);
        }

        _executor.Execute(session, "look auto");

        if (!character.IsImmortal)
        {
            WiznetLines.EnteredWorld(_world, _sink, character);
        }

        session.PromptPending = true;
    }

    /// <summary>The <c>check_playing</c> test: is this character attached elsewhere?</summary>
    /// <param name="session">Connecting session.</param>
    /// <param name="name">Name the session just authenticated as.</param>
    /// <returns>Whether another open session already holds the character.</returns>
    private bool IsAlreadyPlaying(DescriptorData session, string name) =>
        _sessions.TryGetPlayingByCharacterName(name, out DescriptorData existing)
        && !ReferenceEquals(existing, session);

    /// <summary>
    /// Asks whether to take the character over, holding the verified document on the
    /// session until the player answers.
    /// </summary>
    /// <param name="session">Connecting session.</param>
    /// <param name="save">Verified document.</param>
    private void AskToTakeOver(DescriptorData session, CharacterSaveData save)
    {
        session.PendingSave = save;
        session.TrySetState(ConnectionState.BreakConnect);
        SendState(session);
        _writer.WriteLine(session, AlreadyPlayingMessage);
        _writer.WriteText(session, TakeOverPrompt);
    }

    /// <summary>
    /// Answers <c>CON_BREAK_CONNECT</c>.
    /// </summary>
    /// <param name="session">Connecting session.</param>
    /// <param name="line">Answer line.</param>
    private void HandleBreakConnect(DescriptorData session, ReadOnlySpan<char> line)
    {
        ReadOnlySpan<char> answer = line.Trim();

        if (answer.IsEmpty)
        {
            _writer.WriteText(session, PleaseAnswerMessage);
            return;
        }

        switch (answer[0])
        {
            case 'y' or 'Y':
                TakeOver(session);
                break;

            case 'n' or 'N':
                // nanny drops the loaded character and prompts for a name again, with no
                // failure notice.
                ReturnToNamePrompt(session);
                break;

            default:
                _writer.WriteText(session, PleaseAnswerMessage);
                break;
        }
    }

    /// <summary>
    /// Displaces the session that already holds the character, then attaches it here.
    /// </summary>
    /// <param name="session">Connecting session that answered yes.</param>
    /// <remarks>
    /// The old character is detached here rather than by the old socket's teardown, which
    /// the transport posts as a pulse action. Waiting would leave two character objects
    /// with the same name in the world for a pulse, and the old teardown would then remove
    /// the new one.
    /// </remarks>
    private void TakeOver(DescriptorData session)
    {
        if (session.PendingSave is not CharacterSaveData save)
        {
            ReturnToNamePrompt(session, _options.FailureMessage);
            return;
        }

        if (_sessions.TryGetPlayingByCharacterName(save.Name, out DescriptorData existing)
            && !ReferenceEquals(existing, session))
        {
            if (existing.Character is Character character)
            {
                character.LeaveRoom();
                _world.RemoveCharacter(character);
            }

            _sessions.UnbindCharacter(existing);
            existing.Character = null;
            existing.RequestClose(WebSocketCloseCode.Replaced);
        }

        EnterWorldOrReroll(session, save);
    }

    /// <summary>
    /// Attaches the document, or restarts creation for a character who rerolled.
    /// </summary>
    /// <param name="session">Session entering the world.</param>
    /// <param name="save">Verified document.</param>
    /// <remarks>
    /// <c>comm.c:2118</c> tests <c>PLR_REROLL</c> after the reconnect checks and before the
    /// message of the day. A marked character is thrown away and rebuilt from a blank sheet that
    /// keeps only the name, so the whole body, the level, and the inventory go with it.
    /// </remarks>
    private void EnterWorldOrReroll(DescriptorData session, CharacterSaveData save)
    {
        // The site report comes before the reroll branch, which is where the source puts it:
        // after the takeover question and after check_reconnect, which this port has no
        // link-dead body to answer.
        WiznetLines.Connected(_world, _sink, save.Name, session.RemoteAddress, TrustOf(save));

        if (((PlayerFlags)save.Act & PlayerFlags.Reroll) != 0)
        {
            BeginReroll(session, save);
            return;
        }

        EnterWorld(session, save);
    }

    /// <summary>
    /// The <c>get_trust</c> figure for a document that is not attached to a body yet.
    /// </summary>
    /// <param name="save">Verified document.</param>
    /// <returns>The trust value the character will have once attached.</returns>
    /// <remarks>
    /// <see cref="TrustResolver.Resolve"/> needs a character, and nothing is attached at this
    /// point, so the parked trust and the <c>COMM_TRUE_TRUST</c> opt-in are read off the
    /// document instead.
    /// </remarks>
    private static int TrustOf(CharacterSaveData save) =>
        save.Trust != 0 && ((CommFlags)save.Comm & CommFlags.TrueTrust) != 0
            ? save.Trust
            : save.Level;

    /// <summary>
    /// Throws away a rerolled character and drops the session back into creation at the race
    /// prompt, offering the second half of the class table.
    /// </summary>
    /// <param name="session">Session to restart.</param>
    /// <param name="save">Document that carried the reroll mark.</param>
    private void BeginReroll(DescriptorData session, CharacterSaveData save)
    {
        session.PendingName = save.Name;
        session.PendingSave = NewPlayer.Create(save.Name, _clock.GetUtcNow()) with
        {
            Tier = Character.RerollTier,
        };

        // The row keeps its credential, so nothing is re-hashed and nothing is re-typed.
        session.PendingPasswordHash = "";
        session.IsNewCharacter = false;
        session.IsReroll = true;

        if (session.TrySetMasking(false))
        {
            _writer.WriteControl(session, static staging => ControlMessageWriter.WriteEcho(staging, false));
        }

        session.TrySetState(ConnectionState.GetNewRace);
        SendState(session);

        _writer.WriteLine(session, "");
        _writer.WriteLine(session, RaceHeader);
        _writer.WriteLine(session, "");

        foreach (PlayerRace race in RaceTable.Playable)
        {
            _writer.WriteText(session, "  " + race.Name + " ");
        }

        _writer.WriteLine(session, "");
        _writer.WriteText(session, RacePromptShort);
    }

    /// <summary>
    /// Turns a stored document into a live character, on the pulse thread.
    /// </summary>
    /// <param name="save">Document from the authenticator.</param>
    /// <param name="preferredVnum">
    /// Room to use when the document carries none, or 0 to use the configured start room.
    /// A new character is placed in the school room this way.
    /// </param>
    /// <returns>The attached character.</returns>
    /// <remarks>
    /// Identity is minted here rather than in the authenticator, because the id counter
    /// belongs to the world. A document with no room, or one pointing at a vnum this world
    /// does not have, falls back to the preferred room, then the configured start room,
    /// and finally the first room, so a redeployed world cannot strand a player outside
    /// every area.
    /// </remarks>
    private Character Attach(CharacterSaveData save, int preferredVnum = 0)
    {
        Character character = new(_world.NewCharacterId(), save.Name);

        // The world-aware overload rebuilds the carried objects as well as the character.
        save.ApplyTo(character, _world);

        // clear_char stamps logon when the struct is allocated, which for a player is the
        // session they arrive on: the clock this session adds runs from here.
        PlayerClock.StampSession(character, _clock.GetUtcNow().ToUnixTimeSeconds());

        Room? room = _world.GetRoom(ResolveRoomVnum(save, preferredVnum));

        if (room is null && _world.Rooms.Count > 0)
        {
            room = _world.Rooms[0];
        }

        _world.AddCharacter(character);
        room?.AddCharacter(character);

        // The `#PET` section, in the source's order: the pet is rebuilt after its owner is in
        // the world, so it lands in the same room and follows them from the first pulse.
        if (save is { PetVnum: > 0, Pet: CharacterSaveData pet })
        {
            Followers.RestorePet(new CommandContext(character, _world, _sink), character, save.PetVnum, pet);
        }

        return character;
    }

    private int ResolveRoomVnum(CharacterSaveData save, int preferredVnum)
    {
        if (save.RoomVnum != 0)
        {
            return save.RoomVnum;
        }

        return preferredVnum != 0 ? preferredVnum : _options.StartRoomVnum;
    }
}
