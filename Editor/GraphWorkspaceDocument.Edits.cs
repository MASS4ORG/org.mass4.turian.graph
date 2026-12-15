namespace Turian.Editor.Graph;

// Edits: every change to the graph view is recorded as one whole-document step, coalesced per frame, so that the
// studio's Undo and Redo reach it without tracking each command.
public sealed partial class GraphWorkspaceDocument
{
    const string EditLabel = "Edit graph";

    bool batchOpen;
    bool restoring;
    string snapshot = "";
    string savedJson = "";
    string batchStart = "";

    /// <summary>Records the changes made since the last call as one history step; the panel calls it every frame.</summary>
    public void CommitEdits()
    {
        if (!batchOpen || View is null)
        {
            return;
        }

        batchOpen = false;
        var before = batchStart;
        var after = snapshot = View.Serialize();
        if (before != after)
        {
            history.Record(EditLabel, () => Restore(before), () => Restore(after));
        }
    }

    // Replaces the view with a stored state, keeping the camera so the canvas does not jump.
    void Restore(string json)
    {
        restoring = true;
        try
        {
            var camera = View?.Canvas.Camera;
            if (GraphDocumentView.Load(json, host.Types.Registry).View is { } restored)
            {
                if (camera is not null)
                {
                    restored.Canvas.Camera.SetView(camera.Origin, camera.Zoom);
                }

                Attach(restored);
            }
        }
        finally
        {
            restoring = false;
        }

        snapshot = json;
        batchOpen = false;
        Changed?.Invoke();
    }

    void Attach(GraphDocumentView? next)
    {
        if (View is { } old)
        {
            old.Editor.Document.Changed -= OnGraphChanged;
        }

        View = next;
        if (next is not null)
        {
            next.NodeTitle = node => GraphNodeTitle.Describe(next.Editor.Document, node);
            next.Canvas.ShowMinimap = true;
            foreach (var decorator in GraphViewDecorators.All)
            {
                decorator.Decorate(next, host.Types);
            }

            next.Editor.Document.Changed += OnGraphChanged;
        }
    }

    void OnGraphChanged(GraphDocument document, IReadOnlyList<GraphChange> changes)
    {
        if (restoring)
        {
            return;
        }

        if (!batchOpen)
        {
            batchOpen = true;
            batchStart = snapshot;
        }

        Changed?.Invoke();
    }
}
