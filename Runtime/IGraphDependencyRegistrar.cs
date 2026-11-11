namespace Turian.Engine.Graph;

/// <summary>
/// Registers what a graph asset's <see cref="GraphAsset.Dependencies"/> contribute to the session's types, such as
/// signal assets, before the graph loads. Graph bricks add implementations as services.
/// </summary>
public interface IGraphDependencyRegistrar
{
    /// <summary>
    /// Registers <paramref name="dependency"/> when it is of a kind this registrar handles; registering the same
    /// dependency again does nothing.
    /// </summary>
    void Register(DataAsset dependency, GraphTypeRegistry registry);
}
