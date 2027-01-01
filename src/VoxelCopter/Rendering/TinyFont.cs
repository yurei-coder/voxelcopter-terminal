namespace VoxelCopter.Rendering;

/// <summary>5x7 glyphs used when rasterizing terminal cells to a framebuffer dump.</summary>
internal static class TinyFont
{
    public static bool Sample(char ch, int x, int y)
    {
        if ((uint)x >= 5 || (uint)y >= 7) return false;
        ch = char.ToUpperInvariant(ch);
        if (ch < 32 || ch > 126) ch = '?';
        int idx = ch - 32;
        bool any = false;
        for (int r = 0; r < 7; r++) any |= Glyphs[idx * 7 + r] != 0;
        if (!any && ch != ' ') idx = '?' - 32;
        byte bits = Glyphs[idx * 7 + y];
        return (bits & (1 << (4 - x))) != 0;
    }

    // Each glyph is 7 rows, 5 bits wide (MSB unused).
    private static readonly byte[] Glyphs = Build();

    private static byte[] Build()
    {
        var g = new byte[95 * 7];
        void Set(char c, params byte[] rows)
        {
            int i = (c - 32) * 7;
            for (int r = 0; r < 7; r++) g[i + r] = r < rows.Length ? rows[r] : (byte)0;
        }

        Set(' ', 0, 0, 0, 0, 0, 0, 0);
        Set('!', 4, 4, 4, 4, 0, 4, 0);
        Set('#', 10, 31, 10, 10, 31, 10, 0);
        Set('-', 0, 0, 0, 31, 0, 0, 0);
        Set('.', 0, 0, 0, 0, 0, 4, 0);
        Set('/', 1, 2, 4, 4, 8, 16, 0);
        Set('0', 14, 17, 19, 21, 25, 14, 0);
        Set('1', 4, 12, 4, 4, 4, 14, 0);
        Set('2', 14, 17, 1, 6, 8, 31, 0);
        Set('3', 14, 17, 6, 1, 17, 14, 0);
        Set('4', 2, 6, 10, 18, 31, 2, 0);
        Set('5', 31, 16, 30, 1, 17, 14, 0);
        Set('6', 6, 8, 16, 30, 17, 14, 0);
        Set('7', 31, 1, 2, 4, 8, 8, 0);
        Set('8', 14, 17, 14, 17, 17, 14, 0);
        Set('9', 14, 17, 15, 1, 2, 12, 0);
        Set(':', 0, 4, 0, 0, 4, 0, 0);
        Set('[', 14, 8, 8, 8, 8, 14, 0);
        Set(']', 14, 2, 2, 2, 2, 14, 0);
        Set('A', 14, 17, 17, 31, 17, 17, 0);
        Set('B', 30, 17, 30, 17, 17, 30, 0);
        Set('C', 14, 17, 16, 16, 17, 14, 0);
        Set('D', 30, 17, 17, 17, 17, 30, 0);
        Set('E', 31, 16, 30, 16, 16, 31, 0);
        Set('F', 31, 16, 30, 16, 16, 16, 0);
        Set('G', 14, 17, 16, 19, 17, 14, 0);
        Set('H', 17, 17, 31, 17, 17, 17, 0);
        Set('I', 14, 4, 4, 4, 4, 14, 0);
        Set('J', 1, 1, 1, 1, 17, 14, 0);
        Set('K', 17, 18, 28, 18, 17, 17, 0);
        Set('L', 16, 16, 16, 16, 16, 31, 0);
        Set('M', 17, 27, 21, 17, 17, 17, 0);
        Set('N', 17, 25, 21, 19, 17, 17, 0);
        Set('O', 14, 17, 17, 17, 17, 14, 0);
        Set('P', 30, 17, 17, 30, 16, 16, 0);
        Set('Q', 14, 17, 17, 21, 18, 13, 0);
        Set('R', 30, 17, 17, 30, 18, 17, 0);
        Set('S', 15, 16, 14, 1, 1, 30, 0);
        Set('T', 31, 4, 4, 4, 4, 4, 0);
        Set('U', 17, 17, 17, 17, 17, 14, 0);
        Set('V', 17, 17, 17, 17, 10, 4, 0);
        Set('W', 17, 17, 17, 21, 21, 10, 0);
        Set('X', 17, 10, 4, 4, 10, 17, 0);
        Set('Y', 17, 10, 4, 4, 4, 4, 0);
        Set('Z', 31, 2, 4, 8, 16, 31, 0);
        Set('?', 14, 17, 2, 4, 0, 4, 0);
        Set('*', 0, 10, 4, 31, 4, 10, 0);
        Set('+', 0, 4, 4, 31, 4, 4, 0);
        Set('|', 4, 4, 4, 4, 4, 4, 0);
        return g;
    }
}
