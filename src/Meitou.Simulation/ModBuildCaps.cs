using Meitou.Data.Characters;

namespace Meitou.Simulation;

/// <summary>
/// The most muscle a code mod lets a character's body show (docs/modding.md "Build caps"): <see cref="Muscle"/> caps the bulk the bone shape takes
/// from strength and smithing (<see cref="BodyBuild.Muscle"/> and <see cref="BodyBuild.ShapeMuscle"/>), <see cref="Definition"/> the body normal
/// map's blend toward the strong one (<see cref="BodyBuild.Definition"/>). Each is 0 (none) to 1 (as the stats give, the most there is).
/// </summary>
public readonly record struct BuildCap(float Muscle, float Definition)
{
    /// <summary>
    /// No cap: the build as the stats give it.
    /// </summary>
    public static readonly BuildCap None = new(1, 1);

    /// <summary>
    /// The tighter of this cap and <paramref name="other"/>, value by value.
    /// </summary>
    public BuildCap And(BuildCap other) => new(Math.Min(Muscle, other.Muscle), Math.Min(Definition, other.Definition));

    /// <summary>
    /// <paramref name="build"/> held to this cap: its bulk and definition no higher than it, its starvation as it is.
    /// </summary>
    public BodyBuild Apply(BodyBuild build) => build with
    {
        Muscle = Math.Min(build.Muscle, Muscle),
        ShapeMuscle = Math.Min(build.ShapeMuscle, Muscle),
        Definition = Math.Min(build.Definition, Definition),
    };

    /// <summary>
    /// This cap with each value clamped to 0 to 1; a value that is not a number throws.
    /// </summary>
    internal BuildCap Clamped()
    {
        if (!float.IsFinite(Muscle) || !float.IsFinite(Definition))
            throw new ArgumentOutOfRangeException(nameof(BuildCap), this, "A build cap's values are finite numbers.");

        return new(Math.Clamp(Muscle, 0, 1), Math.Clamp(Definition, 0, 1));
    }
}

/// <summary>
/// A code mod's own layer of build caps (docs/modding.md "Build caps"), only from <c>ModContext.AddBuildCaps</c>: the mod's systems set how much
/// muscle each character's body may show, and the drawn body takes the tightest of every mod's layer, so one mod's cap never lifts another's. A
/// character no layer caps is drawn exactly as its stats give.
/// </summary>
public sealed class ModBuildCaps
{
    #region Registration

    /// <summary>
    /// Every layer the registry has taken, by <see cref="Order"/>.
    /// </summary>
    static readonly List<ModBuildCaps> TakenLayers = [];

    /// <summary>
    /// The owning mod of each taken layer, by <see cref="Order"/>: a copy made again whenever a layer is taken, so <see cref="ModAt"/> reads it
    /// without a lock on the publish path.
    /// </summary>
    static volatile string[] s_mods = [];

    /// <summary>
    /// <see cref="Order"/>, written only after <see cref="s_mods"/> names the layer's owner, so a reader that sees the place finds the owner.
    /// </summary>
    int _order = -1;

    /// <summary>
    /// Makes a layer for the mod <paramref name="mod"/>, used once the registry has taken it (<see cref="Take"/>).
    /// </summary>
    internal ModBuildCaps(string mod) => Mod = mod;

    /// <summary>
    /// The id of the mod that owns the layer.
    /// </summary>
    public string Mod { get; }

    /// <summary>
    /// The layer's place among all mods' layers (load order); -1 until the registry takes it, when it sets and reads nothing.
    /// </summary>
    public int Order => Volatile.Read(ref _order);

    /// <summary>
    /// Gives the layer the next place, once; the registry calls it as it commits each mod's registrations in load order.
    /// </summary>
    internal void Take()
    {
        lock (TakenLayers)
        {
            if (_order >= 0) return;

            TakenLayers.Add(this);
            s_mods = [.. TakenLayers.Select(l => l.Mod)];
            Volatile.Write(ref _order, TakenLayers.Count - 1);
        }
    }

    /// <summary>
    /// The mod owning the layer at <paramref name="order"/>; empty for an unknown place. Takes no lock (<see cref="s_mods"/>).
    /// </summary>
    internal static string ModAt(int order)
    {
        var mods = s_mods;
        return (uint)order < (uint)mods.Length ? mods[order] : "";
    }

    #endregion

    #region Per character

    /// <summary>
    /// Caps <paramref name="cold"/>'s build for this layer at <paramref name="cap"/> (each value clamped to 0 to 1), in place of its cap before;
    /// null takes the layer off. Serial phases only; display only, neither hashed nor saved, so the mod sets it again after a load
    /// (<c>IWorldReady</c>). A value that is not a number throws.
    /// </summary>
    public void Set(CharacterCold cold, BuildCap? cap)
    {
        ArgumentNullException.ThrowIfNull(cold);
        var clamped = cap?.Clamped();
        if (Order >= 0) cold.SetBuildCap(Order, clamped);
    }

    /// <summary>
    /// Takes this layer's cap off <paramref name="cold"/>.
    /// </summary>
    public void Clear(CharacterCold cold) => Set(cold, null);

    /// <summary>
    /// This layer's cap on <paramref name="cold"/>, without the other mods'; null for none or a layer not taken.
    /// </summary>
    public BuildCap? Of(CharacterCold cold)
    {
        ArgumentNullException.ThrowIfNull(cold);
        return Order < 0 ? null : cold.BuildCapOf(Order);
    }

    #endregion
}
