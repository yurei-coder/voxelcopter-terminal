namespace VoxelCopter.Input;

public interface IKeyboardBackend
{
    string Name { get; }
    void BeginFrame();
    bool IsDown(GameKey key);
    bool WasPressed(GameKey key);
    string DebugHeld();
}
