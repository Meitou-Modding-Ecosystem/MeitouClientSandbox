using Meitou.Data.Characters;
using Meitou.Simulation;

namespace Meitou.Tests.Modding;

/// <summary>
/// Code mods' build caps (docs/modding.md "Build caps"): a cap holds a body's bulk and definition down and leaves starvation alone, the drawn cap is
/// the tightest of every layer, and a character no layer caps keeps the build its stats give.
/// </summary>
public sealed class BuildCapTests
{
    /// <summary>
    /// A well-muscled, well-defined, half-starved build.
    /// </summary>
    static readonly BodyBuild Strong = new(Muscle: 0.9f, Definition: 0.8f, Starvation: 0.5f, ShapeMuscle: 0.7f, ShapeStarvation: 0.4f);

    /// <summary>
    /// A cap lowers the bulk (live and shape) and the definition to it, never raises them, and leaves starvation as it is.
    /// </summary>
    [Fact]
    public void A_cap_holds_bulk_and_definition_down_only()
    {
        var capped = new BuildCap(0.2f, 0.1f).Apply(Strong);

        Assert.Equal(new BodyBuild(0.2f, 0.1f, 0.5f, 0.2f, 0.4f), capped);
        Assert.Equal(Strong, BuildCap.None.Apply(Strong));
        Assert.Equal(Strong with { Definition = 0.3f }, new BuildCap(1, 0.3f).Apply(Strong));
    }

    /// <summary>
    /// Two caps together are the tighter of each value.
    /// </summary>
    [Fact]
    public void Caps_together_take_the_tighter_value()
    {
        Assert.Equal(new BuildCap(0.2f, 0.4f), new BuildCap(0.2f, 0.9f).And(new BuildCap(0.6f, 0.4f)));
    }

    /// <summary>
    /// A layer's cap is clamped to 0 to 1; one that is not a number throws.
    /// </summary>
    [Fact]
    public void A_layer_clamps_its_cap_and_refuses_nan()
    {
        var layer = Taken("clamp.mod");
        var cold = new CharacterCold();

        layer.Set(cold, new BuildCap(-1, 3));

        Assert.Equal(new BuildCap(0, 1), layer.Of(cold));
        Assert.Throws<ArgumentOutOfRangeException>(() => layer.Set(cold, new BuildCap(float.NaN, 0)));
    }

    /// <summary>
    /// The drawn cap is the tightest of every layer's, value by value; taking a layer off leaves the others, and with none the character is
    /// uncapped.
    /// </summary>
    [Fact]
    public void The_drawn_cap_is_the_tightest_of_every_layer()
    {
        var (a, b) = (Taken("a.mod"), Taken("b.mod"));
        var cold = new CharacterCold();
        Assert.Null(cold.DrawnBuildCap());

        a.Set(cold, new BuildCap(0.3f, 0.9f));
        b.Set(cold, new BuildCap(0.6f, 0.2f));
        Assert.Equal(new BuildCap(0.3f, 0.2f), cold.DrawnBuildCap());
        Assert.Equal(new BuildCap(0.6f, 0.2f), b.Of(cold));

        a.Clear(cold);
        Assert.Equal(new BuildCap(0.6f, 0.2f), cold.DrawnBuildCap());
        Assert.Null(a.Of(cold));

        b.Clear(cold);
        Assert.Null(cold.DrawnBuildCap());
    }

    /// <summary>
    /// A layer the registry has not taken sets and reads nothing.
    /// </summary>
    [Fact]
    public void A_layer_not_taken_does_nothing()
    {
        var layer = new ModBuildCaps("untaken.mod");
        var cold = new CharacterCold();

        layer.Set(cold, new BuildCap(0, 0));

        Assert.Equal(-1, layer.Order);
        Assert.Null(layer.Of(cold));
        Assert.Null(cold.DrawnBuildCap());
    }

    /// <summary>
    /// A layer for <paramref name="mod"/>, taken as the registry takes it.
    /// </summary>
    static ModBuildCaps Taken(string mod)
    {
        var layer = new ModBuildCaps(mod);
        layer.Take();
        return layer;
    }
}
