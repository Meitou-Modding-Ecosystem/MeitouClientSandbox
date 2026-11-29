using System.Numerics;
using Meitou.Data.Gameplay.Ai;
using Meitou.Data.World;
using Meitou.Simulation;
using Meitou.Simulation.Ai;
using Meitou.Simulation.Movement;
using Meitou.Simulation.Player;
using SimWorld = Meitou.Simulation.World;

namespace Meitou.Tests.Modding;

/// <summary>
/// The HUD's Goal line for a character on a code mod's job (docs/modding.md "Mod jobs"): the name the mod registered with <c>AddJobType</c>, where
/// it read "Aimless" (the job's Idle task) before.
/// </summary>
public class ModJobGoalLineTests
{
    /// <summary>
    /// The mod's job type.
    /// </summary>
    const TaskType Training = (TaskType)4523;

    /// <summary>
    /// The registered mod jobs: <see cref="Training"/> as "Training animals".
    /// </summary>
    static readonly Dictionary<TaskType, string> Jobs = new() { [Training] = "Training animals" };

    /// <summary>
    /// A character running <paramref name="type"/> from <paramref name="source"/> on an Idle task.
    /// </summary>
    static CharacterCold Running(TaskType type, TaskSource source) =>
        new() { Running = new RunningTask(CharacterTask.Idle, type, source, 0, CharacterId.None, null, 0) };

    /// <summary>
    /// A character on a mod job's task gets the job's registered name. Catches the Goal line reading "Aimless" while the mod works the character.
    /// </summary>
    [Fact]
    public void A_running_mod_job_names_the_goal()
    {
        var cold = Running(Training, TaskSource.Job);

        Assert.Equal("Training animals", AiSystem.ActivityText(new CharacterHot(), cold, 0, Jobs));
    }

    /// <summary>
    /// The game's own jobs, a mod type run from elsewhere than the job list, an unregistered type and a world without mods keep the old line.
    /// Catches the hook renaming the game's jobs or naming a task that is no mod job.
    /// </summary>
    [Fact]
    public void Anything_but_a_registered_running_mod_job_keeps_the_old_goal()
    {
        var hot = new CharacterHot();

        Assert.Null(AiSystem.ActivityText(hot, Running(TaskType.OperateMachinery, TaskSource.Job), 0, Jobs));
        Assert.Null(AiSystem.ActivityText(hot, Running(Training, TaskSource.Order), 0, Jobs));
        Assert.Null(AiSystem.ActivityText(hot, Running((TaskType)4524, TaskSource.Job), 0, Jobs));
        Assert.Null(AiSystem.ActivityText(hot, Running(Training, TaskSource.Job), 0, null));
        Assert.Null(AiSystem.ActivityText(hot, new CharacterCold(), 0, Jobs));
    }

    /// <summary>
    /// The world publishes the mod job's name for a player's character on it, from the extensions the player system was given. Catches the
    /// snapshot never reaching the hook, so the HUD keeps "Aimless".
    /// </summary>
    [Fact]
    public void The_snapshot_carries_the_mod_jobs_name()
    {
        var extensions = new SimulationExtensions();
        extensions.JobTypes[Training] = "Training animals";
        var ground = new OpenGroundWalkability((_, _) => WorldWater.Height + 100);
        using var world = new SimWorld(new WorldSettings { Seed = 3 }, ground, [new PlayerSystem { Extensions = extensions }]);
        world.Player.Faction = 1;
        var cold = Running(Training, TaskSource.Job);
        (cold.Faction, cold.IsPlayer, cold.Name) = (1, true, "Beetle");
        var id = world.Characters.Spawn(new CharacterHot { Position = new Vector3(100, 0, 100) }, cold, 0);

        world.RunTicks(3);

        Assert.Equal("Training animals", world.Snapshot.Characters.Single(c => c.Id == id).Activity);
    }
}
