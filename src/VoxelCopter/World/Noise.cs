namespace VoxelCopter.World;

public static class Noise
{
    public static float Hash(int x, int z, int seed)
    {
        unchecked
        {
            int n = x * 374761393 + z * 668265263 + seed * 1274126177;
            n = (n ^ (n >> 13)) * 1274126177;
            n ^= n >> 16;
            return (n & 0x7fffffff) / 2147483647f;
        }
    }

    public static float Value(float x, float z, int seed)
    {
        int x0 = (int)MathF.Floor(x);
        int z0 = (int)MathF.Floor(z);
        float tx = Smooth(x - x0);
        float tz = Smooth(z - z0);
        float a = Hash(x0, z0, seed);
        float b = Hash(x0 + 1, z0, seed);
        float c = Hash(x0, z0 + 1, seed);
        float d = Hash(x0 + 1, z0 + 1, seed);
        return Lerp(Lerp(a, b, tx), Lerp(c, d, tx), tz);
    }

    public static float Fbm(float x, float z, int seed, int octaves = 5)
    {
        float sum = 0, amp = 1, freq = 1, norm = 0;
        for (int i = 0; i < octaves; i++)
        {
            sum += Value(x * freq, z * freq, seed + i * 101) * amp;
            norm += amp;
            amp *= 0.5f;
            freq *= 2f;
        }
        return sum / norm;
    }

    private static float Smooth(float t) => t * t * (3 - 2 * t);
    private static float Lerp(float a, float b, float t) => a + (b - a) * t;
}
