namespace Turian.Engine.Graph;

/// <summary>
/// Whom a graph instance runs for, as a feature of <see cref="GraphInstances.Context"/> that node behaviors read.
/// </summary>
public sealed class GraphAgent
{
    /// <summary>
    /// The host object the instance being evaluated was started with; a <see cref="GraphRunnerComponent"/> gives its
    /// node.
    /// </summary>
    public object? Current { get; internal set; }
}
