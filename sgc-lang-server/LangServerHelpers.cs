using DOS.SDK.Build;
using DOS.SDK.Build.Binary;
using DOS.SDK.Build.BuildResources;
using DOS.SDK.Build.Syntax;
using DOS.SDK.Build.Syntax.Noding;
using DOS.SDK.Build.Syntax.Stream;
using Microsoft.VisualStudio.LanguageServer.Protocol;
using System;
using System.Collections.Generic;
using System.Linq;

namespace sgc_lang_server
{
    internal static class LangServerHelpers
    {
        private static SourceSyntaxItem? m_trueLast = null;

        internal static readonly string[] TokenTypes = [
            SemanticTokenTypes.Keyword,
            SemanticTokenTypes.String,
            SemanticTokenTypes.Number,
            SemanticTokenTypes.Variable,
            SemanticTokenTypes.Type,
            SemanticTokenTypes.Class,
            SemanticTokenTypes.Struct,
            SemanticTokenTypes.Function,
            "default" /* for default coloring */];

        internal static readonly string[] TokenModifiers = [
            SemanticTokenModifiers.Declaration,
            "field",
            "local",
            "control",
        ];

        // maximum entries for BOTH modifiers and types.
        private const int MaxLegendEntries = 16;

        // variables for cache and so it keeps up with the legend updates
        private static readonly int FunctionIndex = TokenTypes.IndexOf(SemanticTokenTypes.Function);
        private static readonly int VariableIndex = TokenTypes.IndexOf(SemanticTokenTypes.Variable);
        private static readonly int KeywordIndex = TokenTypes.IndexOf(SemanticTokenTypes.Keyword);
        private static readonly int NumberIndex = TokenTypes.IndexOf(SemanticTokenTypes.Number);
        private static readonly int StringIndex = TokenTypes.IndexOf(SemanticTokenTypes.String);
        private static readonly int TypeIndex = TokenTypes.IndexOf(SemanticTokenTypes.Type);

        private static readonly int DeclarationModifier = 1 << TokenModifiers.IndexOf(SemanticTokenModifiers.Declaration);
        private static readonly int LocalModifier = 1 << TokenModifiers.IndexOf("local");
        private static readonly int FieldModifier = 1 << TokenModifiers.IndexOf("field");
        private static readonly int ControlModifier = 1 << TokenModifiers.IndexOf("control");

        internal static CompletionItem[] Keywords = [];

        internal static void _Init()
        {
            if (TokenTypes.Length > MaxLegendEntries ||
                TokenModifiers.Length > MaxLegendEntries)
            {
                throw new InvalidOperationException("One or more values did not exist in the type array.");
            }

            int[] values = [FunctionIndex, VariableIndex, KeywordIndex, NumberIndex, StringIndex, TypeIndex];
            if (values.IndexOf(-1) >= 0)
            {
                throw new InvalidOperationException("One or more values did not exist in the type array.");
            }

            values = [DeclarationModifier, ControlModifier];
            if (values.IndexOf(-1) >= 0)
            {
                throw new InvalidOperationException("One or more values did not exist in the modifier array.");
            }

            InitKeywordList();
        }

        private static void InitKeywordList()
        {
            List<CompletionItem> items = [];
            AddKeywords(BR.SGC.GlobalTypeDefinitionKeywords, items);
            AddKeywords(BR.SGC.GlobalStatementKeywords, items);
            AddKeywords(BR.SGC.GlobalConstantKeywords, items);
            AddKeywords(BR.SGC.GlobalControlKeywords, items);
            AddKeywords(BR.SGC.GlobalExtraKeywords, items);

            for (int i = 0; i < BR.SGC.GlobalDataTypes.Count; i++)
            {
                string item = BR.SGC.GlobalDataTypes.Keys.ElementAt(i);
                items.Add(new() { Label = item, Detail = $"{item} keyword", Kind = CompletionItemKind.Keyword });
            }

            for (int i = 0; i < BR.SGC.GlobalModifierKeywords.Count; i++)
            {
                string item = BR.SGC.GlobalModifierKeywords.Keys.ElementAt(i);
                items.Add(new() { Label = item, Detail = $"{item} keyword", Kind = CompletionItemKind.Keyword });
            }

            Keywords = [.. items];
        }

        internal static int GetTokenNum(Token token)
        {
            return token switch
            {
                TextSymbolToken when token.IsWordedOperator => KeywordIndex,
                KeywordToken or BoolConstantToken => KeywordIndex,
                IntConstantToken => NumberIndex,
                CharConstantToken or StringConstantToken => StringIndex,
                IdentifierToken => VariableIndex,
                TextSymbolToken => TokenTypes.Length - 1,
                _ => -1,
            };
        }

        internal static int[] GetSemanticData(Node node)
        {
            List<int> data = [];
            var items = node.GetChildren();
            int count = items.Count();
            bool methodDecl = false;

            switch (node)
            {
                case MethodDeclarationNode m:
                    {
                        methodDecl = true;
                        string decl = m.DeclaringType is null ? "$global" : m.DeclaringType.Identifier.Name;
                        string[] param = [.. m.Parameters.Select(p => p.DataType.ToString())];

                        MethodCache method = CacheReader.Active.GetMethod(decl, m.Name, param, out _);
                        CacheReader.Active.WriteParameters(method.parameters);
                        break;
                    }

                case VariableDeclarationStatementNode v:
                    CacheReader.Active.WriteLocalDefinition(v);
                    break;
            }

            for (int i = 0; i < count; i++)
            {
                SourceSyntaxItem? item = items.ElementAtOrDefault(i);

                if (item is Node n)
                {
                    int[] layerData = GetSemanticData(n);
                    data.AddRange(layerData);
                    continue;
                }

                if (item is Token t)
                {
                    int deltaLine = m_trueLast != null ? item.Line - m_trueLast.Line : 0;
                    int deltaStart = CalculateDeltaStartChar(deltaLine, m_trueLast, item);
                    int index = GetTokenNum(t);
                    int mod = 0;

                    switch (node)
                    {
                        case DataTypeNode d:
                            index = KeywordParser.IsDefaultDataType(d.Name) ? KeywordIndex : TypeIndex;
                            break;

                        case MethodCallStatementNode when t is IdentifierToken:
                        case MethodDeclarationNode when t is IdentifierToken:
                            mod = DeclarationModifier;
                            index = FunctionIndex;
                            break;
                    }

                    if (m_trueLast is TypeDefinitionToken)
                        index = TypeIndex;

                    if (BR.SGC.GlobalControlKeywords.Contains(t.Name))
                        mod = ControlModifier;

                    FindMode mode = CacheReader.Active.GetDefinition(t.Name, out _);
                    mod = mode switch
                    {
                        FindMode.Fields => FieldModifier,
                        FindMode.Locals => LocalModifier,
                        _ => mod,
                    };

                    if (index < 0)
                    {
                        Logger.WriteLine($"Failed to parse token {t.Name} at ({t.Line}, {t.StartChar}). An invalid index was assigned.");
                        m_trueLast = item;
                        continue;
                    }

                    data.AddRange([
                        deltaLine,
                        deltaStart,
                        t.Name.Length,
                        index,
                        mod
                    ]);

                    m_trueLast = item;
                    continue;
                }
            }

            if (methodDecl)
                CacheReader.Active.ClearLocalDefinitions();

            return [.. data];
        }

        internal static void ResetSemanticPosition() => m_trueLast = null;

        internal static int CalculateDeltaStartChar(int deltaLine, SourceSyntaxItem? last, SourceSyntaxItem curr)
        {
            if (last is null)
            {
                return curr.StartChar;
            }

            return deltaLine == 0 ? curr.StartChar - last.StartChar : curr.StartChar;
        }

        private static void AddKeywords(string[] keywords, List<CompletionItem> destination)
        {
            for (int i = 0; i < keywords.Length; i++)
            {
                string item = keywords[i];
                destination.Add(new CompletionItem { Label = item, Detail = $"{item} keyword", Kind = CompletionItemKind.Keyword });
            }
        }

    }
}
