using DOS.SDK.Build.Binary;
using DOS.SDK.Build.Syntax.Noding;
using System.Collections.Generic;
using System.Linq;

namespace sgc_lang_server.Filters
{
    internal sealed class CachedSyntaxFilter
    {
        private readonly SyntaxTree m_tree;

        internal CachedSyntaxFilter(SyntaxTree tree) => m_tree = tree;

        internal ICache[] FilterByPosition(int line, int startChar)
        {
            List<ICache> list = [];
            for (int i = 0; i < m_tree.Length; i++)
            {
                Node bigNode = m_tree[i];
                switch (bigNode)
                {
                    case TypeDeclarationNode t:
                        {
                            FieldDeclarationNode[] fields = [.. t.Fields.Where(m => IsPositionOnOrAfter(m, line, startChar))];
                            MethodDeclarationNode[] methods = [.. t.Methods.Where(m => FindScope(m, line, startChar))];

                            if (fields.Length + methods.Length == 0)
                            {
                                // not in scope, GET OUT!!!!
                                continue;
                            }

                            list.Add(CacheReader.Active.GetClass(t.Identifier.Name));
                            break;
                        }

                    case MethodDeclarationNode m:
                        {
                            if (!FindScope(m, line, startChar))
                            {
                                continue;
                            }

                            list.Add(CacheReader.Active.GetMethod(m.Name, true));
                            break;
                        }
                }
            }

            return [.. list];
        }

        internal ClassCache FilterMemberAccess(int line, int startChar)
        {
            ICache[] filtered = FilterByPosition(line, startChar);
            for (int i = 0; i < filtered.Length; i++)
            {
                if (filtered[i] is MethodCache method)
                {
                    Stack<LocalVariableCache> locals = [];
                    if (!FindScope(locals, method.body, line, startChar, out Node node))
                    {
                        continue;
                    }

                    switch (node)
                    {
                    }
                }
            }

            return default;
        }

        private static bool FindScope(Stack<LocalVariableCache> localVarStack, StatementNode[] nodes, int line, int startChar, out Node node)
        {
            for (int i = 0; i < nodes.Length; i++)
            {
                switch (nodes[i])
                {
                    case ConditionStatementNode c:
                        {
                            if (FindScope(localVarStack, [.. c.Statements], line, startChar, out _))
                            {
                                node = c;
                                return true;
                            }

                            break;
                        }

                    case VariableDeclarationStatementNode vd:
                        {
                            LocalVariableCache[] param = CacheManager.CreateParams(vd.DataType.ToString());
                            param[0].name = vd.Identifier.Name;
                            localVarStack.Push(param[0]);

                            if (IsPositionOnOrAfter(vd, line, startChar))
                            {
                                node = vd;
                                return true;
                            }

                            break;
                        }
                }
            }

            node = null!;
            return false;
        }

        private static bool FindScope(MethodDeclarationNode node, int line, int startChar)
        {
            bool foundScope = false;
            foreach (var statement in node.Body)
            {
                if (statement is ConditionStatementNode cond)
                {
                    if (FindScope([], [.. cond.Statements], line, startChar, out _))
                    {
                        foundScope = true;
                        break;
                    }
                }

                if (IsPositionOnOrAfter(statement, line, startChar))
                {
                    foundScope = true;
                    break;
                }
            }

            return foundScope;
        }

        private static bool IsPositionOnOrAfter(Node node, int line, int startChar) => node.Line >= line && node.StartChar >= startChar;
    }

    internal enum FiltrationStrategy
    {
        None,
        MemberAccess,
    }
}
