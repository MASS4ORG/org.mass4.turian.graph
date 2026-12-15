using Autoformers;

namespace Turian.Editor.Graph;

/// <summary>
/// The Inspector's view of a graph asset: an Open in Graph Editor button under its name. The graph's document is hidden
/// from the asset's fields, so a graph is edited in its editor and not as JSON in the Inspector.
/// </summary>
/// <param name="assets">Opens a file in its studio document, here the graph's editor tab.</param>
public sealed class GraphAssetInspector(AssetOpenService assets) : IInspectorSource
{
    /// <inheritdoc />
    public Type SelectionType => typeof(AssetInspection);

    /// <inheritdoc />
    public InspectorSchema? Describe(object selection) =>
        selection is AssetInspection { Target: GraphAsset } inspection
            ? new InspectorSchema(inspection.Title, [],
                [new Button("Open in Graph Editor", () => assets.Open(inspection.AbsolutePath, inspection.Metadata))])
            : null;
}
