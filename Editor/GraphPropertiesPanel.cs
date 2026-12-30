using System.Numerics;
using MASS4.Graph.Dataflow;

namespace Turian.Editor.Graph;

/// <summary>
/// The variables of an open graph, and the settings of its selected variable or value node. The nodes of other bricks
/// have panels of their own.
/// </summary>
/// <param name="workspace">The open tabs.</param>
/// <param name="documentId">The id of the panel's document.</param>
/// <param name="database">The project's assets, whose graphs offer their external variables; null offers none.</param>
public sealed class GraphPropertiesPanel(AssetWorkspace workspace, string documentId, AssetDatabase? database) : IPanel
{
    /// <summary>The panel's id in the dock layout.</summary>
    public const string PanelId = "turian.graph.properties";

    // Read when the author asks for it, because it reads every graph of the project.
    IReadOnlyList<GraphVariable>? shareable;

    /// <inheritdoc />
    public void Render(Gui gui)
    {
        ArgumentNullException.ThrowIfNull(gui);
        if (workspace.Find(documentId)?.Document is not GraphWorkspaceDocument
            {
                IsDisposed: false, IsReadOnly: false, View: { } view,
            } document)
        {
            return;
        }
        using var panel = gui.Node().Expand().Direction(Axis.Vertical).Gap(6).Padding(6).Enter();
        var selected = view.Canvas.Navigation.SelectedKeys;
        if (view.Editor.Document.Nodes.FirstOrDefault(node => selected.Contains(node.Id.ToString())) is { } node)
        {
            DrawNode(gui, view, node);
        }
        GraphFields.Label(gui, "Variables");
        foreach (var variable in view.Editor.Document.Variables.OrderBy(static variable => variable.Id).ToArray())
        {
            DrawVariable(gui, view, variable);
        }
        if (gui.Button("Add variable", id: "graph/variable/add"))
        {
            view.Execute(new SetVariableCommand(GraphVariableEdits.Create(view.Editor.Document)));
        }
        DrawShareable(gui, view, document.Asset);
    }

    static void DrawVariable(Gui gui, GraphDocumentView view, GraphVariable variable)
    {
        var id = variable.Id;
        using var card = gui.Node().ExpandWidth().Direction(Axis.Vertical).Gap(4).Padding(4).Enter();
        var name = variable.Name;
        if (gui.TextInput(ref name, "Name this variable", id: $"graph/variable/name/{id}").Changed)
        {
            Store(view, variable with { Name = name });
        }
        var type = GraphValues.Types.ToList().FindIndex(known => known.Id == variable.TypeId);
        if (gui.Dropdown([.. GraphValues.Types.Select(static known => (Content)known.DisplayName)], ref type,
                "Another type", id: $"graph/variable/type/{id}").Changed)
        {
            Store(view, GraphVariableEdits.Retype(variable, GraphValues.Types[type]));
        }
        if (GraphFields.Choice(gui, $"graph/variable/scope/{id}", "Scope", variable.Scope) is { } scope)
        {
            Store(view, variable with { Scope = scope });
        }
        DrawDefault(gui, view, variable);
        if (gui.Button("Remove", id: $"graph/variable/remove/{id}"))
        {
            view.Execute(new RemoveVariableCommand(id));
        }
    }

    static void DrawDefault(Gui gui, GraphDocumentView view, GraphVariable variable)
    {
        var id = $"graph/variable/default/{variable.Id}";
        object? edited = variable.DefaultValue switch
        {
            bool flag => GraphFields.Flag(gui, id, "Starts as", flag),
            int number when GraphFields.Number(gui, id, "Starts as", number, 1, false) is { } whole =>
                (int)Math.Round(whole),
            float number when GraphFields.Number(gui, id, "Starts as", number, 0.1, false) is { } real => (float)real,
            Vector3 vector => DrawVector(gui, id, vector),
            _ => null,
        };
        if (edited is not null)
        {
            Store(view, variable with { DefaultValue = edited });
        }
    }

    static Vector3? DrawVector(Gui gui, string id, Vector3 vector)
    {
        Vector3? result = null;
        foreach (var (axis, index) in new[] { ("X", 0), ("Y", 1), ("Z", 2) })
        {
            if (GraphFields.Number(gui, $"{id}/{axis}", axis, vector[index], 0.1, false) is { } value)
            {
                vector[index] = (float)value;
                result = vector;
            }
        }
        return result;
    }

    void DrawShareable(Gui gui, GraphDocumentView view, GraphAsset asset)
    {
        if (database is not null && gui.Button("Find external variables of other graphs", id: "graph/variable/find"))
        {
            shareable = GraphVariableEdits.Shareable(view.Editor.Document,
                ProjectGraphs.All(database).Where(graph => graph.Id != asset.Id));
        }
        if (shareable is null)
        {
            return;
        }
        GraphFields.Label(gui, shareable.Count == 0 ? "No other graph has an external variable." : "Share a variable");
        var index = -1;
        if (shareable.Count > 0 && gui.Dropdown([.. shareable.Select(static variable => (Content)variable.Name)],
                ref index, "Pick a variable", id: "graph/variable/share").Changed && index >= 0)
        {
            Store(view, shareable[index]);
            shareable = null;
        }
    }

    static void DrawNode(Gui gui, GraphDocumentView view, GraphNode node)
    {
        var id = node.Id;
        if (node.TypeId == DataflowNodes.GetVariable.Id || node.TypeId == DataflowNodes.Output.Id)
        {
            var current = (node.Payload as VariableReference)?.Variable.Value ?? Guid.Empty;
            if (GraphFields.Variable(gui, view.Editor.Document, $"graph/node/variable/{id}", "Variable", current,
                    static _ => true, false) is { } picked)
            {
                Store(view, node, new VariableReference(new ElementId(picked)));
            }
        }
        switch (node.Payload)
        {
            case CompareSettings compare:
                if (GraphFields.Choice(gui, $"graph/node/comparison/{id}", "Comparison", compare.Comparison) is { } how)
                {
                    Store(view, node, compare with { Comparison = how });
                }
                if (DrawValue(gui, node, compare.Value) is { } limit)
                {
                    Store(view, node, compare with { Value = limit });
                }
                break;
            case LogicSettings logic:
                if (GraphFields.Choice(gui, $"graph/node/logic/{id}", "Operation", logic.Operation) is { } combine)
                {
                    Store(view, node, new LogicSettings(combine));
                }
                break;
            case MathSettings math:
                if (GraphFields.Choice(gui, $"graph/node/math/{id}", "Operation", math.Operation) is { } operation)
                {
                    Store(view, node, math with { Operation = operation });
                }
                if (DrawValue(gui, node, math.Value) is { } operand)
                {
                    Store(view, node, math with { Value = operand });
                }
                break;
        }
    }

    static float? DrawValue(Gui gui, GraphNode node, float value) =>
        (float?)GraphFields.Number(gui, $"graph/node/value/{node.Id}", "b, when nothing connects to it", value, 0.1,
            false);

    static void Store(GraphDocumentView view, GraphVariable variable) => view.Execute(new SetVariableCommand(variable));

    static void Store(GraphDocumentView view, GraphNode node, object settings) =>
        view.Execute(new SetPayloadCommand(node.Id, settings));
}
