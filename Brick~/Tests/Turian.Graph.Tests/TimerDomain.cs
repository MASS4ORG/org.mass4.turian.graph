namespace Turian.Graph.Tests;

/// <summary>A host feature a state reads; absent unless a test provides it.</summary>
sealed class Sensor;

/// <summary>A minimal state-machine domain: Idle → (Go) → Counting → (after one second) → Idle.</summary>
sealed class TimerModule : IStateModule
{
    public static SignalType Go { get; } = new(Id(1), "Go");

    public static NodeType Counting { get; } = new(Id(2), "Counting", [StateNodes.Enter(), StateNodes.Exit()]);

    public static NodeType AfterOneSecond { get; } =
        new(Id(3), "After one second", [StateNodes.From(), StateNodes.To()]);

    public static NodeType Sensing { get; } = new(Id(4), "Sensing", [StateNodes.Enter(), StateNodes.Exit()]);

    public void Register(GraphTypeRegistry registry)
    {
        StateNodes.Register(registry);
        registry.Signals.Register(Go);
        registry.NodeTypes.Register(Counting);
        registry.NodeTypes.Register(AfterOneSecond);
        registry.NodeTypes.Register(Sensing);
    }

    public void ConfigureState(StateSemantics semantics) => semantics
        .AddState(Counting.Id, new CountingState())
        .AddState(Sensing.Id, new SensingState())
        .AddTransition(AfterOneSecond.Id, new AfterOneSecondTransition());

    static StableId Id(int value) => new(new Guid($"7a1e0000-0000-4000-8000-{value:x12}"));

    sealed class CountingState : IStateNode;

    sealed class SensingState : IStateNode
    {
        public IReadOnlyList<Type> RequiredFeatures => [typeof(Sensor)];
    }

    sealed class AfterOneSecondTransition : ITransitionNode
    {
        public bool ShouldFire(TransitionContext context) => context.TimeInState >= 1;
    }
}

/// <summary>Builds timer graphs into assets.</summary>
static class TimerGraph
{
    /// <summary>The element identities a test observes.</summary>
    public sealed record Ids(ElementId Entry, ElementId Idle, ElementId Counting);

    /// <summary>Saves the Idle/Counting machine into a new asset.</summary>
    public static (GraphAsset Asset, Ids Ids) Create(GraphTypeRegistry registry)
    {
        var asset = new GraphAsset();
        var editor = new GraphEditor(new GraphDocument(registry, asset.GraphId));
        var entry = StateGraphBuilder.AddEntry(editor);
        var idle = StateGraphBuilder.AddState(editor);
        var counting = StateGraphBuilder.AddState(editor, TimerModule.Counting);
        StateGraphBuilder.Start(editor, entry, idle.Enter);
        StateGraphBuilder.AddTransition(editor, idle.Exit, counting.Enter, TimerModule.Go);
        var after = new AddNodeCommand(TimerModule.AfterOneSecond);
        var added = editor.Execute(new CompositeCommand("After one second",
        [
            after, new ConnectCommand(counting.Exit.Id, after.PortId(StateNodes.FromKey)),
            new ConnectCommand(after.PortId(StateNodes.ToKey), idle.Enter.Id),
        ]));
        Assert.True(added.Succeeded);
        asset.Save(editor.Document);
        return (asset, new(entry.NodeId, idle.NodeId, counting.NodeId));
    }

    /// <summary>Saves a machine whose initial state needs the <see cref="Sensor"/> feature.</summary>
    public static GraphAsset CreateSensing(GraphTypeRegistry registry)
    {
        var asset = new GraphAsset();
        var editor = new GraphEditor(new GraphDocument(registry, asset.GraphId));
        StateGraphBuilder.Start(editor, StateGraphBuilder.AddEntry(editor),
            StateGraphBuilder.AddState(editor, TimerModule.Sensing).Enter);
        asset.Save(editor.Document);
        return asset;
    }

    /// <summary>Saves a machine without an entry node, which compiles with errors.</summary>
    public static GraphAsset CreateBroken(GraphTypeRegistry registry)
    {
        var asset = new GraphAsset();
        var editor = new GraphEditor(new GraphDocument(registry, asset.GraphId));
        StateGraphBuilder.AddState(editor, TimerModule.Counting);
        asset.Save(editor.Document);
        return asset;
    }

    /// <summary>The current state of a running instance, from the backend's observations.</summary>
    public static ElementId? State(GraphInstances instances, InstanceHandle instance, ElementId entry)
    {
        var observations = new List<GraphObservation>();
        instances.Graph.Observe(instances.Context, instances.Buffer, instance, observations);
        return observations.Where(o => o.Element == entry).Select(static o => o.Value as ElementId?).SingleOrDefault();
    }
}
