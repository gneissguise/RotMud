using System.Buffers;
using RotMud.Commands.Comm;
using RotMud.Core.Domain;
using RotMud.Core.Serialization;
using RotMud.Server.Persistence;
using RotMud.Server.Security;
using RotMud.Server.Net.Routing;

namespace RotMud.Server.Net;

/// <summary>
/// The masked credential change behind <c>password</c>, the port of <c>do_password</c>
/// (<c>rot14-src/src/act_info.c:3552</c>).
/// </summary>
/// <remarks>
/// <para>
/// The source reads both values off the command line and compares the old one with
/// <c>crypt</c> on the spot. That cannot work here: an Argon2id verification at the project
/// floor costs sixty four mebibytes and three passes, which is far too long to spend on the
/// pulse thread. So the two values become masked prompts, the verification and the rewrite
/// run on the thread pool, and the answer comes back through
/// <c>MudWorld.EnqueueAction</c>. That is the one recorded deviation of the row.
/// </para>
/// <para>
/// The plaintext never outlives the line that produced it: it is copied into a pooled
/// character buffer, cleared, and returned, exactly as <see cref="LoginFlow"/> does. Only the
/// PHC string reaches the repository.
/// </para>
/// <para>
/// A wrong password costs <c>WAIT_STATE(ch, 40)</c>, four seconds of pulses turned into the
/// ten seconds the message promises, and the exchange ends rather than re-prompting, which is
/// what the C does.
/// </para>
/// </remarks>
public sealed class PasswordFlow : IPasswordGate
{
    /// <summary>The <c>WAIT_STATE(ch, 40)</c> from <c>do_password</c>: forty quarter-second pulses.</summary>
    public const int WrongPasswordPulses = 40;

    /// <summary>Prompt for the current password.</summary>
    public const string OldPasswordPrompt = "Old password: ";

    /// <summary>Prompt for the replacement password.</summary>
    public const string NewPasswordPrompt = "New password: ";

    /// <summary>Shown when the current password does not match the stored hash.</summary>
    public const string WrongPasswordLine = "Wrong password.  Wait 10 seconds.";

    /// <summary>Shown when the new password is shorter than five characters.</summary>
    public const string ShortPasswordLine = "New password must be at least five characters long.";

    /// <summary>Shown when the new hash is stored.</summary>
    public const string SuccessLine = "Ok.";

    /// <summary>Shown when the row would not accept the new hash.</summary>
    public const string StoreFailureLine = "Your password could not be changed. Try again later.";

    private readonly MudWorld _world;
    private readonly CharacterRepository _repository;
    private readonly CharacterCredentialVerifier _credentials;
    private readonly PromptWriter _writer;
    private readonly TimeProvider _clock;

    /// <summary>Creates the flow.</summary>
    /// <param name="world">World that the pooled work posts its answer to.</param>
    /// <param name="repository">Credential store.</param>
    /// <param name="credentials">Stored and default credential verifier.</param>
    /// <param name="writer">Output writer.</param>
    /// <param name="clock">Clock used for the row timestamp.</param>
    /// <exception cref="ArgumentNullException">A required argument is null.</exception>
    public PasswordFlow(
        MudWorld world,
        CharacterRepository repository,
        CharacterCredentialVerifier credentials,
        PromptWriter writer,
        TimeProvider clock)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(repository);
        ArgumentNullException.ThrowIfNull(credentials);
        ArgumentNullException.ThrowIfNull(writer);
        ArgumentNullException.ThrowIfNull(clock);

        _world = world;
        _repository = repository;
        _credentials = credentials;
        _writer = writer;
        _clock = clock;
    }

    /// <summary>Starts the exchange. Pulse thread only.</summary>
    /// <param name="session">Session of the character changing their credential.</param>
    /// <returns><see langword="true"/> when the old password prompt was shown.</returns>
    public bool Begin(DescriptorData session)
    {
        ArgumentNullException.ThrowIfNull(session);

        if (session.IsClosed || session.Character is not Character character || character.IsNpc)
        {
            return false;
        }

        session.PasswordStep = PasswordStep.Old;

        if (session.TrySetMasking(true))
        {
            _writer.WriteControl(session, static staging => ControlMessageWriter.WriteEcho(staging, true));
        }

        _writer.WriteText(session, OldPasswordPrompt);
        return true;
    }

    /// <summary>Handles one line while the exchange is running. Pulse thread only.</summary>
    /// <param name="session">Session that sent the line.</param>
    /// <param name="line">Raw line.</param>
    /// <returns><see langword="true"/> when the line belonged to the exchange and was consumed.</returns>
    public bool Handle(DescriptorData session, ReadOnlySpan<char> line)
    {
        ArgumentNullException.ThrowIfNull(session);

        switch (session.PasswordStep)
        {
            case PasswordStep.None:
                return false;

            case PasswordStep.Busy:
                // A hash is running on the pool. Drop the line rather than starting a
                // second verification on top of the first.
                return true;

            case PasswordStep.Old:
                Verify(session, line);
                return true;

            default:
                Update(session, line);
                return true;
        }
    }

    private void Verify(DescriptorData session, ReadOnlySpan<char> line)
    {
        string name = CharacterSaveData.NormalizeName(session.Character?.Name ?? "");

        if (name.Length == 0)
        {
            End(session, WrongPasswordLine);
            return;
        }

        int length = line.Length;
        char[] buffer = ArrayPool<char>.Shared.Rent(length < 1 ? 1 : length);
        line.CopyTo(buffer);

        session.PasswordStep = PasswordStep.Busy;
        _ = VerifyAsync(session, name, buffer, length);
    }

    private void Update(DescriptorData session, ReadOnlySpan<char> line)
    {
        // The source also rejects a tilde, but that guards the player file format, which
        // the port does not have: the hash is a PHC string in its own column.
        if (line.Length < LoginFlow.MinPasswordLength)
        {
            End(session, ShortPasswordLine);
            return;
        }

        string name = CharacterSaveData.NormalizeName(session.Character?.Name ?? "");

        if (name.Length == 0)
        {
            End(session, StoreFailureLine);
            return;
        }

        int length = line.Length;
        char[] buffer = ArrayPool<char>.Shared.Rent(length);
        line.CopyTo(buffer);

        session.PasswordStep = PasswordStep.Busy;
        _ = UpdateAsync(session, name, buffer, length);
    }

    private async Task VerifyAsync(DescriptorData session, string name, char[] buffer, int length)
    {
        bool accepted;

        try
        {
            // Task.Run, not a bare async method: Microsoft.Data.Sqlite completes its async
            // API synchronously, so an awaited read would still land on the pulse thread.
            accepted = await Task.Run(() => CheckAsync(name, buffer, length, session.Lifetime))
                .ConfigureAwait(false);
        }
        catch (Exception)
        {
            accepted = false;
        }
        finally
        {
            buffer.AsSpan(0, length).Clear();
            ArrayPool<char>.Shared.Return(buffer);
        }

        _world.EnqueueAction(() => ApplyVerify(session, accepted));
    }

    private async Task<bool> CheckAsync(string name, char[] buffer, int length, CancellationToken token)
    {
        string? hash = await _repository.LoadPasswordHashAsync(name, token).ConfigureAwait(false);

        // A row with no hash accepts the configured default as the old password, which is the
        // bootstrap the login notice tells the player to replace.
        return hash is not null && _credentials.Verify(buffer.AsSpan(0, length), hash);
    }

    private async Task UpdateAsync(DescriptorData session, string name, char[] buffer, int length)
    {
        bool written;

        try
        {
            written = await Task.Run(() => WriteAsync(name, buffer, length, session.Lifetime))
                .ConfigureAwait(false);
        }
        catch (Exception)
        {
            written = false;
        }
        finally
        {
            buffer.AsSpan(0, length).Clear();
            ArrayPool<char>.Shared.Return(buffer);
        }

        _world.EnqueueAction(() =>
        {
            if (written)
            {
                session.MustChangePassword = false;
            }

            End(session, written ? SuccessLine : StoreFailureLine);
        });
    }

    private async Task<bool> WriteAsync(string name, char[] buffer, int length, CancellationToken token)
    {
        string phc = _credentials.Hash(buffer.AsSpan(0, length));

        return await _repository
            .SetPasswordHashAsync(name, phc, _clock.GetUtcNow(), token)
            .ConfigureAwait(false);
    }

    private void ApplyVerify(DescriptorData session, bool accepted)
    {
        if (session.IsClosed)
        {
            session.PasswordStep = PasswordStep.None;
            return;
        }

        if (!accepted)
        {
            if (session.Character is Character character)
            {
                Comm.WaitState(character, WrongPasswordPulses);
            }

            End(session, WrongPasswordLine);
            return;
        }

        session.PasswordStep = PasswordStep.New;
        _writer.WriteText(session, NewPasswordPrompt);
    }

    private void End(DescriptorData session, string line)
    {
        session.PasswordStep = PasswordStep.None;

        if (session.TrySetMasking(false))
        {
            _writer.WriteControl(session, static staging => ControlMessageWriter.WriteEcho(staging, false));
        }

        if (session.IsClosed)
        {
            return;
        }

        _writer.WriteLine(session, line);
        session.PromptPending = true;
    }
}
