using RotMud.Core.Serialization;
using RotMud.Server.Net;

namespace RotMud.TestKit;

/// <summary>An authenticator that answers from a dictionary, so no database is needed.</summary>
public sealed class FakeAuthenticator : ILoginAuthenticator
{
    private readonly Dictionary<string, string> _accounts = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>How many attempts it has been asked to check.</summary>
    public int Attempts { get; private set; }

    /// <summary>Registers an account.</summary>
    public void Add(string name, string password) => _accounts.Add(name, password);

    /// <inheritdoc/>
    public ValueTask<bool> CharacterExistsAsync(string name, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return ValueTask.FromResult(_accounts.ContainsKey(name));
    }

    /// <inheritdoc/>
    public ValueTask<LoginResult> AuthenticateAsync(LoginRequest request, CancellationToken cancellationToken)
    {
        Attempts++;

        // The REPL reads the outcome only, so an empty document is enough here: the login flow is
        // the caller that turns a save into a character.
        return ValueTask.FromResult(
            _accounts.TryGetValue(request.Name, out string? password)
                && request.Password.Span.SequenceEqual(password)
                ? LoginResult.Success(new CharacterSaveData())
                : LoginResult.Rejected());
    }
}
