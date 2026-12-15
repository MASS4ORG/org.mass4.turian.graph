namespace Turian.Engine.Graph;

/// <summary>
/// Rewrites a graph document into the form the interpreter compiles. A module whose node types the interpreter does not
/// evaluate implements it, so the authored document and the compiled one may differ.
/// </summary>
public interface IGraphLowering
{
    /// <summary>Returns the document to compile; the same instance when there is nothing to lower.</summary>
    /// <param name="document">The authored document, which the lowering must not change.</param>
    GraphDocument Lower(GraphDocument document);
}
