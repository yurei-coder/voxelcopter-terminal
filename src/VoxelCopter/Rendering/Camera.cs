using VoxelCopter.Entities;

namespace VoxelCopter.Rendering;

public sealed class Camera
{
    public Vec3 Position;
    public Vec3 Forward;
    public Vec3 Right;
    public Vec3 Up;
    public float FovY = 62f * MathF.PI / 180f;

    public void LookAt(Vec3 from, Vec3 target)
    {
        Position = from;
        Forward = (target - from).Normalized();
        var worldUp = MathF.Abs(Vec3.Dot(Forward, Vec3.Up)) > 0.98f ? new Vec3(0, 0, 1) : Vec3.Up;
        Right = Vec3.Cross(Forward, worldUp).Normalized();
        Up = Vec3.Cross(Right, Forward).Normalized();
    }

    public void Chase(Vec3 heliPos, float yaw, float dt, ref Vec3 smoothPos)
    {
        var back = new Vec3(-MathF.Sin(yaw), 0, -MathF.Cos(yaw));
        var right = new Vec3(MathF.Cos(yaw), 0, -MathF.Sin(yaw));
        var desired = heliPos + back * 13f + right * 5.5f + new Vec3(0, 7.4f, 0);
        if (smoothPos.LengthSq < 0.01f) smoothPos = desired;
        float k = 1f - MathF.Exp(-6f * dt);
        smoothPos = Vec3.Lerp(smoothPos, desired, k);
        LookAt(smoothPos, heliPos + new Vec3(MathF.Sin(yaw), 1.2f, MathF.Cos(yaw)) * 4f);
    }
}
