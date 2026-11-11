namespace Turian.Graph.Tests;

/// <summary>The engine module, composed graph types and per-node runners on the fixed tick.</summary>
public sealed class GraphRunnerTests
{
    static ServiceProvider Services()
    {
        var services = new ServiceCollection()
            .AddSingleton<IGraphTypeModule, TimerModule>()
            .AddSingleton<IGraphTypeModule, TimerModule>();
        new GraphModule().ConfigureServices(services);
        return services.BuildServiceProvider();
    }

    static GraphRunnerComponent Run(IServiceProvider services, GraphAsset asset)
    {
        // Attaching to an awake node injects the services and enables the component.
        var node = new Node();
        node.Awake(null, services);
        var runner = new GraphRunnerComponent { Graph = asset };
        node.AddComponent(runner);
        return runner;
    }

    /// <summary>The module composes registered modules once, with the built-in state and dataflow types.</summary>
    [Fact]
    public void GraphModule_ComposesEachModuleTypeOnce()
    {
        using var services = Services();

        var types = services.GetRequiredService<GraphTypes>();

        Assert.Same(types, services.GetRequiredService<GraphTypes>());
        Assert.True(types.Registry.Signals.TryResolve(TimerModule.Go.Id, out _));
        Assert.True(types.Registry.NodeTypes.TryResolve(StateNodes.Entry.Id, out _));
        Assert.True(types.Registry.NodeTypes.TryResolve(MASS4.Graph.Dataflow.DataflowNodes.GetVariable.Id, out _));
    }

    /// <summary>A signal moves the machine, the fixed tick drives its timer, and stopping frees the instance.</summary>
    [Fact]
    public void Runner_RaisesSignalsAndAdvancesTimersOnTheFixedTick()
    {
        using var services = Services();
        var (asset, ids) = TimerGraph.Create(services.GetRequiredService<GraphTypes>().Registry);
        var runner = Run(services, asset);
        var instances = runner.Instances!;
        ElementId? State() => TimerGraph.State(instances, runner.Instance, ids.Entry);

        Assert.Empty(runner.Diagnostics);
        Assert.Equal(ids.Idle, State());
        runner.OnFixedUpdate(0.1f);
        Assert.Equal(ids.Idle, State());
        Assert.True(runner.Raise(TimerModule.Go));
        runner.OnFixedUpdate(0.1f);
        Assert.Equal(ids.Counting, State());
        for (var tick = 0; tick < 9; tick++)
        {
            runner.OnFixedUpdate(0.1f);
        }
        Assert.Equal(ids.Counting, State());
        runner.OnFixedUpdate(0.25f);
        Assert.Equal(ids.Idle, State());

        runner.OnDisable();
        Assert.Null(runner.Instances);
        Assert.Equal(0, instances.Buffer.Count);
        Assert.False(runner.Raise(TimerModule.Go));
    }

    /// <summary>Runners of one asset share its compiled graph and buffer, with independent instances.</summary>
    [Fact]
    public void Runners_OfOneAsset_ShareTheCompiledGraph()
    {
        using var services = Services();
        var (asset, ids) = TimerGraph.Create(services.GetRequiredService<GraphTypes>().Registry);
        var first = Run(services, asset);
        var second = Run(services, asset);

        first.Raise(TimerModule.Go);
        first.OnFixedUpdate(0.1f);
        second.OnFixedUpdate(0.1f);

        Assert.Same(first.Instances, second.Instances);
        Assert.Equal(2, first.Instances!.Buffer.Count);
        Assert.Equal(ids.Counting, TimerGraph.State(first.Instances, first.Instance, ids.Entry));
        Assert.Equal(ids.Idle, TimerGraph.State(second.Instances!, second.Instance, ids.Entry));
    }

    /// <summary>A graph with compile errors leaves the runner stopped with its diagnostics.</summary>
    [Fact]
    public void Runner_WithABrokenGraph_StaysStoppedWithDiagnostics()
    {
        using var services = Services();
        var runner = Run(services, TimerGraph.CreateBroken(services.GetRequiredService<GraphTypes>().Registry));

        runner.OnFixedUpdate(0.1f);

        Assert.Null(runner.Instances);
        Assert.Contains(runner.Diagnostics, static d => d.Severity == DiagnosticSeverity.Error);
    }

    /// <summary>A document that does not load leaves the runner stopped with the load errors.</summary>
    [Fact]
    public void Runner_WithAnUnreadableDocument_StaysStopped()
    {
        using var services = Services();
        var asset = new GraphAsset { Document = new System.Text.Json.Nodes.JsonObject { ["format"] = "unknown" } };

        var runner = Run(services, asset);

        Assert.Null(runner.Instances);
        Assert.NotEmpty(runner.Diagnostics);
    }

    /// <summary>Registrars see each dependency before the graph loads, once per compiled graph; null references are
    /// skipped.</summary>
    [Fact]
    public void Instances_RegisterDependenciesBeforeLoading()
    {
        var registrar = new RecordingRegistrar();
        var types = new GraphTypes([new TimerModule()], [registrar]);
        var (asset, _) = TimerGraph.Create(types.Registry);
        var dependency = new DataAsset();
        asset.Dependencies = [dependency, null!];

        var instances = types.Instances(asset, out _);
        types.Instances(asset, out _);

        Assert.NotNull(instances);
        Assert.Same(asset.Load(types.Registry).Document!.Registry, instances.Document.Registry);
        Assert.Equal([dependency], registrar.Seen);
    }

    sealed class RecordingRegistrar : IGraphDependencyRegistrar
    {
        public List<DataAsset> Seen { get; } = [];

        public void Register(DataAsset dependency, GraphTypeRegistry registry) => Seen.Add(dependency);
    }

    /// <summary>A graph using node types whose brick is not installed does not run, and reports why.</summary>
    [Fact]
    public void Instances_WithUninstalledNodeTypes_ReportsAndDoesNotRun()
    {
        using var services = Services();
        var (asset, _) = TimerGraph.Create(services.GetRequiredService<GraphTypes>().Registry);
        var withoutTimers = new GraphTypes([]);

        var instances = withoutTimers.Instances(asset, out var diagnostics);

        Assert.Null(instances);
        Assert.NotEmpty(diagnostics);
    }

    /// <summary>Without the graph module, or without an asset, the runner does nothing.</summary>
    [Fact]
    public void Runner_WithoutTypesOrGraph_DoesNothing()
    {
        using var empty = new ServiceCollection().BuildServiceProvider();
        using var services = Services();
        var (asset, _) = TimerGraph.Create(services.GetRequiredService<GraphTypes>().Registry);

        var untyped = Run(empty, asset);
        var unassigned = Run(services, null!);
        untyped.OnFixedUpdate(0.1f);

        Assert.Null(untyped.Types);
        Assert.Null(untyped.Instances);
        Assert.Null(unassigned.Instances);
    }

    /// <summary>A missing host feature fails the start explicitly and leaves no instance behind.</summary>
    [Fact]
    public void Start_WithoutARequiredFeature_ThrowsAndReleasesTheInstance()
    {
        var types = new GraphTypes([new TimerModule()]);
        var instances = types.Instances(TimerGraph.CreateSensing(types.Registry), out var diagnostics)!;

        Assert.Throws<MissingFeatureException>(() => instances.Start());
        Assert.Equal(0, instances.Buffer.Count);
        instances.Context.Set(new Sensor());
        var instance = instances.Start();
        Assert.Equal(1, instances.Buffer.Count);
        instances.Stop(instance);
        instances.Stop(instance);
        Assert.Equal(0, instances.Buffer.Count);
        Assert.DoesNotContain(diagnostics, static d => d.Severity == DiagnosticSeverity.Error);
    }
}
