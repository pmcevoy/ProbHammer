using System.Globalization;
using System.Text.Json.Nodes;
using Acornima;
using Acornima.Ast;

namespace ProbHammer.Tools.WarmindSnapshot;

/// <summary>Converts every variable initializer that is a purely static literal tree to JSON, without running any bundle code.</summary>
public static class StaticLiteralWalker
{
    public static IReadOnlyList<JsonNode> StaticInitializers(string bundleSource)
    {
        var parser = new Parser(new ParserOptions { Tolerant = true });
        Node root;
        try
        {
            root = parser.ParseModule(bundleSource);
        }
        catch (ParseErrorException)
        {
            root = parser.ParseScript(bundleSource);
        }

        var results = new List<JsonNode>();
        var stack = new Stack<Node>();
        stack.Push(root);
        while (stack.Count > 0)
        {
            var node = stack.Pop();
            if (node is VariableDeclarator { Init: { } init } && init is ObjectExpression or ArrayExpression
                && TryConvert(init, out var json))
            {
                results.Add(json!);
                continue;
            }

            foreach (var child in node.ChildNodes)
                stack.Push(child);
        }

        return results;
    }

    public static bool TryConvert(Node node, out JsonNode? json)
    {
        json = null;
        switch (node)
        {
            case ObjectExpression obj:
                var jsonObject = new JsonObject();
                foreach (var member in obj.Properties)
                {
                    if (member is not Property { Computed: false, Kind: PropertyKind.Init, Method: false } property)
                        return false;
                    var key = property.Key switch
                    {
                        Identifier id => id.Name,
                        StringLiteral s => s.Value,
                        NumericLiteral n => n.Value.ToString(CultureInfo.InvariantCulture),
                        _ => null,
                    };
                    if (key is null || !TryConvert(property.Value, out var value))
                        return false;
                    jsonObject[key] = value;
                }

                json = jsonObject;
                return true;

            case ArrayExpression array:
                var jsonArray = new JsonArray();
                foreach (var element in array.Elements)
                {
                    if (element is null || !TryConvert(element, out var value))
                        return false;
                    jsonArray.Add(value);
                }

                json = jsonArray;
                return true;

            case StringLiteral s:
                json = JsonValue.Create(s.Value);
                return true;

            case NumericLiteral n:
                json = NumberNode(n.Value);
                return true;

            case BooleanLiteral b:
                json = JsonValue.Create(b.Value);
                return true;

            case NullLiteral:
                return true;

            case UnaryExpression { Operator: Operator.LogicalNot, Argument: NumericLiteral bang }:
                json = JsonValue.Create(bang.Value == 0);
                return true;

            case UnaryExpression { Operator: Operator.UnaryNegation, Argument: NumericLiteral negated }:
                json = NumberNode(-negated.Value);
                return true;

            case TemplateLiteral { Expressions.Count: 0 } template:
                json = JsonValue.Create(string.Concat(template.Quasis.Select(q => q.Value.Cooked)));
                return true;

            default:
                return false;
        }
    }

    private static JsonNode NumberNode(double value) =>
        value == Math.Floor(value) && Math.Abs(value) < long.MaxValue
            ? JsonValue.Create((long)value)
            : JsonValue.Create(value);
}
