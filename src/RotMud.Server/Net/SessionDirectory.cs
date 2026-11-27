using RotMud.Commands.Interp;
using RotMud.Core.Domain;

namespace RotMud.Server.Net;

/// <summary>
/// The live connection view the staff commands read, backed by the session
/// registry.
/// </summary>
/// <remarks>
/// The registry is written by the socket threads, so every read goes through its
/// snapshot rather than a live view: a command that walked the dictionary directly
/// could see a half-built or half-torn-down session.
/// </remarks>
public sealed class SessionDirectory : IConnectionDirectory
{
    private readonly SessionRegistry _registry;

    /// <summary>Creates the directory.</summary>
    /// <param name="registry">Registry holding the sessions.</param>
    /// <exception cref="ArgumentNullException"><paramref name="registry"/> is null.</exception>
    public SessionDirectory(SessionRegistry registry)
    {
        ArgumentNullException.ThrowIfNull(registry);

        _registry = registry;
    }

    /// <inheritdoc />
    public IReadOnlyList<SessionInfo> Snapshot()
    {
        IReadOnlyList<DescriptorData> sessions = _registry.Snapshot();
        SessionInfo[] connections = new SessionInfo[sessions.Count];

        for (int index = 0; index < sessions.Count; index++)
        {
            DescriptorData session = sessions[index];

            connections[index] = new SessionInfo(
                session.Id,
                session.Character,
                (int)session.State,
                session.RemoteAddress);
        }

        return connections;
    }

    /// <inheritdoc />
    public bool HasSession(Character character)
    {
        ArgumentNullException.ThrowIfNull(character);

        return _registry.TryGetByCharacter(character.Id, out _);
    }

    /// <inheritdoc />
    public bool Disconnect(long sessionId)
    {
        foreach (DescriptorData session in _registry.Snapshot())
        {
            if (session.Id != sessionId || session.IsClosed)
            {
                continue;
            }

            session.RequestClose(WebSocketCloseCode.Normal);

            return true;
        }

        return false;
    }

    /// <inheritdoc />
    public SnoopResult Snoop(Character watcher, Character target)
    {
        ArgumentNullException.ThrowIfNull(watcher);
        ArgumentNullException.ThrowIfNull(target);

        if (!_registry.TryGetByCharacter(target.Id, out DescriptorData victim))
        {
            return SnoopResult.NoSession;
        }

        if (victim.SnoopBy is not null)
        {
            return SnoopResult.Busy;
        }

        if (!_registry.TryGetByCharacter(watcher.Id, out DescriptorData reader))
        {
            return SnoopResult.NoSession;
        }

        // The source walks who snoops on the watcher to catch an attempt to put the
        // chain back on itself; a switched body counts as its puppeteer.
        for (DescriptorData? walk = reader.SnoopBy; walk is not null; walk = walk.SnoopBy)
        {
            if (ReferenceEquals(walk.Character, target)
                || ReferenceEquals(walk.Character?.Original, target))
            {
                return SnoopResult.Loop;
            }
        }

        victim.SnoopBy = reader;
        return SnoopResult.Started;
    }

    /// <inheritdoc />
    public void ClearSnoops(Character watcher)
    {
        ArgumentNullException.ThrowIfNull(watcher);

        if (!_registry.TryGetByCharacter(watcher.Id, out DescriptorData reader))
        {
            return;
        }

        foreach (DescriptorData session in _registry.Snapshot())
        {
            if (ReferenceEquals(session.SnoopBy, reader))
            {
                session.SnoopBy = null;
            }
        }
    }

    /// <inheritdoc />
    public bool SwitchInto(Character staff, Character mobile)
    {
        ArgumentNullException.ThrowIfNull(staff);
        ArgumentNullException.ThrowIfNull(mobile);

        if (!_registry.TryGetByCharacter(staff.Id, out DescriptorData session))
        {
            return false;
        }

        if (_registry.TryGetByCharacter(mobile.Id, out _))
        {
            return false;
        }

        // Rebound rather than unbound: the descriptor stays, so the snoops it holds stay with it the
        // way do_switch leaves snoop_by alone.
        session.Character = mobile;
        mobile.Original = staff;
        _registry.RebindCharacter(session, staff);

        // The next prompt belongs to the new body.
        session.PromptPending = false;
        return true;
    }

    /// <inheritdoc />
    public bool ReturnToBody(Character body)
    {
        ArgumentNullException.ThrowIfNull(body);

        if (body.Original is not Character staff)
        {
            return false;
        }

        if (!_registry.TryGetByCharacter(body.Id, out DescriptorData session))
        {
            return false;
        }

        // Same as the switch: do_return swaps the pointers back and leaves snoop_by alone.
        session.Character = staff;
        body.Original = null;
        _registry.RebindCharacter(session, body);
        session.PromptPending = false;
        return true;
    }
}
