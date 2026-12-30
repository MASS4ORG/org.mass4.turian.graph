using System.Numerics;
using System.Text.Json;

namespace Turian.Engine.Graph;

/// <summary>How two numbers compare.</summary>
public enum NumberComparison
{
    /// <summary>Equal, apart from rounding.</summary>
    Equal,

    /// <summary>Different by more than rounding.</summary>
    NotEqual,

    /// <summary>Above the other.</summary>
    Greater,

    /// <summary>At or above the other.</summary>
    GreaterOrEqual,

    /// <summary>Below the other.</summary>
    Less,

    /// <summary>At or below the other.</summary>
    LessOrEqual,
}

/// <summary>What a <see cref="GraphValues.Logic"/> node computes.</summary>
public enum LogicOperation
{
    /// <summary>Every connected input is true.</summary>
    And,

    /// <summary>Any connected input is true.</summary>
    Or,

    /// <summary>Input a is false.</summary>
    Not,
}

/// <summary>What a <see cref="GraphValues.Math"/> node computes from its inputs a and b.</summary>
public enum MathOperation
{
    /// <summary>a + b.</summary>
    Add,

    /// <summary>a - b.</summary>
    Subtract,

    /// <summary>a × b.</summary>
    Multiply,

    /// <summary>a ÷ b, or 0 when b is 0.</summary>
    Divide,

    /// <summary>The lower one.</summary>
    Min,

    /// <summary>The higher one.</summary>
    Max,
}

/// <summary>The settings of a <see cref="GraphValues.Compare"/> node.</summary>
/// <param name="Comparison">How a compares with b.</param>
/// <param name="Value">Used for b while nothing connects to it.</param>
public sealed record CompareSettings(NumberComparison Comparison, float Value);

/// <summary>The settings of a <see cref="GraphValues.Logic"/> node.</summary>
/// <param name="Operation">What it computes.</param>
public sealed record LogicSettings(LogicOperation Operation);

/// <summary>The settings of a <see cref="GraphValues.Math"/> node.</summary>
/// <param name="Operation">What it computes.</param>
/// <param name="Value">Used for b while nothing connects to it.</param>
public sealed record MathSettings(MathOperation Operation, float Value);

/// <summary>
/// The value types of graph variables and the basic nodes over them, which every session has. States, behavior trees
/// and dataflow of one graph read the same variables through them.
/// </summary>
public sealed class GraphValues : IDataflowModule, IStateModule
{
    const double Tolerance = 1e-6;

    static readonly StableId First = Id("33a990dc-491a-4a83-96d6-3eb6eb1c27c0");
    static readonly StableId Second = Id("b6192a81-86a4-42e7-aa98-b9f1236447b5");
    static readonly StableId Result = Id("ef3a9a50-0728-4d7e-a932-3378975a1898");

    /// <summary>A <see cref="bool"/>.</summary>
    public static PortType Bool { get; } = new(Id("e204254b-11cd-4d2e-81b5-5e40b25a5b02"), "Bool")
    {
        ValueSerializer = new JsonTypeInfoSerializer<bool>(GraphValuesJson.Default.Boolean),
    };

    /// <summary>An <see cref="int"/>; it converts to <see cref="Float"/> where one is needed.</summary>
    public static PortType Int { get; } = new(Id("d23e73c2-6165-49e2-b1b4-7420f0623f32"), "Int")
    {
        ValueSerializer = new JsonTypeInfoSerializer<int>(GraphValuesJson.Default.Int32),
    };

    /// <summary>A <see cref="float"/>.</summary>
    public static PortType Float { get; } = new(Id("555a2c59-cf50-440f-aee3-a2ec517b4190"), "Float")
    {
        ValueSerializer = new JsonTypeInfoSerializer<float>(GraphValuesJson.Default.Single),
    };

    /// <summary>A <see cref="System.Numerics.Vector3"/>, saved as three numbers.</summary>
    public static PortType Vector3 { get; } = new(Id("32d1de3f-22dd-4d38-8abd-e48937d73017"), "Vector3")
    {
        ValueSerializer = new Vector3Serializer(),
    };

    /// <summary>A reference to any host object, such as a target; it is never saved.</summary>
    public static PortType Object { get; } = new(Id("9b968884-0e28-400d-8977-f30f8ea19e4a"), "Object");

    /// <summary>Compares two numbers; its payload is a <see cref="CompareSettings"/>.</summary>
    public static NodeType Compare { get; } = new(Id("0541650a-6af3-426a-83d2-6e06ee0e2a38"), "Compare",
        [In(First, "a", Float), In(Second, "b", Float), Out(Bool)])
    {
        PayloadSerializer = new JsonTypeInfoSerializer<CompareSettings>(GraphValuesJson.Default.CompareSettings),
        DefaultPayload = static () => new CompareSettings(NumberComparison.Greater, 0),
    };

    /// <summary>Combines two flags; its payload is a <see cref="LogicSettings"/>.</summary>
    public static NodeType Logic { get; } = new(Id("ad363c4d-f072-47ee-b467-cf68111e9b04"), "Logic",
        [In(First, "a", Bool), In(Second, "b", Bool), Out(Bool)])
    {
        PayloadSerializer = new JsonTypeInfoSerializer<LogicSettings>(GraphValuesJson.Default.LogicSettings),
        DefaultPayload = static () => new LogicSettings(LogicOperation.And),
    };

    /// <summary>Calculates with two numbers; its payload is a <see cref="MathSettings"/>.</summary>
    public static NodeType Math { get; } = new(Id("d78bd3f9-7b6f-4f4f-9a9f-4e1e60136520"), "Math",
        [In(First, "a", Float), In(Second, "b", Float), Out(Float)])
    {
        PayloadSerializer = new JsonTypeInfoSerializer<MathSettings>(GraphValuesJson.Default.MathSettings),
        DefaultPayload = static () => new MathSettings(MathOperation.Add, 0),
    };

    /// <summary>A state transition that fires while its <see cref="Bool"/> input is true.</summary>
    public static NodeType When { get; } =
        StateNodes.CreateGuardedTransition(Id("c14353fe-5f56-461b-a7c1-52563077364d"), "When", Bool.Id);

    /// <summary>The value types, in the order tools list them.</summary>
    public static IReadOnlyList<PortType> Types { get; } = [Bool, Int, Float, Vector3, Object];

    /// <summary>Whether two numbers compare as asked; numbers a rounding error apart are equal.</summary>
    public static bool Holds(NumberComparison comparison, double a, double b) => comparison switch
    {
        NumberComparison.Equal => System.Math.Abs(a - b) <= Tolerance,
        NumberComparison.NotEqual => System.Math.Abs(a - b) > Tolerance,
        NumberComparison.Greater => a > b,
        NumberComparison.GreaterOrEqual => a >= b,
        NumberComparison.Less => a < b,
        _ => a <= b,
    };

    /// <inheritdoc />
    public void Register(GraphTypeRegistry registry)
    {
        ArgumentNullException.ThrowIfNull(registry);
        StateNodes.Register(registry);
        foreach (var type in Types)
        {
            registry.PortTypes.Register(type);
        }
        foreach (var type in new[] { Compare, Logic, Math, When })
        {
            registry.NodeTypes.Register(type);
        }
        StateNodes.AddTransitionMigration(registry, When.Id);
    }

    /// <inheritdoc />
    public void ConfigureDataflow(DataflowSemantics semantics)
    {
        ArgumentNullException.ThrowIfNull(semantics);
        semantics
            .AddValueType<bool>(Bool.Id)
            .AddValueType<int>(Int.Id)
            .AddValueType<float>(Float.Id)
            .AddValueType<Vector3>(Vector3.Id)
            .AddReferenceType<object>(Object.Id)
            .AddCoercion<int, float>(Int.Id, Float.Id, static value => value)
            .AddNode(Compare.Id, new DataflowNode(static context =>
            {
                var settings = context.Payload as CompareSettings ?? new(NumberComparison.Equal, 0);
                context.Write(2, Holds(settings.Comparison, context.Read<float>(0), Second(context, settings.Value)));
            }))
            .AddNode(Logic.Id, new DataflowNode(static context => context.Write(2, Combine(context))))
            .AddNode(Math.Id, new DataflowNode(static context =>
            {
                var settings = context.Payload as MathSettings ?? new(MathOperation.Add, 0);
                context.Write(2,
                    Calculate(settings.Operation, context.Read<float>(0), Second(context, settings.Value)));
            }));

        static float Second(DataflowContext context, float value) =>
            context.IsConnected(1) ? context.Read<float>(1) : value;
    }

    /// <inheritdoc />
    public void ConfigureState(StateSemantics semantics)
    {
        ArgumentNullException.ThrowIfNull(semantics);
        semantics.AddTransition(When.Id, GuardedTransition.Instance);
    }

    static bool Combine(DataflowContext context)
    {
        var operation = (context.Payload as LogicSettings)?.Operation ?? LogicOperation.And;
        return operation switch
        {
            LogicOperation.Not => !context.Read<bool>(0),
            LogicOperation.Or => context.Read<bool>(0) || context.Read<bool>(1),
            // An input nothing connects to does not count, instead of making the result false.
            _ => (!context.IsConnected(0) || context.Read<bool>(0)) &&
                 (!context.IsConnected(1) || context.Read<bool>(1)),
        };
    }

    static float Calculate(MathOperation operation, float a, float b) => operation switch
    {
        MathOperation.Add => a + b,
        MathOperation.Subtract => a - b,
        MathOperation.Multiply => a * b,
        MathOperation.Divide => MathF.Abs(b) > 0 ? a / b : 0,
        MathOperation.Min => MathF.Min(a, b),
        _ => MathF.Max(a, b),
    };

    static StableId Id(string value) => StableId.Parse(value);

    static PortDeclaration In(StableId key, string name, PortType type) => PortDeclaration.Input(key, name, type.Id);

    static PortDeclaration Out(PortType type) => PortDeclaration.Output(Result, "result", type.Id);

    sealed class Vector3Serializer : IValueSerializer
    {
        public void Write(Utf8JsonWriter writer, object? value)
        {
            var vector = (Vector3)value!;
            writer.WriteStartArray();
            writer.WriteNumberValue(vector.X);
            writer.WriteNumberValue(vector.Y);
            writer.WriteNumberValue(vector.Z);
            writer.WriteEndArray();
        }

        public object? Read(JsonElement element) => element.GetArrayLength() == 3
            ? new Vector3(element[0].GetSingle(), element[1].GetSingle(), element[2].GetSingle())
            : throw new JsonException("A vector has three numbers.");
    }
}

/// <summary>The JSON contract of values and settings, generated so that native builds can read it.</summary>
[JsonSourceGenerationOptions(UseStringEnumConverter = true)]
[JsonSerializable(typeof(bool))]
[JsonSerializable(typeof(int))]
[JsonSerializable(typeof(float))]
[JsonSerializable(typeof(CompareSettings))]
[JsonSerializable(typeof(LogicSettings))]
[JsonSerializable(typeof(MathSettings))]
sealed partial class GraphValuesJson : JsonSerializerContext;
