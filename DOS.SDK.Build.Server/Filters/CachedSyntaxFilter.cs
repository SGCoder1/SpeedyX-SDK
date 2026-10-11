using DOS.SDK.Build.Binary;
using DOS.SDK.Build.BuildResources;
using DOS.SDK.Build.Syntax;
using DOS.SDK.Build.Syntax.Intermediate;
using DOS.SDK.Build.Syntax.Noding;
using DOS.SDK.Build.Syntax.Stream;
using SysExtensions;
using System;

namespace DOS.SDK.Build.Server.Filters
{
    internal sealed class CachedSyntaxFilter
    {
        private readonly UriSyntaxDocument m_document;

        internal CachedSyntaxFilter(UriSyntaxDocument document) => m_document = document;

        internal SourceSyntaxItem FilterByPositionAsItem(uint line, uint startChar)
        {
            var nodes = m_document.tree.RawValues;
            for (int i = 0; i < nodes.Length; i++)
            {
                Node node = nodes[i];
                if (Recurse(node, line, startChar, out SourceSyntaxItem item))
                {
                    return item;
                }
            }

            return null!;
        }

        internal FilterEntry FilterByPosition(uint line, uint startChar)
        {
            for (uint i = 0; i < m_document.tree.Length; i++)
            {
                Node bigNode = m_document.tree[i];
                FilterEntry entry = default;

                switch (bigNode)
                {
                    case TypeDeclarationNode t:
                        {
                            FieldDeclarationNode[] fields = [.. t.Fields.Where(m => IsPositionOnOrAfter(m, line, startChar))];
                            MethodDeclarationNode[] methods = [.. t.Methods.Where(m => FindScope(m, line, startChar, true, out Node _))];

                            if (fields.Length + methods.Length == 0)
                            {
                                // not in scope, GET OUT!!!!
                                continue;
                            }

                            if (methods.Length > 0)
                            {
                                entry.context |= FilterCompletionContext.InsideMethod;
                                entry.methodIndex = t.Methods.IndexOf(methods[0]);
                            }

                            entry.context |= FilterCompletionContext.InsideObject;
                            entry.cache = CacheReader.Active.GetClass(t.Identifier.Name);
                            CacheReader.Active.ClearLocalDefinitions();
                            return entry;
                        }

                    case MethodDeclarationNode m:
                        {
                            if (m.IsExternal || !FindScope(m, line, startChar, false, out SourceSyntaxItem item))
                            {
                                continue;
                            }

                            switch (item)
                            {
                                case MemberAccessNode: entry.context |= FilterCompletionContext.MemberAccess; break;
                                case IncompleteStatementNode ic:
                                    {
                                        if (ic.IsNode(out MemberAccessNode ma))
                                            entry.context |= FilterCompletionContext.MemberAccess;

                                        if (ic.IsNode(out MethodCallStatementNode mc))
                                            entry.context |= FilterCompletionContext.MethodCall;

                                        break;
                                    }
                            }

                            MethodCallCache call = new() { name = m.Name };
                            entry.context |= FilterCompletionContext.InsideMethod;
                            entry.cache = CacheReader.Active.GetMethod(call, out _);
                            CacheReader.Active.ClearLocalDefinitions();
                            return entry;
                        }
                }
            }

            return default;
        }

        internal ClassCache FilterMemberAccess(uint line, uint startChar)
        {
            FilterEntry filtered = FilterByPosition(line, startChar);
            CacheReader reader = CacheReader.Active;

            if (filtered.cache is MethodCache method)
            {
                reader.WriteCurrentClass(method.declType.name);
                reader.WriteParameters(method.parameters);
                ExtractedNodeInfo info = ResolveCache_MA(method.body, line, startChar);
                if (info.IsDefault())
                    return default;

                reader.ClearLocalDefinitions();
                reader.ResetCurrentClass();
                return reader.GetClass(info.left.dataType.name!);
            }

            if (filtered.cache is ClassCache type)
            {
                reader.WriteCurrentClass(type.name);
                for (int i = 0; i < type.methods.Length; i++)
                {
                    MethodCache func = type.methods[i];
                    reader.WriteParameters(func.parameters);

                    ExtractedNodeInfo info = ResolveCache_MA(func.body, line, startChar);
                    if (!info.IsDefault())
                    {
                        reader.ResetCurrentClass();
                        return reader.GetClass(info.left.dataType.name!);
                    }

                    reader.ClearLocalDefinitions();
                }
            }

            return default;
        }

        internal MethodFilterEntry FilterMethodCall(uint line, uint startChar)
        {
            FilterEntry filtered = FilterByPosition(line, startChar);
            CacheReader reader = CacheReader.Active;

            if (filtered.cache is MethodCache method)
            {
                reader.WriteParameters(method.parameters);
                ExtractedNodeInfo info = ResolveCache_MC(method.body, line, startChar, out var call);
                if (!info.IsDefault())
                {
                    reader.ResetCurrentClass();

                    MethodCallCache callCache = new()
                    {
                        declType = info.left.dataType,
                        name = info.left.identifier
                    };

                    return new() { cache = reader.GetMethod(callCache, out _), foundNode = call };
                }

                reader.ClearLocalDefinitions();
            }

            if (filtered.cache is ClassCache type)
            {
                reader.WriteCurrentClass(type.name);
                for (int i = 0; i < type.methods.Length; i++)
                {
                    MethodCache func = type.methods[i];
                    reader.WriteParameters(func.parameters);

                    ExtractedNodeInfo info = ResolveCache_MC(func.body, line, startChar, out var call);
                    if (!info.IsDefault())
                    {
                        reader.ResetCurrentClass();
                        return new() { cache = reader.GetMethod(info.left.identifier, true), foundNode = call };
                    }

                    reader.ClearLocalDefinitions();
                }
            }

            return default;
        }

        internal ICache FilterSymbol(uint line, uint startChar, out bool stringConstant)
        {
            SourceSyntaxItem item = FilterByPositionAsItem(line, startChar);
            FilterEntry entry = FilterByPosition(line, startChar);

            stringConstant = item is StringConstantToken;
            if (item.IsTextSymbol(TextSymbol.GetSize))
            {
                return CacheManager.Int.Value;
            }

            if (item is OperatorNode op)
            {
                if (op.Symbol == TextSymbol.New)
                {
                    return CacheReader.Active.GetOperator(op.ArraySpecified ? OperatorKind.NewArray : OperatorKind.New, true);
                }

                return CacheReader.Active.GetOperator((OperatorKind)(op.Symbol - TextSymbol.Assignment) + 2);
            }

            return Resolve(item, entry, line, startChar);
        }

        private static bool Recurse(SourceSyntaxItem item, uint line, uint startChar, out SourceSyntaxItem found)
        {
            switch (item)
            {
                case OperatorNode op:
                    {
                        ReadOnlySpan<SourceSyntaxItem> values = op.GetChildren();
                        if (values[0].IsPositionOnOrAfter(line, startChar))
                        {
                            found = null!;
                            return true;
                        }

                        if (values[1].IsPositionOnOrAfter(line, startChar))
                        {
                            found = item;
                            return true;
                        }

                        break;
                    }

                case MemberAccessNode:
                case DataTypeNode:
                case Token:
                    {
                        if (item.IsPositionOnOrAfter(line, startChar))
                        {
                            found = item;
                            return true;
                        }

                        break;
                    }

                case Node node:
                    {
                        var values = node.GetChildren();
                        foreach (var value in values)
                        {
                            if (Recurse(value, line, startChar, out found))
                            {
                                return true;
                            }
                        }

                        break;
                    }
            }

            found = null!;
            return false;
        }

        private static ICache Resolve(SourceSyntaxItem item, FilterEntry entry, uint line, uint startChar)
        {
            CacheReader reader = CacheReader.Active;
            switch (item)
            {
                case BoolConstantToken: return CacheManager.Bool.Value;
                case CharConstantToken: return CacheManager.Char.Value;
                case IntConstantToken: return CacheManager.Int.Value;
                case StringConstantToken: return CacheManager.ToPointer(in CacheManager.Char.Value);

                case Token token:
                    {
                        switch (entry.cache)
                        {
                            case MethodCache m: reader.CopyLocalInfo(m); break;
                            case ClassCache c:
                                {
                                    reader.SaveCurrentClass();
                                    reader.WriteCurrentClass(c.name);

                                    for (int i = 0; i < c.methods.Length; i++)
                                    {
                                        MethodCache m = c.methods[i];
                                        if (FindScope(m.body, line, startChar, false, out _))
                                        {
                                            reader.CopyLocalInfo(m);
                                            break;
                                        }
                                    }

                                    break;
                                }
                        }

                        ICache result = null!;
                        ReadOnlySpan<LocalVariableCache> locals = reader.GetLocalDefinitionsRaw();
                        ReadOnlySpan<FieldCache> fields = [.. reader.GetFields(reader.CurrentClass.name), .. reader.GetGlobalFields()];
                        ReadOnlySpan<MethodCache> methods = reader.GetOverloads(token.Name);

                        switch (reader.GetDefinition(token.Name, out TypeCache[] dataTypes))
                        {
                            case FindMode.Class: return dataTypes[0];
                        }

                        for (int i = 0; i < locals.Length; i++)
                        {
                            if (locals[i].name == token.Name)
                            {
                                result = locals[i];
                                break;
                            }
                        }

                        for (int i = 0; i < fields.Length; i++)
                        {
                            if (fields[i].name == token.Name)
                            {
                                result = fields[i];
                                break;
                            }
                        }

                        for (int i = 0; i < methods.Length; i++)
                        {
                            if (methods[i].name == token.Name)
                            {
                                result = methods[i];
                                break;
                            }
                        }

                        reader.RestoreCurrentClass();
                        reader.ClearLocalDefinitions();
                        return result;
                    }

                case MemberAccessNode access:
                    {
                        switch (entry.cache)
                        {
                            case MethodCache m: reader.CopyLocalInfo(m); break;
                            case ClassCache c:
                                {
                                    for (int i = 0; i < c.methods.Length; i++)
                                    {
                                        MethodCache m = c.methods[i];
                                        if (FindScope(m.body, line, startChar, false, out _))
                                        {
                                            reader.CopyLocalInfo(m);
                                            break;
                                        }
                                    }

                                    break;
                                }
                        }

                        NodeHelper.ResolveMemberAccess(access, out var right, out var left, out _);
                        if (access.StartChar + left.identifier.Length >= startChar)
                        {
                            reader.ClearLocalDefinitions();
                            return Resolve(new IdentifierToken(left.identifier, access.Line, access.StartChar), entry, line, startChar);
                        }

                        if (right.IsDefault())
                        {
                            reader.ClearLocalDefinitions();
                            return null!;
                        }

                        if (access.StartChar + left.identifier.Length + right.identifier.Length >= startChar)
                        {
                            var fields = reader.GetFields(left.dataType.name);
                            for (int i = 0; i < fields.Length; i++)
                            {
                                if (fields[i].name == right.identifier)
                                {
                                    reader.ClearLocalDefinitions();
                                    return fields[i];
                                }
                            }
                        }

                        reader.ClearLocalDefinitions();
                        return null!;
                    }

                case DataTypeNode dtnode:
                    {
                        try
                        {
                            TypeCache cache = CacheManager.GetTypeFromNode(dtnode);
                            if (!cache.IsFunctionPointer)
                            {
                                cache = CacheManager.GetRawElemType(in cache);
                            }

                            return cache;
                        }
                        catch
                        {
                            return null!;
                        }
                    }

                default: return null!;
            }
        }

        private static bool FindScope(ReadOnlySpan<StatementNode> nodes, uint line, uint startChar, bool resolveDuringEnumeration, out Node node)
        {
            for (int i = 0; i < nodes.Length; i++)
            {
                switch (nodes[i])
                {
                    case ConditionStatementNode c:
                        {
                            if (c.IsPositionOnOrAfter(line, startChar) ||
                                FindScope(c.Statements, line, startChar, resolveDuringEnumeration, out _))
                            {
                                node = c;
                                return true;
                            }

                            break;
                        }

                    case VariableDeclarationStatementNode vd:
                        {
                            if (resolveDuringEnumeration)
                            {
                                CacheReader.Active.WriteLocalDefinition(vd);
                            }

                            if (vd.IsPositionOnOrAfter(line, startChar))
                            {
                                node = vd;
                                return true;
                            }

                            break;
                        }

                    case MethodCallStatementNode mc:
                        if (mc.IsPositionOnOrAfter(line, startChar))
                        {
                            node = nodes[i];
                            return true;
                        }

                        break;

                    case ReturnStatementNode:
                    case ExpressionStatementNode:
                    case IncompleteStatementNode:
                        if (nodes[i].IsPositionOnOrAfter(line, startChar))
                        {
                            node = nodes[i];
                            return true;
                        }

                        break;
                }
            }

            node = null!;
            return false;
        }

        private static bool FindScope(MethodDeclarationNode decl, uint line, uint startChar, bool bodyOnly, out SourceSyntaxItem item)
        {
            if (!bodyOnly)
            {
                for (int i = 0; i < decl.Modifiers.Length; i++)
                {
                    if (decl.Modifiers[i].IsPositionOnOrAfter(line, startChar))
                    {
                        item = decl.Modifiers[i];
                        return true;
                    }
                }

                if (decl.ReturnType.IsPositionOnOrAfter(line, startChar))
                {
                    item = decl.ReturnType;
                    return true;
                }

                if (decl.Identifier.IsPositionOnOrAfter(line, startChar))
                {
                    item = decl.Identifier;
                    return true;
                }

                for (int i = 0; i < decl.Parameters.Length; i++)
                {
                    ParameterNode param = decl.Parameters[i];
                    if (param.IsPositionOnOrAfter(line, startChar))
                    {
                        item = param;
                        return true;
                    }
                }
            }

            for (int i = 0; i < decl.Body.Length; i++)
            {
                StatementNode statement = decl.Body[i];
                switch (statement)
                {
                    case ConditionStatementNode cond:
                        {
                            if (FindScope(cond, line, startChar, bodyOnly, out var node))
                            {
                                item = node;
                                return true;
                            }

                            break;
                        }

                    default:
                        {
                            if (IsPositionOnOrAfter(statement, line, startChar))
                            {
                                item = statement;
                                return true;
                            }

                            break;
                        }
                }
            }

            item = null!;
            return false;
        }

        private static bool FindScope(MethodDeclarationNode decl, uint line, uint startChar, bool bodyOnly, out Node node)
        {
            if (!bodyOnly)
            {
                for (int i = 0; i < decl.Parameters.Length; i++)
                {
                    ParameterNode param = decl.Parameters[i];
                    if (param.IsPositionOnOrAfter(line, startChar))
                    {
                        node = param;
                        return true;
                    }
                }
            }

            for (int i = 0; i < decl.Body.Length; i++)
            {
                StatementNode statement = decl.Body[i];
                switch (statement)
                {
                    case ConditionStatementNode cond:
                        {
                            if (FindScope(cond, line, startChar, bodyOnly, out node))
                            {
                                return true;
                            }

                            break;
                        }

                    default:
                        {
                            if (IsPositionOnOrAfter(statement, line, startChar))
                            {
                                node = statement;
                                return true;
                            }

                            break;
                        }
                }
            }

            node = null!;
            return false;
        }

        private static bool FindScope(ConditionStatementNode cond, uint line, uint startChar, bool bodyOnly, out Node node)
        {
            if (!bodyOnly)
            {
                for (int i = 0; i < cond.Conditions.Length; i++)
                {
                    BinaryExpressionNode condition = cond.Conditions[i];
                    if (condition.IsPositionOnOrAfter(line, startChar))
                    {
                        node = condition;
                        return true;
                    }
                }
            }

            for (int i = 0; i < cond.Statements.Length; i++)
            {
                StatementNode statement = cond.Statements[i];
                if (statement.IsPositionOnOrAfter(line, startChar))
                {
                    node = statement;
                    return true;
                }
            }

            node = null!;
            return false;
        }

        private static bool IsPositionOnOrAfter(SourceSyntaxItem item, uint line, uint startChar)
        {
            int charBase = item.StartChar;
            if (item.Line >= line && item.StartChar >= startChar)
            {
                return true;
            }

            if (item is Node n)
            {
                int increment = GetNodeChars(n);

                if (item is MethodCallStatementNode)
                    increment++;

                return item.Line >= line && charBase + increment >= startChar;
            }

            return false;
        }

        private static int GetNodeChars(Node node)
        {
            int position = 0;
            foreach (var child in node.GetChildren())
            {
                switch (child)
                {
                    case Token t:
                        position += t.Name.Length;
                        break;

                    case ArgumentNode arg:
                        {
                            if (node is MethodCallStatementNode m &&
                                m.Arguments.IndexOf(arg) != m.Arguments.Length - 1)
                            {
                                position++;
                            }

                            position += GetNodeChars(arg);
                            break;
                        }
                    case Node n:
                        position += GetNodeChars(n);
                        break;
                }
            }

            return position;
        }

        private static ExtractedNodeInfo ResolveCache_MC(ReadOnlySpan<StatementNode> statements, uint line, uint startChar, out MethodCallStatementNode found)
        {
            if (!FindScope(statements, line, startChar, true, out Node node))
            {
                found = null!;
                return default;
            }

            found = null!;
            ExtractedNodeInfo info = default;
            switch (node)
            {
                case VariableDeclarationStatementNode vd:
                    {
                        if (vd.ValueIsNode(out found))
                        {
                            NodeHelper.ResolveVariableDeclaration(vd, out info.left, out _);
                        }

                        break;
                    }
                case MethodCallStatementNode call:
                    found = call;
                    NodeHelper.ResolveMethodCall(call, out _, out info.left, out _, out _);
                    break;

                case IncompleteStatementNode incomplete:
                    {
                        if (incomplete.IsNode(out MethodCallStatementNode call))
                        {
                            found = call;
                            NodeHelper.ResolveMethodCall(call, out var a, out var b, out _, out _);
                            info.left = b.IsDefault() ? a : b;
                        }

                        break;
                    }

                case ExpressionStatementNode exp:
                    {
                        if (exp.IsNode(out AssignmentExpressionNode assign))
                            NodeHelper.ResolveAssignmnet(assign, out _, out info.left, out _, out _);

                        if (exp.IsNode(out UnaryExpressionNode unary))
                            NodeHelper.ResolveUnaryExpression(unary, out info.left, out _, out _, out _);

                        break;
                    }

                case ConditionStatementNode cond:
                    {
                        info = ResolveCache_MC(cond.Statements, line, startChar, out found);
                        break;
                    }
            }

            return info;
        }

        private static ExtractedNodeInfo ResolveCache_MA(ReadOnlySpan<StatementNode> statements, uint line, uint startChar)
        {
            if (!FindScope(statements, line, startChar, true, out Node node))
            {
                return default;
            }

            ExtractedNodeInfo info = default;
            switch (node)
            {
                case IncompleteStatementNode inc:
                    info = ResolveIncomplete(inc);
                    break;

                case VariableDeclarationStatementNode vd:
                    {
                        if (vd.ValueIsNode(out MethodCallStatementNode call))
                        {
                            info.left = ResolveMethodCall_MA(call, line, startChar);
                            break;
                        }

                        NodeHelper.ResolveVariableDeclaration(vd, out info.left, out _);
                        break;
                    }

                case MethodCallStatementNode call:
                    info.left = ResolveMethodCall_MA(call, line, startChar);
                    break;

                case ExpressionStatementNode exp:
                    {
                        if (exp.IsNode(out AssignmentExpressionNode assign))
                        {
                            if (assign.RightIsNode(out MethodCallStatementNode call))
                            {
                                info.left = ResolveMethodCall_MA(call, line, startChar);
                                break;
                            }

                            NodeHelper.ResolveAssignmnet(assign, out _, out info.left, out _, out _);
                        }

                        if (exp.IsNode(out UnaryExpressionNode unary))
                            NodeHelper.ResolveUnaryExpression(unary, out info.left, out _, out _, out _);

                        break;
                    }

                case ConditionStatementNode cond:
                    {
                        info = ResolveCache_MA(cond.Statements, line, startChar);
                        break;
                    }
            }

            return info;
        }

        private static ExtractedNodeInfoRef ResolveMethodCall_MA(MethodCallStatementNode call, uint line, uint startChar)
        {
            if ((call.IsIdentifier(out var id) && IsPositionOnOrAfter(id, line, startChar)) ||
                (call.IsMemberAccess(out var acc) && IsPositionOnOrAfter(acc, line, startChar)))
            {
                NodeHelper.ResolveMethodCall(call, out _, out var info, out _, out _);
                return info;
            }

            for (int i = 0; i < call.Arguments.Length; i++)
            {
                var arg = call.Arguments[i];
                if (IsPositionOnOrAfter(arg, line, startChar))
                {
                    NodeHelper.ResolveArgument(arg, out _, out var info, out _, out _);
                    return info;
                }
            }

            return default;
        }

        private static ExtractedNodeInfo ResolveCache(StatementNode[] statements, uint line, uint startChar)
        {
            if (!FindScope(statements, line, startChar, true, out Node node))
            {
                return default;
            }

            ExtractedNodeInfo info = default;
            switch (node)
            {
                case IncompleteStatementNode inc:
                    info = ResolveIncomplete(inc);
                    break;

                case VariableDeclarationStatementNode vd:
                    NodeHelper.ResolveVariableDeclaration(vd, out info.left, out _);
                    break;

                case MethodCallStatementNode call:
                    {
                        info.left = ResolveMethodCall_MA(call, line, startChar);
                        break;
                    }
                case ExpressionStatementNode exp:
                    {
                        if (exp.IsNode(out AssignmentExpressionNode assign))
                        {
                            if (assign.RightIsNode(out MethodCallStatementNode call))
                            {
                                info.left = ResolveMethodCall_MA(call, line, startChar);
                                break;
                            }

                            NodeHelper.ResolveAssignmnet(assign, out info.right, out info.left, out _, out _);
                        }

                        if (exp.IsNode(out UnaryExpressionNode unary))
                            NodeHelper.ResolveUnaryExpression(unary, out info.left, out _, out _, out _);

                        break;
                    }

                case ConditionStatementNode cond:
                    info = ResolveCache_MA([.. cond.Statements], line, startChar);
                    break;
            }

            return info;
        }

        private static ExtractedNodeInfo ResolveIncomplete(IncompleteStatementNode node)
        {
            if (node.IsNode(out MemberAccessNode ma))
            {
                ExtractedNodeInfo info = default;
                ReadResult result = NodeHelper.ResolveMemberAccess(ma, out _, out info.left, out _);

                if (result == ReadResult.Success)
                    return info;
            }

            if (node.IsNode(out MethodCallStatementNode mc))
            {
                ExtractedNodeInfo info = default;
                ReadResult result = NodeHelper.ResolveMethodCall(mc, out _, out info.left, out _, out _);

                if (result == ReadResult.Success)
                    return info;
            }

            return default;
        }
    }

    internal struct UriSyntaxDocument
    {
        internal string text;
        internal TokenStream stream;
        internal SyntaxTree tree;
        internal AssemblerCache asmCache;
    }

    internal struct FilterEntry
    {
        internal ICache cache;
        internal FilterCompletionContext context;
        internal int fieldIndex;
        internal int methodIndex;
    }

    internal struct MethodFilterEntry
    {
        internal MethodCache cache;
        internal MethodCallStatementNode foundNode;
    }

    internal enum FilterCompletionContext : byte
    {
        None,
        InsideMethod,
        InsideObject,
        MemberAccess = 4,
        MethodCall = 8,
        OnFunctionDeclaration = 16,
    }
}
