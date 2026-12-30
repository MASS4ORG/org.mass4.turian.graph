namespace Turian.Engine.Graph;

/// <summary>
/// One compiled graph and the instances of every entity running it, stored in a single buffer. Instances are
/// independent: each has its own state, timers and variables. Evaluation is synchronous on the game loop thread, and a
/// node behavior may start, evaluate or stop any instance, its own included.
/// </summary>
public sealed class GraphInstances
{
    readonly StateTime time = new();
    readonly GraphAgent agent = new();
    readonly Dictionary<InstanceHandle, object?> agents = [];
    readonly List<InstanceHandle> evaluating = [];
    readonly HashSet<InstanceHandle> stopped = [];
    readonly IReadOnlyDictionary<ElementId, object?> external;

    internal GraphInstances(
        GraphDocument document,
        ICompiledGraph graph,
        IReadOnlyDictionary<ElementId, object?> external)
    {
        Document = document;
        Graph = graph;
        this.external = external;
        Buffer = new InstanceBuffer(graph.InstanceLayout);
        Context = new EvaluationContext().Set(time).Set(agent);
    }

    /// <summary>The document the graph was compiled from, for tools that map observed elements to nodes.</summary>
    public GraphDocument Document { get; }

    /// <summary>The compiled graph.</summary>
    public ICompiledGraph Graph { get; }

    /// <summary>The per-instance storage.</summary>
    public InstanceBuffer Buffer { get; }

    /// <summary>
    /// Host features graphs read while evaluating; the brick provides <see cref="StateTime"/> and
    /// <see cref="GraphAgent"/>, and graph bricks add the features their node types require before the first instance
    /// starts.
    /// </summary>
    public EvaluationContext Context { get; }

    /// <summary>Allocates and initializes an instance, for example entering a state machine's initial state.</summary>
    /// <param name="agent">The host object the instance runs for, which node behaviors read.</param>
    /// <exception cref="MissingFeatureException">The graph requires a feature <see cref="Context"/> lacks.</exception>
    public InstanceHandle Start(object? agent = null)
    {
        var instance = Buffer.Allocate();
        agents.Add(instance, agent);
        var outer = Enter(instance, 0);
        try
        {
            Graph.Initialize(Context, Buffer, instance);
            foreach (var (variable, value) in external)
            {
                SetExternal(instance, variable, value);
            }
        }
        catch
        {
            Release(instance);
            throw;
        }
        finally
        {
            Leave(outer);
        }
        return instance;
    }

    /// <summary>
    /// Advances an instance by <paramref name="deltaSeconds"/>: data, then at most one state transition, then behavior
    /// trees, then control ticks.
    /// </summary>
    /// <exception cref="InvalidOperationException">The backend did not complete synchronously.</exception>
    public void Evaluate(InstanceHandle instance, double deltaSeconds)
    {
        var outer = Enter(instance, deltaSeconds);
        evaluating.Add(instance);
        try
        {
            var evaluation = Graph.EvaluateAsync(Context, Buffer, instance);
            if (!evaluation.IsCompleted)
            {
                throw new InvalidOperationException("Graphs evaluated on the game loop must complete synchronously.");
            }
            evaluation.GetAwaiter().GetResult();
        }
        finally
        {
            evaluating.RemoveAt(evaluating.Count - 1);
            Leave(outer);
            if (!evaluating.Contains(instance) && stopped.Contains(instance))
            {
                End(instance);
            }
        }
    }

    /// <summary>Raises a signal, such as a state trigger, for the instance's next evaluation; false when the graph does
    /// not use it.</summary>
    public bool Raise(InstanceHandle instance, SignalType signal) => Graph.Raise(Buffer, instance, signal);

    /// <summary>
    /// Aborts what the behavior trees of an instance are doing, so that they start over on its next evaluation. During
    /// an evaluation of the instance it takes effect when the trees finish their tick.
    /// </summary>
    public void Interrupt(InstanceHandle instance)
    {
        var outer = Enter(instance, 0);
        try
        {
            Graph.Stop(Context, Buffer, instance);
        }
        finally
        {
            Leave(outer);
        }
    }

    /// <summary>
    /// Ends what an instance is doing and releases it; its handle becomes stale. An instance that is being evaluated is
    /// released when its evaluation ends.
    /// </summary>
    public void Stop(InstanceHandle instance)
    {
        if (Buffer.IsAlive(instance) && stopped.Add(instance) && !evaluating.Contains(instance))
        {
            End(instance);
        }
    }

    void End(InstanceHandle instance)
    {
        try
        {
            Interrupt(instance);
        }
        finally
        {
            Release(instance);
        }
    }

    /// <summary>
    /// The identity of the graph's variable with a name, for host code that looks its variables up once.
    /// </summary>
    /// <returns>Null when no variable has the name.</returns>
    public ElementId? FindVariable(string name) =>
        Document.Variables.FirstOrDefault(variable => variable.Name == name)?.Id;

    /// <summary>Sets a variable of an instance.</summary>
    /// <returns>False when the graph has no such variable of type <typeparamref name="T"/>.</returns>
    public bool SetVariable<T>(InstanceHandle instance, ElementId variable, T value) where T : unmanaged =>
        Graph.SetVariable(Buffer, instance, variable, value);

    /// <summary>Sets an object variable of an instance; null empties it.</summary>
    /// <returns>False when the graph has no such variable.</returns>
    public bool SetVariableReference(InstanceHandle instance, ElementId variable, object? value) =>
        Graph.SetVariable(Buffer, instance, variable, value);

    /// <summary>The value of a variable of an instance.</summary>
    /// <exception cref="KeyNotFoundException">The graph has no such variable.</exception>
    /// <exception cref="InvalidOperationException">The variable is of another type.</exception>
    public T GetVariable<T>(InstanceHandle instance, ElementId variable) where T : unmanaged =>
        Data.GetVariable<T>(Buffer, instance, variable);

    /// <summary>
    /// The object in a variable of an instance; null when it is empty or not a <typeparamref name="T"/>.
    /// </summary>
    /// <exception cref="KeyNotFoundException">The graph has no such variable.</exception>
    /// <exception cref="InvalidOperationException">The variable holds no objects.</exception>
    public T? GetVariableReference<T>(InstanceHandle instance, ElementId variable) where T : class =>
        Data.GetVariableReference<object>(Buffer, instance, variable) as T;

    DataflowProgram Data => ((InterpretedGraph)Graph).Data;

    /// <summary>Gives every instance the value of an external variable.</summary>
    internal void SetExternal(ElementId variable, object? value)
    {
        foreach (var instance in agents.Keys)
        {
            SetExternal(instance, variable, value);
        }
    }

    void SetExternal(InstanceHandle instance, ElementId variable, object? value)
    {
        if (Document.TryGetVariable(variable, out var declared) && declared.Scope == VariableScope.External)
        {
            Graph.SetVariable(Buffer, instance, variable, value);
        }
    }

    // Node behaviors may evaluate other instances of the same graph, so the features go back to what they were.
    (object? Agent, double Delta) Enter(InstanceHandle instance, double deltaSeconds)
    {
        var outer = (agent.Current, time.DeltaSeconds);
        agent.Current = agents.GetValueOrDefault(instance);
        time.DeltaSeconds = deltaSeconds;
        return outer;
    }

    void Leave((object? Agent, double Delta) outer) => (agent.Current, time.DeltaSeconds) = outer;

    void Release(InstanceHandle instance)
    {
        agents.Remove(instance);
        stopped.Remove(instance);
        Buffer.Release(instance);
    }
}
