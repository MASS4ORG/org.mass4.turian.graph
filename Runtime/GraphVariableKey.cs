namespace Turian.Engine.Graph;

/// <summary>
/// Marks a class whose TypeId is the identity of the graph variable it names, so code refers to it without a string.
/// </summary>
public interface IGraphVariableKey;

/// <summary>Finds the variables that marker classes name.</summary>
public static class GraphVariableKey
{
    /// <summary>The identity of the variable <typeparamref name="TKey"/> names.</summary>
    public static ElementId Of<TKey>() where TKey : class, IGraphVariableKey => Identity<TKey>.Id;

    static class Identity<TKey>
    {
        internal static readonly ElementId Id = new(TypeRegistry.GetKeyIdOrThrow(typeof(TKey)));
    }
}
