using Meitou.Simulation;
using Meitou.Simulation.Movement;

/// <summary>
/// <c>fetchtrace &lt;name&gt; [ticks]</c>: per tick, a builder's task, its site's owed materials, what it carries of them and its fetch source's
/// stock, printed when anything changes (a builder looping between a storage and its site).
/// </summary>
static class FetchTraceProbe
{
    public static void Run(ProbeWorld probe, string name, int ticks)
    {
        var world = probe.World;
        foreach (int i in probe.Named(name))
        {
            string last = "";
            for (int t = 0; t < ticks; t++)
            {
                var c = probe.Characters.Cold(i)!;
                ref var n = ref probe.Characters.Next[i];
                var site = c.BuildSite is { } id ? world.Buildings.Find(id) : null;
                var owed = site is null ? "" : string.Join(",", site.Materials.Where(m => m.Required > m.Delivered).Select(m => $"{m.Item}:{m.Delivered:F0}/{m.Required:F0}"));
                var carried = c.Inventory is null ? "" : string.Join(",", c.Inventory.Items.Select(x => $"{x.Record}x{x.Quantity}@{x.Section}"));
                var bag = c.Inventory?.Backpack?.Contents is { } b ? string.Join(",", b.Items.Select(x => $"{x.Record}x{x.Quantity}")) : "";
                string stock = "";
                if (c.FetchSite is { } from && world.Machines.Find(from) is { Storage: { } inv })
                    stock = string.Join(",", inv.Items.Where(x => x.Record == c.FetchRecord).Select(x => $"{x.Quantity}@{x.Section}"));
                string line = $"task={(CharacterTask)n.Task} site={c.BuildSite} stalled={site?.Stalled} owed=[{owed}] fetch={c.FetchSite}/{c.FetchItem}/{c.FetchRecord} "
                    + $"stock=[{stock}] inv=[{carried}] bag=[{bag}] full={c.Inventory?.Items.Count}";
                if (line != last)
                {
                    Console.WriteLine($"tick {world.Tick} pos={n.Position:F0} speed={n.Velocity.Length():F1} {line}");
                    last = line;
                }

                probe.Tick(1);
            }
        }
    }
}
