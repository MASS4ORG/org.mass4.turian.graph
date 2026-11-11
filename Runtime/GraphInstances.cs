namespace Turian.Engine.Graph;

/// <summary>
/// One compiled graph and the instances of every entity running it, stored in a single buffer. Instances are
/// independent: each has its own state, timers and variables. Evaluation is synchronous on the game loop thread.
/// </summary>
public sealed class GraphInstances
{
    readonly StateTime time = new();

    internal GraphInstances(GraphDocument document, ICompiledGraph graph)
    {
        Document = document;
        Graph = graph;
        Buffer = new InstanceBuffer(graph.InstanceLayout);
        Context = new EvaluationContext().Set(time);
    }

    /// <summary>The document the graph was compiled from, for tools that map observed elements to nodes.</summary>
    public GraphDocument Document { get; }

    /// <summary>The compiled graph.</summary>
    public ICompiledGraph Graph { get; }

    /// <summary>The per-instance storage.</summary>
    public InstanceBuffer Buffer { get; }

    /// <summary>
    /// Host features graphs read while evaluating; the brick provides <see cref="StateTime"/>, and graph bricks add
    /// the features their node types require before the first instance starts.
    /// </summary>
    public EvaluationContext Context { get; }

    /// <summary>Allocates and initializes an instance, for example entering a state machine's initial state.</summary>
    /// <exception cref="MissingFeatureException">The graph requires a feature <see cref="Context"/> lacks.</exception>
    public InstanceHandle Start()
    {
        var instance = Buffer.Allocate();
        try
        {
            Graph.Initialize(Context, Buffer, instance);
        }
        catch
        {
            Buffer.Release(instance);
            throw;
        }
        return instance;
    }

    /// <summary>Advances an instance by <paramref name="deltaSeconds"/>: data, then at most one state transition, then
    /// control ticks.</summary>
    /// <exception cref="InvalidOperationException">The backend did not complete synchronously.</exception>
    public void Evaluate(InstanceHandle instance, double deltaSeconds)
    {
        time.DeltaSeconds = deltaSeconds;
        var evaluation = Graph.EvaluateAsync(Context, Buffer, instance);
        if (!evaluation.IsCompleted)
        {
            throw new InvalidOperationException("Graphs evaluated on the game loop must complete synchronously.");
        }
        evaluation.GetAwaiter().GetResult();
    }

    /// <summary>Raises a signal, such as a state trigger, for the instance's next evaluation; false when the graph does
    /// not use it.</summary>
    public bool Raise(InstanceHandle instance, SignalType signal) => Graph.Raise(Buffer, instance, signal);

    /// <summary>Releases an instance; its handle becomes stale.</summary>
    public void Stop(InstanceHandle instance)
    {
        if (Buffer.IsAlive(instance))
        {
            Buffer.Release(instance);
        }
    }
}
