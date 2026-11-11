namespace Turian.Graph.Tests;

/// <summary>Graph documents stored as DataAssets, identified by the asset id.</summary>
public sealed class GraphAssetTests
{
    static GraphTypes Types() => new([new TimerModule()]);

    /// <summary>A new asset loads as an empty graph with the asset's identity.</summary>
    [Fact]
    public void Load_WithoutDocument_ReturnsAnEmptyGraphOfTheAsset()
    {
        var asset = new GraphAsset();

        var loaded = asset.Load(Types().Registry);

        Assert.Empty(loaded.Diagnostics);
        Assert.Empty(loaded.Document!.Nodes);
        Assert.Equal(new StableId(asset.Id), loaded.Document.AssetId);
    }

    /// <summary>Saving and loading keeps the topology and identities.</summary>
    [Fact]
    public void SaveAndLoad_RoundTripTheDocument()
    {
        var types = Types();
        var (asset, ids) = TimerGraph.Create(types.Registry);

        var loaded = asset.Load(types.Registry).Document!;

        Assert.Equal(5, loaded.Nodes.Count);
        Assert.NotNull(loaded.GetNode(ids.Counting));
        Assert.Equal(asset.GraphId, loaded.AssetId);
    }

    /// <summary>A copy made with Instantiate is its own graph, even though its stored document names the original.</summary>
    [Fact]
    public void Load_OfACopy_UsesTheCopysIdentity()
    {
        var types = Types();
        var (asset, _) = TimerGraph.Create(types.Registry);
        var copy = DataAsset.Instantiate(asset);

        var loaded = copy.Load(types.Registry).Document!;

        Assert.NotEqual(asset.GraphId, copy.GraphId);
        Assert.Equal(copy.GraphId, loaded.AssetId);
        Assert.Equal(asset.GraphId.ToString(), asset.Document!["assetId"]!.GetValue<string>());
    }

    /// <summary>Saving another graph's document is rejected and leaves the asset unchanged.</summary>
    [Fact]
    public void Save_RejectsAnotherGraphsDocument()
    {
        var types = Types();
        var asset = new GraphAsset();
        var changes = 0;
        asset.Changed += (_, _) => changes++;

        Assert.Throws<ArgumentException>(() => asset.Save(new GraphDocument(types.Registry, StableId.New())));
        asset.Save(new GraphDocument(types.Registry, asset.GraphId));

        Assert.Equal(1, changes);
        Assert.NotNull(asset.Document);
    }

    /// <summary>Content of node types that are not installed survives a load without them.</summary>
    [Fact]
    public void Load_WithoutTheDomain_PreservesUnavailableContent()
    {
        var (asset, ids) = TimerGraph.Create(Types().Registry);
        var bare = new GraphTypeRegistry();
        StateNodes.Register(bare);

        var loaded = asset.Load(bare);

        Assert.NotNull(loaded.Document);
        Assert.NotNull(loaded.Document.GetNode(ids.Counting));
        Assert.NotEmpty(loaded.Diagnostics);
    }
}
