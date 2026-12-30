namespace Turian.Editor.Graph;

/// <summary>
/// Runs around the save of a graph asset, so a brick can derive a file from it, such as a baked material. A failure
/// does not undo the save: the graph shows it until the next save.
/// </summary>
public interface IGraphSaveHook
{
    /// <summary>Completes the asset before it is written, such as with assets its new content depends on.</summary>
    /// <param name="asset">The graph asset about to be saved; its document is still the one last saved.</param>
    /// <param name="document">The graph as edited.</param>
    void BeforeSave(GraphAsset asset, GraphDocument document)
    {
    }

    /// <summary>Does the hook's work for a saved graph.</summary>
    /// <param name="path">The graph asset's file, as written.</param>
    /// <param name="asset">The graph asset as saved.</param>
    /// <returns>Why the work failed, in one sentence, or null on success.</returns>
    string? AfterSave(string path, GraphAsset asset);
}

/// <summary>
/// The save hooks of the running studio. A brick's editor code adds its hooks while it is active, because the studio's
/// services are fixed before that code loads.
/// </summary>
// shortcut: static registry, move to a host service if a second hook kind appears
public static class GraphSaveHooks
{
    static readonly List<IGraphSaveHook> hooks = [];

    /// <summary>The hooks registered now, as a snapshot that later registrations do not change.</summary>
    internal static IReadOnlyList<IGraphSaveHook> All => [.. hooks];

    /// <summary>Adds a hook that runs after every graph save.</summary>
    /// <param name="hook">The hook.</param>
    /// <returns>The registration; disposing it removes the hook.</returns>
    public static IDisposable Add(IGraphSaveHook hook)
    {
        ArgumentNullException.ThrowIfNull(hook);
        hooks.Add(hook);
        return new Registration(hook);
    }

    sealed class Registration(IGraphSaveHook hook) : IDisposable
    {
        public void Dispose() => hooks.Remove(hook);
    }
}
