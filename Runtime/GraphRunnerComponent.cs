namespace Turian.Engine.Graph;

/// <summary>
/// Runs one instance of a graph asset for this node, advancing it on every fixed tick while enabled. All runners of the
/// same asset share its compiled graph and instance buffer.
/// </summary>
[TypeId("9c60a4ef-b386-450e-8be5-18748f238977")]
[ComponentContextMenu("Graph/Graph Runner")]
public sealed class GraphRunnerComponent : Component
{
    /// <summary>The graph this node runs.</summary>
    public GraphAsset? Graph { get; set; }

    /// <summary>The session's graph types, or null in hosts without the graph module.</summary>
    [InjectService(Optional = true), JsonIgnore]
    public GraphTypes? Types { get; private set; }

    /// <summary>The compiled graph and its instances while running; null when stopped or when the graph has errors.</summary>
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

        Instances = Types.Instances(Graph, out var diagnostics);
        Diagnostics = diagnostics;
        if (Instances is not null)
        {
            Instance = Instances.Start();
        }
    }

    /// <inheritdoc />
    public override void OnFixedUpdate(float fixedDeltaTime) => Instances?.Evaluate(Instance, fixedDeltaTime);

    /// <inheritdoc />
    public override void OnDisable()
    {
        Instances?.Stop(Instance);
        Instances = null;
        Instance = default;
    }

    /// <summary>Raises a signal, such as a state trigger, for this node's next tick; false when stopped or unused.</summary>
    public bool Raise(SignalType signal) => Instances?.Raise(Instance, signal) ?? false;
}
