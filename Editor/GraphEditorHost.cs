using Microsoft.Extensions.DependencyInjection;

namespace Turian.Editor.Graph;

/// <summary>
/// The engine services graph documents work with. The types are composed from the studio's services and from
/// <see cref="GraphTypeModules"/>, and composed again after a module is added or removed.
/// </summary>
public sealed class GraphEditorHost
{
    readonly IServiceProvider services;
    GraphTypes? types;
    int typesVersion = -1;

    GraphEditorHost(IServiceProvider services, AssetDatabase? database)
    {
        this.services = services;
        Database = database;
    }

    /// <summary>Resolves the graph assets a document refers to; plain files when null.</summary>
    public AssetDatabase? Database { get; }

    /// <summary>
    /// The session's graph types, which resolve every node a graph uses. The built-in nodes are always present; nodes
    /// that only other bricks provide show as unavailable until those bricks are active.
    /// </summary>
    public GraphTypes Types
    {
        get
        {
            if (types is null || typesVersion != GraphTypeModules.Version)
            {
                typesVersion = GraphTypeModules.Version;
                types = new GraphTypes([.. services.GetServices<IGraphTypeModule>(), .. GraphTypeModules.All],
                    services.GetServices<IGraphDependencyRegistrar>());
            }

            return types;
        }
    }

    /// <summary>The host over the running studio's services.</summary>
    /// <param name="services">The studio's service provider.</param>
    public static GraphEditorHost From(IServiceProvider services)
    {
        ArgumentNullException.ThrowIfNull(services);
        return new GraphEditorHost(services, services.GetService<AssetDatabase>());
    }

    /// <summary>Lets every <see cref="IGraphSaveHook"/> complete an asset and returns the failures.</summary>
    public static IReadOnlyList<string> RunBeforeSave(GraphAsset asset, GraphDocument document) =>
        Run(hook =>
        {
            hook.BeforeSave(asset, document);
            return null;
        });

    /// <summary>Runs every <see cref="IGraphSaveHook"/> for a saved graph and returns the failures.</summary>
    public IReadOnlyList<string> RunSaveHooks(string path, GraphAsset asset) =>
        Run(hook => hook.AfterSave(path, asset));

    static List<string> Run(Func<IGraphSaveHook, string?> run)
    {
        var errors = new List<string>();
        foreach (var hook in GraphSaveHooks.All)
        {
            try
            {
                if (run(hook) is { } error)
                {
                    errors.Add(error);
                }
            }
            catch (Exception exception)
            {
                errors.Add(exception.Message);
            }
        }

        return errors;
    }
}
