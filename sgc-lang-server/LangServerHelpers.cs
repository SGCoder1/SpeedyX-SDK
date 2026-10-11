using DOS.SDK.Build;
using DOS.SDK.Build.Binary;
using DOS.SDK.Build.BuildResources;
using DOS.SDK.Build.Server.Filters;
using DOS.SDK.Build.Syntax;
using DOS.SDK.Build.Syntax.Noding;
using DOS.SDK.Build.Syntax.Stream;
using LspTypes;
using SysExtensions;
using System;
using System.Collections.Generic;
using System.Linq;

namespace sgc_lang_server
{
    internal static class LangServerHelpers
    {
        private static SourceSyntaxItem? m_trueLast = null;
        private static bool m_shouldDeleteNext = false;

        internal static readonly SemanticTokenTypes[] TokenTypes = [
            SemanticTokenTypes.Keyword,
            SemanticTokenTypes.String,
            SemanticTokenTypes.Number,
            SemanticTokenTypes.Variable,
            SemanticTokenTypes.Type,
            SemanticTokenTypes.Class,
            SemanticTokenTypes.Struct,
            SemanticTokenTypes.Function,
            SemanticTokenTypes.Default /* for default coloring */];

        internal static readonly SemanticTokenModifiers[] TokenModifiers = [
            SemanticTokenModifiers.Declaration,
            SemanticTokenModifiers.Field,
            SemanticTokenModifiers.Local,
            SemanticTokenModifiers.Control,
        ];


        private const int MaxLegendEntries = 16; // maximum entries for BOTH modifiers and types.
        private const int MinTokenAllocation = 256;

        // variables for cache and so it keeps up with the legend updates
        private static readonly int DefaultIndex = TokenTypes.IndexOf(SemanticTokenTypes.Default);
        private static readonly int FunctionIndex = TokenTypes.IndexOf(SemanticTokenTypes.Function);
        private static readonly int StructIndex = TokenTypes.IndexOf(SemanticTokenTypes.Struct);
        private static readonly int ClassIndex = TokenTypes.IndexOf(SemanticTokenTypes.Class);
        private static readonly int VariableIndex = TokenTypes.IndexOf(SemanticTokenTypes.Variable);
        private static readonly int KeywordIndex = TokenTypes.IndexOf(SemanticTokenTypes.Keyword);
        private static readonly int NumberIndex = TokenTypes.IndexOf(SemanticTokenTypes.Number);
        private static readonly int StringIndex = TokenTypes.IndexOf(SemanticTokenTypes.String);
        private static readonly int TypeIndex = TokenTypes.IndexOf(SemanticTokenTypes.Type);

        private static readonly int DeclarationModifier = 1 << TokenModifiers.IndexOf(SemanticTokenModifiers.Declaration);
        private static readonly int LocalModifier = 1 << TokenModifiers.IndexOf(SemanticTokenModifiers.Local);
        private static readonly int FieldModifier = 1 << TokenModifiers.IndexOf(SemanticTokenModifiers.Field);
        private static readonly int ControlModifier = 1 << TokenModifiers.IndexOf(SemanticTokenModifiers.Control);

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

            values = [DeclarationModifier, ControlModifier, LocalModifier, ControlModifier];
            if (values.IndexOf(-1) >= 0)
            {
                throw new InvalidOperationException("One or more values did not exist in the modifier array.");
            }

            InitKeywordList();
        }

        internal static CompletionItem[] GetCompletionItems(ClassCache cache, FilterEntry entry)
        {
            List<string> usedNames = [];
            List<CompletionItem> items = [];
            bool memberAccess = (entry.context & FilterCompletionContext.MemberAccess) == FilterCompletionContext.MemberAccess;

            for (int i = 0; i < cache.fields.Length; i++)
            {
                FieldCache field = cache.fields[i];
                items.Add(new()
                {
                    Label = field.name,
                    Kind = CompletionItemKind.Field,
                    Preselect = memberAccess,
                    Detail = $"(field) {CacheManager.ToFullType(field.type)} {field.name}{(field.inline ? $"[{field.inlineElemCount}]" : "")}",
                });
            }

            for (int i = 0; i < cache.methods.Length; i++)
            {
                MethodCache method = cache.methods[i];
                if (usedNames.Contains(method.name))
                {
                    continue;
                }

                items.Add(new()
                {
                    Label = method.name,
                    Kind = CompletionItemKind.Method,
                    Detail = $"(method) {MethodMangler.Format(method)}"
                });

                bool scoped = (entry.context & FilterCompletionContext.InsideMethod) == FilterCompletionContext.InsideMethod && i == entry.methodIndex;
                items.AddRange(GetCompletionItems(method, scoped));
            }

            return [.. items];
        }

        internal static CompletionItem[] GetCompletionItems(MethodCache cache, bool insideScope)
        {
            List<CompletionItem> items = [];

            if (insideScope)
            {
                for (int i = 0; i < cache.parameters.Length; i++)
                {
                    LocalVariableCache param = cache.parameters[i];
                    items.Add(new()
                    {
                        Label = param.name,
                        Kind = CompletionItemKind.Variable,
                        Preselect = true,
                        Detail = $"(parameter) {CacheManager.ToFullType(param.type)} {param.name}"
                    });
                }

                for (int i = 0; i < cache.variables.Length; i++)
                {
                    LocalVariableCache local = cache.variables[i];
                    items.Add(new()
                    {
                        Label = local.name,
                        Kind = CompletionItemKind.Variable,
                        Preselect = true,
                        Detail = $"(local) {CacheManager.ToFullType(local.type)} {local.name}"
                    });
                }
            }

            return [.. items];
        }

        internal static SignatureInformation[] GetSignatures(MethodCache[] methods)
        {
            SignatureInformation[] signatures = new SignatureInformation[methods.Length];
            for (int i = 0; i < methods.Length; i++)
            {
                MethodCache method = methods[i];
                signatures[i] = new()
                {
                    Label = $"{MethodMangler.Format(method)}",
                    Parameters = GetParameters(method),
                };
            }

            return signatures;
        }

        private static ParameterInformation[] GetParameters(MethodCache method)
        {
            ParameterInformation[] parameters = new ParameterInformation[method.parameters.Length];
            for (int i = 0; i < method.parameters.Length; i++)
            {
                parameters[i] = new()
                {
                    Label = $"{CacheManager.ToFullType(method.parameters[i].type)} {method.parameters[i].name}"
                };
            }

            return parameters;
        }

        internal static int GetActiveParam(MethodCallStatementNode call, uint startChar)
        {
            ExtractedNodeInfoRef info = default;
            try
            {
                NodeHelper.ResolveMethodCall(call, out var a, out var b, out _, out _);
                info = a.IsDefault() ? b : a;
            }
            catch { }
            ;

            int currentChar = call.StartChar + 1;
            if (info.identifier != null)
                currentChar += info.identifier.Length;

            int length = call.Arguments.Length;
            int lastIndex = length - 1;

            for (int i = 0; i < length; i++)
            {
                ArgumentNode arg = call.Arguments[i];

                currentChar += arg is not null ? arg.Name.Length : 0;

                if (call.IsMissingLastArgument && i == lastIndex)
                    currentChar += call.SpacesBetweenLastArgument;

                if (currentChar >= startChar)
                    return i;

                if (i != length - 1)
                {
                    ArgumentNode next = call.Arguments[i + 1];
                    currentChar += arg is not null && next is not null ? next.StartChar - arg.StartChar : 2;
                }
            }

            return 0;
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
                TextSymbolToken t when t.IsWordedOperator => KeywordIndex,
                KeywordToken or BoolConstantToken or NullPointerConstantToken => KeywordIndex,
                IntConstantToken => NumberIndex,
                CharConstantToken or StringConstantToken => StringIndex,
                IdentifierToken when CacheReader.Active.GetDefinition(token.Name, out _) is FindMode.Methods or FindMode.GlobalFunctions => FunctionIndex,
                IdentifierToken when CacheReader.Active.GetDefinition(token.Name, out _) == FindMode.Class => TypeIndex,
                IdentifierToken => VariableIndex,
                TextSymbolToken => TokenTypes.Length - 1,
                _ => -1,
            };
        }

        internal static int[] GetSemanticData(TokenStream stream, CachedSyntaxFilter filter)
        {
            ReadOnlySpan<Token> filtered = ((ReadOnlySpan<Token>)stream.RawValues).Where(predi_tokens);
            DynamicSafeArray<int> result = [];
            result.Preallocate(MinTokenAllocation * 5);  // to avoid calling add a lot.

            CacheReader reader = CacheReader.Active;
            for (int i = 0; i < filtered.Length; i++)
            {
                Token token = filtered[i];
                int deltaLine = m_trueLast != null ? token.Line - m_trueLast.Line : token.Line - 1;
                int deltaStart = CalculateDeltaStartChar((uint)deltaLine, m_trueLast, token);

                ICache cache = filter.FilterSymbol((uint)token.Line, (uint)token.StartChar, out bool stringConstant);
                var index = cache switch
                {
                    TypeCache type => type.IsStruct ? StructIndex : type.IsPrimitive ? KeywordIndex : ClassIndex,
                    MethodCache => FunctionIndex,
                    FieldCache or LocalVariableCache => VariableIndex,
                    _ => GetTokenNum(token),
                };
                var mod = cache switch
                {
                    FieldCache => FieldModifier,
                    LocalVariableCache => LocalModifier,
                    MethodCache => DeclarationModifier,
                    _ => 0,
                };

                if (BR.SGC.GlobalControlKeywords.Contains(token.Name))
                    mod = ControlModifier;

                if (index == FunctionIndex)
                    mod = DeclarationModifier;

                if (index < 0)
                {
                    switch (token)
                    {
                        case ProcessorDirectiveToken: ++i; break;
                        case NewLineToken: break;
                        default:
                            SGCLogger.WriteLine($"Failed to parse token {token.Name} at ({token.Line}, {token.StartChar}). An invalid index was assigned.");
                            break;
                    }

                    m_trueLast = stream[i];
                    continue;
                }

                m_trueLast = token;
                result.AddMany(
                    deltaLine,
                    deltaStart,
                    token.Name.Length,
                    index,
                    mod
                );
            }

            return result;
        }

        internal static uint[] GetSemanticData(Node node)
        {
            DynamicSafeArray<uint> data = [];
            var items = node.GetChildren();
            int count = items.Length;
            bool methodDecl = false;
            bool typeDecl = false;
            CacheReader reader = CacheReader.Active;

            switch (node)
            {
                case TypeDeclarationNode t:
                    typeDecl = true;
                    reader.WriteCurrentClass(t);
                    break;

                case MethodDeclarationNode m:
                    {
                        methodDecl = true;
                        MethodCallCache call = new()
                        {
                            declType = m.DeclaringType is not null ? new() { name = m.DeclaringType.Identifier.Name } : default,
                            parameters = CacheManager.CreateParams(m.Parameters),
                            name = m.Name,
                        };

                        MethodCache method = reader.GetMethod(call, out _);
                        reader.WriteParameters(method.parameters);
                        break;
                    }

                case VariableDeclarationStatementNode v:
                    reader.WriteLocalDefinition(v);
                    break;
            }

            for (int i = 0; i < count; i++)
            {
                SourceSyntaxItem? item = items[i];

                if (item is Node n)
                {
                    uint[] layerData = GetSemanticData(n);
                    data.AddMany(layerData);
                    continue;
                }

                if (item is Token t)
                {
                    int deltaLine = m_trueLast != null ? item.Line - m_trueLast.Line : item.Line - 1;
                    int deltaStart = CalculateDeltaStartChar((uint)deltaLine, m_trueLast, item);
                    int index = GetTokenNum(t);
                    int mod = reader.GetDefinition(t.Name, out _) switch
                    {
                        FindMode.Locals => LocalModifier,
                        FindMode.Fields => FieldModifier,
                        FindMode.Methods or FindMode.GlobalFunctions => DeclarationModifier,
                        _ => 0,
                    };

                    switch (node)
                    {
                        case MemberAccessNode:
                            mod = i == count - 1 ? FieldModifier : mod;
                            break;

                        case DataTypeNode d:
                            index = KeywordParser.IsDefaultDataType(d.Name) ? KeywordIndex : TypeIndex;
                            break;

                        case MethodCallStatementNode when t is IdentifierToken:
                        case MethodDeclarationNode when t is IdentifierToken:
                            index = mod == DeclarationModifier ? FunctionIndex : index;
                            break;
                    }

                    if (m_trueLast is TypeDefinitionToken)
                        index = TypeIndex;

                    if (index == TypeIndex)
                        index = reader.GetClass(t.Name).structure ? StructIndex : ClassIndex;

                    if (BR.SGC.GlobalControlKeywords.Contains(t.Name))
                        mod = ControlModifier;

                    if (index == FunctionIndex)
                        mod = DeclarationModifier;

                    if (index < 0)
                    {
                        SGCLogger.WriteLine($"Failed to parse token {t.Name} at ({t.Line}, {t.StartChar}). An invalid index was assigned.");
                        m_trueLast = item;
                        continue;
                    }

                    data.AddMany(
                        (uint)deltaLine,
                        (uint)deltaStart,
                        (uint)t.Name.Length,
                        (uint)index,
                        (uint)mod
                    );

                    m_trueLast = item;
                    continue;
                }
            }

            if (typeDecl)
                reader.ResetCurrentClass();

            if (methodDecl)
                reader.ClearLocalDefinitions();

            return [.. data];
        }

        internal static void ResetSemanticPosition() => m_trueLast = null;

        internal static int CalculateDeltaStartChar(uint deltaLine, SourceSyntaxItem? last, SourceSyntaxItem curr)
        {
            return deltaLine == 0 && last is not null ? curr.StartChar - last.StartChar : curr.StartChar - 1;
        }

        private static void AddKeywords(string[] keywords, List<CompletionItem> destination)
        {
            for (int i = 0; i < keywords.Length; i++)
            {
                string item = keywords[i];
                destination.Add(new CompletionItem { Label = item, Detail = $"{item} keyword", Kind = CompletionItemKind.Keyword });
            }
        }

        private static bool predi_tokens(Token token)
        {
            if (m_shouldDeleteNext)
            {
                m_shouldDeleteNext = false;
                return false;
            }

            if (token is ProcessorDirectiveToken)
            {
                m_shouldDeleteNext = true;
                return false;
            }

            if (token is NewLineToken)
            {
                return false;
            }

            return true;
        }
    }

}
