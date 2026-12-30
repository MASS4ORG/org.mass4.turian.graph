namespace Turian.Engine.Graph;

/// <summary>
/// The session's graph types: one registry and one set of dataflow, control, state and behavior semantics composed from
/// every <see cref="IGraphTypeModule"/> registered as a service, and the compiled instances of each graph asset in use.
/// Graph bricks contribute types with <c>services.AddSingleton&lt;IGraphTypeModule, TheirModule&gt;()</c>.
/// </summary>
public sealed class GraphTypes
{
    readonly Dictionary<StableId, (JsonObject? Source, GraphInstances Instances)> compiled = [];
    readonly HashSet<GraphInstances> running = [];
    readonly Dictionary<ElementId, object?> external = [];
    readonly IGraphDependencyRegistrar[] registrars;
    readonly List<IGraphLowering> lowerings = [];

    /// <summary>
    /// Composes the built-in types and <paramref name="modules"/>, binding each module type once. The
    /// <paramref name="registrars"/> register each asset's dependencies before it loads.
    /// </summary>
    /// <exception cref="ArgumentException">Two modules register or bind the same identity.</exception>
    public GraphTypes(IEnumerable<IGraphTypeModule> modules, IEnumerable<IGraphDependencyRegistrar>? registrars = null)
    {
        ArgumentNullException.ThrowIfNull(modules);
        this.registrars = [.. registrars ?? []];
        DataflowNodes.Register(Registry);
        StateNodes.Register(Registry);
        BehaviourNodes.Register(Registry);
        foreach (var module in modules.Prepend(new GraphValues()).DistinctBy(static module => module.GetType()))
        {
            Registry.Add(module);
            (module as IDataflowModule)?.ConfigureDataflow(Dataflow);
            (module as IControlModule)?.ConfigureControl(Control);
            (module as IStateModule)?.ConfigureState(State);
            (module as IBehaviourModule)?.ConfigureBehaviour(Behaviour);
            if (module is IGraphLowering lowering)
            {
                lowerings.Add(lowering);
            }
        }
        Interpreter = new GraphInterpreter(Dataflow, Control, State, Behaviour);
    }

    /// <summary>
    /// Applies every module's lowering, in registration order, to the document the interpreter compiles.
    /// </summary>
    /// <param name="document">The authored document.</param>
    public GraphDocument Lower(GraphDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);
        foreach (var lowering in lowerings)
        {
            document = lowering.Lower(document);
        }

        return document;
    }

    /// <summary>Every node, port, signal and annotation type graphs in this session resolve against.</summary>
    public GraphTypeRegistry Registry { get; } = new();

    /// <summary>Dataflow value types and node behaviors of every module.</summary>
    public DataflowSemantics Dataflow { get; } = new();

    /// <summary>Control node behaviors of every module.</summary>
    public ControlSemantics Control { get; } = new();

    /// <summary>State and transition behaviors of every module.</summary>
    public StateSemantics State { get; } = new();

    /// <summary>Behavior-tree leaves, guards and scores of every module.</summary>
    public BehaviourSemantics Behaviour { get; } = new();

    /// <summary>The backend graphs compile with.</summary>
    public GraphInterpreter Interpreter { get; }

    /// <summary>
    /// Registers what an asset's dependencies contribute, and what the dependencies of the graphs among them do, those
    /// first.
    /// </summary>
    public void RegisterDependencies(GraphAsset asset)
    {
        ArgumentNullException.ThrowIfNull(asset);
        RegisterDependencies(asset, [asset.Id]);
    }

    void RegisterDependencies(GraphAsset asset, HashSet<Guid> visited)
    {
        foreach (var dependency in asset.Dependencies.OfType<DataAsset>())
        {
            if (dependency is GraphAsset graph && visited.Add(graph.Id))
            {
                RegisterDependencies(graph, visited);
            }
            foreach (var registrar in registrars)
            {
                registrar.Register(dependency, Registry);
            }
        }
    }

    /// <summary>
    /// Sets an external variable, such as "raid active", in every instance of every graph that declares it, also in
    /// those that start later.
    /// </summary>
    /// <param name="variable">The identity of the variable, which the graphs share.</param>
    /// <param name="value">A value of the variable's type; graphs that declare another type keep their own.</param>
    public void SetExternal(ElementId variable, object? value)
    {
        external[variable] = value;
        foreach (var instances in running)
        {
            instances.SetExternal(variable, value);
        }
    }

    /// <summary>
    /// Returns the compiled instances of <paramref name="asset"/>, loading and compiling it on first use and after its
    /// document changed; instances that run keep the document they started with. Every caller for the same graph shares
    /// one instance buffer. Null when loading or compiling reported errors.
    /// </summary>
    public GraphInstances? Instances(GraphAsset asset, out IReadOnlyList<Diagnostic> diagnostics)
    {
        ArgumentNullException.ThrowIfNull(asset);
        if (compiled.TryGetValue(asset.GraphId, out var known) &&
            (ReferenceEquals(known.Source, asset.Document) || JsonNode.DeepEquals(known.Source, asset.Document)))
        {
            diagnostics = [];
            return known.Instances;
        }

        RegisterDependencies(asset);

        var loaded = asset.Load(Registry);
        if (loaded.Document is not { } document || loaded.Diagnostics.Any(static d => d.Severity == DiagnosticSeverity.Error))
        {
            diagnostics = loaded.Diagnostics;
            return null;
        }

        var lowered = Lower(document);
        var result = Interpreter.Compile(lowered);
        diagnostics = [.. loaded.Diagnostics, .. result.Diagnostics];
        if (result.Graph is not { } graph)
        {
            return null;
        }

        var instances = new GraphInstances(lowered, graph, external);
        compiled[asset.GraphId] = (asset.Document, instances);
        if (known.Instances is { Buffer.Count: 0 } replaced)
        {
            running.Remove(replaced);
        }
        running.Add(instances);
        return instances;
    }
}
