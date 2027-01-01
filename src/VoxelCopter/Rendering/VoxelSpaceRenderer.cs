using VoxelCopter.Entities;
using VoxelCopter.World;

namespace VoxelCopter.Rendering;

/// <summary>
/// Comanche-style Voxel Space renderer: columns drawn front-to-back with a
/// per-column y-buffer, perspective height projection, LOD step growth, fog,
/// and horizon tilt for pitch/roll.
/// </summary>
public sealed class VoxelSpaceRenderer
{
    private static readonly Rgb SkyTop = new(78, 138, 206);
    private static readonly Rgb SkyHorizon = new(186, 214, 232);
    private static readonly Rgb Fog = new(176, 200, 220);

    private int[] _yBuffer = Array.Empty<int>();
    private float[] _colDepth = Array.Empty<float>();

    public float[] ColumnDepth => _colDepth;
    public int[] YBuffer => _yBuffer;

    public void Render(HeightmapTerrain terrain, VoxelSpaceCamera cam, FrameBuffer fb, float time)
    {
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
        float mapCamX = cam.X * terrain.MapScale;
        float mapCamZ = cam.Z * terrain.MapScale;
        float scale = cam.Scale * h / 90f;

        float z = 1.2f;
        float dz = 0.55f;
        float far = cam.Far;

        while (z < far)
        {
            // Left/right frustum edges in map space.
            float half = z * 0.85f;
            float leftX = mapCamX + (-cos * half - sin * z) * terrain.MapScale * 0.55f;
            float leftZ = mapCamZ + (sin * half - cos * z) * terrain.MapScale * 0.55f;
            float rightX = mapCamX + (cos * half - sin * z) * terrain.MapScale * 0.55f;
            float rightZ = mapCamZ + (-sin * half - cos * z) * terrain.MapScale * 0.55f;

            // The classic formulation uses camera-relative offsets:
            // pleft  = (-cos*z - sin*z,  sin*z - cos*z) + camera
            // I'll use a clearer yaw basis instead.
            float fx = MathF.Sin(cam.Yaw);
            float fz = MathF.Cos(cam.Yaw);
            float rx = MathF.Cos(cam.Yaw);
            float rz = -MathF.Sin(cam.Yaw);
            float view = z * 0.92f;
            leftX = (cam.X + fx * z - rx * view) * terrain.MapScale;
            leftZ = (cam.Z + fz * z - rz * view) * terrain.MapScale;
            rightX = (cam.X + fx * z + rx * view) * terrain.MapScale;
            rightZ = (cam.Z + fz * z + rz * view) * terrain.MapScale;

            float dx = (rightX - leftX) / w;
            float dzm = (rightZ - leftZ) / w;
            float invZ = 1f / z;
            float fogT = Math.Clamp((z - 18f) / (far - 18f), 0f, 1f);
            fogT *= fogT;

            float px = leftX;
            float pz = leftZ;
            for (int i = 0; i < w; i++)
            {
                if (_yBuffer[i] > 0)
                {
                    float height = terrain.SampleHeight(px, pz);
                    var color = terrain.SampleColor(px, pz);
                    if (height <= terrain.SeaLevel + 0.05f)
                    {
                        float wave = 0.06f * MathF.Sin(time * 2.1f + px * 0.15f + pz * 0.11f);
                        color = color.Scale(0.94f + wave);
                    }
                    else
                    {
                        float shade = 0.78f + 0.22f * MathF.Sin(px * 0.07f + pz * 0.05f);
                        color = color.Scale(shade);
                    }

                    color = Rgb.Lerp(color, Fog, fogT);

                    float horizon = cam.Horizon + (i - w * 0.5f) * cam.Roll;
                    int heightOnScreen = (int)((cam.Height - height) * invZ * scale + horizon);
                    DrawVerticalLine(fb, i, heightOnScreen, _yBuffer[i], color);
                    if (heightOnScreen < _yBuffer[i])
                    {
                        _yBuffer[i] = Math.Max(0, heightOnScreen);
                        _colDepth[i] = z;
                    }
                }

                px += dx;
                pz += dzm;
            }

            z += dz;
            dz += 0.018f + z * 0.0045f;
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
        float half = depth * 0.92f;
        float nx = side / half;
        sx = (int)((nx * 0.5f + 0.5f) * fb.Width);
        float scale = cam.Scale * fb.Height / 90f;
        float horizon = cam.Horizon + (sx - fb.Width * 0.5f) * cam.Roll;
        sy = (int)((cam.Height - world.Y) / depth * scale + horizon);
        size = Math.Clamp(18f / depth, 0.15f, 8f);
        return (uint)sx < (uint)fb.Width;
    }

    private static void DrawSky(FrameBuffer fb, VoxelSpaceCamera cam)
    {
        int w = fb.Width, h = fb.Height;
        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                float horizon = cam.Horizon + (x - w * 0.5f) * cam.Roll;
                float t = Math.Clamp((horizon - y) / Math.Max(8f, horizon), 0f, 1f);
                fb[x, y] = Rgb.Lerp(SkyHorizon, SkyTop, t);
            }
        }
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
    public float Scale = 58f;
    public float Far = 160f;

    public void FromHelicopter(Vec3 pos, float yaw, Vec3 velocity, float strafeHint, int screenHeight)
    {
        X = pos.X;
        Z = pos.Z;
        Height = pos.Y + 2.1f;
        Yaw = yaw;
        float speed = velocity.LengthXZ;
        Pitch = Math.Clamp(-velocity.Y * 0.035f - speed * 0.004f, -0.28f, 0.22f);
        Roll = Math.Clamp(strafeHint * 0.045f, -0.18f, 0.18f);
        Horizon = screenHeight * 0.46f + Pitch * screenHeight;
    }
}
