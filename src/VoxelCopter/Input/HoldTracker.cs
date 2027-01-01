namespace VoxelCopter.Input;

/// <summary>
/// Console.ReadKey reports presses (and OS key-repeat) but not releases.
/// A key stays "held" for a short window after the last event so flight
/// controls feel continuous in Windows Terminal and typical Unix terminals.
/// </summary>
public sealed class HoldTracker
{
    private readonly Dictionary<ConsoleKey, float> _until = new();
    public float HoldSeconds { get; set; } = 0.16f;

    public void Note(ConsoleKey key, float now) => _until[key] = now + HoldSeconds;

    public bool Held(ConsoleKey key, float now) =>
        _until.TryGetValue(key, out var t) && now <= t;

    public void ApplyHeld(InputState state, float now)
    {
        state.Forward = Held(ConsoleKey.W, now) || Held(ConsoleKey.UpArrow, now);
        state.Back = Held(ConsoleKey.S, now) || Held(ConsoleKey.DownArrow, now);
        state.YawLeft = Held(ConsoleKey.A, now) || Held(ConsoleKey.LeftArrow, now);
        state.YawRight = Held(ConsoleKey.D, now) || Held(ConsoleKey.RightArrow, now);
        state.StrafeLeft = Held(ConsoleKey.Q, now);
        state.StrafeRight = Held(ConsoleKey.E, now);
        state.CollectiveUp = Held(ConsoleKey.R, now) || Held(ConsoleKey.PageUp, now);
        state.CollectiveDown = Held(ConsoleKey.F, now) || Held(ConsoleKey.PageDown, now);
        state.FireGun = Held(ConsoleKey.Spacebar, now);
        state.FireRocket = Held(ConsoleKey.X, now) || Held(ConsoleKey.Tab, now);
    }
}
