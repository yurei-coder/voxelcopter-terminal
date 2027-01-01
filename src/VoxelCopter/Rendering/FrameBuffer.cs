namespace VoxelCopter.Rendering;

public sealed class FrameBuffer
{
    public int Width { get; private set; }
    public int Height { get; private set; }
    public Rgb[] Pixels { get; private set; }

    public FrameBuffer(int width, int height)
    {
        Width = Math.Max(1, width);
        Height = Math.Max(1, height);
        Pixels = new Rgb[Width * Height];
    }

    public void Resize(int width, int height)
    {
        width = Math.Max(1, width);
        height = Math.Max(1, height);
        if (width == Width && height == Height) return;
        Width = width;
        Height = height;
        Pixels = new Rgb[Width * Height];
    }

    public ref Rgb this[int x, int y] => ref Pixels[y * Width + x];

    public void Clear(Rgb color)
    {
        Array.Fill(Pixels, color);
    }

    public void Set(int x, int y, Rgb color)
    {
        if ((uint)x >= (uint)Width || (uint)y >= (uint)Height) return;
        Pixels[y * Width + x] = color;
    }

    public Rgb Get(int x, int y)
    {
        if ((uint)x >= (uint)Width || (uint)y >= (uint)Height) return Rgb.Black;
        return Pixels[y * Width + x];
    }

    public void Blend(int x, int y, Rgb color, float alpha)
    {
        if ((uint)x >= (uint)Width || (uint)y >= (uint)Height) return;
        Pixels[y * Width + x] = Rgb.Lerp(Pixels[y * Width + x], color, alpha);
    }

    public void Add(int x, int y, Rgb color)
    {
        if ((uint)x >= (uint)Width || (uint)y >= (uint)Height) return;
        Pixels[y * Width + x] = Pixels[y * Width + x].Add(color);
    }

    public void FillRect(int x, int y, int w, int h, Rgb color)
    {
        int x0 = Math.Max(0, x);
        int y0 = Math.Max(0, y);
        int x1 = Math.Min(Width, x + w);
        int y1 = Math.Min(Height, y + h);
        for (int py = y0; py < y1; py++)
        {
            int row = py * Width;
            for (int px = x0; px < x1; px++)
                Pixels[row + px] = color;
        }
    }

    /// <summary>
    /// Scene finish: darken every second pixel row by 10% and add a vignette.
    /// HUD text is written after this, onto the Screen.
    /// </summary>
    public void FinishScene()
    {
        int w = Width, h = Height;
        float cx = (w - 1) * 0.5f;
        float cy = (h - 1) * 0.5f;
        float maxR = MathF.Sqrt(cx * cx + cy * cy);
        for (int y = 0; y < h; y++)
        {
            float row = (y & 1) == 1 ? 0.90f : 1f;
            int rowOff = y * w;
            for (int x = 0; x < w; x++)
            {
                float dx = (x - cx) / maxR;
                float dy = (y - cy) / maxR;
                float vig = 1f - 0.20f * (dx * dx + dy * dy);
                Pixels[rowOff + x] = Pixels[rowOff + x].Scale(row * vig);
            }
        }
    }

    public void FillRectAdd(int x, int y, int w, int h, Rgb color)
    {
        int x0 = Math.Max(0, x);
        int y0 = Math.Max(0, y);
        int x1 = Math.Min(Width, x + w);
        int y1 = Math.Min(Height, y + h);
        for (int py = y0; py < y1; py++)
        {
            int row = py * Width;
            for (int px = x0; px < x1; px++)
                Pixels[row + px] = Pixels[row + px].Add(color);
        }
    }

    public void WritePpm(string path)
    {
        using var fs = File.Create(path);
        using var bw = new BinaryWriter(fs);
        var header = System.Text.Encoding.ASCII.GetBytes($"P6\n{Width} {Height}\n255\n");
        bw.Write(header);
        foreach (var p in Pixels)
        {
            bw.Write(p.R);
            bw.Write(p.G);
            bw.Write(p.B);
        }
    }
}
