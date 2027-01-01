namespace VoxelCopter.Input;

public static class Keyboard
{
    public static void Poll(InputState state, HoldTracker holds, float now)
    {
        state.BeginFrame();
        state.ClearHeld();
        while (Console.KeyAvailable)
        {
            var key = Console.ReadKey(intercept: true);
            holds.Note(key.Key, now);
            ApplyEdge(state, key);
        }
        holds.ApplyHeld(state, now);
    }

    public static void ApplyEdge(InputState state, ConsoleKeyInfo key)
    {
        var k = key.Key;
        char c = char.ToLowerInvariant(key.KeyChar);

        if (k == ConsoleKey.Escape) { state.Pause = true; state.Cancel = true; }
        if (k == ConsoleKey.Enter) state.Confirm = true;
        if (c == 'c') state.WinchToggle = true;
        if (c == 'h') state.Help = true;
        if (c == 'p') state.Pause = true;
        if (k == ConsoleKey.UpArrow || c == 'w') state.MenuUp = true;
        if (k == ConsoleKey.DownArrow || c == 's') state.MenuDown = true;
        if (k == ConsoleKey.LeftArrow || c == 'a') state.MenuLeft = true;
        if (k == ConsoleKey.RightArrow || c == 'd') state.MenuRight = true;
        if (c >= '1' && c <= '9') state.Typed = c;
        if (c == 'u') state.Typed = 'u';
        if (c == 'n') state.Typed = 'n';
    }
}
