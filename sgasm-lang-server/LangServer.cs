using DOS.SDK.Build.Binary;
using DOS.SDK.Build.Server;
using DOS.SDK.Build.Server.Filters;
using DOS.SDK.Build.Syntax.Assembly;
using DOS.SDK.Build.Syntax.Stream;
using DOS.SDK.Runtime.Processor;
using Microsoft.VisualStudio.LanguageServer.Protocol;
using StreamJsonRpc;
using SysExtensions;
using System.Diagnostics;

namespace sgasm_lang_server
{
    internal sealed class LangServer : LanguageServer
    {
        private readonly Dictionary<string, List<Diagnostic>> m_diags;
        private Dictionary<string, UriSyntaxDocument> m_documents;
        private string[] m_tokenTypes = [SemanticTokenTypes.Keyword, "register", "directive", SemanticTokenTypes.Number, SemanticTokenTypes.String];

        internal LangServer(JsonRpc connection) : base(connection)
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
                    TextDocumentSync = new() { Change = TextDocumentSyncKind.Full },
                    CompletionProvider = new(),
                    SemanticTokensOptions = new()
                    {
                        Full = true,
                        Legend = new() { TokenTypes = m_tokenTypes }
                    },
                }
            };
        }

        public override async Task<CompletionList> Completion(CompletionParams param)
        {
            DynamicSafeArray<CompletionItem> completions = [];
            MnemonicOpcode[] opcodes0 = Enum.GetValues<MnemonicOpcode>();
            RegisterOpcode[] opcodes1 = Enum.GetValues<RegisterOpcode>();

            string formatted = param.TextDocument.Uri.GetComponents(UriComponents.AbsoluteUri, UriFormat.Unescaped);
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
                completions.Add(new() { Label = label.name, Detail = $"{(label.external ? "extern" : "")} label {label.name}", Kind = CompletionItemKind.Field });
            }

            return new() { Items = completions };
        }

        public override Task DocumentChange(DidChangeTextDocumentParams param)
        {
            string formatted = param.TextDocument.Uri.GetComponents(UriComponents.AbsoluteUri, UriFormat.Unescaped);
            UriSyntaxDocument document = m_documents[formatted];
            document.text = param.ContentChanges[0].Text;
            document.stream = TokenStream.Tokenize(document.text, Language.SGAssembly, out var problems);
            document.asmCache = CacheManager.ConstructCache(document.stream);

            Diagnostic[] diagnostics = ConvertProblems(problems);
            NotifyDiagnostics(new() { Uri = param.TextDocument.Uri, Diagnostics = diagnostics });

            m_documents[formatted] = document;
            return Task.CompletedTask;
        }

        public override async Task<SemanticTokens> FullSemanticTokens(SemanticTokensParams param)
        {
            string formatted = param.TextDocument.Uri.GetComponents(UriComponents.AbsoluteUri, UriFormat.Unescaped);
            if (!m_documents.TryGetValue(formatted, out var document))
            {
                string local = param.TextDocument.Uri.GetComponents(UriComponents.Path, UriFormat.Unescaped);
                document = default;
                document.text = File.ReadAllText(local);
                document.stream = TokenStream.Tokenize(document.text, Language.SGAssembly, out var problems);
                document.asmCache = CacheManager.ConstructCache(document.stream);
                m_documents.Add(formatted, document);

                NotifyDiagnostics(new() { Uri = param.TextDocument.Uri, Diagnostics = ConvertProblems(problems) });
            }

            DynamicSafeArray<int> data = [];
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
                    deltaLine,
                    deltaStart,
                    token.Name.Length,
                    index,
                    0
                );
            }

            return new() { Data = data };
        }

        private int _GetTokenNum(Token token)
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
                IdentifierToken or NewLineToken or PunctuationToken => defaultIndex,
                _ => -1,
            };
        }
    }
}
