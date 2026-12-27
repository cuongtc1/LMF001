using Godot;
using LumiFeast.Game.Common;
using LumiFeast.Game.Systems.Debug;
using LumiFeast.Logic.Common;

namespace LumiFeast.Game.Boot;

/// <summary>Entry scene: loads the data, then opens the first stage.</summary>
public partial class Boot : Node
{
    public override void _Ready()
    {
        try
        {
            GameServices.Load();
        }
        catch (GameDataException error)
        {
            GameLog.Error(error);
            GetTree().Quit(1);
            return;
        }

        var data = GameServices.Data;
        GameLog.Info(MessageKeys.DataLoaded, data.Characters.Count, data.Monsters.Count, data.Stages.Count);
        GameLog.Info(MessageKeys.GameBooted);
        var script = AutoplayRunner.RequestedScript();
        GetTree().CallDeferred(SceneTree.MethodName.ChangeSceneToFile, FirstScene(script));
    }

    private static string FirstScene(string? script)
    {
        if (System.Linq.Enumerable.Contains(OS.GetCmdlineUserArgs(), GameConstants.CombatTestArgument) || Starts(script, GameConstants.DuelScriptPrefix))
        {
            return GameConstants.CombatTestScene;
        }

        if (System.Linq.Enumerable.Contains(OS.GetCmdlineUserArgs(), GameConstants.PlaygroundArgument) || Starts(script, GameConstants.PlaygroundScriptPrefix))
        {
            return GameConstants.PlaygroundScene;
        }

        if (System.Linq.Enumerable.Contains(OS.GetCmdlineUserArgs(), GameConstants.FirstRunArgument) || Starts(script, GameConstants.FirstRunScriptPrefix))
        {
            return GameConstants.FirstRunScene;
        }

        return script is null || Starts(script, GameConstants.RunScriptPrefix) ? GameConstants.RunScene : GameConstants.PrototypeScene;
    }

    private static bool Starts(string? script, string prefix) => script is not null && script.StartsWith(prefix, System.StringComparison.Ordinal);
}
