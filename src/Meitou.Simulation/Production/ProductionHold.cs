namespace Meitou.Simulation.Production;

/// <summary>
/// A machine's production hold, the player's Make until / Resume at setting (docs/simulation.md "Production hold"): production of an item pauses
/// once the outpost holds <see cref="MakeUntil"/> of it and stays paused until the stock falls to <see cref="ResumeAt"/> (without one, below
/// <see cref="MakeUntil"/>). Meitou's setting, not in the original; save keys <c>meitou make until</c>, <c>meitou resume at</c> and
/// <c>meitou held item N</c>.
/// </summary>
public sealed class ProductionHold
{
    /// <summary>
    /// The largest amount either setting takes.
    /// </summary>
    public const int MaxAmount = 999_999;

    /// <summary>
    /// The stock that pauses production (null: off, the machine works as the original's).
    /// </summary>
    public int? MakeUntil { get; private set; }

    /// <summary>
    /// The stock a paused item waits for before production resumes (null: off, it resumes below <see cref="MakeUntil"/>); always below
    /// <see cref="MakeUntil"/>.
    /// </summary>
    public int? ResumeAt { get; private set; }

    /// <summary>
    /// The items whose production is paused now, ordinal order (a production machine's or farm's one output, a bench's queued items).
    /// </summary>
    public SortedSet<string> Held { get; } = new(StringComparer.Ordinal);

    /// <summary>
    /// The item the panel shows the stock of (the output, or a bench's first queued craft's item; null: none) and that stock in the outpost, both
    /// from the last tick's update (<see cref="ProductionHolds"/>). Derived; not saved, not hashed.
    /// </summary>
    public string? ShownItem { get; internal set; }

    /// <summary>
    /// The outpost's stock of <see cref="ShownItem"/> at the last update (see <see cref="ShownItem"/>).
    /// </summary>
    public int ShownStock { get; internal set; }

    /// <summary>
    /// Whether the hold is on (<see cref="MakeUntil"/> set).
    /// </summary>
    public bool On => MakeUntil is not null;

    /// <summary>
    /// Whether production of <paramref name="item"/> is paused.
    /// </summary>
    public bool Holds(string? item) => item is not null && Held.Contains(item);

    /// <summary>
    /// Sets both settings: amounts clamped to 0..<see cref="MaxAmount"/>, a resume amount at or above the make amount (or without one) turned off.
    /// Turning the hold off releases every held item.
    /// </summary>
    public void Set(int? makeUntil, int? resumeAt)
    {
        MakeUntil = makeUntil is { } until ? Math.Clamp(until, 0, MaxAmount) : null;
        ResumeAt = resumeAt is { } at && MakeUntil is { } top && at < top ? Math.Max(0, at) : null;
        if (MakeUntil is null) Held.Clear();
    }

    /// <summary>
    /// Whether <paramref name="item"/> is paused at <paramref name="stock"/>, given whether it was: a free item pauses at <see cref="MakeUntil"/> or
    /// more; a paused one resumes at <see cref="ResumeAt"/> or less, or without it below <see cref="MakeUntil"/>.
    /// </summary>
    public bool Next(bool held, int stock)
    {
        if (MakeUntil is not { } until) return false;
        if (!held) return stock >= until;

        return ResumeAt is { } at ? stock > at : stock >= until;
    }

    /// <summary>
    /// Updates <paramref name="item"/>'s pause for <paramref name="stock"/> (<see cref="Next"/>); true when it changed.
    /// </summary>
    public bool Update(string item, int stock)
    {
        bool was = Held.Contains(item);
        bool now = Next(was, stock);
        if (now == was) return false;

        if (now) Held.Add(item);
        else Held.Remove(item);
        return true;
    }

    /// <summary>
    /// Copies <paramref name="other"/>'s settings and held items (an upgraded building's machine).
    /// </summary>
    internal void CopyFrom(ProductionHold other)
    {
        Set(other.MakeUntil, other.ResumeAt);
        Held.Clear();
        Held.UnionWith(other.Held);
    }

    /// <summary>
    /// Adds the hold to the world's state hash (nothing while it is off).
    /// </summary>
    internal void Hash(ref StateHasher h)
    {
        if (MakeUntil is not { } until) return;

        h.Add(0x486F6C64);
        h.Add(until);
        h.Add(ResumeAt ?? -1);
        h.Add(Held.Count);
        foreach (var item in Held) h.Add(Rng.StableHash(item));
    }
}

/// <summary>
/// A machine's Make until / Resume at amounts, from its panel (<see cref="ProductionHold.Set"/>; null turns one off): applied to a complete machine
/// of the player's faction with an item output. Engine setting, not in the original.
/// </summary>
public sealed record SetProductionHold(string Site, int? MakeUntil, int? ResumeAt) : SimCommand;
