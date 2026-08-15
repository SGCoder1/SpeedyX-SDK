using DOS.SDK.Build.Binary;
using DOS.SDK.Build.Binary.Sections;
using DOS.SDK.Build.Parsing;
using DOS.SDK.Build.Syntax.Intermediate;
using Mono.Cecil.Cil;
using SysExtensions;
using System.Collections.Generic;
using System.Diagnostics;
using System.Reflection.Metadata.Ecma335;

namespace IL2SG16
{
    internal delegate void ILCodeHandler(
        Instruction ilInstruction,
        Stack<ValueNode> stack,
        List<SGAssemblyInstruction> instructions);

    internal static class ILOptimizedMapper
    {
        internal static Dictionary<Code, ILCodeHandler> Map = new()
        {
            // how come discards don't work?
            [Code.Nop] = (_, _, list) => optimized_pure_mne(list, "nop"),
            [Code.Ret] = (_, _, list) => optimized_pure_mne(list, "ret"),
            [Code.Stloc_0] = (_, _, list) => optimized_stloc(list, 0),
            [Code.Stloc_1] = (_, _, list) => optimized_stloc(list, 1),
            [Code.Stloc_2] = (_, _, list) => optimized_stloc(list, 2),
            [Code.Stloc_3] = (_, _, list) => optimized_stloc(list, 3),
            [Code.Ldstr] = (inst, stack, _) => optimized_ldstr(inst, stack),
        };

        private static void optimized_pure_mne(List<SGAssemblyInstruction> list, string mne) => list.Add(new(mne));
        
        private static void optimized_ldstr(Instruction inst, Stack<ValueNode> stack)
        {
            BuildParser parser = BuildParser.Active;
            int num = parser.GetGenericNumber<SGAssemblyString>();
            string? value = inst.Operand.ToString();

            Debug.Assert(value != null, "Is the instruction or the operand null?");

            SGAssemblyString str = new($"str{(num == 0 ? "" : num)}", value);
            str.Resolve(parser.GetCurrentDataOffset());
            parser.Data.Add(str);

            stack.Push(new AnyValueNode(str.Name, IROffsetAttribute.dtsect, (uint)str.Address));
        }

        private static void optimized_stloc(List<SGAssemblyInstruction> list, int index) => 
            list.Add(new("mv", $"[sp-{4 * index}]", AsmCallingConvention.Normal.ret_val.ToLowerString()));
    }
}
