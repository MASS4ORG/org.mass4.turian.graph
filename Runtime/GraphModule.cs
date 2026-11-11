namespace Turian.Engine.Graph;

/// <summary>
/// Registers the session's <see cref="GraphTypes"/>, composed from every graph type module and dependency registrar
/// service.
/// </summary>
public sealed class GraphModule : IEngineServiceModule
{
    /// <inheritdoc />
    public void ConfigureServices(IServiceCollection services) =>
        services.AddSingleton(static sp => new GraphTypes(
            sp.GetServices<IGraphTypeModule>(), sp.GetServices<IGraphDependencyRegistrar>()));
}
