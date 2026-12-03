using Gaya.Sdk;

namespace Turian.Editor.Graph;

/// <summary>
/// The canvas of one graph document with its toolbar and node palette. It looks the document up in the workspace each
/// frame, so a tab opened again under the same id is picked up.
/// </summary>
/// <param name="workspace">The open tabs.</param>
/// <param name="documentId">The id of the panel's document.</param>
public sealed class GraphCanvasPanel(AssetWorkspace workspace, string documentId) : IPanel
{
    /// <summary>The panel's id in the dock layout.</summary>
    public const string PanelId = "turian.graph.canvas";

    const string CanvasId = "graph-canvas";

    bool paletteOpen;

    /// <inheritdoc />
    public void Render(Gui gui)
    {
        ArgumentNullException.ThrowIfNull(gui);

        // Edits made in the last frame become one history step before this frame builds the canvas.
        var document = workspace.Find(documentId)?.Document as GraphWorkspaceDocument;
        if (gui.Pass == Pass.Pass1Build)
        {
            document?.CommitEdits();
        }

        if (document is null || document.IsDisposed)
        {
            return;
        }

        using (gui.Node().Expand().Direction(Axis.Vertical).Gap(6).Padding(6).Enter())
        {
            if (document.OpenError is { } error)
            {
                gui.DrawText(error);
                return;
            }

            if (document.View is not { } view)
            {
                return;
            }

            Toolbar(gui, document);
            if (paletteOpen)
            {
                Palette(gui, view);
            }

            if (document.IsReadOnly)
            {
                gui.DrawText("This graph is read-only.");
            }

            if (view.Diagnostics.Count > 0)
            {
                gui.DrawText(string.Join("; ", view.Diagnostics.Select(static d => $"{d.Id}: {d.Message}")));
            }

            using var host = gui.Node().Expand().Enter();
            view.Canvas.ProcessInput(gui);
            view.Draw(gui, CanvasId);
        }
    }

    void Toolbar(Gui gui, GraphWorkspaceDocument document)
    {
        using var row = gui.Node().ExpandWidth().Direction(Axis.Horizontal).Gap(8).Enter();
        if (gui.Button("Add node", id: "graph/add-node"))
        {
            paletteOpen = !paletteOpen;
        }

        if (gui.Button("Undo", id: "graph/undo"))
        {
            document.Undo();
        }

        if (gui.Button("Redo", id: "graph/redo"))
        {
            document.Redo();
        }

        if (gui.Button("Frame all", id: "graph/frame-all"))
        {
            document.View?.Canvas.FitAll();
        }
    }

    // Adds the chosen node at the canvas origin; the author moves it from there.
    void Palette(Gui gui, GraphDocumentView view)
    {
        using var row = gui.Node().ExpandWidth().Direction(Axis.Horizontal).Gap(6).Enter();
        foreach (var type in view.Palette())
        {
            if (gui.Button(type.DisplayName, id: $"graph/palette/{type.Id}"))
            {
                view.AddNode(type, view.Canvas.Camera.Origin);
            }
        }
    }
}
