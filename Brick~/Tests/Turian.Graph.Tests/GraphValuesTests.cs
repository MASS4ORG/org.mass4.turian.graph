using System.Numerics;
using MASS4.Attributes;

namespace Turian.Graph.Tests;

/// <summary>The shared value types, the nodes over them and the variables of an instance.</summary>
public sealed class GraphValuesTests
{
    readonly GraphTypes types = new([]);

    /// <summary>A comparison uses its own value until something connects to b.</summary>
    [Theory]
    [InlineData(NumberComparison.Equal, 2, 2, true)]
    [InlineData(NumberComparison.NotEqual, 2, 2, false)]
    [InlineData(NumberComparison.Greater, 3, 2, true)]
    [InlineData(NumberComparison.GreaterOrEqual, 2, 2, true)]
    [InlineData(NumberComparison.Less, 3, 2, false)]
    [InlineData(NumberComparison.LessOrEqual, 1, 2, true)]
    public void Compare_UsesItsValueOrInput(NumberComparison comparison, int a, float b, bool expected)
    {
        Assert.Equal(expected, Evaluate<bool>(GraphValues.Compare, new CompareSettings(comparison, b), GraphValues.Bool,
            (GraphValues.Int, a)));
        Assert.Equal(expected, Evaluate<bool>(GraphValues.Compare,
            new CompareSettings(comparison, 99), GraphValues.Bool,
            (GraphValues.Int, a), (GraphValues.Float, b)));
    }

    /// <summary>An unconnected input of an And or Or does not decide the result.</summary>
    [Theory]
    [InlineData(LogicOperation.And, true, null, true)]
    [InlineData(LogicOperation.And, true, false, false)]
    [InlineData(LogicOperation.And, true, true, true)]
    [InlineData(LogicOperation.Or, false, null, false)]
    [InlineData(LogicOperation.Or, false, true, true)]
    [InlineData(LogicOperation.Not, false, null, true)]
    public void Logic_CombinesConnectedInputs(LogicOperation operation, bool a, bool? b, bool expected)
    {
        (PortType, object)[] inputs = b is { } second
            ? [(GraphValues.Bool, a), (GraphValues.Bool, second)]
            : [(GraphValues.Bool, a)];

        Assert.Equal(expected, Evaluate<bool>(GraphValues.Logic,
            new LogicSettings(operation), GraphValues.Bool, inputs));
    }

    /// <summary>Dividing by zero gives zero instead of a value that spreads through the graph.</summary>
    [Theory]
    [InlineData(MathOperation.Add, 8)]
    [InlineData(MathOperation.Subtract, 4)]
    [InlineData(MathOperation.Multiply, 12)]
    [InlineData(MathOperation.Divide, 3)]
    [InlineData(MathOperation.Min, 2)]
    [InlineData(MathOperation.Max, 6)]
    public void Math_Calculates(MathOperation operation, float expected)
    {
        Assert.Equal(expected, Evaluate<float>(GraphValues.Math, new MathSettings(operation, 2), GraphValues.Float,
            (GraphValues.Float, 6f)), 5);
        Assert.Equal(0, Evaluate<float>(GraphValues.Math, new MathSettings(MathOperation.Divide, 0), GraphValues.Float,
            (GraphValues.Float, 6f)), 5);
    }

    /// <summary>Defaults of every kind that can be saved survive saving, and each instance starts with them.</summary>
    [Fact]
    public void Variables_KeepTheirDefaultsAndBelongToOneInstance()
    {
        var graph = new GraphBuilder(types.Registry);
        var flag = graph.Variable(GraphValues.Bool, true);
        var count = graph.Variable(GraphValues.Int, 3);
        var hunger = graph.Variable(GraphValues.Float, 0.5f, name: "Hunger");
        var place = graph.Variable(GraphValues.Vector3, new Vector3(1, 2, 3));
        var target = graph.Variable(GraphValues.Object);
        var instances = types.Instances(graph.Save(), out var diagnostics)!;
        Assert.Empty(diagnostics);
        var (first, second) = (instances.Start(), instances.Start());

        Assert.True(instances.SetVariable(first, count, 4));
        Assert.False(instances.SetVariable(first, count, 4f));
        Assert.False(instances.SetVariable(first, ElementId.New(), 4));
        Assert.True(instances.SetVariableReference(first, target, "pawn"));

        Assert.Equal((4, 3), (instances.GetVariable<int>(first, count), instances.GetVariable<int>(second, count)));
        Assert.True(instances.GetVariable<bool>(second, flag));
        Assert.Equal(0.5f, instances.GetVariable<float>(second, hunger));
        Assert.Equal(new Vector3(1, 2, 3), instances.GetVariable<Vector3>(second, place));
        Assert.Equal("pawn", instances.GetVariableReference<string>(first, target));
        Assert.Null(instances.GetVariableReference<Node>(first, target));
        Assert.Null(instances.GetVariableReference<string>(second, target));
        Assert.Equal(hunger, instances.FindVariable("Hunger"));
        Assert.Null(instances.FindVariable("Thirst"));
    }

    /// <summary>A marker class names a variable by its TypeId.</summary>
    [Fact]
    public void GraphVariableKey_IsTheTypeId() =>
        Assert.Equal(ElementId.Parse("5d0f6d0e-3f0b-4a43-9c55-0a4f0c1d7e21"), GraphVariableKey.Of<HungerKey>());

    [TypeId("5d0f6d0e-3f0b-4a43-9c55-0a4f0c1d7e21")]
    sealed class HungerKey : IGraphVariableKey;

    T Evaluate<T>(NodeType type, object settings, PortType result, params (PortType Type, object Value)[] inputs)
        where T : unmanaged
    {
        var graph = new GraphBuilder(types.Registry);
        var node = graph.Add(type, settings);
        for (var i = 0; i < inputs.Length; i++)
        {
            graph.Read(graph.Variable(inputs[i].Type, inputs[i].Value), node, i);
        }
        var output = graph.Output(result, node, 2);
        var instances = types.Instances(graph.Save(), out var diagnostics)!;
        Assert.Empty(diagnostics);
        return instances.Graph.ReadOutput<T>(instances.Context, instances.Buffer, instances.Start(), output);
    }
}
