namespace Turian.Editor.Graph;

/// <summary>The workspace kind that opens graph assets as documents of the graph canvas.</summary>
/// <param name="host">The engine services its documents work with.</param>
public sealed class GraphDocumentKind(GraphEditorHost host) : IWorkspaceDocumentKind
{
    /// <summary>The id of the kind, which the dock layout and the document panels share.</summary>
    public const string KindId = "turian.graph";

    /// <summary>What the kind is called in menus.</summary>
    public const string KindTitle = "Graph";

    // The payload type of graph assets, as GraphAsset declares it.
    const string GraphTypeId = "7ebc31a1-32ea-44c7-ae0b-9f209cb8e3e4";

    /// <inheritdoc />
    public string Id => KindId;

    /// <inheritdoc />
    public string Title => KindTitle;

    /// <inheritdoc />
    public bool CanOpen(string sourcePath)
    {
        if (!string.Equals(Path.GetExtension(sourcePath), ".dataasset", StringComparison.OrdinalIgnoreCase)
            || !File.Exists(sourcePath))
        {
            return false;
        }

        // Asked before every open, so only the head of the file is read: the payload type comes first.
        using var reader = new StreamReader(sourcePath);
        var head = new char[1024];
        var read = reader.Read(head, 0, head.Length);
        return new string(head, 0, read).Contains(GraphTypeId, StringComparison.OrdinalIgnoreCase);
    }

    /// <inheritdoc />
    public IWorkspaceDocument Open(DocumentOpenContext context) => new GraphWorkspaceDocument(context, host);
}
