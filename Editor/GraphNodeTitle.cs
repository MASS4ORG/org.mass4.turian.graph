using MASS4.Graph.Dataflow;

namespace Turian.Editor.Graph;

/// <summary>The title a graph node shows: a property node names its property, an output node names its output, and every other node its type.</summary>
public static class GraphNodeTitle
{
    /// <summary>The title of a node that the document can resolve.</summary>
    /// <param name="document">The graph the node belongs to.</param>
    /// <param name="node">The node to title.</param>
    public static string Describe(GraphDocument document, GraphNode node)
    {
        if (node.Payload is VariableReference reference && document.TryGetVariable(reference.Variable, out var variable))
        {
            // A property reads under its own name, as in Unity's shader graph; an output keeps its marker.
            return node.TypeId == DataflowNodes.Output.Id ? "Output · " + variable.Name : variable.Name;
        }

        if (GraphVariableEdits.Describe(node.Payload) is { } text)
        {
            return text;
        }
        return document.Registry.NodeTypes.TryResolve(node.TypeId, out var type) ? type.DisplayName : "Unknown";
    }
}
