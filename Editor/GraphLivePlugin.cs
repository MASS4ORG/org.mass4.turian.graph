using Microsoft.Extensions.DependencyInjection;

namespace Turian.Editor.Graph;

/// <summary>
/// Contributes the graph editor to the running studio while the brick's editor code is loaded: the <c>.dataasset</c>
/// document kind of graphs with their canvas and properties panels.
/// </summary>
public sealed class GraphLivePlugin : ILivePlugin
{
    /// <inheritdoc />
    public IDisposable Activate(LivePluginContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        var host = GraphEditorHost.From(context.Services);
        var workspace = context.Services.GetRequiredService<AssetWorkspace>();
        var withdrawals = new Withdrawals();
        try
        {
            string[] kinds = [GraphDocumentKind.KindId];
            context.DocumentKinds.Register(new DocumentKind(GraphDocumentKind.KindId, GraphDocumentKind.KindTitle));
            withdrawals.Add(() => context.DocumentKinds.Remove(GraphDocumentKind.KindId));
            context.Panels.Register(PanelDescriptor.ForDocuments(GraphCanvasPanel.PanelId, "Graph",
                PanelPlacement.Center, kinds, (_, document) => new GraphCanvasPanel(workspace, document.Id)));
            withdrawals.Add(() => context.Panels.Remove(GraphCanvasPanel.PanelId));
            context.Panels.Register(PanelDescriptor.ForDocuments(GraphPropertiesPanel.PanelId, "Graph Properties",
                PanelPlacement.Right, kinds,
                (_, document) => new GraphPropertiesPanel(workspace, document.Id, host.Database)));
            withdrawals.Add(() => context.Panels.Remove(GraphPropertiesPanel.PanelId));
            withdrawals.Add(context.Services.GetRequiredService<WorkspaceDocumentKindRegistry>()
                .Add(new GraphDocumentKind(host)).Dispose);
            withdrawals.Add(context.Services.GetRequiredService<InspectorSourceCatalog>()
                .Add(new GraphAssetInspector(context.Services.GetRequiredService<AssetOpenService>())).Dispose);
        }
        catch
        {
            withdrawals.Dispose();
            throw;
        }

        return withdrawals;
    }

    // Withdraws the newest contribution first.
    sealed class Withdrawals : IDisposable
    {
        readonly Stack<Action> actions = new();

        public void Add(Action withdraw) => actions.Push(withdraw);

        public void Dispose()
        {
            while (actions.TryPop(out var withdraw))
            {
                withdraw();
            }
        }
    }
}
