namespace Turian.Engine.Graph;

/// <summary>
/// Runs one instance of a graph asset for this node, advancing it on fixed ticks while enabled. All runners of the same
/// asset share its compiled graph and instance buffer, and node behaviors see this node as the
/// <see cref="GraphAgent"/>.
/// </summary>
[TypeId("9c60a4ef-b386-450e-8be5-18748f238977")]
[ComponentContextMenu("Graph/Graph Runner")]
public sealed class GraphRunnerComponent : Component
{
    double untilTick;
    double sinceTick;

    /// <summary>The graph this node runs.</summary>
    public GraphAsset? Graph { get; set; }

    /// <summary>
    /// Seconds between evaluations; 0 evaluates on every fixed tick. Large crowds evaluate less often, and each runner
    /// starts at its own point of the interval so that they do not all run on one tick.
    /// </summary>
    public double TickInterval { get; set; }

    /// <summary>
    /// Seeds the random choices of behavior trees; runners with one seed make the same ones. With 0 each runner has its
    /// own seed, made from the component's id.
    /// </summary>
    public int Seed { get; set; }

    /// <summary>The session's graph types, or null in hosts without the graph module.</summary>
    [InjectService(Optional = true), JsonIgnore]
    public GraphTypes? Types { get; private set; }

    /// <summary>
    /// The compiled graph and its instances while running; null when stopped or when the graph has errors.
    /// </summary>
    [JsonIgnore]
    public GraphInstances? Instances { get; private set; }

    /// <summary>This node's instance while running.</summary>
    [JsonIgnore]
    public InstanceHandle Instance { get; private set; }

    /// <summary>Load and compile findings from the last start; errors leave the runner stopped.</summary>
    [JsonIgnore]
    public IReadOnlyList<Diagnostic> Diagnostics { get; private set; } = [];

    /// <inheritdoc />
    public override void OnEnable()
    {
        OnDisable();
        if (Graph is null || Types is null)
        {
            return;
        }

        var instances = Types.Instances(Graph, out var diagnostics);
        Diagnostics = diagnostics;
        if (instances is null)
        {
            return;
        }

        Instance = instances.Start(Node);
        Instances = instances;
        (instances.Graph as InterpretedGraph)?.Behaviour?.Seed(instances.Buffer, Instance,
            Seed == 0 ? Id.GetHashCode() : Seed);
        untilTick = TickInterval * new Random(Id.GetHashCode()).NextDouble();
        sinceTick = 0;
    }

    /// <inheritdoc />
    public override void OnFixedUpdate(float fixedDeltaTime)
    {
        if (Instances is null)
        {
            return;
        }

        sinceTick += fixedDeltaTime;
        untilTick -= fixedDeltaTime;
        if (untilTick > 0)
        {
            return;
        }

        // Before the evaluation, so that a node behavior can wake or stop its own runner.
        var elapsed = sinceTick;
        sinceTick = 0;
        untilTick = TickInterval;
        Instances.Evaluate(Instance, elapsed);
    }

    /// <inheritdoc />
    public override void OnDisable()
    {
        var (instances, instance) = (Instances, Instance);
        Instances = null;
        Instance = default;
        instances?.Stop(instance);
    }

    /// <summary>Evaluates on the next fixed tick, however long the interval is.</summary>
    public void Wake() => untilTick = 0;

    /// <summary>
    /// Aborts what the graph's behavior trees are doing and evaluates on the next fixed tick, where they start over.
    /// </summary>
    public void Interrupt()
    {
        Instances?.Interrupt(Instance);
        Wake();
    }

    /// <summary>
    /// Raises a signal, such as a state trigger, for this node's next tick; false when stopped or unused.
    /// </summary>
    public bool Raise(SignalType signal) => Instances?.Raise(Instance, signal) ?? false;

    /// <inheritdoc cref="GraphInstances.SetVariable{T}"/>
    /// <remarks>False as well while the runner is stopped.</remarks>
    public bool SetVariable<T>(ElementId variable, T value) where T : unmanaged =>
        Instances?.SetVariable(Instance, variable, value) ?? false;

    /// <inheritdoc cref="GraphInstances.SetVariableReference"/>
    /// <remarks>False as well while the runner is stopped.</remarks>
    public bool SetVariableReference(ElementId variable, object? value) =>
        Instances?.SetVariableReference(Instance, variable, value) ?? false;

    /// <summary>The value of a variable; the default of <typeparamref name="T"/> while stopped.</summary>
    /// <inheritdoc cref="GraphInstances.GetVariable{T}"/>
    public T GetVariable<T>(ElementId variable) where T : unmanaged =>
        Instances is { } instances ? instances.GetVariable<T>(Instance, variable) : default;

    /// <summary>The object in a variable; null while stopped, empty or not a <typeparamref name="T"/>.</summary>
    /// <inheritdoc cref="GraphInstances.GetVariableReference{T}"/>
    public T? GetVariableReference<T>(ElementId variable) where T : class =>
        Instances?.GetVariableReference<T>(Instance, variable);
}
