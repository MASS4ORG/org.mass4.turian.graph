using System.Text.Json;

namespace Turian.Editor.Graph;

/// <summary>The graph assets of the open project.</summary>
public static class ProjectGraphs
{
    /// <summary>Reads every graph asset; one that cannot be read is left out.</summary>
    /// <param name="database">The project's assets.</param>
    public static IReadOnlyList<GraphAsset> All(AssetDatabase database)
    {
        ArgumentNullException.ThrowIfNull(database);
        var type = TypeRegistry.GetIdOrThrow(typeof(GraphAsset));
        return
        [
            .. database.GetAssetsSnapshot()
                .Where(record => record.DataAssetPayloadTypeId == type)
                .Select(record => Read(Path.Combine(record.ProjectRootPath, record.SourceRelativePath), database))
                .OfType<GraphAsset>(),
        ];
    }

    static GraphAsset? Read(string path, AssetDatabase database)
    {
        try
        {
            return File.Exists(path) ? DataAsset.LoadContent(path, database) as GraphAsset : null;
        }
        catch (Exception exception) when (exception is IOException or JsonException)
        {
            // Another program may be halfway through writing the file.
            return null;
        }
    }
}
