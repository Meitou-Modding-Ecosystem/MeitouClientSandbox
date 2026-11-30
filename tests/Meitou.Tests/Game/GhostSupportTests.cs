using System.Numerics;
using Meitou.Data.Gameplay.Construction;
using Meitou.Game.Building;
using Meitou.Simulation.Construction;
using Meitou.Simulation.Navigation;

namespace Meitou.Tests.Game;

/// <summary>
/// A ghost on top of finished furniture (<see cref="GhostSupport"/>, docs/game/buildings-production.md "Standing on furniture"): the cursor's ray
/// meets the furniture's collision, and the ghost stands there unblocked by what it stands on.
/// </summary>
public sealed class GhostSupportTests
{
    /// <summary>
    /// The table's half width.
    /// </summary>
    const float TableHalf = 5;

    /// <summary>
    /// The table's height.
    /// </summary>
    const float TableTop = 5.5f;

    /// <summary>
    /// A solid box's footprint from (-half, 0, -half) to (half, height, half), with its twelve triangles.
    /// </summary>
    static BuildingFootprint Box(float half, float height)
    {
        Vector3[] c =
        [
            new(-half, 0, -half), new(half, 0, -half), new(half, 0, half), new(-half, 0, half),
            new(-half, height, -half), new(half, height, -half), new(half, height, half), new(-half, height, half),
        ];
        int[] faces = [0, 1, 2, 0, 2, 3, 4, 6, 5, 4, 7, 6, 0, 4, 5, 0, 5, 1, 1, 5, 6, 1, 6, 2, 2, 6, 7, 2, 7, 3, 3, 7, 4, 3, 4, 0];
        Vector2[] hull = [new(-half, -half), new(half, -half), new(half, half), new(-half, half)];
        return new BuildingFootprint(hull, 0, height) { Triangles = [.. faces.Select(i => c[i])], Solids = [(0, faces.Length)] };
    }

    /// <summary>
    /// The table at <paramref name="at"/>.
    /// </summary>
    static SupportCandidate Table(Vector3 at) => new("table", at, Quaternion.Identity, Box(TableHalf, TableTop));

    [Fact]
    public void A_ray_from_above_stands_on_the_table_top()
    {
        var hit = GhostSupport.Along(new Vector3(1, 100, 2), -Vector3.UnitY, 1000, [Table(Vector3.Zero)]);

        Assert.NotNull(hit);
        Assert.True(hit.Value.Level);
        Assert.Equal(TableTop, hit.Value.Position.Y, 3);
        Assert.Equal("table", hit.Value.Record);
    }

    [Fact]
    public void A_ray_meeting_the_tables_side_is_not_level()
    {
        var hit = GhostSupport.Along(new Vector3(-100, 2, 0), Vector3.UnitX, 1000, [Table(Vector3.Zero)]);

        Assert.NotNull(hit);
        Assert.False(hit.Value.Level);
        Assert.Equal(-TableHalf, hit.Value.Position.X, 3);
    }

    [Fact]
    public void The_nearest_table_along_the_ray_wins_and_one_beyond_the_floor_is_not_met()
    {
        var down = -Vector3.UnitY;
        var near = new Vector3(0, 10, 0);
        var hit = GhostSupport.Along(new Vector3(0, 100, 0), down, 1000, [Table(Vector3.Zero), Table(near)]);

        Assert.Equal(near.Y + TableTop, hit!.Value.Position.Y, 3);
        Assert.Null(GhostSupport.Along(new Vector3(0, 100, 0), down, 90, [Table(Vector3.Zero)]));
        Assert.Null(GhostSupport.Along(new Vector3(20, 100, 0), down, 1000, [Table(Vector3.Zero)]));
    }

    [Fact]
    public void A_turned_table_is_met_in_its_own_space()
    {
        var turned = new SupportCandidate("table", new Vector3(50, 0, 0), Quaternion.CreateFromAxisAngle(Vector3.UnitY, MathF.PI / 4),
            Box(TableHalf, TableTop));

        // 6 out along X lies beyond the half width of 5 unturned, but inside the turned table's corner (5 x sqrt 2).
        var hit = GhostSupport.Along(new Vector3(56, 100, 0), -Vector3.UnitY, 1000, [turned]);

        Assert.True(hit is { Level: true });
    }

    /// <summary>
    /// Services that know the table's and the display's collision.
    /// </summary>
    static readonly PlacementServices Indoors = new()
    {
        Ground = (_, _) => 0,
        Footprint = id => id switch { "table" => Box(TableHalf, TableTop), "display" => Box(2, 8), _ => null },
        StaticAround = (_, _) => [],
        Supports = id => id == "table",
    };

    /// <summary>
    /// The floor of a level building the player owns, round the origin.
    /// </summary>
    static GhostFloor OwnedFloor() => new("house", [new(-100, -100), new(100, -100), new(100, 100), new(-100, 100)], 0, "house-1", true);

    /// <summary>
    /// A finished table site on the house's floor at the origin.
    /// </summary>
    static BuildingSnapshot TableSite() => new("site-table", "table", Vector3.Zero, Quaternion.Identity, 0, "house", 0, 1, 1, [], true, false);

    /// <summary>
    /// A display ghost at <paramref name="at"/> on the house's floor, with the table site there, standing on <paramref name="support"/>.
    /// </summary>
    static PlacementQuery DisplayGhost(Vector3 at, SupportHit? support)
    {
        var display = new BuildingBuildData { Id = "display", Name = "display", IsInteriorFurniture = true };
        return new PlacementQuery(display, at, Quaternion.Identity, 0, 0, [], [], [], [TableSite()], [], "player", Indoors)
        {
            On = OwnedFloor(),
            Support = support,
        };
    }

    [Fact]
    public void A_ghost_on_the_table_top_may_stand_but_one_on_the_floor_against_the_table_may_not()
    {
        var top = new Vector3(0, TableTop, 0);
        var onTop = new SupportHit(top, 10, true, "table", Vector3.Zero);

        Assert.Equal(PlacementFailure.None, PlacementCheck.Evaluate(DisplayGhost(top, onTop)));
        // On the floor straddling the table's edge, its side cuts the ghost's footprint.
        Assert.Equal(PlacementFailure.TooCloseToBuilding, PlacementCheck.Evaluate(DisplayGhost(new Vector3(TableHalf, 0, 0), null)));
    }

    [Fact]
    public void A_ghost_on_the_tables_side_is_not_level()
    {
        var side = new SupportHit(new Vector3(0, TableTop, 0), 10, false, "table", Vector3.Zero);

        Assert.Equal(PlacementFailure.NotLevel, PlacementCheck.Evaluate(DisplayGhost(side.Position, side)));
    }
}
