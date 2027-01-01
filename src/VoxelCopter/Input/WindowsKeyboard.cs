using System.Runtime.InteropServices;

namespace VoxelCopter.Input;

/// <summary>
/// Real held-key state via GetAsyncKeyState. Works in Windows Terminal even when
/// Console.ReadKey misses repeats or never reports key-up.
/// </summary>
public sealed class WindowsKeyboard : IKeyboardBackend
{
    private readonly Dictionary<GameKey, bool> _prev = new();
    private readonly Dictionary<GameKey, bool> _now = new();

    public string Name => "win32";

    public void BeginFrame()
    {
        try
        {
            while (Console.KeyAvailable)
                Console.ReadKey(intercept: true);
        }
        catch (InvalidOperationException)
        {
        }

        foreach (GameKey key in Enum.GetValues<GameKey>())
        {
            _prev[key] = _now.TryGetValue(key, out var was) && was;
            _now[key] = (GetAsyncKeyState(Vk(key)) & 0x8000) != 0;
        }
    }

    public bool IsDown(GameKey key) => _now.TryGetValue(key, out var d) && d;

    public bool WasPressed(GameKey key) => IsDown(key) && !(_prev.TryGetValue(key, out var p) && p);

    public string DebugHeld()
    {
        var parts = new List<string>();
        foreach (GameKey key in Enum.GetValues<GameKey>())
            if (IsDown(key)) parts.Add(key.ToString());
        return parts.Count == 0 ? "-" : string.Join(' ', parts);
    }

    private static int Vk(GameKey key) => key switch
    {
        GameKey.W => 0x57,
        GameKey.A => 0x41,
        GameKey.S => 0x53,
        GameKey.D => 0x44,
        GameKey.Q => 0x51,
        GameKey.E => 0x45,
        GameKey.R => 0x52,
        GameKey.F => 0x46,
        GameKey.C => 0x43,
        GameKey.X => 0x58,
        GameKey.H => 0x48,
        GameKey.P => 0x50,
        GameKey.U => 0x55,
        GameKey.N => 0x4E,
        GameKey.I => 0x49,
        GameKey.Up => 0x26,
        GameKey.Down => 0x28,
        GameKey.Left => 0x25,
        GameKey.Right => 0x27,
        GameKey.Space => 0x20,
        GameKey.Tab => 0x09,
        GameKey.Enter => 0x0D,
        GameKey.Escape => 0x1B,
        GameKey.PageUp => 0x21,
        GameKey.PageDown => 0x22,
        GameKey.F3 => 0x72,
        _ => 0
    };

    [DllImport("user32.dll")]
    private static extern short GetAsyncKeyState(int vKey);
}
