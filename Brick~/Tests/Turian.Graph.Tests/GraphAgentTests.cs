namespace Turian.Graph.Tests;

/// <summary>Behavior trees, states and variables of one graph on per-node runners.</summary>
public sealed class GraphAgentTests
{
    readonly AgentModule module = new();
    readonly GraphTypes types;

    /// <summary>Composes the test domain.</summary>
    public GraphAgentTests() => types = new([module]);

    /// <summary>One variable opens the transition into a state, and the state's tree then runs.</summary>
    [Fact]
    public void Transition_ReadsTheVariableTheTreeUses()
    {
        var graph = new GraphBuilder(types.Registry);
        var fear = graph.Variable(GraphValues.Float, 0f);
        var (entry, idle, busy) =
            (graph.Add(StateNodes.Entry), graph.Add(StateNodes.State), graph.Add(AgentModule.Busy));
        graph.Connect(entry, 0, idle, 0);
        graph.Connect(busy, 2, graph.Add(AgentModule.Act), 0);
        var afraid = graph.Add(GraphValues.Compare, new CompareSettings(NumberComparison.Greater, 0.5f));
        graph.Read(fear, afraid, 0);
        var when = graph.Add(GraphValues.When);
        graph.Connect(idle, 1, when, 0);
        graph.Connect(when, 1, busy, 0);
        graph.Connect(afraid, 2, when, 2);
        var seen = 0f;
        module.OnTick = (_, context) => seen = context.GetVariable<float>(fear);
        var runner = Run(graph.Save(), "Ann");

        runner.OnFixedUpdate(0.1f);
        Assert.Empty(module.Log);
        Assert.True(runner.SetVariable(fear, 0.9f));
        runner.OnFixedUpdate(0.1f);

        Assert.Equal(["tick Ann 0.1", "end Ann"], module.Log);
        Assert.Equal((0.9f, 0.9f), (seen, runner.GetVariable<float>(fear)));
    }

    /// <summary>Runners with an interval evaluate once per interval, with the time since the last evaluation.</summary>
    [Fact]
    public void TickInterval_SkipsTicksAndWakeEndsTheWait()
    {
        var runner = Run(new GraphBuilder(types.Registry).Act().Save(), "Ann", 0.5);

        for (var tick = 0; tick < 20; tick++)
        {
            runner.OnFixedUpdate(0.1f);
        }
        Assert.InRange(module.Log.Count(static entry => entry.StartsWith("tick", StringComparison.Ordinal)), 3, 5);
        Assert.Contains("tick Ann 0.5", module.Log);

        while (module.Log.Count > 0)
        {
            module.Log.Clear();
            runner.OnFixedUpdate(0.01f);
        }
        runner.Wake();
        runner.OnFixedUpdate(0.01f);
        Assert.NotEmpty(module.Log);
    }

    /// <summary>
    /// A leaf may disable its own runner: the instance finishes the tick, lets go of what it holds with its own agent,
    /// and is released once.
    /// </summary>
    [Fact]
    public void Runner_StoppedByItsOwnLeaf_ReleasesAfterTheTick()
    {
        var runner = Run(new GraphBuilder(types.Registry).Act().Save(), "Ann");
        var instances = runner.Instances!;
        module.OnTick = (_, _) =>
        {
            runner.OnDisable();
            runner.OnDisable();
            Assert.Equal(1, instances.Buffer.Count);
        };

        runner.OnFixedUpdate(0.1f);

        Assert.Equal(["tick Ann 0.1", "end Ann", "Aborted Ann"], module.Log);
        Assert.Equal(0, instances.Buffer.Count);
        runner.OnFixedUpdate(0.1f);
        Assert.Equal(3, module.Log.Count);
    }

    /// <summary>A state that stops its instance on entry leaves none of its tree's leaves unended.</summary>
    [Fact]
    public void Stop_FromAStateEntry_StillEndsTheTree()
    {
        var graph = new GraphBuilder(types.Registry);
        var (entry, idle, busy) =
            (graph.Add(StateNodes.Entry), graph.Add(StateNodes.State), graph.Add(AgentModule.Busy));
        var when = graph.Add(GraphValues.When);
        graph.Connect(entry, 0, idle, 0);
        graph.Connect(idle, 1, when, 0);
        graph.Connect(when, 1, busy, 0);
        graph.Connect(graph.Add(GraphValues.Logic, new LogicSettings(LogicOperation.And)), 2, when, 2);
        graph.Connect(busy, 2, graph.Add(AgentModule.Act), 0);
        var instances = types.Instances(graph.Save(), out _)!;
        var ann = instances.Start("Ann");
        module.OnEnterState = () => instances.Stop(ann);

        instances.Evaluate(ann, 0.1);

        Assert.Equal(["tick Ann 0.1", "end Ann", "Aborted Ann"], module.Log);
        Assert.Equal(0, instances.Buffer.Count);
    }

    /// <summary>A leaf that stops its instance while it is being ended ends once.</summary>
    [Fact]
    public void Stop_FromAnEndingLeaf_ReleasesOnce()
    {
        var instances = types.Instances(new GraphBuilder(types.Registry).Act().Save(), out _)!;
        var ann = instances.Start("Ann");
        instances.Evaluate(ann, 0.1);
        module.OnExit = () => instances.Stop(ann);

        instances.Stop(ann);

        Assert.Equal(1, module.Log.Count(static entry => entry == "Aborted Ann"));
        Assert.Equal(0, instances.Buffer.Count);
    }

    /// <summary>An interrupted runner starts its trees over on the next tick, however long the interval is.</summary>
    [Fact]
    public void Interrupt_StartsOver()
    {
        var runner = Run(new GraphBuilder(types.Registry).Act().Save(), "Ann", 100);
        runner.Interrupt();
        runner.OnFixedUpdate(0.1f);
        runner.Interrupt();
        runner.OnFixedUpdate(0.1f);

        Assert.Equal(["tick Ann 0.1", "end Ann", "Aborted Ann", "tick Ann 0.1", "end Ann"], module.Log);
    }

    /// <summary>A leaf may evaluate, start and stop another instance and still sees its own agent afterwards.</summary>
    [Fact]
    public void Evaluate_Nested_RestoresTheOuterAgent()
    {
        var instances = types.Instances(new GraphBuilder(types.Registry).Act().Save(), out _)!;
        var (ann, bob) = (instances.Start("Ann"), instances.Start("Bob"));
        module.OnTick = (agent, _) =>
        {
            if (agent.Current is "Ann")
            {
                instances.Evaluate(bob, 0.2);
                instances.Stop(bob);
                instances.Start("Eve");
            }
        };

        instances.Evaluate(ann, 0.1);

        Assert.Equal(["tick Ann 0.1", "tick Bob 0.2", "end Bob", "Aborted Bob", "end Ann"], module.Log);
        Assert.Equal(2, instances.Buffer.Count);
    }

    /// <summary>
    /// An external variable has one value for every graph that declares it, whenever its instances start.
    /// </summary>
    [Fact]
    public void SetExternal_ReachesRunningAndLaterInstances()
    {
        var raid = ElementId.New();
        var (declaring, second, other) =
            (new GraphBuilder(types.Registry), new GraphBuilder(types.Registry), new GraphBuilder(types.Registry));
        declaring.Variable(GraphValues.Bool, false, VariableScope.External, raid);
        second.Variable(GraphValues.Bool, false, VariableScope.External, raid);
        other.Variable(GraphValues.Bool, false, VariableScope.Local, raid);
        var running = types.Instances(declaring.Save(), out _)!;
        var early = running.Start();

        types.SetExternal(raid, true);
        var (late, local) = (types.Instances(second.Save(), out _)!, types.Instances(other.Save(), out _)!);

        Assert.True(running.GetVariable<bool>(early, raid));
        Assert.True(running.GetVariable<bool>(running.Start(), raid));
        Assert.True(late.GetVariable<bool>(late.Start(), raid));
        Assert.False(local.GetVariable<bool>(local.Start(), raid));
    }

    /// <summary>A saved graph compiles again for runners that start later; those that run keep theirs.</summary>
    [Fact]
    public void Instances_CompileAgainAfterTheDocumentChanged()
    {
        var graph = new GraphBuilder(types.Registry).Act();
        var before = Run(graph.Save(), "Ann");
        graph.Save();
        Assert.Same(before.Instances, types.Instances(graph.Asset, out _));

        graph.Variable(GraphValues.Int, 7, name: "New");
        var after = Run(graph.Save(), "Bob");

        Assert.NotSame(before.Instances, after.Instances);
        Assert.NotNull(after.Instances!.FindVariable("New"));
        before.OnFixedUpdate(0.1f);
        Assert.Contains("tick Ann 0.1", module.Log);
    }

    /// <summary>Dependencies of graphs register before the graphs, and graphs that list each other end.</summary>
    [Fact]
    public void RegisterDependencies_ReachesNestedGraphs()
    {
        var registrar = new Recorder();
        var session = new GraphTypes([], [registrar]);
        var signal = new DataAsset();
        var (inner, outer) = (new GraphAsset(), new GraphAsset());
        inner.Dependencies = [signal, outer];
        outer.Dependencies = [inner];

        session.RegisterDependencies(outer);

        Assert.Equal([signal, outer, inner], registrar.Seen);
    }

    /// <summary>A stopped runner takes no values and has none.</summary>
    [Fact]
    public void Runner_Stopped_HasNoVariables()
    {
        var runner = new GraphRunnerComponent();

        Assert.False(runner.SetVariable(ElementId.New(), 1));
        Assert.False(runner.SetVariableReference(ElementId.New(), "x"));
        Assert.Equal(0, runner.GetVariable<int>(ElementId.New()));
        Assert.Null(runner.GetVariableReference<string>(ElementId.New()));
    }

    GraphRunnerComponent Run(GraphAsset asset, string name, double interval = 0)
    {
        var node = new Node { Name = name };
        node.Awake(null, new ServiceCollection().AddSingleton(types).BuildServiceProvider());
        var runner = new GraphRunnerComponent { Graph = asset, TickInterval = interval };
        node.AddComponent(runner);
        return runner;
    }

    sealed class Recorder : IGraphDependencyRegistrar
    {
        public List<DataAsset> Seen { get; } = [];

        public void Register(DataAsset dependency, GraphTypeRegistry registry) => Seen.Add(dependency);
    }
}
