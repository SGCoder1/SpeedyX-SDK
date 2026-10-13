using DOS.SDK.Build.Parsing;
using DOS.SDK.Build.Syntax.Intermediate;
using System;
using System.Collections.Generic;

namespace ilcmp
{
    internal static class VirtualStack
    {
        internal static string? ResolveParameter(Stack<ValueNode> stack)
        {
            ValueNode node = stack.Pop();
            if (node is AnyValueNode a)
            {
                if (a.OffsetAttribute == IROffsetAttribute.dtsect)
                {
                    var obj = BuildParser.Active.Data.Find(m => m.TryGetAddress(out int addr) && addr == a.Offset);
                    return obj == null ? throw new InvalidOperationException($"Unable to find a label with offset {a.Offset}.") : $"[{obj.Name}]";
                }

                return a.Value.ToString();
            }

            return null;
        }
    }
}
