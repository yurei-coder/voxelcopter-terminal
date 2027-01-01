using VoxelCopter.Entities;
using VoxelCopter.World;

namespace VoxelCopter.Rendering;

/// <summary>
/// Voxel Space renderer after the public s-macke/VoxelSpace structure:
/// front-to-back columns, per-column y-buffer, perspective height projection,
/// growing step, and horizon tilt. The view looks along the helicopter forward
/// vector. Height and colour are sampled with bilinear filtering and mip LOD.
/// </summary>
public sealed class VoxelSpaceRenderer
{
    private static readonly Rgb SkyTop = new(86, 146, 210);
    private static readonly Rgb SkyHorizon = new(196, 218, 232);
    private static readonly Rgb Fog = new(188, 210, 226);
    private static readonly Rgb Water = new(34, 88, 138);

    private int[] _yBuffer = Array.Empty<int>();
    private float[] _colDepth = Array.Empty<float>();
    private Rgb[]? _sky;
    private int _skyW, _skyH;
    private float _skyHorizon, _skyRoll;

    public float[] ColumnDepth => _colDepth;
    public int[] YBuffer => _yBuffer;

    public void Render(HeightmapTerrain terrain, VoxelSpaceCamera cam, FrameBuffer fb, float time)
    {
        _ = time;
        int w = fb.Width;
        int h = fb.Height;
        if (_yBuffer.Length != w)
        {
            _yBuffer = new int[w];
            _colDepth = new float[w];
        }

        DrawSky(fb, cam);

        for (int i = 0; i < w; i++)
        {
            _yBuffer[i] = h;
            _colDepth[i] = cam.Far;
        }

        float sin = MathF.Sin(cam.Yaw);
        float cos = MathF.Cos(cam.Yaw);
        // Helicopter forward is (sin, cos); right is (cos, -sin).
        float fwdX = sin;
        float fwdZ = cos;
        float rightX = cos;
        float rightZ = -sin;
        float scale = cam.Scale * h / 100f;
        float z = 1f;
        float dz = 0.22f;
        float far = cam.Far;

        while (z < far)
        {
            float leftX = cam.X + fwdX * z - rightX * z;
            float leftZ = cam.Z + fwdZ * z - rightZ * z;
            float rightWX = cam.X + fwdX * z + rightX * z;
            float rightWZ = cam.Z + fwdZ * z + rightZ * z;
            float invW = 1f / w;
            float dx = (rightWX - leftX) * invW;
            float dy = (rightWZ - leftZ) * invW;
            float plx = leftX;
            float ply = leftZ;

            float invZ = 1f / z;
            // Fog toward the sky colour hides the far edge of the heightfield.
            float fogT = Math.Clamp((z - far * 0.16f) / (far * 0.78f), 0f, 1f);
            fogT = fogT * fogT * (3f - 2f * fogT);
            fogT *= 0.86f;
            int lod = z < 18f ? 0 : z < 40f ? 1 : z < 78f ? 2 : z < 130f ? 3 : 4;

            for (int i = 0; i < w; i++)
            {
                if (_yBuffer[i] > 0)
                {
                    float height;
                    Rgb color;
                    float sx = Math.Clamp(plx, 0.05f, terrain.SizeX - 0.05f);
                    float sz = Math.Clamp(ply, 0.05f, terrain.SizeZ - 0.05f);
                    float mapX = terrain.ToMapX(sx);
                    float mapZ = terrain.ToMapZ(sz);
                    height = terrain.SampleHeightLod(mapX, mapZ, lod);
                    color = terrain.SampleColorLod(mapX, mapZ, lod);
                    if (!terrain.InBounds(plx, ply))
                        color = Rgb.Lerp(color, Fog, 0.55f);

                    if (height <= terrain.SeaLevel + 0.85f)
                    {
                        // Soft shoreline, then a flat calm sea. Distance haze is applied below.
                        float shore = Math.Clamp((height - terrain.SeaLevel) / 0.85f, 0f, 1f);
                        shore = shore * shore * (3f - 2f * shore);
                        color = Rgb.Lerp(Water, color, shore);
                        height = terrain.SeaLevel + (height - terrain.SeaLevel) * shore;
                    }

                    color = Rgb.Lerp(color, SkyHorizon, fogT);

                    float horizon = cam.Horizon + (i - w * 0.5f) * cam.Roll;
                    int heightOnScreen = (int)((cam.Height - height) * invZ * scale + horizon);
                    DrawVerticalLine(fb, i, heightOnScreen, _yBuffer[i], color);
                    if (heightOnScreen < _yBuffer[i])
                    {
                        _yBuffer[i] = Math.Max(0, heightOnScreen);
                        _colDepth[i] = z;
                    }
                }

                plx += dx;
                ply += dy;
            }

            z += dz;
            dz += 0.010f + z * 0.0016f;
        }
    }

    public bool Project(VoxelSpaceCamera cam, FrameBuffer fb, Vec3 world, out int sx, out int sy, out float depth, out float size)
    {
        sx = sy = 0;
        depth = 0;
        size = 0;
        float fx = MathF.Sin(cam.Yaw);
        float fz = MathF.Cos(cam.Yaw);
        float rx = MathF.Cos(cam.Yaw);
        float rz = -MathF.Sin(cam.Yaw);
        float dx = world.X - cam.X;
        float dz = world.Z - cam.Z;
        depth = dx * fx + dz * fz;
        if (depth < 1.2f || depth > cam.Far) return false;

        float side = dx * rx + dz * rz;
        float nx = side / depth;
        sx = (int)((nx * 0.5f + 0.5f) * fb.Width);
        float scale = cam.Scale * fb.Height / 100f;
        float horizon = cam.Horizon + (sx - fb.Width * 0.5f) * cam.Roll;
        sy = (int)((cam.Height - world.Y) / depth * scale + horizon);
        size = Math.Clamp(14f / depth, 0.12f, 5f);
        return (uint)sx < (uint)fb.Width;
    }

    private void DrawSky(FrameBuffer fb, VoxelSpaceCamera cam)
    {
        int w = fb.Width, h = fb.Height;
        bool reuse = _sky != null && _skyW == w && _skyH == h
            && MathF.Abs(_skyHorizon - cam.Horizon) < 0.35f
            && MathF.Abs(_skyRoll - cam.Roll) < 0.002f;
        if (!reuse)
        {
            _sky = new Rgb[w * h];
            _skyW = w;
            _skyH = h;
            _skyHorizon = cam.Horizon;
            _skyRoll = cam.Roll;
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    float horizon = cam.Horizon + (x - w * 0.5f) * cam.Roll;
                    float t = Math.Clamp((horizon - y) / Math.Max(8f, horizon), 0f, 1f);
                    _sky[y * w + x] = Rgb.Lerp(SkyHorizon, SkyTop, t);
                }
            }
        }

        Array.Copy(_sky!, fb.Pixels, w * h);
    }

    private static void DrawVerticalLine(FrameBuffer fb, int x, int yTop, int yBottom, Rgb color)
    {
        if (yTop < 0) yTop = 0;
        if (yBottom > fb.Height) yBottom = fb.Height;
        if (yTop >= yBottom) return;
        int w = fb.Width;
        var pixels = fb.Pixels;
        for (int y = yTop; y < yBottom; y++)
            pixels[y * w + x] = color;
    }
}

public sealed class VoxelSpaceCamera
{
    public float X, Z, Height;
    public float Yaw;
    public float Pitch;
    public float Roll;
    public float Horizon;
    public float Scale = 74f;
    public float Far = 220f;

    public void FromHelicopter(Vec3 pos, float yaw, Vec3 velocity, float strafeHint, int screenHeight)
    {
        X = pos.X;
        Z = pos.Z;
        Height = pos.Y + 16f;
        Yaw = yaw;
        float speed = velocity.LengthXZ;
        Pitch = Math.Clamp(-0.12f - velocity.Y * 0.012f - speed * 0.0012f, -0.28f, 0.04f);
        Roll = Math.Clamp(strafeHint * 0.035f, -0.14f, 0.14f);
        Horizon = screenHeight * 0.40f + Pitch * screenHeight;
    }
}
