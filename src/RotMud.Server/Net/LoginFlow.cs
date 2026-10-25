using System.Buffers;
using RotMud.Core.Domain;

namespace RotMud.Server.Net;

/// <summary>
/// The port of <c>nanny</c> (<c>ROT1_4Src/src/comm.c:1966</c>), limited to the
/// states Phase 3 needs: <see cref="ConnectionState.GetName"/>,
/// <see cref="ConnectionState.GetOldPassword"/>, and
/// <see cref="ConnectionState.Playing"/>.
/// </summary>
/// <remarks>
/// <para>
/// Everything here runs on the pulse thread. The greeting is queued as an action
/// when the socket is accepted, so the banner and the state message are built
/// with the same staging buffer the pulse flush uses.
/// </para>
/// <para>
/// Passwords never become strings. They are copied into a pooled character
/// buffer, handed to <see cref="ILoginAuthenticator"/> as a
/// <see cref="ReadOnlyMemory{T}"/>, cleared, and returned to the pool. Nothing
/// about a rejected attempt is logged.
/// </para>
/// <para>
/// A rejected credential produces one message for both a missing account and a
/// wrong password, so the flow does not leak whether a name exists.
/// </para>
/// </remarks>
public sealed class LoginFlow
{
    /// <summary>Longest accepted player name.</summary>
    public const int MaxNameLength = 12;

    /// <summary>Prompt shown while collecting a name.</summary>
    public const string NamePrompt = "By what name do you wish to be known? ";

    /// <summary>Prompt shown while collecting a password.</summary>
    public const string PasswordPrompt = "Password: ";

    /// <summary>Shown when a name is rejected, before the name prompt is repeated.</summary>
    public const string IllegalNameMessage = "Illegal name, try another.";

    private readonly MudWorld _world;
    private readonly ILoginAuthenticator _authenticator;
    private readonly PromptWriter _writer;
    private readonly LoginOptions _options;

    /// <summary>Creates the flow.</summary>
    /// <param name="world">World that actions are posted to.</param>
    /// <param name="authenticator">Credential verifier.</param>
    /// <param name="writer">Output writer.</param>
    /// <param name="options">Login tunables.</param>
    public LoginFlow(MudWorld world, ILoginAuthenticator authenticator, PromptWriter writer, LoginOptions options)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(authenticator);
        ArgumentNullException.ThrowIfNull(writer);
        ArgumentNullException.ThrowIfNull(options);

        _world = world;
        _authenticator = authenticator;
        _writer = writer;
        _options = options;
    }

    /// <summary>Greets a freshly accepted connection. Pulse thread only.</summary>
    /// <param name="session">New session.</param>
    public void Begin(DescriptorData session)
    {
        ArgumentNullException.ThrowIfNull(session);

        _writer.WriteControl(session, static staging => ControlMessageWriter.WriteHello(staging));
        _writer.WriteLine(session, _options.Banner);

        session.TrySetState(ConnectionState.GetName);
        SendState(session);

        _writer.WriteText(session, NamePrompt);
    }

    /// <summary>Handles one canonicalized line. Pulse thread only.</summary>
    /// <param name="session">Session that sent the line.</param>
    /// <param name="line">Command text.</param>
    public void Handle(DescriptorData session, ReadOnlySpan<char> line)
    {
        ArgumentNullException.ThrowIfNull(session);

        switch (session.State)
        {
            case ConnectionState.GetName:
                HandleName(session, line);
                break;

            case ConnectionState.GetOldPassword:
                HandlePassword(session, line);
                break;

            default:
                break;
        }
    }

    private void HandleName(DescriptorData session, ReadOnlySpan<char> line)
    {
        ReadOnlySpan<char> trimmed = line.Trim();

        if (trimmed.IsEmpty)
        {
            // read_from_buffer guarantees a blank line becomes a single space, so an
            // empty name means the player pressed Enter at the name prompt. matching
            // nanny, that closes the connection.
            session.RequestClose(WebSocketCloseCode.Normal);
            return;
        }

        if (trimmed.Length > MaxNameLength)
        {
            // nanny rejects the name and asks again rather than truncating it, which
            // would quietly log the player in under a different name.
            _writer.WriteLine(session, IllegalNameMessage);
            _writer.WriteText(session, NamePrompt);
            return;
        }

        session.PendingName = Capitalize(trimmed);
        session.TrySetState(ConnectionState.GetOldPassword);
        SendState(session);

        if (session.TrySetMasking(true))
        {
            _writer.WriteControl(session, static staging => ControlMessageWriter.WriteEcho(staging, true));
        }

        _writer.WriteText(session, PasswordPrompt);
    }

    private void HandlePassword(DescriptorData session, ReadOnlySpan<char> line)
    {
        int length = line.Length;
        char[] buffer = ArrayPool<char>.Shared.Rent(length < 1 ? 1 : length);
        line.CopyTo(buffer);

        LoginRequest request = new(session.PendingName, buffer.AsMemory(0, length));
        ValueTask<LoginResult> pending;

        try
        {
            pending = _authenticator.AuthenticateAsync(request, session.Lifetime);
        }
        catch (OperationCanceledException)
        {
            // The connection went away mid-attempt; there is nobody to answer.
            ClearAndReturn(buffer, length);
            return;
        }
        catch (Exception)
        {
            ClearAndReturn(buffer, length);
            Apply(session, LoginResult.Rejected());
            return;
        }

        if (pending.IsCompletedSuccessfully)
        {
            LoginResult result = pending.Result;
            ClearAndReturn(buffer, length);
            Apply(session, result);
            return;
        }

        _ = CompleteAsync(session, buffer, length, pending);
    }

    private static string Capitalize(ReadOnlySpan<char> name)
    {
        if (name.IsEmpty)
        {
            return "";
        }

        if (!char.IsAsciiLetterLower(name[0]))
        {
            return name.ToString();
        }

        char[] characters = name.ToArray();
        characters[0] = char.ToUpperInvariant(characters[0]);
        return new string(characters);
    }

    private async Task CompleteAsync(DescriptorData session, char[] buffer, int length, ValueTask<LoginResult> pending)
    {
        LoginResult result;

        try
        {
            result = await pending.ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            result = LoginResult.Rejected();
        }
        catch (Exception)
        {
            result = LoginResult.Rejected();
        }
        finally
        {
            ClearAndReturn(buffer, length);
        }

        _world.EnqueueAction(() => Apply(session, result));
    }

    private void Apply(DescriptorData session, LoginResult result)
    {
        if (session.IsClosed)
        {
            // The connection ended while the check was running. Never attach a
            // character to a dead descriptor; drop it from the world instead.
            DetachCharacter(result.Character);
            return;
        }

        if (result.Outcome != LoginOutcome.Success || result.Character is null)
        {
            if (session.TrySetMasking(false))
            {
                _writer.WriteControl(session, static staging => ControlMessageWriter.WriteEcho(staging, false));
            }

            session.TrySetState(ConnectionState.GetName);
            SendState(session);

            _writer.WriteLine(session, _options.FailureMessage);
            _writer.WriteText(session, NamePrompt);
            session.PromptPending = false;
            return;
        }

        if (session.TrySetMasking(false))
        {
            _writer.WriteControl(session, static staging => ControlMessageWriter.WriteEcho(staging, false));
        }

        session.Character = result.Character;
        session.TrySetState(ConnectionState.Playing);
        SendState(session);

        _writer.WriteLine(session, "Welcome, " + result.Character.Name + ".");
        RoomDescriber.WriteLook(session, _writer, result.Character);
        session.PromptPending = true;
    }

    private void SendState(DescriptorData session)
    {
        ConnectionState state = session.State;
        _writer.WriteControl(session, staging => ControlMessageWriter.WriteState(staging, state));
    }

    private void DetachCharacter(Character? character)
    {
        if (character is null)
        {
            return;
        }

        character.LeaveRoom();
        _world.RemoveCharacter(character);
    }

    private static void ClearAndReturn(char[] buffer, int length)
    {
        buffer.AsSpan(0, length).Clear();
        ArrayPool<char>.Shared.Return(buffer);
    }
}
