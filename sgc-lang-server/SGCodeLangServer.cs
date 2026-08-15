using DOS.SDK.Build;
using DOS.SDK.Build.Binary;
using DOS.SDK.Build.Parsing;
using DOS.SDK.Build.Server;
using DOS.SDK.Build.Server.Filters;
using DOS.SDK.Build.Syntax;
using DOS.SDK.Build.Syntax.Noding;
using DOS.SDK.Build.Syntax.Stream;
using Microsoft.VisualStudio.LanguageServer.Protocol;
using StreamJsonRpc;
using SysExtensions;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace sgc_lang_server
{
    internal partial class SGCodeLangServer : LanguageServer
    {
        private readonly ManualResetEventSlim m_cacheDirtyEvent = new(false);
        private readonly Thread m_docCacheThread;
        private bool m_projectMode;
        private CancellationTokenSource m_docChangeToken;
        private UriSyntaxDocument[] m_uriDocuments;
        private readonly Dictionary<string, UriSyntaxDocument> m_documents;
        private CacheReader m_reader = default!;
        private TypeCacheManager m_manager = new();
        private CompilerCache m_cache;
        private readonly Dictionary<string, List<Diagnostic>> m_diags = [];
        private TaskCompletionSource<bool> m_cacheReady = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private bool m_caching;

        internal SGCodeLangServer(JsonRpc rpc) : base(rpc)
        {
            m_docChangeToken = new();
            m_documents = [];
            m_uriDocuments = [];
            m_docCacheThread = new(PushCaches)
            {
                Name = "Cache Background Thread",
                IsBackground = true,
            };
        }

        public async override Task<InitializeResult> Initialize(InitializeParams param)
        {
#if DEBUG
            Debugger.Launch();
#endif

            Debug.Assert(param.RootUri is not null, "The client should NOT send this null.");
            StartCacheThread();

            string rootFolderUri = param.RootUri.LocalPath.TrimStart('\\', '/');
            string[] projectFiles = Directory.GetFiles(Path.GetFullPath(rootFolderUri), "*.scproj");
            string[] rootSourceFiles = Directory.GetFiles(Path.GetFullPath(rootFolderUri), "*.sc");

            if (projectFiles.Length != 0)
            {
                string project = projectFiles[0];
                using ProjectFileParser parser = new(project);
                string? src = parser.SourceDirectory?.Trim('"', '/', '\\');
                AssemblyType type = parser.OutputType;
                if (type == 0)
                {
                    // At this point, the project is invalid.
                    goto _finishInit;
                }

                string? projectDir = Path.GetDirectoryName(project);
                string[] sourceFiles = Directory.GetFiles(Path.Combine(projectDir!, src!), "*.sc", SearchOption.AllDirectories);
                for (int i = 0; i < sourceFiles.Length; i++)
                {
                    Uri u = new(sourceFiles[i], UriKind.Absolute);
                    string formatted = u.GetComponents(UriComponents.Path, UriFormat.Unescaped);

                    m_documents.Add(u.AbsoluteUri, new() { text = $"#f \"{formatted}\" {Environment.NewLine}" + File.ReadAllText(sourceFiles[i]) });
                    TokenizeOne(u);
                }

                m_projectMode = true;
                m_uriDocuments = [.. m_documents.Values];
                m_cacheDirtyEvent.Set();
                goto _finishInit;
            }

            if (rootSourceFiles.Length != 0)
            {
                for (int i = 0; i < rootSourceFiles.Length; i++)
                {
                    Uri u = new(rootSourceFiles[i], UriKind.Absolute);
                    string formatted = u.GetComponents(UriComponents.Path, UriFormat.Unescaped);

                    m_documents.Add(u.AbsoluteUri, new() { text = $"#f \"{formatted}\" {Environment.NewLine}" + File.ReadAllText(rootSourceFiles[i]) });
                    TokenizeOne(u);
                }

                m_uriDocuments = [.. m_documents.Values];
                m_cacheDirtyEvent.Set();
                m_projectMode = true;
                goto _finishInit;
            }

        _finishInit:
            LangServerHelpers._Init();
            SGCLogger.WriteLine("Language server initialized.");

            return new()
            {
                Capabilities = new ServerCapabilities
                {
                    TextDocumentSync = new TextDocumentSyncOptions() { Change = TextDocumentSyncKind.Full },
                    CompletionProvider = new CompletionOptions { ResolveProvider = false, TriggerCharacters = [">", "."] },
                    DefinitionProvider = true,
                    HoverProvider = true,
                    SignatureHelpProvider = new()
                    {
                        RetriggerCharacters = [","],
                        TriggerCharacters = ["(", ","],
                    },
                    SemanticTokensOptions = new SemanticTokensOptions()
                    {
                        Full = true,
                        Legend = new()
                        {
                            TokenTypes = LangServerHelpers.TokenTypes.ElementsToString(),
                            TokenModifiers = LangServerHelpers.TokenModifiers.ElementsToString(),
                        },
                    }
                }
            };
        }

        public override Task Initialized()
        {
            _ = PushAll();
            return Task.CompletedTask;
        }

        public override Task Shutdown()
        {
            EndCacheThread();
            return Task.CompletedTask;
        }

        public override async Task<CompletionList> Completion(CompletionParams param)
        {
#if DEBUG
            SGCLogger.WriteLine("{func: textDocument/completion} called.");
#endif

            List<CompletionItem> items = [];
            if (!await AcquireCacheLock())
            {
                SGCLogger.WriteLine("Couldn't get full completion because it timed out.");
                goto _justHaveSomeKeywordsAtLeast;
            }

            string formatted = param.TextDocument.Uri.Unescape();
            CachedSyntaxFilter filter = new(m_documents[formatted]);

            int line = param.Position.Line;
            int startChar = param.Position.Character;

            if (m_projectMode)
                line++;

            try
            {
                switch (param.Context?.TriggerCharacter)
                {
                    case ".":
                    case ">":
                        {
                            ClassCache cache = filter.FilterMemberAccess((uint)line, (uint)startChar);
                            if (cache.IsDefault())
                            {
                                // likely not member access or something invalid
                                goto _end;
                            }

                            FilterEntry e = new() { context = FilterCompletionContext.MemberAccess, cache = cache, fieldIndex = -1, methodIndex = -1 };
                            items.AddRange(LangServerHelpers.GetCompletionItems(cache, e));
                            goto _end;
                        }

                    default:
                        {
                            FilterEntry filtered = filter.FilterByPosition((uint)line, (uint)startChar);
                            switch (filtered.cache)
                            {
                                case ClassCache c:
                                    items.AddRange(LangServerHelpers.GetCompletionItems(c, filtered));
                                    break;

                                case MethodCache method:
                                    items.AddRange(LangServerHelpers.GetCompletionItems(
                                        method,
                                        (filtered.context & FilterCompletionContext.InsideMethod) == FilterCompletionContext.InsideMethod));
                                    break;
                            }

                            break;
                        }
                }
            }
            catch (Exception ex)
            {
                SGCLogger.WriteLine($"Something failed when getting completion items: {ex.Message}");
            }

            for (int i = 0; i < m_cache.classes?.Length; i++)
            {
                ClassCache cache = m_cache.classes[i];
                items.Add(new()
                {
                    Label = cache.name,
                    Kind = cache.structure ? CompletionItemKind.Struct : CompletionItemKind.Class,
                    Detail = $"{(cache.structure ? "struct" : "class")} {cache.name}",
                });
            }

            for (int i = 0; i < m_cache.globalFields?.Length; i++)
            {
                FieldCache cache = m_cache.globalFields[i];
                items.Add(new()
                {
                    Label = cache.name,
                    Kind = CompletionItemKind.Field,
                    Detail = $"(field) {CacheManager.ToFullType(cache.type)} {cache.name}",
                });
            }

            for (int i = 0; i < m_cache.globalMethods?.Length; i++)
            {
                MethodCache cache = m_cache.globalMethods[i];
                items.Add(new()
                {
                    Label = cache.name,
                    Kind = CompletionItemKind.Function,
                    Detail = $"(method) {CacheManager.ToFullType(cache)}",
                });
            }

        _justHaveSomeKeywordsAtLeast:
            items.AddRange(LangServerHelpers.Keywords);

        _end:
            m_reader.ClearLocalDefinitions();
            ReleaseCacheLock();
            return new CompletionList
            {
                Items = [.. items],
            };
        }

        [JsonRpcMethod("textDocument/didOpen", UseSingleObjectParameterDeserialization = true)]
        public void DocOpen(DidOpenTextDocumentParams param)
        {
#if DEBUG
            SGCLogger.WriteLine("{func: textDocument/didOpen} called.");
#endif

            m_documents.Add(param.TextDocument.Uri.Unescape(), new() { text = param.TextDocument.Text });
        }

        [JsonRpcMethod("textDocument/didChangeWatchedFiles", UseSingleObjectParameterDeserialization = true)]
        public void DocWatch(DidOpenTextDocumentParams param)
        {
#if DEBUG
            SGCLogger.WriteLine("{func: textDocument/didChangeWatchedFiles} called.");
#endif

            m_documents.Add(param.TextDocument.Uri.Unescape(), new() { text = param.TextDocument.Text });
        }

        public override Task DocumentChange(DidChangeTextDocumentParams param)
        {
#if DEBUG
            SGCLogger.WriteLine("{func: textDocument/didChange} called.");
#endif

            var tcs = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            Interlocked.Exchange(ref m_cacheReady, tcs);

            CancellationTokenSource source = new();
            var old = Interlocked.Exchange(ref m_docChangeToken, source);
            old.Cancel();
            old.Dispose();

            Uri uri = param.TextDocument.Uri;

            string formatted = uri.Unescape();
            string local = uri.UnescapeLocal();

            UriSyntaxDocument document = m_documents[formatted];
            document.text = $"#f \"{local}\" {Environment.NewLine}" + param.ContentChanges[0].Text;
            m_documents[formatted] = document;
            TokenizeOne(uri);

            _ = _DoDocChange(uri, document, source.Token);

            return Task.CompletedTask;
        }

        public override async Task<SemanticTokens> FullSemanticTokens(SemanticTokensParams param)
        {
            while (!await AcquireCacheLock())
            {
            }

            string absUri = param.TextDocument.Uri.AbsoluteUri;
            if (!m_documents.TryGetValue(absUri, out UriSyntaxDocument document))
            {
                string path = param.TextDocument.Uri.AbsolutePath;
                document = new() { text = File.ReadAllText(path) };
                m_documents.Add(absUri, document);
            }

            DynamicSafeArray<int> data = [];
            try
            {
                m_reader?.ClearLocalDefinitions();
                for (int i = 0; i < document.tree?.Length; i++)
                {
                    int[] semanticData = LangServerHelpers.GetSemanticData(document.tree[i]);
                    data.AddMany(semanticData);
                }

                LangServerHelpers.ResetSemanticPosition();
                goto _end;
            }
            catch (Exception ex)  // default
            {
                SGCLogger.WriteLine($"Semantic creation failed in file: {param.TextDocument.Uri}.");
                SGCLogger.WriteLine("Exception: " + ex.ToString());
            }

            TokenStream stream = document.stream!;
            for (int i = 0; i < stream.Length; i++)
            {
                Token last = i - 1 >= 0 ? stream[i - 1] : null!;
                Token token = stream[i];

                int index = LangServerHelpers.GetTokenNum(token);
                if (index < 0)
                {
                    continue;
                }

                int deltaLine = last != null ? (token.Line - last.Line) : 0;
                int deltaStart = LangServerHelpers.CalculateDeltaStartChar((uint)deltaLine, last, token);

                data.AddMany(
                    deltaLine,
                    deltaStart,
                    token.Name.Length,
                    index,
                    0
                );
            }

        _end:
            ReleaseCacheLock();
            return new SemanticTokens { Data = [.. data], };
        }

        public override async Task<Hover> Hover(TextDocumentPositionParams param)
        {
            if (!await AcquireCacheLock())
            {
                return new Hover() { Contents = CreateMarkupError() };
            }

            string formatted = param.TextDocument.Uri.GetComponents(UriComponents.AbsoluteUri, UriFormat.Unescaped);
            CachedSyntaxFilter filter = new(m_documents[formatted]);

            int line = param.Position.Line;
            int startChar = param.Position.Character;

            if (m_projectMode)
                line++;

            string codeSymbol = string.Empty;

            try
            {
                ICache cache = filter.FilterSymbol((uint)line, (uint)startChar);
                switch (cache)
                {
                    case MethodCache m:
                        codeSymbol = $"(method) {MethodMangler.Format(m)}";
                        break;

                    case TypeCache t:
                        codeSymbol = CacheManager.ToFullType(t);
                        break;

                    case LocalVariableCache l:
                        codeSymbol = $"({(l.offset < 0 ? "parameter" : "local variable")}) {CacheManager.ToFullType(l.type)} {l.name}";
                        break;

                    case FieldCache f:
                        codeSymbol = $"(field) {CacheManager.ToFullType(f.type)} {f.name}";
                        break;
                }
            }
            catch (Exception ex)
            {
                ReleaseCacheLock();
                SGCLogger.WriteLine($"Could not get hover info: {ex.Message}");
                return new() { Contents = CreateMarkupErrorFromException() };
            }

            ReleaseCacheLock();
            return new() { Contents = CreateMarkupCode(codeSymbol) };
        }

        public override async Task<SignatureHelp> SignatureHelp(SignatureHelpParams param)
        {
#if DEBUG
            SGCLogger.WriteLine("{func: textDocument/signatureHelp} called.");
#endif

            string formatted = param.TextDocument.Uri.Unescape();
            CachedSyntaxFilter filter = new(m_documents[formatted]);  // a filter being useful here??? wow

            int line = param.Position.Line;
            if (m_projectMode)
                line++;

            MethodFilterEntry entry = filter.FilterMethodCall((uint)line, (uint)param.Position.Character);
            if (entry.cache.IsDefault())
            {
                return new()
                {
                };
            }

            MethodCache[] overloads = CacheReader.Active.GetOverloads(entry.cache.name);
            return new()
            {
                Signatures = LangServerHelpers.GetSignatures(overloads),
                ActiveSignature = 0,
                ActiveParameter = LangServerHelpers.GetActiveParam(entry.foundNode, (uint)param.Position.Character),
            };
        }
    }
}
