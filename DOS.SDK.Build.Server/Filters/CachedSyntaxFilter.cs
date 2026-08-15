using DOS.SDK.Build.Binary;
using DOS.SDK.Build.BuildResources;
using DOS.SDK.Build.Syntax;
using DOS.SDK.Build.Syntax.Intermediate;
using DOS.SDK.Build.Syntax.Noding;
using DOS.SDK.Build.Syntax.Stream;
using SysExtensions;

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
                            if (m.IsExternal || !FindScope(m.Body, line, startChar, out var node))
                                continue;

                            switch (node)
                            {
                                case MemberAccessNode: entry.context |= FilterCompletionContext.MemberAccess; break;
                                case IncompleteStatementNode ic:
                                    {
                                        if (ic.IsNode(out MemberAccessNode ma))
                                            entry.context |= FilterCompletionContext.MemberAccess;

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
                    return new() { cache = reader.GetMethod(info.left.identifier), foundNode = call };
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

        internal ICache FilterSymbol(uint line, uint startChar)
        {
            CacheReader reader = CacheReader.Active;
            SourceSyntaxItem item = FilterByPositionAsItem(line, startChar);
            FilterEntry entry = FilterByPosition(line, startChar);

            switch (entry.cache)
            {
                case ClassCache: break;
                case MethodCache m: reader.CopyLocalInfo(m); break;
            }

            switch (item)
            {
                case Token token:
                    {
                        ReadOnlySpan<LocalVariableCache> locals = reader.GetLocalDefinitions();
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
                                return locals[i];
                            }
                        }

                        for (int i = 0; i < fields.Length; i++)
                        {
                            if (fields[i].name == token.Name)
                            {
                                return fields[i];
                            }
                        }

                        for (int i = 0; i < methods.Length; i++)
                        {
                            if (methods[i].name == token.Name)
                            {
                                return methods[i];
                            }
                        }                        

                        return null!;
                    }

                case DataTypeNode dtnode:
                    {
                        try
                        {
                            return CacheManager.GetTypeFromNode(dtnode);
                        }
                        catch
                        {
                            return null!;
                        }
                    }

                default: return null!;
            }
        }

        private static bool Recurse(SourceSyntaxItem item, uint line, uint startChar, out SourceSyntaxItem found)
        {
            switch (item)
            {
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
                        foreach (var values in node.GetChildren())
                        {
                            if (Recurse(values, line, startChar, out found))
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

        private static bool FindScope(ReadOnlySpan<StatementNode> nodes, uint line, uint startChar, out Node node)
        {
            for (int i = 0; i < nodes.Length; i++)
            {
                switch (nodes[i])
                {
                    case ConditionStatementNode c:
                        {
                            if (IsPositionOnOrAfter(c, line, startChar) ||
                                FindScope(c.Statements, line, startChar, out _))
                            {
                                node = c;
                                return true;
                            }

                            break;
                        }

                    case VariableDeclarationStatementNode vd:
                        {
                            CacheReader.Active.WriteLocalDefinition(vd);

                            if (IsPositionOnOrAfter(vd, line, startChar))
                            {
                                node = vd;
                                return true;
                            }

                            break;
                        }

                    case MethodCallStatementNode mc:
                        if (IsPositionOnOrAfter(mc, line, startChar))
                        {
                            node = nodes[i];
                            return true;
                        }

                        break;

                    case ReturnStatementNode:
                    case ExpressionStatementNode:
                    case IncompleteStatementNode:
                        if (IsPositionOnOrAfter(nodes[i], line, startChar))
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
                if (cond.Condition.IsPositionOnOrAfter(line, startChar))
                {
                    node = cond.Condition;
                    return true;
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

        private static ExtractedNodeInfo ResolveCache_MC(StatementNode[] statements, uint line, uint startChar, out MethodCallStatementNode found)
        {
            if (!FindScope(statements, line, startChar, out Node node))
            {
                found = null!;
                return default;
            }

            found = null!;
            ExtractedNodeInfo info = default;
            switch (node)
            {
                case VariableDeclarationStatementNode vd:
                    NodeHelper.ResolveVariableDeclaration(vd, out info.left, out _);
                    break;

                case MethodCallStatementNode call:
                    found = call;
                    NodeHelper.ResolveMethodCall(call, out _, out info.left, out _, out _);
                    break;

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
                        info = ResolveCache_MC([.. cond.Statements], line, startChar, out found);
                        break;
                    }
            }

            return info;
        }

        private static ExtractedNodeInfo ResolveCache_MA(StatementNode[] statements, uint line, uint startChar)
        {
            if (!FindScope(statements, line, startChar, out Node node))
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
                        info = ResolveCache_MA([.. cond.Statements], line, startChar);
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
                    break;
                }
            }

            return default;
        }

        private static ExtractedNodeInfo ResolveCache(StatementNode[] statements, uint line, uint startChar)
        {
            if (!FindScope(statements, line, startChar, out Node node))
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
        internal CompilerCache cache;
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

    internal enum FilterCompletionContext
    {
        None,
        InsideMethod,
        InsideObject,
        MemberAccess = 4,
    }
}
