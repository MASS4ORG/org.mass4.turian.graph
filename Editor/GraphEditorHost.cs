using Microsoft.Extensions.DependencyInjection;

namespace Turian.Editor.Graph;

/// <summary>
/// The engine services graph documents work with. The types fall back to the built-in nodes when the graph service is
/// not registered, so a graph still opens; nodes that only other bricks provide then show as unavailable.
/// </summary>
public sealed record GraphEditorHost
{
    /// <summary>The session's graph types, which resolve every node a graph uses.</summary>
    public required GraphTypes Types { get; init; }

    /// <summary>Resolves the graph assets a document refers to; plain files when null.</summary>
    public AssetDatabase? Database { get; init; }

    /// <summary>The host over the running studio's services.</summary>
    /// <param name="services">The studio's service provider.</param>
    public static GraphEditorHost From(IServiceProvider services)
    {
        ArgumentNullException.ThrowIfNull(services);
        return new GraphEditorHost
        {
            Types = services.GetService<GraphTypes>() ?? new GraphTypes([]),
            Database = services.GetService<AssetDatabase>(),
        };
    }
}
