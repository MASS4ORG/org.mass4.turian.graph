namespace Turian.Engine.Graph;

/// <summary>
/// A node graph stored as a DataAsset. The asset id is the graph's identity, so the engine, the asset database and
/// MASS4.Graph refer to one graph by one identity.
/// </summary>
[TypeId("7ebc31a1-32ea-44c7-ae0b-9f209cb8e3e4")]
[CreateAssetMenu(fileName: "New Graph.dataasset", path: "Graph/Graph")]
public sealed class GraphAsset : DataAsset
{
    /// <summary>
    /// The document in MASS4.Graph JSON, including its default-view layout; null for a new, empty graph. Hidden from the
    /// Inspector: the graph editor is where it is read and written.
    /// </summary>
    [Hide]
    public JsonObject? Document { get; set; }

    /// <summary>
    /// Assets the document refers to by identity, such as signal assets, so the engine loads them with the graph and
    /// <see cref="IGraphDependencyRegistrar"/> services can register them before it loads.
    /// </summary>
    public List<DataAsset> Dependencies { get; set; } = [];

    /// <summary>The graph identity: this asset's id.</summary>
    [JsonIgnore]
    public StableId GraphId => new(Id);

    /// <summary>
    /// Reads the document against <paramref name="registry"/>, preserving content of unavailable types. The stored
    /// asset id is replaced by <see cref="GraphId"/>, so copies made with <see cref="DataAsset.Instantiate{T}"/> load
    /// as their own graph.
    /// </summary>
    public GraphLoadResult Load(GraphTypeRegistry registry)
    {
        ArgumentNullException.ThrowIfNull(registry);
        if (Document is null)
        {
            return new(new GraphDocument(registry, GraphId), []);
        }

        var json = Document.DeepClone().AsObject();
        json["assetId"] = GraphId.ToString();
        return GraphJson.Deserialize(json.ToJsonString(), registry);
    }

    /// <summary>Stores <paramref name="document"/> with its layout and raises <see cref="DataAsset.Changed"/>.</summary>
    /// <exception cref="ArgumentException">The document belongs to another graph.</exception>
    public void Save(GraphDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);
        if (document.AssetId != GraphId)
        {
            throw new ArgumentException($"The document belongs to graph {document.AssetId}, not {GraphId}.",
                nameof(document));
        }

        Document = JsonNode.Parse(GraphJson.Serialize(document))!.AsObject();
        NotifyChanged(nameof(Document));
    }
}
