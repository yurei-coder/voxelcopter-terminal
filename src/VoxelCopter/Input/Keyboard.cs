namespace VoxelCopter.Input;

public static class Keyboard
{
    public static IKeyboardBackend CreateBackend()
    {
        if (OperatingSystem.IsWindows())
            return new WindowsKeyboard();
        return new ConsoleKeyboard();
    }

    public static void Poll(InputState state, IKeyboardBackend backend)
    {
        backend.BeginFrame();
        state.BeginFrame();
        state.ClearHeld();

        state.Forward = backend.IsDown(GameKey.W) || backend.IsDown(GameKey.Up);
        state.Back = backend.IsDown(GameKey.S) || backend.IsDown(GameKey.Down);
        state.YawLeft = backend.IsDown(GameKey.A) || backend.IsDown(GameKey.Left);
        state.YawRight = backend.IsDown(GameKey.D) || backend.IsDown(GameKey.Right);
        state.StrafeLeft = backend.IsDown(GameKey.Q);
        state.StrafeRight = backend.IsDown(GameKey.E);
        state.CollectiveUp = backend.IsDown(GameKey.R) || backend.IsDown(GameKey.PageUp);
        state.CollectiveDown = backend.IsDown(GameKey.F) || backend.IsDown(GameKey.PageDown);
        state.FireGun = backend.IsDown(GameKey.Space);
        state.FireRocket = backend.IsDown(GameKey.X) || backend.IsDown(GameKey.Tab);

        if (backend.WasPressed(GameKey.C)) state.WinchToggle = true;
        if (backend.WasPressed(GameKey.H)) state.Help = true;
        if (backend.WasPressed(GameKey.P) || backend.WasPressed(GameKey.Escape))
        {
            state.Pause = true;
            state.Cancel = true;
        }
        if (backend.WasPressed(GameKey.Enter)) state.Confirm = true;
        if (backend.WasPressed(GameKey.Up) || backend.WasPressed(GameKey.W)) state.MenuUp = true;
        if (backend.WasPressed(GameKey.Down) || backend.WasPressed(GameKey.S)) state.MenuDown = true;
        if (backend.WasPressed(GameKey.Left) || backend.WasPressed(GameKey.A)) state.MenuLeft = true;
        if (backend.WasPressed(GameKey.Right) || backend.WasPressed(GameKey.D)) state.MenuRight = true;
        if (backend.WasPressed(GameKey.U)) state.Typed = 'u';
        if (backend.WasPressed(GameKey.N)) state.Typed = 'n';
        if (backend.WasPressed(GameKey.I) || backend.WasPressed(GameKey.F3)) state.ToggleDebug = true;
    }
}
