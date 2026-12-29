using Meitou.Content;
using Meitou.Game.Host;
using Meitou.Modding;

namespace Meitou.Tests.Modding;

/// <summary>
/// The mods Meitou has built in (<see cref="BuiltInMods"/>, docs/formats/rekenshi.md "Built in"): the retired Formations code mod is not run
/// beside the engine's own formations, which it used to take the right press from, and turns those settings on.
/// </summary>
public class BuiltInModsTests
{
    /// <summary>
    /// A temporary Kenshi install with the Formations code mod in its mods folder and enabled in <c>data/mods.cfg</c>.
    /// </summary>
    sealed class InstallWithFormations : IDisposable
    {
        /// <summary>
        /// The install's root folder.
        /// </summary>
        public string Root { get; } = Directory.CreateTempSubdirectory("meitou-builtin-").FullName;

        /// <summary>
        /// The Formations mod as the mods folder has it.
        /// </summary>
        public ModInfo Mod { get; }

        /// <summary>
        /// Lays out the install: an empty <c>gamedata.base</c>, the mod with its manifest (version 0.8.3, the last one released) and the mods list.
        /// </summary>
        public InstallWithFormations()
        {
            var data = Directory.CreateDirectory(Path.Combine(Root, "data")).FullName;
            File.WriteAllText(Path.Combine(data, "gamedata.base"), "");
            File.WriteAllText(Path.Combine(data, "mods.cfg"), "Formations.mod\n");

            var folder = Directory.CreateDirectory(Path.Combine(Root, "mods", "Formations")).FullName;
            File.WriteAllText(Path.Combine(folder, "Formations.mod"), "");
            const string manifest =
                """{ "id": "formations", "version": "0.8.3", "apiVersion": 2, "assemblies": ["Formations.dll"], "entry": "Formations.Mod" }""";
            File.WriteAllText(Path.Combine(folder, ModList.CodeManifestFile), manifest);
            Mod = new ModInfo("Formations", Path.Combine(folder, "Formations.mod"), ModSource.Local);
        }

        /// <summary>
        /// Deletes the install.
        /// </summary>
        public void Dispose() => Directory.Delete(Root, recursive: true);
    }

    /// <summary>
    /// The Formations code mod is known as built in by its id, so the game does not run it: run beside the engine it took every right drag first
    /// and laid the squads in shapes of its own, a wedge picked on the Squads tab coming out as a line.
    /// </summary>
    [Fact]
    public void FormationsModIsNotRun()
    {
        using var install = new InstallWithFormations();

        Assert.Same(CoveredMods.Formations, CoveredMods.BuiltInOf(install.Mod));
        Assert.True(BuiltInMods.IsCovered(install.Mod));

        List<ModInfo> enabled = [install.Mod];
        List<ModInfo> disabled = [];
        BuiltInMods.SkipCovered(enabled, disabled);
        Assert.Empty(enabled);
        Assert.Equal([install.Mod], disabled);
    }

    /// <summary>
    /// A player who had the mod enabled gets the engine's formations instead: Formation drag and Advanced squad formations are turned on once, with
    /// a notice, and not again after the player turns them off.
    /// </summary>
    [Fact]
    public void FormationsModTurnsOnTheEnginesFormationsOnce()
    {
        using var install = new InstallWithFormations();
        var config = UserConfig.Load(Path.Combine(install.Root, "config.json"));

        var notices = BuiltInMods.Adopt(config, GameInstall.Open(install.Root));

        Assert.Single(notices);
        Assert.True(config.FormationDrag);
        Assert.True(config.SquadFormations);

        (config.FormationDrag, config.SquadFormations) = (false, false);
        Assert.Empty(BuiltInMods.Adopt(config, GameInstall.Open(install.Root)));
        Assert.False(config.FormationDrag);
        Assert.False(config.SquadFormations);
    }
}
