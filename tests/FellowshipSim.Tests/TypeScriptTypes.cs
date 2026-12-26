using System.Collections;
using System.Reflection;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using FellowshipSim.Core.Engine;

namespace FellowshipSim.Tests;

internal static class TypeScriptTypes
{
    private static readonly NullabilityInfoContext Nullability = new();

    public static string Of(Type root)
    {
        var text = new StringBuilder();
        var written = new HashSet<Type>();
        var waiting = new Queue<Type>([root]);
        while (waiting.TryDequeue(out var type))
        {
            if (!written.Add(type)) continue;
            if (text.Length > 0) text.Append('\n');
            text.Append("export interface ").Append(type.Name).Append(" {\n");
            foreach (var property in type.GetProperties(BindingFlags.Public | BindingFlags.Instance))
            {
                if (property.GetCustomAttribute<JsonIgnoreAttribute>() != null || property.GetIndexParameters().Length > 0) continue;
                var optional = Nullability.Create(property).ReadState == NullabilityState.Nullable;
                text.Append("  ").Append(JsonNamingPolicy.CamelCase.ConvertName(property.Name)).Append(optional ? "?: " : ": ")
                    .Append(NameOf(property.PropertyType, waiting)).Append('\n');
            }
            text.Append("}\n");
        }
        return text.ToString();
    }

    private static string NameOf(Type type, Queue<Type> waiting)
    {
        type = Nullable.GetUnderlyingType(type) ?? type;
        if (type == typeof(string) || type == typeof(RunSeed)) return "string";
        if (type == typeof(bool)) return "boolean";
        if (type == typeof(double) || type == typeof(int)) return "number";
        if (type.IsEnum) return string.Join(" | ", Enum.GetNames(type).Select(n => $"'{n}'"));
        if (type.IsGenericType && type.GetGenericTypeDefinition() == typeof(IReadOnlyDictionary<,>))
        {
            return $"Record<string, {NameOf(type.GetGenericArguments()[1], waiting)}>";
        }
        if (type.IsGenericType && type.IsAssignableTo(typeof(IEnumerable))) return NameOf(type.GetGenericArguments()[0], waiting) + "[]";
        waiting.Enqueue(type);
        return type.Name;
    }
}
