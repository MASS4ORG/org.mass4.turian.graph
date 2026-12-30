namespace Turian.Editor.Graph;

/// <summary>
/// One graph asset open as a workspace tab. It owns the graph's view and its saved state, and a graph that could not be
/// loaded losslessly opens with an error and no view, so that saving can never overwrite it.
/// </summary>
public sealed partial class GraphWorkspaceDocument : IWorkspaceDocument
{
    readonly GraphEditorHost host;
    IReadOnlyList<string> saveErrors = [];
    readonly IDocumentHistory history;
    readonly string path;
    GraphAsset asset;
    DateTime diskWriteTime;
    bool disposed;

    /// <summary>Opens a graph asset for the workspace.</summary>
    /// <param name="context">The source, its asset id, read-only flag and undo history.</param>
    /// <param name="host">The engine services the document works with.</param>
    /// <exception cref="IOException">The file cannot be read or is not a graph asset.</exception>
    public GraphWorkspaceDocument(DocumentOpenContext context, GraphEditorHost host)
    {
        ArgumentNullException.ThrowIfNull(context);
        this.host = host ?? throw new ArgumentNullException(nameof(host));
        path = context.SourcePath;
        Id = context.DocumentId;
        IsReadOnly = context.IsReadOnly;
        history = context.History;
        asset = ReadAsset();
        Open(asset.Document);
    }

    /// <inheritdoc />
    public string Id { get; }

    /// <inheritdoc />
    public string Kind => GraphDocumentKind.KindId;

    /// <inheritdoc />
    public string Title => Path.GetFileNameWithoutExtension(path);

    /// <inheritdoc />
    public string? SourcePath => path;

    /// <summary>Whether the view has edits the file does not have yet.</summary>
    public bool IsDirty => batchOpen || !SameContent(snapshot, savedJson);

    // Undo can re-serialize the same graph with its keys in another order, which is not an edit; compare the parsed content.
    static bool SameContent(string a, string b) =>
        a == b || (a.Length > 0 && b.Length > 0 && JsonNode.DeepEquals(JsonNode.Parse(a), JsonNode.Parse(b)));

    /// <inheritdoc />
    public bool IsReadOnly { get; }

    /// <summary>Why the file changed or disappeared while the document is open; saving then needs an overwrite.</summary>
    public string? Conflict => !File.Exists(path) ? "The graph file was deleted on disk."
        : File.GetLastWriteTimeUtc(path) != diskWriteTime ? "The graph file changed on disk." : null;

    /// <summary>Why the document could not be opened, or null when its view is available.</summary>
    public string? OpenError { get; private set; }

    /// <summary>The editable view of the graph; null while <see cref="OpenError"/> is set.</summary>
    public GraphDocumentView? View { get; private set; }

    /// <summary>
    /// The asset behind the view. A domain editor adds to its dependencies together with a graph edit, which the next
    /// save writes.
    /// </summary>
    public GraphAsset Asset => asset;

    /// <summary>Whether the tab closed, which releases the view.</summary>
    public bool IsDisposed => disposed;

    /// <inheritdoc />
    public event Action? Changed;

    /// <summary>What the save hooks reported on the last save: derived files that could not be written.</summary>
    public IReadOnlyList<string> SaveErrors => saveErrors;

    /// <inheritdoc />
    public DocumentSaveResult Save(bool overwrite = false)
    {
        if (OpenError is { } error)
        {
            return DocumentSaveResult.Failed(error);
        }

        if (IsReadOnly)
        {
            return DocumentSaveResult.Failed("This document is read-only.");
        }

        if (!overwrite && Conflict is { } conflict)
        {
            return DocumentSaveResult.Failed(conflict);
        }

        CommitEdits();
        saveErrors = View is { } view ? GraphEditorHost.RunBeforeSave(asset, view.Editor.Document) : [];
        try
        {
            asset.Document = JsonNode.Parse(snapshot)!.AsObject();
            Serializer.Save<DataAsset>(path, asset);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return DocumentSaveResult.Failed(exception.Message);
        }

        savedJson = snapshot;
        diskWriteTime = File.GetLastWriteTimeUtc(path);
        saveErrors = [.. saveErrors, .. host.RunSaveHooks(path, asset)];
        Changed?.Invoke();
        return DocumentSaveResult.Saved;
    }

    /// <inheritdoc />
    public void Reload()
    {
        CommitEdits();
        asset = ReadAsset();
        Open(asset.Document);
        history.Clear();
        Changed?.Invoke();
    }

    /// <summary>Reverts the latest recorded step.</summary>
    public void Undo()
    {
        CommitEdits();
        history.Undo();
    }

    /// <summary>Reapplies the latest undone step.</summary>
    public void Redo()
    {
        CommitEdits();
        history.Redo();
    }

    /// <inheritdoc />
    public void Dispose()
    {
        if (disposed)
        {
            return;
        }

        CommitEdits();
        disposed = true;
        Attach(null);
    }

    GraphAsset ReadAsset() =>
        DataAsset.LoadContent(path, host.Database) as GraphAsset
        ?? throw new IOException($"{path} is not a graph asset.");

    // Shows a document's content as the saved state; a document that does not load losslessly has no view.
    void Open(JsonObject? document)
    {
        batchOpen = false;
        OpenError = null;
        var registry = host.Types.Registry;
        GraphDocumentView? opened;
        if (document is null)
        {
            opened = new GraphDocumentView(new GraphEditor(new GraphDocument(registry, asset.GraphId)));
        }
        else
        {
            var json = document.DeepClone().AsObject();
            json["assetId"] = asset.GraphId.ToString();
            var loaded = GraphDocumentView.Load(json.ToJsonString(), registry);
            opened = loaded.View;
            if (opened is null)
            {
                var errors = loaded.Diagnostics.Where(static d => d.Severity == DiagnosticSeverity.Error)
                    .Select(static d => d.Message).ToList();
                OpenError = errors.Count > 0 ? string.Join("; ", errors) : "The graph could not be loaded.";
            }
        }

        Attach(opened);
        snapshot = savedJson = opened?.Serialize() ?? "";
        diskWriteTime = File.GetLastWriteTimeUtc(path);
    }
}
