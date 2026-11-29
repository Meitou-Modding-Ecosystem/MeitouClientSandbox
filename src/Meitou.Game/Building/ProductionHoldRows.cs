using System.Globalization;
using Meitou.Simulation.Production;

namespace Meitou.Game.Building;

/// <summary>
/// A machine's production hold on the selected building's medical panel (docs/game/ui-screens.md "Selected building", docs/simulation.md
/// "Production hold"): a Make until row and a Resume at row under Condition, each with its amount (or Off) in the number column, - and + at the
/// bar's right end (a click changes the amount by 1, Shift+click by 10) and the rest of the row opening a box to type it. Make until's bar fills
/// with the outpost's stock towards the amount, red while production waits. Meitou's setting, not in the original.
/// </summary>
sealed class ProductionHoldRows(PlayerInterface player)
{
    /// <summary>
    /// The row kind of Make until (<see cref="PlayerInterface.MedicalRow.Hold"/>).
    /// </summary>
    internal const string Until = "until";

    /// <summary>
    /// The row kind of Resume at (<see cref="PlayerInterface.MedicalRow.Hold"/>).
    /// </summary>
    internal const string Resume = "resume";

    /// <summary>
    /// The action prefix of the rows' controls: <c>machine-hold-</c>, the row kind, then <c>-down</c>, <c>-up</c> or <c>-edit</c>.
    /// </summary>
    internal const string ActionPrefix = "machine-hold-";

    /// <summary>
    /// Every action of the rows' controls, registered as Meitou's shared actions (<c>PlayerUiExtension</c>): a HUD control runs only a registered
    /// action.
    /// </summary>
    internal static readonly string[] Actions =
        [.. from kind in new[] { Until, Resume } from verb in new[] { "down", "up", "edit" } select ActionPrefix + kind + "-" + verb];

    /// <summary>
    /// The step of a Shift+click.
    /// </summary>
    internal const int ShiftStep = 10;

    /// <summary>
    /// The two rows of a machine's hold.
    /// </summary>
    internal static IEnumerable<PlayerInterface.MedicalRow> Rows(ProductionHoldView hold)
    {
        yield return UntilRow(hold);
        yield return ResumeRow(hold);
    }

    /// <summary>
    /// Make until: the amount, the bar filled to the stock over it (yellow, red while paused) and the tooltip with the stock and the controls.
    /// </summary>
    static PlayerInterface.MedicalRow UntilRow(ProductionHoldView hold)
    {
        var lines = new List<string> { Loc.Tr("Production pauses once the outpost's storage holds this many of what the machine makes.") };
        if (hold.MakeUntil is not null && hold.ItemName is { } name) lines.Add(Loc.Tr("{1} in storage: {2,num}", name, hold.Stock));
        if (hold.Held) lines.Add(Loc.Tr("Paused: the operators go on to their next job."));
        lines.Add(Controls);

        float fraction = StockShare(hold);
        string tip = string.Join("\n", lines);
        return hold.Held
            ? new(Loc.Tr("Make until"), 0, 0, fraction, Amount(hold.MakeUntil), "", false, tip) { Hold = Until }
            : new(Loc.Tr("Make until"), 0, fraction, 0, Amount(hold.MakeUntil), "", false, tip) { Hold = Until };
    }

    /// <summary>
    /// Make until's bar: the stock over the amount (at most 1; full at 0), empty while it is Off.
    /// </summary>
    static float StockShare(ProductionHoldView hold)
    {
        if (hold.MakeUntil is not { } until) return 0;

        return until > 0 ? Math.Min(1, (float)hold.Stock / until) : 1;
    }

    /// <summary>
    /// Resume at: the amount, the bar filled to it over Make until, and the tooltip.
    /// </summary>
    static PlayerInterface.MedicalRow ResumeRow(ProductionHoldView hold)
    {
        string text = Loc.Tr("Once paused, production waits until the outpost's storage holds this many or fewer. Off: it resumes as soon as the stock falls below Make until.");
        float fraction = hold is { ResumeAt: { } at, MakeUntil: > 0 and var until } ? (float)at / until : 0;
        return new(Loc.Tr("Resume at"), 0, fraction, 0, Amount(hold.ResumeAt), "", false, text + "\n" + Controls) { Hold = Resume };
    }

    /// <summary>
    /// The controls' line of both tooltips.
    /// </summary>
    static string Controls => Loc.Tr("Click - or + to change it by 1, Shift+click by 10, or click the row to type it.");

    /// <summary>
    /// An amount in the number column: the number, or Off.
    /// </summary>
    static string Amount(int? amount) => amount is { } n ? n.ToString(CultureInfo.InvariantCulture) : Loc.Tr("Off");

    /// <summary>
    /// A press of a row's control (<paramref name="action"/> without its <c>meitou:</c> prefix) on machine <paramref name="site"/>: - and + step
    /// the amount (by <see cref="ShiftStep"/> with <paramref name="shift"/>), the row itself opens the box. False for any other action.
    /// </summary>
    internal bool Press(string site, ProductionHoldView hold, string action, bool shift)
    {
        if (!action.StartsWith(ActionPrefix, StringComparison.Ordinal)) return false;

        string[] parts = action[ActionPrefix.Length..].Split('-');
        if (parts is not [var kind and (Until or Resume), var verb]) return false;

        bool resume = kind == Resume;
        player.InterfaceSounds.Sound("General_Click");
        if (verb == "edit")
        {
            Edit(site, hold, resume);
            return true;
        }

        int delta = (shift ? ShiftStep : 1) * (verb == "up" ? 1 : -1);
        var (until, at) = Step(hold.MakeUntil, hold.ResumeAt, resume, delta);
        Send(site, until, at);
        return true;
    }

    /// <summary>
    /// The amounts after a - or + of <paramref name="delta"/> on Make until or (<paramref name="resume"/>) Resume at. An amount that is Off starts
    /// at the step on + (Resume at only below Make until, which it needs); stepping below 0 turns it Off. Make until lowered to Resume at or below
    /// takes Resume at down with it, to one below (Off below 0); Resume at stays below Make until.
    /// </summary>
    internal static (int? Until, int? Resume) Step(int? until, int? resume, bool onResume, int delta)
    {
        if (!onResume)
        {
            int? next = Stepped(until, delta);
            return (next, Below(resume, next));
        }

        if (until is null) return (null, null);

        return (until, Below(Stepped(resume, delta), until));
    }

    /// <summary>
    /// <paramref name="amount"/> stepped by <paramref name="delta"/>: Off starts at <paramref name="delta"/> on a +, stays Off on a -; below 0 is Off;
    /// at most <see cref="ProductionHold.MaxAmount"/>.
    /// </summary>
    static int? Stepped(int? amount, int delta)
    {
        if (amount is not { } n) return delta > 0 ? delta : null;

        long next = (long)n + delta;
        return next < 0 ? null : (int)Math.Min(next, ProductionHold.MaxAmount);
    }

    /// <summary>
    /// <paramref name="resume"/> kept below <paramref name="until"/>: Off without Make until, else at most one below it (Off below 0).
    /// </summary>
    static int? Below(int? resume, int? until)
    {
        if (resume is not { } r || until is not { } top) return null;

        int capped = Math.Min(r, top - 1);
        return capped >= 0 ? capped : null;
    }

    /// <summary>
    /// The amount typed into the box: blank is Off, digits (separators and spaces ignored) the number up to <see cref="ProductionHold.MaxAmount"/>;
    /// null <paramref name="valid"/> for anything else.
    /// </summary>
    internal static int? Parse(string text, out bool valid)
    {
        string digits = new([.. text.Where(c => !char.IsWhiteSpace(c) && c is not (',' or '.' or '\''))]);
        valid = true;
        if (digits.Length == 0) return null;

        valid = digits.All(char.IsAsciiDigit);
        if (!valid) return null;

        return digits.Length > 6 ? ProductionHold.MaxAmount : Math.Min(int.Parse(digits, CultureInfo.InvariantCulture), ProductionHold.MaxAmount);
    }

    /// <summary>
    /// Opens the box for Make until or (<paramref name="resume"/>) Resume at with its amount; an accepted amount is sent with the other kept
    /// (Make until's lowering takes Resume at down, <see cref="Below"/>), a text that is no amount changes nothing.
    /// </summary>
    void Edit(string site, ProductionHoldView hold, bool resume)
    {
        int? current = resume ? hold.ResumeAt : hold.MakeUntil;
        string caption = resume ? Loc.Tr("Resume at") : Loc.Tr("Make until");
        string text = current?.ToString(CultureInfo.InvariantCulture) ?? "";
        player.TextEntryDialog.Ask(caption, Loc.Tr("Type an amount, or leave it empty to turn it off."), text, 7, typed => Typed(site, hold, resume, typed));
    }

    /// <summary>
    /// The amount typed for Make until or (<paramref name="resume"/>) Resume at, sent when it is one.
    /// </summary>
    void Typed(string site, ProductionHoldView hold, bool resume, string typed)
    {
        int? amount = Parse(typed, out bool valid);
        if (!valid) return;

        if (resume) Send(site, hold.MakeUntil, hold.MakeUntil is null ? null : Below(amount, hold.MakeUntil));
        else Send(site, amount, Below(hold.ResumeAt, amount));
    }

    /// <summary>
    /// Sends the machine's new amounts.
    /// </summary>
    void Send(string site, int? until, int? resume) =>
        player.Say(new SetProductionHold(site, until, resume) { Tick = player.Session.World.Tick });
}
