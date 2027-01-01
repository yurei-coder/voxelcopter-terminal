namespace VoxelCopter.Input;

public sealed class InputState
{
    public bool Forward, Back, StrafeLeft, StrafeRight;
    public bool YawLeft, YawRight;
    public bool CollectiveUp, CollectiveDown;
    public bool FireGun, FireRocket;
    public bool WinchToggle;
    public bool Pause, Confirm, Cancel;
    public bool MenuUp, MenuDown, MenuLeft, MenuRight;
    public bool Help, Restart;
    public bool ToggleDebug;
    public char Typed;

    public void BeginFrame()
    {
        WinchToggle = false;
        Pause = false;
        Confirm = false;
        Cancel = false;
        MenuUp = MenuDown = MenuLeft = MenuRight = false;
        Help = false;
        Restart = false;
        ToggleDebug = false;
        Typed = '\0';
    }

    public void ClearHeld()
    {
        Forward = Back = StrafeLeft = StrafeRight = false;
        YawLeft = YawRight = false;
        CollectiveUp = CollectiveDown = false;
        FireGun = FireRocket = false;
    }
}
