using Meitou.Simulation.Construction;

namespace Meitou.Simulation.Production;

/// <summary>
/// Updates every machine's production hold (<see cref="ProductionHold"/>, docs/simulation.md "Production hold") once a tick, before the machines
/// work: each item the machine makes is paused or released by the stock of it in the machine's outpost (<see cref="Stock"/>). Serial phases only.
/// </summary>
static class ProductionHolds
{
    /// <summary>
    /// Whether <paramref name="m"/> takes a hold: it makes an item (a production machine's or farm's output, a crafting bench's queue) and is not a
    /// storage.
    /// </summary>
    internal static bool CanHold(Machine m) => !m.Data.IsStorage && (m.Output is not null || m.Craft is not null);

    /// <summary>
    /// Updates the holds of every machine that has one on; a machine whose building is not complete keeps its pauses as they are.
    /// </summary>
    internal static void Update(World world)
    {
        Dictionary<(int Town, string Item), int>? counted = null;
        foreach (var m in world.Machines.All)
        {
            var hold = m.Hold;
            if (!hold.On || !CanHold(m))
            {
                hold.ShownItem = null;
                hold.ShownStock = 0;
                continue;
            }

            if (world.Buildings.Find(m.Site) is not { Complete: true } site) continue;

            counted ??= [];
            UpdateMachine(world, m, site, counted);
        }
    }

    /// <summary>
    /// Pauses or releases each item <paramref name="m"/> makes by its stock, forgets paused items it no longer makes, and notes the shown item's
    /// stock.
    /// </summary>
    static void UpdateMachine(World world, Machine m, BuildSite site, Dictionary<(int Town, string Item), int> counted)
    {
        var hold = m.Hold;
        var items = ItemsOf(m);
        hold.Held.RemoveWhere(item => !items.Contains(item));
        hold.ShownItem = items.Count > 0 ? items[0] : null;
        hold.ShownStock = 0;

        foreach (var item in items)
        {
            int stock = Stock(world, m, site, item, counted);
            hold.Update(item, stock);
            if (item == hold.ShownItem) hold.ShownStock = stock;
        }
    }

    /// <summary>
    /// The items <paramref name="m"/> makes, the one it works first leading: its output's, or a bench's queued crafts' items in queue order, each once.
    /// </summary>
    internal static List<string> ItemsOf(Machine m)
    {
        var items = new List<string>();
        if (m.Output is { } output) items.Add(output.Recipe.Item);
        if (m.Craft is { } craft)
        {
            foreach (var job in craft.Queue)
                if (!items.Contains(job.Option.Item)) items.Add(job.Option.Item);
        }

        return items;
    }

    /// <summary>
    /// The stock of <paramref name="item"/> for <paramref name="m"/>'s hold: in an outpost of its owner, every complete machine of the outpost's
    /// (<see cref="InOutpost"/>) counted once a tick for all its machines; outside one, the machine itself and every complete storage of the same
    /// owner within <see cref="ConstructionSystem.SourceRangeSquared"/> of it (the range its operators fetch from).
    /// </summary>
    internal static int Stock(World world, Machine m, BuildSite site, string item, Dictionary<(int Town, string Item), int> counted)
    {
        if (OutpostOf(world, site) is not { } town) return Count(m, item) + NearbyStock(world, m, site, item);
        if (counted.TryGetValue((town, item), out int known)) return known;

        int stock = 0;
        foreach (var other in world.Machines.All)
            if (world.Buildings.Find(other.Site) is { } at && InOutpost(at, town, site.Owner)) stock += Count(other, item);

        counted[(town, item)] = stock;
        return stock;
    }

    /// <summary>
    /// The player outpost <paramref name="site"/> stands in and its owner owns (its <see cref="BuildSite.Town"/> while that outpost exists); null
    /// for a building outside every outpost.
    /// </summary>
    static int? OutpostOf(World world, BuildSite site) =>
        site.Town != 0 && world.Buildings.FindTown(site.Town) is { } town && town.Owner == site.Owner ? site.Town : null;

    /// <summary>
    /// Whether <paramref name="at"/> is a complete, standing building of <paramref name="owner"/>'s in outpost <paramref name="town"/>.
    /// </summary>
    static bool InOutpost(BuildSite at, int town, int owner) => at is { Complete: true, Destroyed: false } && at.Town == town && at.Owner == owner;

    /// <summary>
    /// The stock of <paramref name="item"/> in the complete storages of <paramref name="site"/>'s owner within the source range of
    /// <paramref name="m"/>, the machine itself left out.
    /// </summary>
    static int NearbyStock(World world, Machine m, BuildSite site, string item)
    {
        int stock = 0;
        foreach (var other in world.Machines.All)
        {
            if (other == m || other.Storage is null || !other.Data.IsStorage) continue;
            if (world.Buildings.Find(other.Site) is not { Complete: true, Destroyed: false } at || at.Owner != site.Owner) continue;
            if (System.Numerics.Vector3.DistanceSquared(at.Position, site.Position) > ConstructionSystem.SourceRangeSquared) continue;

            stock += Count(other, item);
        }

        return stock;
    }

    /// <summary>
    /// The units of <paramref name="item"/> one machine holds: its storage grid's stacks, its output and a bench's finished items. Inputs are left
    /// out (they are being used up), and so are bags inside the grid.
    /// </summary>
    internal static int Count(Machine m, string item)
    {
        int units = 0;
        if (m.Storage is { } grid)
        {
            foreach (var stack in grid.Items)
                if (stack.Record == item) units += stack.Quantity;
        }

        if (m.Output is { } output && output.Recipe.Item == item) units += output.Count;
        if (m.Craft is { } craft)
        {
            foreach (var done in craft.Done)
                if (done.Record == item) units += done.Quantity;
        }

        return units;
    }
}
