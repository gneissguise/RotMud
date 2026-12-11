namespace RotMud.Core.Domain;

/// <summary>
/// The three vital pairs of <c>char_data</c> plus the stun counter. Mirrors
/// <c>hit</c>/<c>max_hit</c>, <c>mana</c>/<c>max_mana</c>,
/// <c>move</c>/<c>max_move</c>, and <c>stunned</c> in
/// <c>rot14-src/src/merc.h</c>.
/// </summary>
/// <remarks>
/// <para>
/// The six vital fields are signed 16-bit, matching <c>sh_int</c> on the Linux
/// build (<c>merc.h:77</c>). Signedness matters: <c>damage()</c> subtracts from
/// <c>hit</c> before <c>update_pos</c> resolves the outcome, so a character can
/// hold a negative hit value for the rest of the strike.
/// </para>
/// <para>
/// There is no maximum stun. <see cref="Stun"/> is a combat-round counter that
/// <c>multi_hit</c> decrements once per <c>PULSE_VIOLENCE</c>; it never appears
/// in the prompt and is never saved.
/// </para>
/// <para>
/// Use <see cref="CreateDefault"/> for the state of a brand new character.
/// <c>default(Vitals)</c> is all zeros, which no live character should hold, so
/// every container that owns this struct must initialise it explicitly.
/// </para>
/// </remarks>
public struct Vitals
{
    /// <summary>Vital value and maximum given to a brand new character (<c>recycle.c:418</c>).</summary>
    public const short NewCharacterValue = 100;

    /// <summary>Lowest storable vital value.</summary>
    public const short MinValue = short.MinValue;

    /// <summary>Highest storable vital value.</summary>
    public const short MaxValue = short.MaxValue;

    private short _hit;
    private short _maxHit;
    private short _mana;
    private short _maxMana;
    private short _move;
    private short _maxMove;
    private int _stun;

    /// <summary>Creates the state a fresh character starts with: six values at 100 and no stun.</summary>
    public static Vitals CreateDefault()
    {
        Vitals vitals = default;
        vitals._hit = NewCharacterValue;
        vitals._maxHit = NewCharacterValue;
        vitals._mana = NewCharacterValue;
        vitals._maxMana = NewCharacterValue;
        vitals._move = NewCharacterValue;
        vitals._maxMove = NewCharacterValue;
        vitals._stun = 0;
        return vitals;
    }


    /// <summary>Current hit points.</summary>
    public short Hit
    {
        readonly get => _hit;
        set => _hit = value;
    }

    /// <summary>Maximum hit points.</summary>
    public short MaxHit
    {
        readonly get => _maxHit;
        set => _maxHit = value;
    }

    /// <summary>Current mana.</summary>
    public short Mana
    {
        readonly get => _mana;
        set => _mana = value;
    }

    /// <summary>Maximum mana.</summary>
    public short MaxMana
    {
        readonly get => _maxMana;
        set => _maxMana = value;
    }

    /// <summary>Current movement points.</summary>
    public short Move
    {
        readonly get => _move;
        set => _move = value;
    }

    /// <summary>Maximum movement points.</summary>
    public short MaxMove
    {
        readonly get => _maxMove;
        set => _maxMove = value;
    }

    /// <summary>Remaining stunned combat rounds. Zero means equilibrium.</summary>
    public int Stun
    {
        readonly get => _stun;
        set => _stun = value;
    }

    /// <summary>Whether the character is still stunned.</summary>
    public readonly bool IsStunned => _stun > 0;

    /// <summary>Clamps every current value to its maximum and every maximum into the storable range.</summary>
    /// <remarks>
    /// Current values are only lowered, never raised, so a negative hit total
    /// (a character mid-strike) survives the clamp.
    /// </remarks>
    public void Clamp()
    {
        _maxHit = ClampMaximum(_maxHit);
        _maxMana = ClampMaximum(_maxMana);
        _maxMove = ClampMaximum(_maxMove);

        _hit = ClampCurrent(_hit, _maxHit);
        _mana = ClampCurrent(_mana, _maxMana);
        _move = ClampCurrent(_move, _maxMove);
    }

    /// <summary>Applies a regeneration gain to hit points, capped by <see cref="MaxHit"/>.</summary>
    /// <param name="gain">Hit points to add. Zero and negative values apply nothing.</param>
    /// <returns>The amount actually applied, matching <c>UMIN(gain, max - current)</c>.</returns>
    public int AddHit(int gain) => Add(ref _hit, _maxHit, gain);

    /// <summary>Applies a regeneration gain to mana, capped by <see cref="MaxMana"/>.</summary>
    /// <param name="gain">Mana to add. Zero and negative values apply nothing.</param>
    /// <returns>The amount actually applied.</returns>
    public int AddMana(int gain) => Add(ref _mana, _maxMana, gain);

    /// <summary>Applies a regeneration gain to movement, capped by <see cref="MaxMove"/>.</summary>
    /// <param name="gain">Movement to add. Zero and negative values apply nothing.</param>
    /// <returns>The amount actually applied.</returns>
    public int AddMove(int gain) => Add(ref _move, _maxMove, gain);

    /// <summary>
    /// Spends one stunned combat round. Mirrors the decrement in <c>multi_hit</c>
    /// (<c>fight.c:242</c>).
    /// </summary>
    /// <returns><see langword="true"/> on the round that restores equilibrium.</returns>
    public bool DecrementStun()
    {
        if (_stun <= 0)
        {
            return false;
        }

        _stun--;
        return _stun == 0;
    }

    private static short ClampMaximum(short maximum) => maximum < 0 ? (short)0 : maximum;

    private static short ClampCurrent(short current, short maximum) => current > maximum ? maximum : current;

    private static int Add(ref short current, short maximum, int gain)
    {
        if (gain <= 0)
        {
            return 0;
        }

        int room = maximum - current;
        if (room <= 0)
        {
            return 0;
        }

        int applied = Math.Min(gain, room);
        current = (short)(current + applied);
        return applied;
    }
}
