namespace Turian.Editor.Graph;

/// <summary>
/// Adds presentation to a graph view: node bodies, previews and other settings a domain needs. The view is decorated
/// each time it is opened or restored.
/// </summary>
public interface IGraphViewDecorator
{
    /// <summary>Configures a view whose document is a graph of this decorator's domain.</summary>
    /// <param name="view">The view to configure.</param>
    /// <param name="types">The graph types the view's document resolves against.</param>
    void Decorate(GraphDocumentView view, GraphTypes types);
}

/// <summary>
/// The view decorators of the running studio. A brick's editor code adds its decorator while it is active, because the
/// studio's services are fixed before that code loads.
/// </summary>
// shortcut: static registry, move to a host service if a second decorator kind appears
public static class GraphViewDecorators
{
    static readonly List<IGraphViewDecorator> decorators = [];

    /// <summary>The decorators registered now, as a snapshot that later registrations do not change.</summary>
    internal static IReadOnlyList<IGraphViewDecorator> All => [.. decorators];

    /// <summary>Adds a decorator that configures every graph view opened after it.</summary>
    /// <param name="decorator">The decorator.</param>
    /// <returns>The registration; disposing it removes the decorator.</returns>
    public static IDisposable Add(IGraphViewDecorator decorator)
    {
        ArgumentNullException.ThrowIfNull(decorator);
        decorators.Add(decorator);
        return new Registration(decorator);
    }

    sealed class Registration(IGraphViewDecorator decorator) : IDisposable
    {
        public void Dispose() => decorators.Remove(decorator);
    }
}
