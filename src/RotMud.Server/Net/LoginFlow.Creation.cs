using RotMud.Commands.Comm;
using RotMud.Core.Domain;
using RotMud.Core.Progression;
using RotMud.Core.Serialization;

namespace RotMud.Server.Net;

/// <summary>
/// The character-creation half of <c>nanny</c>: the states from
/// <c>CON_GET_NEW_PASSWORD</c> to <c>CON_GET_ALIGNMENT</c>, plus the shared finishing step.
/// </summary>
/// <remarks>
/// <para>
/// Ported from <c>rot14-src/src/comm.c:2221-2430</c>. The prompts, refusals, race
/// and class listings, and the alignment values match the source. Two Argon2id
/// calls happen off the pulse loop, so the plaintext password lives only as long
/// as the line that produced it and only the PHC string is kept.
/// </para>
/// <para>
/// The three states that follow alignment, the customization menu and the weapon pick,
/// live in <c>LoginFlow.Creation.Groups.cs</c> because they are the only ones that need a
/// live character rather than a document.
/// </para>
/// </remarks>
public sealed partial class LoginFlow
{
    private const string RaceHeader = "The following races are available:";
    private const string RacePrompt = "What is your race (help for more information)? ";
    private const string RacePromptShort = "What is your race? (help for more information) ";
    private const string InvalidRaceMessage = "That is not a valid race.";
    private const string SexPrompt = "What is your sex (M/F/N)? ";
    private const string InvalidSexMessage = "That's not a sex.\n\rWhat IS your sex? ";
    private const string ClassHeader = "The following classes are available:";
    private const string ClassPrompt = "What is your class ? ";
    private const string InvalidClassMessage = "That's not a class.\n\rWhat IS your class? ";
    private const string NotFirstTierMessage = "That's not a first tier class.\n\rWhat IS your class? ";
    private const string NotSecondTierMessage = "That's not a second tier class.\n\rWhat IS your class? ";
    private const string AlignmentPrompt = "Which alignment (G/N/E)? ";
    private const string InvalidAlignmentMessage = "That's not a valid alignment.\n\rWhich alignment (G/N/E)? ";
    private const string RetryPasswordPrompt = "Retype password: ";

    /// <summary>Starts creation for a name the authenticator reported as free.</summary>
    /// <param name="session">Session being created.</param>
    /// <param name="name">Name the player typed.</param>
    private void BeginCreation(DescriptorData session, string name)
    {
        session.PendingName = name;
        session.PendingSave = null;
        session.PendingPasswordHash = "";

        WriteMasking(session, true);

        _writer.WriteText(session, "New character.\n\rGive me a password for " + name + ": ");

        if (session.TrySetState(ConnectionState.GetNewPassword))
        {
            SendState(session);
        }

        session.PromptPending = false;
    }

    private void HandleNewPassword(DescriptorData session, ReadOnlySpan<char> line)
    {
        if (line.Length < MinPasswordLength)
        {
            // nanny writes the refusal and the prompt back to back, then waits again
            // in the same state.
            _writer.WriteLine(session, "Password must be at least five characters long.");
            _writer.WriteText(session, NewPasswordPrompt);
            return;
        }

        int length = line.Length;
        char[] buffer = _passwordPool.Rent(length);
        line.CopyTo(buffer);

        _ = HashNewPasswordAsync(session, buffer, length);
    }

    private async Task HashNewPasswordAsync(DescriptorData session, char[] buffer, int length)
    {
        string hash;

        try
        {
            // Argon2id is deliberately expensive, so it never runs on the loop.
            hash = await Task.Run(() => _hasher.Hash(buffer.AsSpan(0, length)), session.Lifetime)
                .ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            return;
        }
        catch (Exception)
        {
            hash = "";
        }
        finally
        {
            ClearAndReturn(buffer, length);
        }

        _world.EnqueueAction(() => ContinueAfterNewPassword(session, hash));
    }

    private void ContinueAfterNewPassword(DescriptorData session, string hash)
    {
        if (session.IsClosed)
        {
            return;
        }

        if (hash.Length == 0)
        {
            ReturnToNamePrompt(session, _options.FailureMessage);
            return;
        }

        session.PendingPasswordHash = hash;
        session.TrySetState(ConnectionState.ConfirmNewPassword);
        SendState(session);
        _writer.WriteText(session, ConfirmPasswordPrompt);
    }

    private void HandleConfirmNewPassword(DescriptorData session, ReadOnlySpan<char> line)
    {
        int length = line.Length;
        char[] buffer = _passwordPool.Rent(length < 1 ? 1 : length);
        line.CopyTo(buffer);

        _ = VerifyNewPasswordAsync(session, buffer, length);
    }

    private async Task VerifyNewPasswordAsync(DescriptorData session, char[] buffer, int length)
    {
        bool matches;

        try
        {
            string stored = session.PendingPasswordHash;
            matches = stored.Length != 0
                && await Task.Run(() => _hasher.Verify(buffer.AsSpan(0, length), stored), session.Lifetime)
                    .ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            return;
        }
        catch (Exception)
        {
            matches = false;
        }
        finally
        {
            ClearAndReturn(buffer, length);
        }

        _world.EnqueueAction(() =>
        {
            if (matches)
            {
                BeginRaceSelection(session);
            }
            else
            {
                RetryNewPassword(session);
            }
        });
    }

    private void RetryNewPassword(DescriptorData session)
    {
        if (session.IsClosed)
        {
            return;
        }

        session.PendingPasswordHash = "";
        session.TrySetState(ConnectionState.GetNewPassword);
        SendState(session);

        _writer.WriteLine(session, "Passwords don't match.");
        _writer.WriteText(session, RetryPasswordPrompt);
    }

    private void BeginRaceSelection(DescriptorData session)
    {
        if (session.IsClosed)
        {
            return;
        }

        session.PendingSave = NewPlayer.Create(session.PendingName, _clock.GetUtcNow());
        WriteMasking(session, false);
        session.TrySetState(ConnectionState.GetNewRace);
        SendState(session);

        _writer.WriteLine(session, RaceHeader);
        _writer.WriteText(session, "\n\r");

        int column = 0;

        foreach (PlayerRace race in RaceTable.Playable)
        {
            // sprintf(newbuf, "%6s%-24s", ...) from nanny.
            _writer.WriteText(session, "      " + race.Name.PadRight(24, ' '));

            if (++column >= 2)
            {
                _writer.WriteLine(session, "");
                column = 0;
            }
        }

        if (column != 0)
        {
            _writer.WriteLine(session, "");
        }

        _writer.WriteLine(session, "");
        _writer.WriteText(session, RacePrompt);
    }

    private void HandleRace(DescriptorData session, ReadOnlySpan<char> line)
    {
        ReadOnlySpan<char> word = FirstWord(line);

        PlayerRace? race = RaceTable.Lookup(word);

        if (race is null)
        {
            _writer.WriteLine(session, InvalidRaceMessage);
            WriteRaceList(session);
            return;
        }

        session.PendingSave = (session.PendingSave ?? NewPlayer.Create(session.PendingName, _clock.GetUtcNow())) with
        {
            Race = race.Index,
            Size = race.Size,
            AffectedBy = (ulong)race.AffectedBy,
            ShieldedBy = (ulong)race.ShieldedBy,
            Immunity = (ulong)race.Immunity,
            Resistance = (ulong)race.Resistance,
            Vulnerability = (ulong)race.Vulnerability,
            Form = (ulong)race.Form,
            Parts = (ulong)race.Parts,

            // nanny copies pc_race_table.stats into perm_stat at this point.
            PermStats = [.. race.StartingStats],
            CreationPoints = race.Points,
        };

        session.TrySetState(ConnectionState.GetNewSex);
        SendState(session);
        _writer.WriteText(session, SexPrompt);
    }

    private void WriteRaceList(DescriptorData session)
    {
        _writer.WriteLine(session, RaceHeader);

        foreach (PlayerRace race in RaceTable.Playable)
        {
            _writer.WriteText(session, "  " + race.Name + " ");
        }

        _writer.WriteLine(session, "");
        _writer.WriteText(session, RacePromptShort);
    }

    private void HandleSex(DescriptorData session, ReadOnlySpan<char> line)
    {
        ReadOnlySpan<char> trimmed = line.Trim();

        if (trimmed.IsEmpty)
        {
            _writer.WriteText(session, InvalidSexMessage);
            return;
        }

        int sex = char.ToLowerInvariant(trimmed[0]) switch
        {
            'm' => 1,
            'f' => 2,
            'n' => 0,
            _ => -1,
        };

        if (sex < 0)
        {
            _writer.WriteText(session, InvalidSexMessage);
            return;
        }

        session.PendingSave = (session.PendingSave ?? NewPlayer.Create(session.PendingName, _clock.GetUtcNow())) with
        {
            Sex = sex,
            TrueSex = sex,
        };

        session.TrySetState(ConnectionState.GetNewClass);
        SendState(session);

        _writer.WriteLine(session, ClassHeader);
        _writer.WriteText(session, "\n\r");

        // comm.c offers one half of the table: the first seven classes for an ordinary
        // character, the second seven for one rebuilt by a reroll.
        bool rerolled = Rerolled(session);
        int from = rerolled ? ClassTable.Count / 2 : 0;
        int to = rerolled ? ClassTable.Count : ClassTable.Count / 2;

        for (int index = from; index < to; index++)
        {
            _writer.WriteLine(session, "      " + ClassTable.NameOf(index).ToString());
        }

        _writer.WriteLine(session, "");
        _writer.WriteText(session, ClassPrompt);
    }

    private void HandleClass(DescriptorData session, ReadOnlySpan<char> line)
    {
        ReadOnlySpan<char> word = FirstWord(line);
        bool rerolled = Rerolled(session);
        int classIndex = LookupClass(word, rerolled ? ClassTier.Second : ClassTier.First);

        if (classIndex < 0)
        {
            int anyClass = LookupClass(word, ClassTier.Any);
            string refusal = anyClass < 0
                ? InvalidClassMessage
                : rerolled ? NotSecondTierMessage : NotFirstTierMessage;

            _writer.WriteText(session, refusal);
            return;
        }

        CharacterSaveData pending =
            session.PendingSave ?? NewPlayer.Create(session.PendingName, _clock.GetUtcNow());

        session.PendingSave = pending with
        {
            Class = classIndex,
        };

        // nanny reports the new player to the staff at this prompt, the creation notice first
        // and then the site report, before it offers the alignment question.
        WiznetLines.Newbie(_world, _sink, session.PendingName);
        WiznetLines.NewPlayer(_world, _sink, session.PendingName, session.RemoteAddress, pending.Level);

        session.TrySetState(ConnectionState.GetAlignment);
        SendState(session);

        _writer.WriteLine(session, "");
        _writer.WriteLine(session, "You may be good, neutral, or evil.");
        _writer.WriteText(session, AlignmentPrompt);
    }

    private void HandleAlignment(DescriptorData session, ReadOnlySpan<char> line)
    {
        ReadOnlySpan<char> trimmed = line.Trim();

        if (trimmed.IsEmpty)
        {
            _writer.WriteText(session, InvalidAlignmentMessage);
            return;
        }

        int alignment = char.ToLowerInvariant(trimmed[0]) switch
        {
            'g' => 750,
            'n' => 0,
            'e' => -750,
            _ => int.MinValue,
        };

        if (alignment == int.MinValue)
        {
            _writer.WriteText(session, InvalidAlignmentMessage);
            return;
        }

        CharacterSaveData? save = session.PendingSave;

        if (save is null)
        {
            ReturnToNamePrompt(session, _options.FailureMessage);
            return;
        }

        // The finishing bonuses live on the domain type, so the draft character goes
        // through the same path a loaded one would.
        Character draft = new(0, save.Name);
        save.ApplyTo(draft);
        draft.Alignment = alignment;

        // nanny grants the race's bonus groups, the basic group, and the class base group at
        // this prompt, before it offers the customization branch, so the menu can price what
        // is left and refuse what is already known.
        SkillGrants.GrantStartingSkills(draft);

        session.PendingCharacter = draft;
        session.TrySetState(ConnectionState.DefaultChoice);
        SendState(session);

        _writer.WriteLine(session, "");
        _writer.WriteLine(session, CustomizeQuestion);
        _writer.WriteLine(session, CustomizeExplanation);
        _writer.WriteText(session, CustomizePrompt);
    }

    /// <summary>
    /// Writes the finished character and hands it to the registrar, which owns the write.
    /// </summary>
    /// <param name="session">Session that finished creation.</param>
    private void FinishCreation(DescriptorData session)
    {
        Character? draft = session.PendingCharacter;

        if (draft is null)
        {
            ReturnToNamePrompt(session, _options.FailureMessage);
            return;
        }

        CharacterCreation.Finish(draft);

        CharacterSaveData finished = CharacterSaveData.FromCharacter(draft, _clock.GetUtcNow());
        string hash = session.PendingPasswordHash;

        session.PendingSave = null;
        session.PendingCharacter = null;
        session.PendingMenu = null;
        session.PendingPasswordHash = "";

        if (session.IsReroll)
        {
            // A reroll reuses the name and the credential, so the row is overwritten rather
            // than inserted, and the rebuilt character keeps the reroll's tier.
            session.IsReroll = false;
            session.IsNewCharacter = true;
            _ = ReplaceAsync(session, finished);
            return;
        }

        session.IsNewCharacter = true;

        _ = RegisterAsync(session, finished, hash);
    }

    private async Task RegisterAsync(DescriptorData session, CharacterSaveData save, string passwordHash)
    {
        LoginResult result;

        try
        {
            // Registration opens a SQLite connection and commits a row, and that client completes
            // its async API synchronously, which would put the write inside the pulse step. The
            // Task.Run is what the password paths already do for the same reason.
            result = await Task.Run(
                    () => _registrar.RegisterAsync(save, passwordHash, session.Lifetime).AsTask(),
                    session.Lifetime)
                .ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            return;
        }
        catch (Exception)
        {
            result = LoginResult.Rejected();
        }

        _world.EnqueueAction(() => Apply(session, result));
    }

    private async Task ReplaceAsync(DescriptorData session, CharacterSaveData save)
    {
        LoginResult result;

        try
        {
            // Same reason as RegisterAsync: the write must not run inside the pulse step.
            result = await Task.Run(
                    () => _registrar.ReplaceAsync(save, session.Lifetime).AsTask(),
                    session.Lifetime)
                .ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            return;
        }
        catch (Exception)
        {
            result = LoginResult.Rejected();
        }

        _world.EnqueueAction(() => Apply(session, result));
    }

    private void WriteMasking(DescriptorData session, bool masking)
    {
        if (session.TrySetMasking(masking))
        {
            _writer.WriteControl(
                session,
                staging => ControlMessageWriter.WriteEcho(staging, masking));
        }
    }

    private static ReadOnlySpan<char> FirstWord(ReadOnlySpan<char> line)
    {
        ReadOnlySpan<char> trimmed = line.Trim();

        for (int index = 0; index < trimmed.Length; index++)
        {
            if (char.IsWhiteSpace(trimmed[index]))
            {
                return trimmed[..index];
            }
        }

        return trimmed;
    }

    /// <summary>
    /// Matches a class word the way <c>class_lookup</c> does: exact first, then a
    /// unique prefix.
    /// </summary>
    /// <param name="word">Word the player typed.</param>
    /// <param name="tier">Which half of the table may match.</param>
    /// <returns>The class index, or -1 when nothing matches or a tier check fails.</returns>
    private static int LookupClass(ReadOnlySpan<char> word, ClassTier tier)
    {
        if (word.IsEmpty)
        {
            return -1;
        }

        int half = ClassTable.Count / 2;
        int from = tier == ClassTier.Second ? half : 0;
        int to = tier == ClassTier.First ? half : ClassTable.Count;
        int prefixMatch = -1;
        int prefixMatches = 0;

        for (int index = from; index < to; index++)
        {
            ReadOnlySpan<char> name = ClassTable.NameOf(index);

            if (name.Equals(word, StringComparison.OrdinalIgnoreCase))
            {
                return index;
            }

            if (name.StartsWith(word, StringComparison.OrdinalIgnoreCase))
            {
                prefixMatch = index;
                prefixMatches++;
            }
        }

        return prefixMatches == 1 ? prefixMatch : -1;
    }

    /// <summary>Whether this session is rebuilding a rerolled character.</summary>
    /// <param name="session">Session in creation.</param>
    /// <returns>Whether the second tier is on offer.</returns>
    private static bool Rerolled(DescriptorData session) =>
        session.PendingSave?.Tier == Character.RerollTier;

    /// <summary>Which half of the class table a lookup may match.</summary>
    private enum ClassTier
    {
        /// <summary>The first seven classes, for an ordinary character.</summary>
        First,

        /// <summary>The second seven classes, for a rerolled character.</summary>
        Second,

        /// <summary>Every class, used only to choose which refusal to print.</summary>
        Any,
    }
}
