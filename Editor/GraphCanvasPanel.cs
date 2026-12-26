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
                Message(gui, error);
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
                Message(gui, "This graph is read-only.");
            }

            if (view.Diagnostics.Count > 0)
            {
                Message(gui, string.Join("; ", view.Diagnostics.Select(static d => $"{d.Id}: {d.Message}")));
            }

            if (document.SaveErrors.Count > 0)
            {
                Message(gui, "Not built: " + string.Join("; ", document.SaveErrors));
            }

            using var host = gui.Node().Expand().Enter();
            view.Canvas.ProcessInput(gui);
            view.Draw(gui, CanvasId);
        }
    }

    static void Message(Gui gui, string text) =>
        gui.DrawText(text, ThemeTokens.Current.Text(12), ThemeTokens.Current.Ink, centerInRect: false);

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

        if (gui.Button("Frame all", id: "graph/frame-all") && document.View is { } view)
        {
            FrameAll(view.Canvas);
        }
    }

    // Frames the content, but never zooms in past 100% and never out to where node labels stop showing.
    static void FrameAll(GraphCanvas canvas)
    {
        canvas.FitAll();
        var camera = canvas.Camera;
        var zoom = Math.Clamp(camera.Zoom, canvas.CompactZoom, 1);
        if (zoom == camera.Zoom)
        {
            return;
        }

        // FitAll centred the content, so the centre of the visible area stays the same at the new zoom.
        var visible = canvas.VisibleBounds;
        var center = visible.Center;
        var width = visible.Width * camera.Zoom / zoom;
        var height = visible.Height * camera.Zoom / zoom;
        camera.SetView(new(center.X - width / 2, center.Y - height / 2), zoom);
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
