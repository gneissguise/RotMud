namespace RotMud.IO.Ansi;

/// <summary>
/// ANSI SGR sequence tables for the ROT brace tokens, mirroring
/// <c>colour</c> and <c>colour_channel</c> in <c>ROT1_4Src/src/comm.c</c>.
/// </summary>
public static class AnsiPalette
{
    /// <summary>Largest sequence this table emits, in bytes.</summary>
    public const int MaxSequenceBytes = 7;

    /// <summary>Writes a colour sequence such as <c>ESC[0;31m</c>.</summary>
    /// <param name="destination">Buffer of at least <see cref="MaxSequenceBytes"/> bytes.</param>
    /// <param name="intensity">0 for the normal form, 1 for the bright form.</param>
    /// <param name="color">ANSI colour number, 30 to 37.</param>
    /// <returns>Bytes written.</returns>
    public static int WriteColor(Span<byte> destination, byte intensity, byte color)
    {
        destination[0] = 0x1B;
        destination[1] = (byte)'[';
        destination[2] = (byte)(intensity == 0 ? '0' : '1');
        destination[3] = (byte)';';
        destination[4] = (byte)'3';
        destination[5] = (byte)('0' + (color - 30));
        destination[6] = (byte)'m';
        return 7;
    }

    /// <summary>Writes the reset sequence <c>ESC[0m</c>.</summary>
    /// <param name="destination">Buffer of at least 4 bytes.</param>
    /// <returns>Bytes written.</returns>
    public static int WriteReset(Span<byte> destination)
    {
        destination[0] = 0x1B;
        destination[1] = (byte)'[';
        destination[2] = (byte)'0';
        destination[3] = (byte)'m';
        return 4;
    }

    /// <summary>Writes the blink sequence <c>ESC[5m</c>.</summary>
    /// <param name="destination">Buffer of at least 4 bytes.</param>
    /// <returns>Bytes written.</returns>
    public static int WriteBlink(Span<byte> destination)
    {
        destination[0] = 0x1B;
        destination[1] = (byte)'[';
        destination[2] = (byte)'5';
        destination[3] = (byte)'m';
        return 4;
    }

    /// <summary>
    /// Maps a stored colour selection of 1 to 16 to an intensity and colour
    /// number. Selection 1 is red through 7 white, 8 is dark grey, 9 to 15 are
    /// the bright colours, and 16 is black.
    /// </summary>
    /// <param name="selection">Colour selection.</param>
    /// <param name="intensity">Normal or bright form.</param>
    /// <param name="color">ANSI colour number.</param>
    /// <returns>Whether the selection was in range.</returns>
    public static bool TryResolve(byte selection, out byte intensity, out byte color)
    {
        switch (selection)
        {
            case >= 1 and <= 7:
                intensity = 0;
                color = (byte)(30 + selection);
                return true;

            case 8:
                intensity = 1;
                color = 30;
                return true;

            case >= 9 and <= 15:
                intensity = 1;
                color = (byte)(30 + selection - 8);
                return true;

            case 16:
                intensity = 0;
                color = 30;
                return true;

            default:
                intensity = 0;
                color = 30;
                return false;
        }
    }
}
