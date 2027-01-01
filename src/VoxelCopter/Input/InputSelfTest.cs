namespace VoxelCopter.Input;

public static class InputSelfTest
{
    public static void Run()
    {
        var fake = new FakeKeyboard();
        var state = new InputState();

        fake.Set(GameKey.W, true);
        Keyboard.Poll(state, fake);
        if (!state.Forward) throw new InvalidOperationException("W should set Forward.");

        fake.Set(GameKey.W, false);
        fake.Set(GameKey.A, true);
        Keyboard.Poll(state, fake);
        if (state.Forward) throw new InvalidOperationException("Releasing W should clear Forward.");
        if (!state.YawLeft) throw new InvalidOperationException("A should set YawLeft.");

        fake.Set(GameKey.A, false);
        fake.Press(GameKey.Enter);
        Keyboard.Poll(state, fake);
        if (!state.Confirm) throw new InvalidOperationException("Enter should confirm.");

        fake.Press(GameKey.R);
        fake.Set(GameKey.R, true);
        Keyboard.Poll(state, fake);
        if (!state.CollectiveUp) throw new InvalidOperationException("R should raise collective.");
    }

    private sealed class FakeKeyboard : IKeyboardBackend
    {
        private readonly HashSet<GameKey> _down = new();
        private readonly HashSet<GameKey> _pressed = new();
        private readonly HashSet<GameKey> _queued = new();
        public string Name => "fake";
        public void BeginFrame()
        {
            _pressed.Clear();
            foreach (var k in _queued) _pressed.Add(k);
            _queued.Clear();
        }
        public bool IsDown(GameKey key) => _down.Contains(key);
        public bool WasPressed(GameKey key) => _pressed.Contains(key);
        public string DebugHeld() => string.Join(' ', _down);
        public void Set(GameKey key, bool down)
        {
            if (down) _down.Add(key);
            else _down.Remove(key);
        }
        public void Press(GameKey key)
        {
            _down.Add(key);
            _queued.Add(key);
        }
    }
}
