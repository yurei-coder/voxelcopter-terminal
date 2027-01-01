using VoxelCopter.Input;

namespace VoxelCopter.Tests;

public class InputTests
{
    [Fact]
    public void Mapping_HoldAndRelease()
    {
        InputSelfTest.Run();
    }

    [Fact]
    public void ConsoleMap_ReadsWasdFromKeyChar()
    {
        var info = new ConsoleKeyInfo('w', ConsoleKey.W, false, false, false);
        Assert.True(ConsoleKeyboard.TryMap(info, out var key));
        Assert.Equal(GameKey.W, key);
    }
}
