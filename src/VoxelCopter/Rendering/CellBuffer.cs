namespace VoxelCopter.Rendering;

public struct Cell
{
    public char Glyph;
    public Rgb Fg;
    public Rgb Bg;
}

public sealed class CellBuffer
{
    public int Width { get; private set; }
    public int Height { get; private set; }
    public Cell[] Cells { get; private set; }

    public CellBuffer(int width, int height)
    {
        Width = Math.Max(1, width);
        Height = Math.Max(1, height);
        Cells = new Cell[Width * Height];
    }

    public void Resize(int width, int height)
    {
        width = Math.Max(1, width);
        height = Math.Max(1, height);
        if (width == Width && height == Height) return;
        Width = width;
        Height = height;
        Cells = new Cell[Width * Height];
    }

    public ref Cell this[int x, int y] => ref Cells[y * Width + x];

    public void FromFrame(FrameBuffer fb)
    {
        int cols = fb.Width;
        int rows = fb.Height / 2;
        Resize(cols, rows);
        for (int y = 0; y < rows; y++)
        {
            for (int x = 0; x < cols; x++)
            {
                var top = fb.Get(x, y * 2);
                var bot = fb.Get(x, y * 2 + 1);
                ref var cell = ref this[x, y];
                cell.Glyph = '▀';
                cell.Fg = top.Quantize();
                cell.Bg = bot.Quantize();
            }
        }
    }

    public void PutText(int x, int y, string text, Rgb fg, Rgb? bg = null)
    {
        if ((uint)y >= (uint)Height) return;
        for (int i = 0; i < text.Length; i++)
        {
            int cx = x + i;
            if ((uint)cx >= (uint)Width) break;
            ref var cell = ref this[cx, y];
            cell.Glyph = text[i];
            cell.Fg = fg;
            if (bg.HasValue) cell.Bg = bg.Value;
            else cell.Bg = cell.Bg.Scale(0.25f);
        }
    }

    public void PutTextCentered(int y, string text, Rgb fg, Rgb? bg = null)
    {
        int x = Math.Max(0, (Width - text.Length) / 2);
        PutText(x, y, text, fg, bg);
    }

    public void FillRow(int y, Rgb bg)
    {
        if ((uint)y >= (uint)Height) return;
        for (int x = 0; x < Width; x++)
        {
            ref var cell = ref this[x, y];
            cell.Glyph = ' ';
            cell.Fg = bg;
            cell.Bg = bg;
        }
    }

    public void Rasterize(FrameBuffer fb)
    {
        const int scale = 8;
        fb.Resize(Width * scale, Height * scale);
        for (int y = 0; y < Height; y++)
        for (int x = 0; x < Width; x++)
        {
            var cell = this[x, y];
            int ox = x * scale;
            int oy = y * scale;
            if (cell.Glyph == '▀')
            {
                fb.FillRect(ox, oy, scale, scale / 2, cell.Fg);
                fb.FillRect(ox, oy + scale / 2, scale, scale / 2, cell.Bg);
            }
            else
            {
                fb.FillRect(ox, oy, scale, scale, cell.Bg);
                if (cell.Glyph != ' ')
                {
                    for (int gy = 0; gy < 7; gy++)
                    for (int gx = 0; gx < 5; gx++)
                    {
                        if (!TinyFont.Sample(cell.Glyph, gx, gy)) continue;
                        fb.Set(ox + gx, oy + gy, cell.Fg);
                    }
                }
            }
        }
    }

    public void Dim()
    {
        for (int i = 0; i < Cells.Length; i++)
        {
            Cells[i].Fg = Cells[i].Fg.Scale(0.45f);
            Cells[i].Bg = Cells[i].Bg.Scale(0.45f);
        }
    }
}
