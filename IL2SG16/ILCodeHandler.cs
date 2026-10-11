using DOS.SDK.Build.Binary;
using DOS.SDK.Build.Binary.Sections;
using DOS.SDK.Build.BuildResources;
using DOS.SDK.Build.Parsing;
using DOS.SDK.Build.Syntax.Intermediate;
using DOS.SDK.Runtime.Processor;
using Mono.Cecil.Cil;
using SysExtensions;
using System.Collections.Generic;
using System.Diagnostics;
using System.Reflection.Metadata;
using Instruction = Mono.Cecil.Cil.Instruction;


namespace IL2SG16
{
    internal delegate void ILCodeHandler(
        Instruction ilInstruction,
        Stack<ValueNode> stack,
        List<SGAssemblyCodeObject> instructions);

    internal delegate void ILCodeHandlerW(
        ILOperandInfo operandInfo,
        Stack<ValueNode> evaluationStack,
        BlockNode irBlock);

    internal static class ILMapper
    {
        internal static Dictionary<ILOpCode, ILCodeHandlerW> Map = new()
        {
            [ILOpCode.Nop] = (_, _, block) => __pure_nop(block),
            [ILOpCode.Ret] = (_, eval, block) => __pure_ret(eval, block),
            [ILOpCode.Add] = (_, eval, block) => __op_arith(IRMnemonic.add, eval, block),
            [ILOpCode.Sub] = (_, eval, block) => __op_arith(IRMnemonic.sub, eval, block),
            [ILOpCode.Mul] = (_, eval, block) => __op_arith(IRMnemonic.mult, eval, block),
            [ILOpCode.Div] = (_, eval, block) => __op_arith(IRMnemonic.div, eval, block),        
        };

        private static void __pure_nop(BlockNode block) => block.Instructions.Add(new MnemonicInstructionNode(IRMnemonic.noopr));

        private static void __pure_ret(Stack<ValueNode> evaluation, BlockNode block)
        {
            evaluation.TryPop(out ValueNode? node);
            block.Instructions.Add(new UnaryInstructionNode(IRMnemonic.ret, node));
        }

        private static void __op_arith(IRMnemonic mne, Stack<ValueNode> evaluation, BlockNode block)
        {
            switch (mne)
            {
                case IRMnemonic.add:
                case IRMnemonic.sub:
                case IRMnemonic.mult:
                case IRMnemonic.div:
                    break;
                default:
                    ExceptionHelpers.ThrowInternal_BadIRMne();
                    break;
            }

            if (!evaluation.TryPop(out var value1) || !evaluation.TryPop(out var value2))
            {
                DiagnosticHelpers.WriteBadEvalReadCount();
                return;
            }

            block.Instructions.Add(new BinaryInstructionNode(mne, value2, value1));
            evaluation.Push(value2);
        }
    }



    internal static class ILOptimizedMapper
    {
        internal static Dictionary<Code, ILCodeHandler> Map = new()
        {
            // how come discards don't work?
            [Code.Nop] = (_, _, list) => optimized_pure_mne(list, MnemonicOpcode.NOP),
            [Code.Ret] = (_, _, list) => optimized_pure_mne(list, MnemonicOpcode.RET),
            [Code.Stloc_0] = (_, _, list) => optimized_stloc(list, 0),
            [Code.Stloc_1] = (_, _, list) => optimized_stloc(list, 1),
            [Code.Stloc_2] = (_, _, list) => optimized_stloc(list, 2),
            [Code.Stloc_3] = (_, _, list) => optimized_stloc(list, 3),
            [Code.Ldstr] = (inst, stack, _) => optimized_ldstr(inst, stack),
        };

        private static void optimized_pure_mne(List<SGAssemblyCodeObject> list, MnemonicOpcode mne) => list.Add(new SGAssemblyInstruction(mne));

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

        private static void optimized_stloc(List<SGAssemblyCodeObject> list, int index) =>
            list.Add(new SGAssemblyInstruction(MnemonicOpcode.MV, $"[sp-{4 * index}]", AsmCallingConvention.Normal.ret_val.ToLowerString()));
    }
}
