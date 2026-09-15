using DOS.SDK.Build;
using DOS.SDK.Build.Binary;
using DOS.SDK.Build.BuildResources;
using DOS.SDK.Build.Parsing;
using DOS.SDK.Build.Server;
using DOS.SDK.Build.Server.Filters;
using DOS.SDK.Build.Syntax;
using DOS.SDK.Build.Syntax.Assembly;
using DOS.SDK.Build.Syntax.Emit;
using DOS.SDK.Build.Syntax.Noding;
using DOS.SDK.Build.Syntax.Noding.Assembly;
using DOS.SDK.Build.Syntax.Stream;
using DOS.SDK.Runtime.Processor;
using LspTypes;
using PolyType;
using StreamJsonRpc;
using SysExtensions;
using System.Diagnostics;

namespace sgasm_lang_server
{
    [GenerateShape]
    internal sealed partial class SGAssemblyLangServer : LanguageServer
    {
        private readonly Dictionary<string, List<Diagnostic>> m_diags;
        private readonly Dictionary<string, UriSyntaxDocument> m_documents;
        private readonly SemanticTokenTypes[] m_tokenTypes = [
            SemanticTokenTypes.Keyword, SemanticTokenTypes.Register, SemanticTokenTypes.Directive, SemanticTokenTypes.Number, SemanticTokenTypes.String];

        internal SGAssemblyLangServer(JsonRpc connection) : base(connection)
        {
            m_diags = [];
            m_documents = [];
        }

        public override async Task<InitializeResult> Initialize(InitializeParams param)
        {
#if DEBUG
            Debugger.Launch();
#endif

            return new()
            {
                Capabilities = new()
                {
                    TextDocumentSync = new(TextDocumentSyncKind.Full),
                    CompletionProvider = new(),
                    SemanticTokensProvider = new SemanticTokensOptions()
                    {
                        Full = true,
                        Legend = new() { tokenTypes = m_tokenTypes.ElementsToString() }
                    },
                },
            };
        }

        public override async Task<CompletionList?> Completion(CompletionParams param, CancellationToken cancellationToken)
        {
            DynamicSafeArray<CompletionItem> completions = [];
            MnemonicOpcode[] opcodes0 = Enum.GetValues<MnemonicOpcode>();
            RegisterOpcode[] opcodes1 = Enum.GetValues<RegisterOpcode>();

            string formatted = new Uri(param.TextDocument.Uri).UnescapeLocal();
            UriSyntaxDocument document = m_documents[formatted];
            LabelCache[] labels = document.asmCache.labels;

            for (int i = 1; i < opcodes0.Length; i++)
            {
                string mneToWrite = opcodes0[i].ToLowerString();
                completions.Add(new() { Label = mneToWrite, Detail = $"{mneToWrite} mnemonic", Kind = CompletionItemKind.Function });
            }

            for (int i = 0; i < opcodes1.Length; i++)
            {
                string regToWrite = opcodes1[i].ToLowerString();
                completions.Add(new() { Label = regToWrite, Detail = $"{regToWrite} register", Kind = CompletionItemKind.Variable });
            }

            for (int i = 0; i < labels.Length; i++)
            {
                LabelCache label = labels[i];
                MarkupContent? markup = null;

                if (MethodMangler.IsMangled(label.name))
                {
                    string demangled = MethodMangler.Demangle(label.name, true);
                    markup = new MarkupContent() { Kind = MarkupKind.Markdown, Value = $"**Demangled Function:** {demangled}" };
                }

                completions.Add(new()
                {
                    Label = label.name,
                    Detail = $"{(label.external ? "extern" : "")} label {label.name}",
                    Kind = CompletionItemKind.Field,
                    Documentation = markup,
                });
            }

            return new() { Items = completions };
        }

        public override Task DidChange(DidChangeTextDocumentParams param)
        {
            DynamicSafeArray<Problem> probs = [];
            Uri du = new(param.TextDocument.Uri);

            string formatted = du.Unescape();
            string local = du.UnescapeLocal();

            UriSyntaxDocument document = m_documents[formatted];
            document.text = param.ContentChanges.First().Text;
            document.stream = TokenStream.Tokenize(document.text, Language.SGAssembly, out _);
            document.asmCache = CacheManager.ConstructCache(document.stream);
            document.tree = SyntaxTree.CreateAssembly(document.stream, out var problems);
            probs.AddMany(problems);

            AsmSection section = AsmSection.none;
            AssemblerParser parser = new(new(AssemblyType.lib, "", "1[impl]", false, false, 0));

            for (int i = 0; i < document.tree.Length; i++)
            {
                switch (document.tree[i])
                {
                    case DirectiveNode directive:
                        {
                            AssemblyDirective dir0 = directive.MainDirective.Directive;
                            if (directive.TryGetLabel(out var label))
                            {
                                var labels = dir0 == AssemblyDirective.EXTERN ? parser.Imports : parser.Exports;
                                labels.Add(label);
                                continue;
                            }

                            if (directive.TryGetSection(out AsmSection newSection))
                            {
                                section = newSection;
                                continue;
                            }

                            continue;
                        }

                    case ConstantLabelEntryNode cnLabelEntry:
                        parser.Data.Add(cnLabelEntry.DataObject);
                        continue;

                    case CodeLabelEntryNode codeLabelEntry:
                        {
                            if (!codeLabelEntry.TryGetUnresolvedLabel(out var label))
                            {
                                probs.Add(new("lc:formatted:0", ProblemKind.Error, "Duplicate labels.", codeLabelEntry));
                                continue;
                            }

                            label.Resolve(parser.GetCurrentCodeOffset());
                            parser.Symbols.Add(label);
                            continue;
                        }
                }
            }

            for (int i = 0; i < document.tree.Length; i++)
            {
                switch (document.tree[i])
                {
                    case DirectiveNode directive:
                        {
                            if (directive.TryGetSection(out AsmSection newSection))
                            {
                                section = newSection;
                                continue;
                            }

                            continue;
                        }

                    case InstructionEntryNode entry0:
                        {
                            if (!entry0.TryGetInstruction(out _, out var error))
                            {
                                probs.Add(new("lc:formatted:0", 0, ProblemKind.Error, error.Message, entry0, entry0.ToString().Length));
                            }

                            continue;
                        }
                }
            }

            Diagnostic[] diagnostics = ConvertProblems(probs);
            NotifyDiagnostics(new() { Uri = param.TextDocument.Uri, Diagnostics = diagnostics });
            probs.Clear();

            m_documents[formatted] = document;
            return Task.CompletedTask;
        }

        public override async Task<SemanticTokens?> FullSemanticTokens(SemanticTokensParams param, CancellationToken cancellationToken)
        {
            Uri du = new(param.TextDocument.Uri);
            string formatted = du.Unescape();
            if (!m_documents.TryGetValue(formatted, out var document))
            {
                string local = du.UnescapeLocal();
                document = default;
                document.text = File.ReadAllText(local);
                document.stream = TokenStream.Tokenize(document.text, Language.SGAssembly, out var problems);
                document.asmCache = CacheManager.ConstructCache(document.stream);
                m_documents.Add(formatted, document);

                NotifyDiagnostics(new() { Uri = param.TextDocument.Uri, Diagnostics = ConvertProblems(problems) });
            }

            DynamicSafeArray<uint> data = [];
            TokenStream stream = document.stream;
            for (int i = 0; i < stream.Length; i++)
            {
                Token last = i - 1 >= 0 ? stream[i - 1] : null!;
                Token token = stream[i];

                int index = _GetTokenNum(token);
                if (index < 0)
                {
                    continue;
                }

                int deltaLine = last != null ? (token.Line - last.Line) : token.Line;
                int deltaStart = CalculateDeltaStartChar((uint)deltaLine, last, token);

                data.AddMany(
                    (uint)deltaLine,
                    (uint)deltaStart,
                    (uint)token.Name.Length,
                    (uint)index,
                    0u
                );
            }

            return new() { Data = data };
        }

        private static int _GetTokenNum(Token token)
        {
            int keywordIndex = 0;
            int registerIndex = 1;
            int directiveIndex = 2;
            int integerIndex = 3;
            int letterIndex = 4;
            int defaultIndex = 5;

            return token switch
            {
                MnemonicToken => keywordIndex,
                RegisterToken => registerIndex,
                DirectiveToken => directiveIndex,
                IntConstantToken => integerIndex,
                StringConstantToken or CharConstantToken => letterIndex,
                IdentifierToken or NewLineToken or PunctuationToken or TextSymbolToken => defaultIndex,
                _ => -1,
            };
        }
    }
}
