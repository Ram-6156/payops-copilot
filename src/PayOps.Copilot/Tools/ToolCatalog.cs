using System.ComponentModel;
using System.Reflection;
using Microsoft.Extensions.AI;

namespace PayOps.Copilot.Tools;

/// <summary>One place that turns the tool classes into AI tools, so the agent and the MCP server expose the same set.</summary>
public static class ToolCatalog
{
    public static IEnumerable<MethodInfo> ToolMethods(Type toolClass) =>
        toolClass.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
            .Where(m => m.GetCustomAttribute<DescriptionAttribute>() is not null);

    public static IList<AITool> For(params object[] toolInstances) =>
        toolInstances.SelectMany(t => ToolMethods(t.GetType()).Select(m => (AITool)AIFunctionFactory.Create(m, t))).ToList();
}
