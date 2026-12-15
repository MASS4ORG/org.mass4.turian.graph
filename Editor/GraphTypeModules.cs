namespace Turian.Editor.Graph;

/// <summary>
/// The graph type modules the running studio adds to the engine's. A brick's editor code adds its module while it is
/// active, because the studio's services are fixed before that code loads.
/// </summary>
// shortcut: static registry, move to a host service if a second module source appears
public static class GraphTypeModules
{
    static readonly List<IGraphTypeModule> modules = [];
    static int version;

    /// <summary>Counts every add and removal, so a holder of composed types knows when to compose them again.</summary>
    internal static int Version => version;

    /// <summary>The modules registered now, as a snapshot that later registrations do not change.</summary>
    internal static IReadOnlyList<IGraphTypeModule> All => [.. modules];

    /// <summary>Adds a module whose types graphs in the studio can use.</summary>
    /// <param name="module">The module.</param>
    /// <returns>The registration; disposing it removes the module.</returns>
    public static IDisposable Add(IGraphTypeModule module)
    {
        ArgumentNullException.ThrowIfNull(module);
        modules.Add(module);
        version++;
        return new Registration(module);
    }

    sealed class Registration(IGraphTypeModule module) : IDisposable
    {
        public void Dispose()
        {
            if (modules.Remove(module))
            {
                version++;
            }
        }
    }
}
