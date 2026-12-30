using MASS4.Graph.Behaviour;
using MASS4.Graph.Dataflow;

namespace Turian.Graph.Tests;

/// <summary>A behavior-tree domain of one leaf that runs test code, and a state that owns a tree.</summary>
sealed class AgentModule : IBehaviourModule, IStateModule
{
    public static NodeType Act { get; } = new(Id(1), "Act", [BehaviourNodes.Parent()]);

    public static NodeType Busy { get; } =
        new(Id(2), "Busy", [StateNodes.Enter(), StateNodes.Exit(), BehaviourNodes.Child()]);

    /// <summary>What the leaf does; it keeps running.</summary>
    public Action<GraphAgent, BehaviourContext>? OnTick { get; set; }

    /// <summary>What the leaf does when it ends.</summary>
    public Action? OnExit { get; set; }

    /// <summary>What a busy state does when it is entered.</summary>
    public Action? OnEnterState { get; set; }

    public List<string> Log { get; } = [];

    public void Register(GraphTypeRegistry registry)
    {
        BehaviourNodes.Register(registry);
        registry.NodeTypes.Register(Act);
        registry.NodeTypes.Register(Busy);
    }

    public void ConfigureBehaviour(BehaviourSemantics semantics) => semantics.AddLeaf(Act.Id, new ActLeaf(this));

    public void ConfigureState(StateSemantics semantics) => semantics.AddState(Busy.Id, new BusyState(this));

    static StableId Id(int value) => new(new Guid($"7a1e0000-0000-4000-9000-{value:x12}"));

    sealed class BusyState(AgentModule module) : IStateNode
    {
        public void OnEnter(StateContext context) => module.OnEnterState?.Invoke();
    }

    sealed class ActLeaf(AgentModule module) : IBehaviourLeaf
    {
        public NodeStatus OnTick(BehaviourContext context)
        {
            var agent = context.Evaluation.Get<GraphAgent>();
            module.Log.Add($"tick {Name(agent)} {context.DeltaSeconds:0.0}");
            module.OnTick?.Invoke(agent, context);
            module.Log.Add($"end {Name(agent)}");
            return NodeStatus.Running;
        }

        public void OnExit(BehaviourContext context, BehaviourExit reason)
        {
            module.Log.Add($"{reason} {Name(context.Evaluation.Get<GraphAgent>())}");
            module.OnExit?.Invoke();
        }

        static string Name(GraphAgent agent) => (agent.Current as Node)?.Name ?? agent.Current as string ?? "nobody";
    }
}

/// <summary>Builds graph assets with variables, dataflow and trees.</summary>
sealed class GraphBuilder(GraphTypeRegistry registry)
{
    public GraphAsset Asset { get; } = new();

    public GraphEditor Editor => field ??= new(new GraphDocument(registry, Asset.GraphId));

    public ElementId Variable(PortType type, object? value = null, VariableScope scope = VariableScope.Local,
        ElementId? id = null, string name = "variable")
    {
        var variable = new GraphVariable(id ?? ElementId.New(), name, type.Id, scope) { DefaultValue = value };
        Assert.True(Editor.Execute(new SetVariableCommand(variable)).Succeeded);
        return variable.Id;
    }

    public AddNodeCommand Add(NodeType type, object? payload = null)
    {
        var command = new AddNodeCommand(type, payload ?? type.DefaultPayload?.Invoke());
        Assert.True(Editor.Execute(command).Succeeded);
        return command;
    }

    public void Connect(AddNodeCommand from, int output, AddNodeCommand to, int input)
    {
        var result = Editor.Connect(from.PortId(from.Type.Ports[output].Key), to.PortId(to.Type.Ports[input].Key));
        Assert.True(result.Succeeded, string.Join("; ", result.Diagnostics));
    }

    /// <summary>A node that reads a variable into an input.</summary>
    public void Read(ElementId variable, AddNodeCommand to, int input) =>
        Connect(Add(DataflowNodes.GetVariable, new VariableReference(variable)), 0, to, input);

    /// <summary>An output variable that takes a node's result.</summary>
    public ElementId Output(PortType type, AddNodeCommand from, int output)
    {
        var variable = Variable(type, scope: VariableScope.Output);
        Connect(from, output, Add(DataflowNodes.Output, new VariableReference(variable)), 0);
        return variable;
    }

    /// <summary>A root with one acting leaf.</summary>
    public GraphBuilder Act()
    {
        Connect(Add(BehaviourNodes.Root), 0, Add(AgentModule.Act), 0);
        return this;
    }

    public GraphAsset Save()
    {
        Asset.Save(Editor.Document);
        return Asset;
    }
}
