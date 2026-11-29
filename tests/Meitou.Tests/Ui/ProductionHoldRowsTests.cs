using Meitou.Data.Ui;
using Meitou.Game.Building;
using Meitou.Game.Ui;
using Meitou.Modding;
using Meitou.Simulation.Production;

namespace Meitou.Tests.Ui;

/// <summary>
/// The production hold's panel rows (docs/game/ui-screens.md "Selected building"): the - and + steps, the typed amount and the rows shown.
/// </summary>
public class ProductionHoldRowsTests
{
    /// <summary>
    /// - and + on Make until and Resume at: Off starts at the step, below 0 is Off, Make until lowered drags Resume at below it, Resume at stays
    /// below Make until and needs it. Catches a step that left Resume at at or above Make until, which the hold would silently drop.
    /// </summary>
    [Fact]
    public void Steps_keep_resume_at_below_make_until()
    {
        Assert.Equal(((int?)1, (int?)null), ProductionHoldRows.Step(null, null, onResume: false, 1));
        Assert.Equal(((int?)10, (int?)null), ProductionHoldRows.Step(null, null, onResume: false, 10));
        Assert.Equal(((int?)null, (int?)null), ProductionHoldRows.Step(null, null, onResume: false, -1));
        Assert.Equal(((int?)null, (int?)null), ProductionHoldRows.Step(0, null, onResume: false, -1));
        Assert.Equal(((int?)5, (int?)4), ProductionHoldRows.Step(15, 9, onResume: false, -10));
        Assert.Equal(((int?)0, (int?)null), ProductionHoldRows.Step(1, 0, onResume: false, -1));

        Assert.Equal(((int?)null, (int?)null), ProductionHoldRows.Step(null, null, onResume: true, 1));
        Assert.Equal(((int?)20, (int?)10), ProductionHoldRows.Step(20, null, onResume: true, 10));
        Assert.Equal(((int?)20, (int?)19), ProductionHoldRows.Step(20, 15, onResume: true, 10));
        Assert.Equal(((int?)20, (int?)null), ProductionHoldRows.Step(20, 0, onResume: true, -1));
        Assert.Equal(((int?)ProductionHold.MaxAmount, (int?)null), ProductionHoldRows.Step(ProductionHold.MaxAmount, null, onResume: false, 10));
    }

    /// <summary>
    /// The typed amount: blank turns it off, digits with separators read as the number, capped at the largest amount, anything else is refused.
    /// Catches a typo that turned the hold off instead of changing nothing.
    /// </summary>
    [Fact]
    public void A_typed_amount_is_digits_or_blank()
    {
        Assert.Equal(((int?)null, true), (ProductionHoldRows.Parse("  ", out bool blank), blank));
        Assert.Equal(((int?)1500, true), (ProductionHoldRows.Parse("1,500", out bool separated), separated));
        Assert.Equal(((int?)ProductionHold.MaxAmount, true), (ProductionHoldRows.Parse("12345678", out bool big), big));
        Assert.Equal(((int?)null, false), (ProductionHoldRows.Parse("12a", out bool letters), letters));
        Assert.Equal(((int?)null, false), (ProductionHoldRows.Parse("-5", out bool negative), negative));
    }

    /// <summary>
    /// The two rows: Make until's amount and its bar at the stock over it (red while paused), Resume at's Off, both tagged for their controls.
    /// Catches rows bound without the controls' kind, which would draw the plain arrows instead of - and +.
    /// </summary>
    [Fact]
    public void The_rows_show_the_amounts_and_the_stock()
    {
        var rows = ProductionHoldRows.Rows(new ProductionHoldView(20, null, false, "water", "Water", 5)).ToList();

        Assert.Equal((ProductionHoldRows.Until, "20", 0.25f), (rows[0].Hold, rows[0].Value, rows[0].Yellow));
        Assert.Equal((ProductionHoldRows.Resume, "Off"), (rows[1].Hold, rows[1].Value));

        var paused = ProductionHoldRows.Rows(new ProductionHoldView(20, 10, true, "water", "Water", 25)).First();

        Assert.Equal((0f, 1f), (paused.Yellow, paused.Red));
    }

    /// <summary>
    /// Every - / + / row control the panel draws runs: its action is one of Meitou's registered shared actions, so a click reaches the building
    /// panel's handler. Catches controls that drew fine but did nothing when clicked, as the first build's did (#125).
    /// </summary>
    [Fact]
    public void Every_hold_control_runs_a_registered_action()
    {
        var host = new UiHost();
        var run = new List<string>();
        using var module = host.Register(new PlayerUiExtension((name, _) => run.Add(name)));
        host.Arrange(UiMode.Meitou, 800, 600, new UiBindings(), new Dictionary<string, UiRect> { [UiSlots.Overlay] = new(0, 0, 800, 600) });

        foreach (string action in ProductionHoldRows.Actions)
        {
            var control = new UiControl("hold", "Button", new(0, 0, 10, 10), "+", "meitou:" + action, "", true, new Dictionary<string, string>(),
                System.Numerics.Vector4.Zero);

            Assert.True(host.Dispatch(control), action);
        }

        Assert.Equal(ProductionHoldRows.Actions, run);
        Assert.Equal(6, run.Count);
    }

    /// <summary>
    /// A held machine says Paused instead of Working; a held farm only once its crop is harvested (it still harvests). Catches a paused machine
    /// still reading Working, as Matthew saw in game (#125).
    /// </summary>
    [Fact]
    public void A_held_machine_says_paused()
    {
        var held = new ProductionHoldView(20, null, true, "water", "Water", 20);
        var machine = new MachineSnapshot("1", "well", [], null, null, null, 0, 1, 1) { Hold = held };
        var farm = new FarmView(1, 0, 3, 10, default, 1, 1, 0);

        Assert.True(ProductionWindows.HoldPaused(machine));
        Assert.False(ProductionWindows.HoldPaused(machine with { Hold = held with { Held = false } }));
        Assert.False(ProductionWindows.HoldPaused(machine with { Hold = null }));
        Assert.False(ProductionWindows.HoldPaused(machine with { Farm = farm }));
        Assert.True(ProductionWindows.HoldPaused(machine with { Farm = farm with { Harvested = 10 } }));
    }
}
