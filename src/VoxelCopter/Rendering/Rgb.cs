namespace VoxelCopter.Rendering;

public readonly struct Rgb : IEquatable<Rgb>
{
    public readonly byte R;
    public readonly byte G;
    public readonly byte B;

    public Rgb(byte r, byte g, byte b)
    {
        R = r;
        G = g;
        B = b;
    }

    public static Rgb Black => new(0, 0, 0);
    public static Rgb White => new(255, 255, 255);

    public static Rgb Lerp(Rgb a, Rgb b, float t)
    {
        t = Math.Clamp(t, 0f, 1f);
        return new Rgb(
            (byte)(a.R + (b.R - a.R) * t),
            (byte)(a.G + (b.G - a.G) * t),
            (byte)(a.B + (b.B - a.B) * t));
    }

    public Rgb Scale(float s)
    {
        s = Math.Clamp(s, 0f, 2f);
        return new Rgb(
            (byte)Math.Clamp((int)(R * s), 0, 255),
            (byte)Math.Clamp((int)(G * s), 0, 255),
            (byte)Math.Clamp((int)(B * s), 0, 255));
    }

    /// <summary>Drop the low bits the eye cannot see, so unchanged cells stay equal in the diff.</summary>
    public Rgb Quantize() => new((byte)(R & 0xF8), (byte)(G & 0xF8), (byte)(B & 0xF8));

    public Rgb Add(Rgb other) => new(
        (byte)Math.Min(255, R + other.R),
        (byte)Math.Min(255, G + other.G),
        (byte)Math.Min(255, B + other.B));

    public Rgb Mul(Rgb other) => new(
        (byte)(R * other.R / 255),
        (byte)(G * other.G / 255),
        (byte)(B * other.B / 255));

    public bool Equals(Rgb other) => R == other.R && G == other.G && B == other.B;
    public override bool Equals(object? obj) => obj is Rgb c && Equals(c);
    public override int GetHashCode() => (R << 16) | (G << 8) | B;
    public static bool operator ==(Rgb a, Rgb b) => a.Equals(b);
    public static bool operator !=(Rgb a, Rgb b) => !a.Equals(b);
}
