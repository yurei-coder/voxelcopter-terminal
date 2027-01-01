namespace VoxelCopter.Input;

/// <summary>
/// Linux/macOS fallback. Console.ReadKey reports presses and OS repeat, not releases.
/// Keys stay down for a generous window so a held key survives the repeat delay.
/// </summary>
public sealed class ConsoleKeyboard : IKeyboardBackend
{
    private readonly Dictionary<GameKey, float> _until = new();
    private readonly HashSet<GameKey> _pressed = new();
    private readonly HashSet<GameKey> _down = new();
    private float _now;
    public float HoldSeconds { get; set; } = 0.45f;
    public string Name => "console";
    public ConsoleKey LastConsoleKey { get; private set; }
    public char LastChar { get; private set; }

    public void BeginFrame()
    {
        _pressed.Clear();
        _now = Environment.TickCount64 / 1000f;
        try
        {
            while (Console.KeyAvailable)
            {
                var info = Console.ReadKey(intercept: true);
                LastConsoleKey = info.Key;
                LastChar = info.KeyChar;
                if (TryMap(info, out var key))
                {
                    _until[key] = _now + HoldSeconds;
                    _pressed.Add(key);
                }
            }
        }
        catch (InvalidOperationException)
        {
            // Input redirected.
        }

        _down.Clear();
        foreach (var kv in _until)
            if (_now <= kv.Value) _down.Add(kv.Key);
    }

    public bool IsDown(GameKey key) => _down.Contains(key);
    public bool WasPressed(GameKey key) => _pressed.Contains(key);

    public string DebugHeld()
    {
        if (_down.Count == 0) return "-";
        return string.Join(' ', _down.OrderBy(k => k.ToString()));
    }

    public static bool TryMap(ConsoleKeyInfo info, out GameKey key)
    {
        char c = char.ToLowerInvariant(info.KeyChar);
        key = info.Key switch
        {
            ConsoleKey.W => GameKey.W,
            ConsoleKey.A => GameKey.A,
            ConsoleKey.S => GameKey.S,
            ConsoleKey.D => GameKey.D,
            ConsoleKey.Q => GameKey.Q,
            ConsoleKey.E => GameKey.E,
            ConsoleKey.R => GameKey.R,
            ConsoleKey.F => GameKey.F,
            ConsoleKey.C => GameKey.C,
            ConsoleKey.X => GameKey.X,
            ConsoleKey.H => GameKey.H,
            ConsoleKey.P => GameKey.P,
            ConsoleKey.U => GameKey.U,
            ConsoleKey.N => GameKey.N,
            ConsoleKey.I => GameKey.I,
            ConsoleKey.UpArrow => GameKey.Up,
            ConsoleKey.DownArrow => GameKey.Down,
            ConsoleKey.LeftArrow => GameKey.Left,
            ConsoleKey.RightArrow => GameKey.Right,
            ConsoleKey.Spacebar => GameKey.Space,
            ConsoleKey.Tab => GameKey.Tab,
            ConsoleKey.Enter => GameKey.Enter,
            ConsoleKey.Escape => GameKey.Escape,
            ConsoleKey.PageUp => GameKey.PageUp,
            ConsoleKey.PageDown => GameKey.PageDown,
            ConsoleKey.F3 => GameKey.F3,
            _ => c switch
            {
                'w' => GameKey.W,
                'a' => GameKey.A,
                's' => GameKey.S,
                'd' => GameKey.D,
                'q' => GameKey.Q,
                'e' => GameKey.E,
                'r' => GameKey.R,
                'f' => GameKey.F,
                'c' => GameKey.C,
                'x' => GameKey.X,
                'h' => GameKey.H,
                'p' => GameKey.P,
                'u' => GameKey.U,
                'n' => GameKey.N,
                'i' => GameKey.I,
                _ => (GameKey)(-1)
            }
        };
        return (int)key >= 0;
    }
}
