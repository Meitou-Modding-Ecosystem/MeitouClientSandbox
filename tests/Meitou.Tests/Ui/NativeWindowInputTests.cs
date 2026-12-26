using System.Numerics;
using Meitou.Data.Ui;
using Meitou.Game;
using Meitou.Game.Ui;

namespace Meitou.Tests.Ui;

/// <summary>
/// A game window the native Meitou HUD paints itself lies over the popup mod overlays, so it takes the press and Esc there
/// (<see cref="PlayerInterface.NativeWindowAt(IReadOnlyList{MyGuiScreenFrame}, Vector2)"/>, <see cref="PlayerInterface.GameWindowsTakeEscape"/>).
/// </summary>
public class NativeWindowInputTests
{
    static UiControl Panel(string name, UiRect bounds) =>
        new(name, "Widget", bounds, "", "", "", true, new Dictionary<string, string>(), Vector4.One);

    static MyGuiScreenFrame Screen(string id, UiRect bounds) => new(id, [Panel(id + "-window", bounds), Panel(id + "-close", new(bounds.X + bounds.Width - 20, bounds.Y, 20, 20))]);

    [Fact]
    public void AStorageWindowCoversThePopupOverlayUnderIt()
    {
        var storage = Screen("storage", new(0, 400, 600, 300));

        Assert.True(PlayerInterface.PaintedNatively("storage"));
        Assert.True(PlayerInterface.NativeWindowAt([storage], new(590, 410)));    // the close button
        Assert.True(PlayerInterface.NativeWindowAt([storage], new(300, 600)));    // the window's background
        Assert.False(PlayerInterface.NativeWindowAt([storage], new(700, 600)));   // beside it: the mod window's
    }

    [Fact]
    public void AScreenTheHudDoesNotPaintItselfLeavesThePopupOverlayOnTop()
    {
        var screen = Screen("some-mod-screen", new(0, 0, 400, 400));

        Assert.False(PlayerInterface.PaintedNatively("some-mod-screen"));
        Assert.False(PlayerInterface.NativeWindowAt([screen], new(100, 100)));
    }

    [Fact]
    public void ANativeWindowUnderAnotherScreenStillCoversThePopupOverlay()
    {
        var storage = Screen("storage", new(0, 0, 400, 400));
        var other = Screen("some-mod-screen", new(0, 0, 400, 400));

        Assert.True(PlayerInterface.NativeWindowAt([storage, other], new(100, 100)));
        Assert.False(PlayerInterface.NativeWindowAt([], new(100, 100)));
    }

    [Theory]
    [InlineData(true, true, true)]
    [InlineData(true, false, false)]
    [InlineData(false, true, false)]
    [InlineData(false, false, false)]
    public void EscClosesTheMeitouHudsGameWindowsBeforeTheModsSeeIt(bool nativeHud, bool gameWindowShown, bool first)
    {
        Assert.Equal(first, PlayerInterface.GameWindowsTakeEscape(nativeHud, gameWindowShown));
    }
}
