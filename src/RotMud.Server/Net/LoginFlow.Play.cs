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
/// Ported from <c>rot14-src/src/comm.c:1966</c> (<c>nanny</c>), its <c>check_playing</c>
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
    /// The greeting sent once the message of the day is acknowledged, matching the line at
    /// <c>comm.c:2587</c>. Tests assert against this constant so a test can never disagree with the
    /// server about it.
    /// </summary>
    public const string WelcomeLine = "Welcome to ROT 1.4.  Please do not feed the immortals.";

    /// <summary>
    /// Shown after the welcome line when the row had no hash and the default password was
    /// accepted.
    /// </summary>
    /// <remarks>
    /// The notice is deliberately on its own block and names the command: the account is safe only
    /// once somebody replaces the shared value, and that is the player's first task.
    /// </remarks>
    public const string DefaultPasswordNotice =
        "\n\rThis character had no password of its own, so the server admitted you with the default\n\r"
        + "password. Set your own now: type `password` and follow the two prompts.\n\r";

    /// <summary>
    /// Shows the message of the day and waits for one line, the <c>CON_READ_MOTD</c> state.
    /// </summary>
    /// <param name="session">Session that just authenticated.</param>
    /// <param name="save">Verified document.</param>
    private void BeginMotd(DescriptorData session, CharacterSaveData save)
    {
        session.PendingSave = save;
        session.TrySetState(ConnectionState.ReadMotd);
        SendState(session);

        string? motd = FindHelp("motd", save.Level);

        _writer.WriteText(session, motd ?? "No help on that word.");
        _writer.WriteText(session, "\n\r");
    }

    /// <summary>
    /// Answers <c>CON_READ_MOTD</c>; any line enters the world, as the source does.
    /// </summary>
    /// <param name="session">Session reading the MOTD.</param>
    /// <param name="line">Line that acknowledged the MOTD.</param>
    private void HandleReadMotd(DescriptorData session, ReadOnlySpan<char> line)
    {
        _ = line;

        if (session.PendingSave is CharacterSaveData save)
        {
            EnterWorld(session, save);
        }
    }

    /// <summary>
    /// Attaches a loaded document and drops the session into play.
    /// </summary>
    /// <param name="session">Session entering the world.</param>
    /// <param name="save">Document to attach.</param>
    private void EnterWorld(DescriptorData session, CharacterSaveData save)
    {
        bool isNew = session.IsNewCharacter;
        session.IsNewCharacter = false;

        Character character = Attach(save, isNew);
        session.Character = character;
        session.PendingSave = null;
        session.TrySetState(ConnectionState.Playing);
        SendState(session);
        _sessions.BindCharacter(session);

        _writer.WriteLine(session, WelcomeLine);

        if (session.MustChangePassword)
        {
            _writer.WriteText(session, DefaultPasswordNotice);
        }

        if (isNew)
        {
            // nanny hands out the pack and the maps, then points a raw recruit at the
            // newbie help entry before the first prompt.
            NewbieEquipment.GiveStartingEquipment(_world, character);
            _writer.WriteLine(session, "Ok.");
            _writer.WriteText(session, "\n\r");
            _executor.Execute(session, "help newbie info");
            _writer.WriteText(session, "\n\r");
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
        _executor.Execute(session, "unread");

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
    /// <para>
    /// Detaching is not just leaving the room. The displaced body owes a snapshot, because its
    /// teardown will never take one (the reference is cleared below), and it owes the release of
    /// its carried objects, because the attach rebuilds them from the document and the old
    /// instances would otherwise stay in the world index forever. The document handed to the
    /// attach is therefore the live body's own snapshot, not the older row the authenticator
    /// verified: anything gained since the last autosave travels with the player instead of being
    /// silently rolled back.
    /// </para>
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
                save = CharacterSaveData.FromCharacter(character, _clock.GetUtcNow());
                _sink.SaveCharacter(character);
                CharacterDeparture.LeaveWorld(_world, character);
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

        BeginMotd(session, save);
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
            ControlMessageWriter.SendEcho(session, false);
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
    /// <param name="isNew">Whether this session has just finished creating the character.</param>
    /// <returns>The attached character.</returns>
    /// <remarks>
    /// Identity is minted here rather than in the authenticator, because the id counter
    /// belongs to the world. The room comes from <see cref="ResolveRoomVnum"/>. Should even that
    /// room be missing from a reduced world, the character takes the first room the world holds,
    /// because the source's <c>char_to_room(ch, NULL)</c> would leave a roomless character that
    /// crashes on the next look.
    /// </remarks>
    private Character Attach(CharacterSaveData save, bool isNew)
    {
        Character character = new(_world.NewCharacterId(), save.Name);

        // The world-aware overload rebuilds the carried objects as well as the character.
        save.ApplyTo(character, _world);

        // clear_char stamps logon when the struct is allocated, which for a player is the
        // session they arrive on: the clock this session adds runs from here.
        PlayerClock.StampSession(character, _clock.GetUtcNow().ToUnixTimeSeconds());

        Room? room = _world.GetRoom(ResolveRoomVnum(save, character, isNew));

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

    /// <summary>
    /// Picks the room a session's character lands in, in the source's order.
    /// </summary>
    /// <param name="save">Document the character was rebuilt from.</param>
    /// <param name="character">The attached character, for its level, trust, and alignment.</param>
    /// <param name="isNew">Whether this session has just finished creating the character.</param>
    /// <returns>The room vnum to place the character in.</returns>
    /// <remarks>
    /// `nanny` (`comm.c:2621-2635`) puts a brand-new character in the school, and everybody else
    /// back in the room they saved in. Only when that room is null does the ladder begin: an
    /// immortal goes to the chat room, an evil character to the evil temple, and everybody else
    /// to the temple. A saved vnum whose area no longer loads leaves `in_room` null in the source,
    /// so the port asks the world whether it still holds the room and falls through when it does
    /// not, which is what keeps a redeployed world from stranding a player outside every area.
    /// </remarks>
    private int ResolveRoomVnum(CharacterSaveData save, Character character, bool isNew)
    {
        if (isNew)
        {
            return NewbieEquipment.SchoolRoomVnum;
        }

        if (save.RoomVnum != 0 && _world.GetRoom(save.RoomVnum) is not null)
        {
            return save.RoomVnum;
        }

        // IS_IMMORTAL reads get_trust, so a parked trust under COMM_TRUE_TRUST counts.
        if (TrustResolver.Resolve(character) >= Levels.Immortal)
        {
            return RoomVnums.Chat;
        }

        return character.Alignment < 0 ? RoomVnums.TempleEvil : RoomVnums.Temple;
    }
}
