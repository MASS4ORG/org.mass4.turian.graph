using System.Globalization;
using System.Numerics;

namespace Turian.Editor.Graph;

/// <summary>Edits and names of graph variables that need no user interface.</summary>
public static class GraphVariableEdits
{
    /// <summary>A new number variable with a name the graph does not use yet.</summary>
    public static GraphVariable Create(GraphDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);
        var number = 1;
        while (document.Variables.Any(variable => variable.Name == $"Variable {number}"))
        {
            number++;
        }
        return Retype(new GraphVariable(ElementId.New(), $"Variable {number}", default, VariableScope.Local),
            GraphValues.Float);
    }

    /// <summary>The variable with another type and that type's zero as its default.</summary>
    public static GraphVariable Retype(GraphVariable variable, PortType type)
    {
        ArgumentNullException.ThrowIfNull(variable);
        ArgumentNullException.ThrowIfNull(type);
        object? zero = type == GraphValues.Bool ? false
            : type == GraphValues.Int ? 0
            : type == GraphValues.Float ? 0f
            : type == GraphValues.Vector3 ? Vector3.Zero
            : null;
        return variable with { TypeId = type.Id, DefaultValue = zero };
    }

    /// <summary>The name of a variable, or "missing" when the graph does not have it.</summary>
    public static string NameOf(GraphDocument document, Guid variable)
    {
        ArgumentNullException.ThrowIfNull(document);
        return document.TryGetVariable(new ElementId(variable), out var found) ? found.Name : "missing";
    }

    /// <summary>
    /// The external variables that other graphs declare and this one does not. A graph that declares one of them too
    /// shares its value with those graphs.
    /// </summary>
    /// <param name="document">The graph that would share them.</param>
    /// <param name="graphs">The other graphs of the project.</param>
    public static IReadOnlyList<GraphVariable> Shareable(GraphDocument document, IEnumerable<GraphAsset> graphs)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(graphs);
        return
        [
            .. graphs.SelectMany(graph => graph.Load(document.Registry).Document?.Variables ?? [])
                .Where(variable => variable.Scope == VariableScope.External &&
                                   !document.TryGetVariable(variable.Id, out _))
                .DistinctBy(static variable => variable.Id)
                .OrderBy(static variable => variable.Name, StringComparer.OrdinalIgnoreCase),
        ];
    }

    /// <summary>What a value node does, in a few words for its title; null for other nodes.</summary>
    public static string? Describe(object? settings) => settings switch
    {
        CompareSettings compare => $"a {Symbol(compare.Comparison)} b ({Number(compare.Value)})",
        LogicSettings logic => logic.Operation == LogicOperation.Not
            ? "not a"
            : $"a {logic.Operation.ToString().ToLowerInvariant()} b",
        MathSettings math => $"{math.Operation} ({Number(math.Value)})",
        _ => null,
    };

    /// <summary>The short form of a comparison.</summary>
    public static string Symbol(NumberComparison comparison) => comparison switch
    {
        NumberComparison.Equal => "=",
        NumberComparison.NotEqual => "!=",
        NumberComparison.Greater => ">",
        NumberComparison.GreaterOrEqual => ">=",
        NumberComparison.Less => "<",
        _ => "<=",
    };

    static string Number(float value) => value.ToString("0.###", CultureInfo.InvariantCulture);
}
