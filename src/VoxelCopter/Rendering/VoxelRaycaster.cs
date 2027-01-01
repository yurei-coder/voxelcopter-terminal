using VoxelCopter.Entities;
using VoxelCopter.World;

namespace VoxelCopter.Rendering;

public sealed class VoxelRaycaster
{
    private static readonly Vec3 Sun = new Vec3(0.45f, 0.82f, 0.28f).Normalized();
    private static readonly Rgb Fog = new(168, 196, 220);
    private static readonly Rgb SkyTop = new(78, 138, 206);
    private static readonly Rgb SkyHorizon = new(186, 214, 232);

    public void Render(VoxelWorld world, Camera camera, FrameBuffer fb, float time)
    {
        int w = fb.Width;
        int h = fb.Height;
        float aspect = w / (float)h;
        float tan = MathF.Tan(camera.FovY * 0.5f);
        float maxDist = MathF.Max(world.SizeX, world.SizeZ) * 1.35f;

        Parallel.For(0, h, y =>
        {
            float v = (1f - 2f * ((y + 0.5f) / h)) * tan;
            for (int x = 0; x < w; x++)
            {
                float u = (2f * ((x + 0.5f) / w) - 1f) * tan * aspect;
                var dir = (camera.Forward + camera.Right * u + camera.Up * v).Normalized();
                fb[x, y] = Trace(world, camera.Position, dir, maxDist, time);
            }
        });
    }

    private static Rgb Trace(VoxelWorld world, Vec3 origin, Vec3 dir, float maxDist, float time)
    {
        float ox = origin.X, oy = origin.Y, oz = origin.Z;
        int mapX = (int)MathF.Floor(ox);
        int mapY = (int)MathF.Floor(oy);
        int mapZ = (int)MathF.Floor(oz);

        int stepX = dir.X > 0 ? 1 : -1;
        int stepY = dir.Y > 0 ? 1 : -1;
        int stepZ = dir.Z > 0 ? 1 : -1;

        float tDeltaX = dir.X != 0 ? MathF.Abs(1f / dir.X) : 1e30f;
        float tDeltaY = dir.Y != 0 ? MathF.Abs(1f / dir.Y) : 1e30f;
        float tDeltaZ = dir.Z != 0 ? MathF.Abs(1f / dir.Z) : 1e30f;

        float tMaxX = dir.X > 0 ? (mapX + 1 - ox) * tDeltaX : (ox - mapX) * tDeltaX;
        float tMaxY = dir.Y > 0 ? (mapY + 1 - oy) * tDeltaY : (oy - mapY) * tDeltaY;
        float tMaxZ = dir.Z > 0 ? (mapZ + 1 - oz) * tDeltaZ : (oz - mapZ) * tDeltaZ;
        if (dir.X == 0) tMaxX = 1e30f;
        if (dir.Y == 0) tMaxY = 1e30f;
        if (dir.Z == 0) tMaxZ = 1e30f;

        float t = 0;
        int axis = 1;
        int maxSteps = world.SizeX + world.SizeY + world.SizeZ + 24;

        for (int i = 0; i < maxSteps && t < maxDist; i++)
        {
            if (world.InBounds(mapX, mapY, mapZ))
            {
                var vox = world.Get(mapX, mapY, mapZ);
                if (vox != Voxel.Air)
                {
                    var n = axis switch
                    {
                        0 => new Vec3(-stepX, 0, 0),
                        1 => new Vec3(0, -stepY, 0),
                        _ => new Vec3(0, 0, -stepZ)
                    };
                    var color = VoxelInfo.Color(vox);
                    if (vox == Voxel.Water)
                    {
                        float wave = 0.08f * MathF.Sin(time * 2.2f + mapX * 0.35f + mapZ * 0.27f);
                        color = color.Scale(0.92f + wave);
                    }

                    float ndotl = MathF.Max(0f, Vec3.Dot(n, Sun));
                    float shade = 0.42f + 0.58f * ndotl;
                    if (n.Y > 0.5f) shade += 0.08f;
                    if (n.Y < -0.5f) shade *= 0.55f;
                    color = color.Scale(shade);

                    float fog = Math.Clamp(t / maxDist, 0f, 1f);
                    fog *= fog;
                    return Rgb.Lerp(color, Fog, fog * 0.85f);
                }
            }
            else if (t > 0.5f && (mapY < 0 || mapY >= world.SizeY ||
                                  mapX < -2 || mapZ < -2 || mapX > world.SizeX + 1 || mapZ > world.SizeZ + 1))
            {
                break;
            }

            if (tMaxX < tMaxY)
            {
                if (tMaxX < tMaxZ) { t = tMaxX; tMaxX += tDeltaX; mapX += stepX; axis = 0; }
                else { t = tMaxZ; tMaxZ += tDeltaZ; mapZ += stepZ; axis = 2; }
            }
            else
            {
                if (tMaxY < tMaxZ) { t = tMaxY; tMaxY += tDeltaY; mapY += stepY; axis = 1; }
                else { t = tMaxZ; tMaxZ += tDeltaZ; mapZ += stepZ; axis = 2; }
            }
        }

        float skyT = Math.Clamp(dir.Y * 0.5f + 0.5f, 0f, 1f);
        var sky = Rgb.Lerp(SkyHorizon, SkyTop, skyT);
        if (dir.Y < 0)
            sky = Rgb.Lerp(Fog, SkyHorizon, Math.Clamp(dir.Y + 1f, 0f, 1f));
        return sky;
    }
}
