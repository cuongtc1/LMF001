using System.Linq;
using Godot;

namespace LumiFeast.Game.Common;

/// <summary>Pictures of scripted games, saved to user:// or to the folder given with --shots=.</summary>
public static class Screenshots
{
    private const string FolderArgument = "--shots=";

    private static readonly string Folder =
        OS.GetCmdlineUserArgs().FirstOrDefault(arg => arg.StartsWith(FolderArgument, System.StringComparison.Ordinal))?[FolderArgument.Length..] ?? "user://";

    /// <summary>The picture of this very tick: it is drawn after the physics step.</summary>
    public static async void Take(Node node, string name)
    {
        await node.ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        node.GetViewport().GetTexture().GetImage().SavePng(Folder.PathJoin($"{name}.png"));
    }
}
