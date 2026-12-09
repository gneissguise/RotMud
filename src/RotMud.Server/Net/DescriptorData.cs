using RotMud.Commands.Olc;
using RotMud.Core.Domain;
using RotMud.Core.Progression;
using RotMud.Core.Serialization;

namespace RotMud.Server.Net;

/// <summary>
/// One connected descriptor: the inbound mailbox, the outbound queue, the login
/// state, and the character it drives. This is the port's
/// <c>DESCRIPTOR_DATA</c> (<c>rot14-src/src/merc.h:347</c>).
/// </summary>
/// <remarks>
/// <para>
/// The inbound and outbound sides are thread safe. Everything else is owned by
/// the pulse loop: only <see cref="GameLoop"/> may change <see cref="State"/>,
/// <see cref="Character"/>, or the prompt flags, because those describe world
/// state. The socket receive loop may set <see cref="Client"/>,
/// <see cref="LastClientActivity"/>, and call <see cref="RequestClose"/>.
/// </para>
/// <para>
/// <see cref="Staging"/> is a scratch buffer for the pulse loop so building a
/// prompt does not allocate. It is not thread safe; the receive loop keeps its
/// own <see cref="PooledBufferWriter"/>.
/// </para>
/// </remarks>
public sealed class DescriptorData : IDisposable
{
    private readonly CancellationTokenSource _lifetime = new();
    private readonly CancellationToken _lifetimeToken;
    private int _requestedCloseCode;
    private int _closed;
    private long _lastActivityTicks;

    /// <summary>Creates a descriptor for an accepted socket.</summary>
    /// <param name="id">Monotonic connection id, used in logs.</param>
    /// <param name="channel">Inbound mailbox for this connection.</param>
    /// <param name="output">Outbound queue for this connection.</param>
    /// <param name="remoteAddress">Peer address, for logs only.</param>
    public DescriptorData(long id, ConnectionChannel channel, OutboundBuffer output, string remoteAddress)
    {
        ArgumentNullException.ThrowIfNull(channel);
        ArgumentNullException.ThrowIfNull(output);

        Id = id;
        Channel = channel;
        Output = output;
        RemoteAddress = remoteAddress ?? "";
        _lifetimeToken = _lifetime.Token;
    }

    /// <summary>Monotonic connection id, for logs.</summary>
    public long Id { get; }

    /// <summary>Inbound mailbox drained by the pulse loop.</summary>
    public ConnectionChannel Channel { get; }

    /// <summary>Outbound queue drained by the send loop.</summary>
    public OutboundBuffer Output { get; }

    /// <summary>Scratch buffer for building outbound payloads on the pulse loop.</summary>
    public PooledBufferWriter Staging { get; } = new();

    /// <summary>Canonicaliser and repeat counters, one per connection.</summary>
    public CommandInput Input { get; } = new();

    /// <summary>Peer address, for logs only.</summary>
    public string RemoteAddress { get; }

    /// <summary>
    /// Signalled when the connection must stop. Captured at construction so the
    /// token stays usable after <see cref="Dispose"/> releases the source.
    /// </summary>
    public CancellationToken Lifetime => _lifetimeToken;

    /// <summary>Current login or play state.</summary>
    public ConnectionState State { get; private set; } = ConnectionState.GetName;

    /// <summary>The character in play, or null while logging in.</summary>
    public Character? Character { get; set; }

    /// <summary>
    /// The connection reading this one's input, matching <c>descriptor_data.snoop_by</c>.
    /// </summary>
    /// <remarks>
    /// Held as the descriptor rather than the character so a staff member who switches
    /// bodies keeps the snoop, which is what the C pointer does. Pulse thread only.
    /// </remarks>
    public DescriptorData? SnoopBy { get; set; }

    /// <summary>
    /// This connection's OLC state, the <c>descriptor_data.editor</c> and <c>pEdit</c> pair.
    /// </summary>
    /// <remarks>
    /// One editor per connection, and it dies with the connection, which is what makes a
    /// dropped session leave no modal state behind for the next login to inherit.
    /// </remarks>
    public OlcSession Olc { get; } = new();

    /// <summary>Whether the client is currently masking input.</summary>
    public bool IsMasking { get; private set; }

    /// <summary>Whether a prompt is waiting to be appended on this pulse.</summary>
    public bool PromptPending { get; set; }

    /// <summary>
    /// Whether a command has been dispatched since the last flush. Mirrors
    /// <c>d-&gt;fcommand</c> and drives the leading newline in
    /// <c>write_to_buffer</c>.
    /// </summary>
    public bool CommandSinceLastOutput { get; set; }

    /// <summary>Last frame received from the client, in UTC.</summary>
    public DateTimeOffset LastClientActivity =>
        new(Volatile.Read(ref _lastActivityTicks), TimeSpan.Zero);

    /// <summary>Name collected while logging in, before a character exists.</summary>
    public string PendingName { get; set; } = "";

    /// <summary>
    /// Argon2id PHC string for the password entered during character creation.
    /// </summary>
    /// <remarks>
    /// The plaintext never outlives the line that produced it: it is hashed off the
    /// pulse loop and only the hash is kept, which is the same shape a ROT player
    /// file stores. The field is cleared when the session leaves login.
    /// </remarks>
    public string PendingPasswordHash { get; set; } = "";

    /// <summary>
    /// Whether the session was admitted because its row had no password hash and the configured
    /// default password was accepted, so the player must set one of their own.
    /// </summary>
    /// <remarks>
    /// Set from <see cref="LoginResult.UsedDefaultPassword"/> when the credentials are applied and
    /// cleared when the <c>password</c> exchange stores a replacement, so the notice is shown once
    /// per login rather than on every prompt.
    /// </remarks>
    public bool MustChangePassword { get; set; }

    /// <summary>
    /// Document being assembled during character creation.
    /// </summary>
    /// <remarks>
    /// Each creation state fills one field: race, sex, class, then alignment. The
    /// finished document goes to the registrar, which owns the write.
    /// </remarks>
    public CharacterSaveData? PendingSave { get; set; }

    /// <summary>
    /// Live character being created, built from <see cref="PendingSave"/> once the alignment
    /// prompt is answered.
    /// </summary>
    /// <remarks>
    /// The customization menu spends creation points and grants skills on a real
    /// <see cref="Character"/>, so the last creation states work on this draft rather than on
    /// the document, and the document is rebuilt from it at the end.
    /// </remarks>
    public Character? PendingCharacter { get; set; }

    /// <summary>Customization menu in progress, matching <c>char_data.gen_data</c>.</summary>
    public GroupMenu? PendingMenu { get; set; }

    /// <summary>
    /// Whether this session just finished creating its character.
    /// </summary>
    /// <remarks>
    /// Set when the registration is written and consumed once the character enters play,
    /// which is where <c>nanny</c> grants the survival pack and the map objects.
    /// </remarks>
    public bool IsNewCharacter { get; set; }

    /// <summary>
    /// Whether this session is rebuilding a character who rerolled.
    /// </summary>
    /// <remarks>
    /// A rerolled character keeps its name and its credential but not its body, so the
    /// finished creation overwrites the stored row instead of inserting a new one.
    /// </remarks>
    public bool IsReroll { get; set; }

    /// <summary>
    /// Text still waiting to be paged out, matching <c>descriptor_data.showstr_head</c>.
    /// </summary>
    /// <remarks>
    /// The C translates the brace tokens before staging, which the port does not need: the
    /// pager hands each slice back to <see cref="PromptWriter"/>, which colours it, so the
    /// stored text stays the string the command produced.
    /// </remarks>
    public string? PageText { get; set; }

    /// <summary>Offset of the next unshown character, matching <c>descriptor_data.showstr_point</c>.</summary>
    public int PageOffset { get; set; }

    /// <summary>Whether a page is waiting for the player to ask for the next one.</summary>
    public bool HasPendingPage => !string.IsNullOrEmpty(PageText);

    /// <summary>Which masked credential prompt is waiting, if any.</summary>
    public PasswordStep PasswordStep { get; set; }

    /// <summary>Drops whatever page was staged, the <c>free_string(showstr_head)</c> reset.</summary>
    public void ClearPage()
    {
        PageText = null;
        PageOffset = 0;
    }

    /// <summary>Records that a frame arrived from the client.</summary>
    /// <param name="now">Current UTC time.</param>
    public void MarkActivity(DateTimeOffset now) =>
        Volatile.Write(ref _lastActivityTicks, now.UtcTicks);

    /// <summary>Close code the transport should send, or 0 when none was requested.</summary>
    public int RequestedCloseCode => Volatile.Read(ref _requestedCloseCode);

    /// <summary>
    /// Whether the connection is closing or closed. Queued work that would attach
    /// a character checks this first.
    /// </summary>
    public bool IsClosed => Volatile.Read(ref _closed) != 0;

    /// <summary>Changes the login state.</summary>
    /// <param name="state">New state.</param>
    /// <returns>Whether the state changed.</returns>
    public bool TrySetState(ConnectionState state)
    {
        if (State == state)
        {
            return false;
        }

        State = state;
        return true;
    }

    /// <summary>Records that the client must mask its input.</summary>
    /// <param name="masking">Whether to mask.</param>
    /// <returns>Whether the value changed.</returns>
    public bool TrySetMasking(bool masking)
    {
        if (IsMasking == masking)
        {
            return false;
        }

        IsMasking = masking;
        return true;
    }

    /// <summary>Asks the transport to close the connection with a close code. Safe from any thread.</summary>
    /// <param name="closeCode">One of the <see cref="WebSocketCloseCode"/> values.</param>
    public void RequestClose(int closeCode)
    {
        if (Interlocked.CompareExchange(ref _requestedCloseCode, closeCode, 0) != 0)
        {
            return;
        }

        Volatile.Write(ref _closed, 1);

        try
        {
            _lifetime.Cancel();
        }
        catch (ObjectDisposedException)
        {
            // The pulse loop already tore the descriptor down.
        }
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        Volatile.Write(ref _closed, 1);
        Channel.Dispose();
        Output.Dispose();
        Staging.Dispose();
        _lifetime.Dispose();
    }
}
