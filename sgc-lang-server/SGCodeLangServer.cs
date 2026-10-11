using DOS.SDK.Build;
using DOS.SDK.Build.Binary;
using DOS.SDK.Build.Parsing;
using DOS.SDK.Build.Server;
using DOS.SDK.Build.Server.Filters;
using DOS.SDK.Build.Syntax;
using DOS.SDK.Build.Syntax.Stream;
using LspTypes;
using PolyType;
using StreamJsonRpc;
using SysExtensions;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;

namespace sgc_lang_server
{
    [GenerateShape(IncludeMethods = MethodShapeFlags.PublicInstance)]
    internal partial class SGCodeLangServer : LanguageServer
    {
        private readonly Thread m_docCacheThread;
        private bool m_projectMode;
        private CancellationTokenSource m_docChangeToken;
        private UriSyntaxDocument[] m_uriDocuments;
        private readonly Dictionary<string, UriSyntaxDocument> m_documents;
        private CacheReader m_reader = default!;
        private TypeCacheManager m_manager = new();
        private StrongBox<CompilerCache> m_cacheRef;
        private readonly Dictionary<string, List<Diagnostic>> m_diags = [];
        private TaskCompletionSource<bool> m_cacheReady = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private bool m_caching;

        internal SGCodeLangServer(JsonRpc rpc) : base(rpc,
#if DEBUG
            true
#else
            false
#endif
            )
        {
            m_cacheRef = new();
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
            Debugger.Break();
#endif

            Debug.Assert(param.RootUri is not null, "The client should NOT send this null.");
            StartCacheThread();

            string rootFolderUri = param.RootUri.UnescapeLocal();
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
                    Uri du = new(sourceFiles[i]);
                    m_documents.Add(du.Unescape(), new() { text = $"#f \"{du.UnescapeLocal()}\" {Environment.NewLine}" + File.ReadAllText(sourceFiles[i]) });
                    TokenizeOne(du);
                }

                m_projectMode = true;
                m_uriDocuments = [.. m_documents.Values];
                goto _finishInit;
            }

            if (rootSourceFiles.Length != 0)
            {
                for (int i = 0; i < rootSourceFiles.Length; i++)
                {
                    Uri du = new(rootSourceFiles[i]);
                    m_documents.Add(du.Unescape(), new() { text = $"#f \"{du.UnescapeLocal()}\" {Environment.NewLine}" + File.ReadAllText(rootSourceFiles[i]) });
                    TokenizeOne(du);
                }

                m_uriDocuments = [.. m_documents.Values];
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
                    Workspace = new()
                    {
                        FileOperations = new()
                        {
                            DidRename = new() { Filters = [CreateOperationFilter("**/*.sc", FileOperationPatternKind.File, true)] },
                            WillRename = new() { Filters = [CreateOperationFilter("**/*.sc", FileOperationPatternKind.File, true)] }
                        }
                    },
                    TextDocumentSync = new(TextDocumentSyncKind.Full),
                    CompletionProvider = new() { ResolveProvider = false, TriggerCharacters = [">", "."] },
                    HoverProvider = true,
                    RenameProvider = true,
                    SignatureHelpProvider = new()
                    {
                        RetriggerCharacters = [","],
                        TriggerCharacters = ["("],
                    },
                    SemanticTokensProvider = new SemanticTokensOptions()
                    {
                        Full = true,
                        Legend = new()
                        {
                            tokenModifiers = LangServerHelpers.TokenModifiers.ElementsToString(),
                            tokenTypes = LangServerHelpers.TokenTypes.ElementsToString(),
                        }
                    },
                }
            };
        }

        public override Task Initialized()
        {
            SetCacheCancellationToken(m_docChangeToken.Token);
            m_cacheDirtyEvent.Set();
            return Task.CompletedTask;
        }

        public override Task Shutdown()
        {
            EndCacheThread();
            return Task.CompletedTask;
        }

        public async override Task<CompletionList?> Completion(CompletionParams param, CancellationToken token)
        {
            List<CompletionItem> items = [];

            try
            {
                using CacheLockScope scope = await TryAcquireCacheLock(false, token);
                if (!scope.HasValidLock)
                {
                    goto _justHaveSomeKeywordsAtLeast;
                }

                CachedSyntaxFilter filter = new(m_documents[new Uri(param.TextDocument.Uri).Unescape()]);

                uint line = param.Position.Line;
                uint startChar = param.Position.Character;

                if (m_projectMode)
                {
                    line++;
                    startChar++;
                }

                try
                {
                    switch (param.Context?.TriggerCharacter)
                    {
                        case ".":
                        case ">":
                            {
                                ClassCache cache = filter.FilterMemberAccess(line, startChar);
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
                                FilterEntry filtered = filter.FilterByPosition(line, startChar);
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

                ref CompilerCache cmpCache = ref m_cacheRef.Value;
                for (int i = 0; i < cmpCache.classes?.Length; i++)
                {
                    ClassCache cache = cmpCache.classes[i];
                    items.Add(new()
                    {
                        Label = cache.name,
                        Kind = cache.structure ? CompletionItemKind.Struct : CompletionItemKind.Class,
                        Detail = $"{(cache.structure ? "struct" : "class")} {cache.name}",
                    });
                }

                for (int i = 0; i < cmpCache.globalFields?.Length; i++)
                {
                    FieldCache cache = cmpCache.globalFields[i];
                    items.Add(new()
                    {
                        Label = cache.name,
                        Kind = CompletionItemKind.Field,
                        Detail = $"(field) {CacheManager.ToFullType(cache.type)} {cache.name}",
                    });
                }

                for (int i = 0; i < cmpCache.globalMethods?.Length; i++)
                {
                    MethodCache cache = cmpCache.globalMethods[i];
                    items.Add(new()
                    {
                        Label = cache.name,
                        Kind = CompletionItemKind.Function,
                        Detail = $"(global function) {CacheManager.ToFullType(cache)}",
                    });
                }
            }
            catch (OperationCanceledException)
            {
                SGCLogger.WriteLine("Couldn't get full completion because it timed out.");
                goto _justHaveSomeKeywordsAtLeast;
            }

        _justHaveSomeKeywordsAtLeast:
            items.AddRange(LangServerHelpers.Keywords);

        _end:
            m_reader.ClearLocalDefinitions();
            return new() { Items = [.. items] };
        }

        public async override Task DidOpen(DidOpenTextDocumentParams param)
        {
            Uri uri = new(param.TextDocument.Uri);
            if (!m_documents.TryGetValue(uri.Unescape(), out _))
            {
                m_documents.Add(uri.Unescape(), new() { text = param.TextDocument.Text });
            }
        }

        public async override Task DidChangeWatchedFiles(DidOpenTextDocumentParams param)
        {
            if (param.TextDocument is null)
            {
                return;
            }

            Uri uri = new(param.TextDocument.Uri);
            if (!m_documents.TryGetValue(uri.Unescape(), out _))
            {
                m_documents.Add(uri.Unescape(), new() { text = param.TextDocument.Text });
            }
        }

        public async override Task<WorkspaceEdit?> WillRenameFiles(RenameFilesParams param)
        {
            foreach (var file in param.Files)
            {
                if (file.OldUri is null || file.NewUri is null)
                {
                    continue;
                }

                Uri newUri = new(file.NewUri);

                m_documents.Remove(new Uri(file.OldUri).Unescape(), out var newDocument);
                newDocument.text = File.ReadAllText(newUri.UnescapeLocal());
                newDocument.tree = null!;
                newDocument.stream = null!;

                m_documents[newUri.Unescape()] = newDocument;
            }

            return null;
        }

        public async override Task DidRenameFiles(RenameFilesParams param)
        {
            foreach (var file in param.Files)
            {
                if (file.OldUri is null || file.NewUri is null)
                {
                    continue;
                }

                TokenizeOne(new(file.NewUri));
            }

            return;
        }

        public override Task DidChange(DidChangeTextDocumentParams param)
        {
#if DEBUG
            SGCLogger.WriteLine("{func: textDocument/didChange} called.");
#endif

            var tcs = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            Interlocked.Exchange(ref m_cacheReady, tcs);

            CancellationTokenSource source = new();
            var old = Interlocked.Exchange(ref m_docChangeToken, source);
            try
            {
                old?.Cancel();
            }
            catch { }

            Uri uri = new(param.TextDocument.Uri);

            string formatted = uri.Unescape();
            string local = uri.UnescapeLocal();

            UriSyntaxDocument document = m_documents[formatted];
            document.text = $"#f \"{local}\" {Environment.NewLine}" + param.ContentChanges.First().Text;
            m_documents[formatted] = document;
            TokenizeOne(uri);

            _ = _DoDocChange(uri, source);

            return Task.CompletedTask;
        }

        public override async Task<SemanticTokens?> FullSemanticTokens(SemanticTokensParams param, CancellationToken cancellationToken)
        {
            try
            {
                using (await SemanticTokenLockScope.AcquireLockAsync(cancellationToken))
                using (CacheLockScope scope = await TryAcquireCacheLock(true, cancellationToken))
                {
                    if (!scope.HasValidLock)
                    {
                        LogMessage(new() { MessageType = MessageType.Warning, 
                            Message = "textDocument/semanticTokens was unable to hold the cache lock. It could be deadlocked."});
                    }

                    Uri uri = new(param.TextDocument.Uri);
                    string absUri = uri.Unescape();

                    if (!m_documents.TryGetValue(absUri, out UriSyntaxDocument document))
                    {
                        string path = uri.UnescapeLocal();
                        document = new() { text = File.ReadAllText(path) };
                        m_documents.Add(absUri, document);
                    }

                    DynamicSafeArray<uint> data = [];
                    try
                    {
                        m_reader?.ClearLocalDefinitions();
                        for (int i = 0; i < document.tree?.Length; i++)
                        {
                            uint[] semanticData = LangServerHelpers.GetSemanticData(document.tree[i]);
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
                            (uint)deltaLine,
                            (uint)deltaStart,
                            (uint)token.Name.Length,
                            (uint)index,
                            0
                        );
                    }

                _end:
                    return new SemanticTokens { Data = data };
                }
            }
            catch (OperationCanceledException)
            {
                throw;
            }
        }

        public override async Task<Hover?> Hover(TextDocumentPositionParams param, CancellationToken token)
        {
            try
            {
                using var scope = await m_cacheLock.ReadLockAsync(token);

                CachedSyntaxFilter filter = new(m_documents[new Uri(param.TextDocument.Uri).Unescape()]);

                uint line = param.Position.Line;
                uint startChar = param.Position.Character;

                if (m_projectMode)
                {
                    line++;
                    startChar++;
                }

                MarkupBuilder builder = new("sgc");

                try
                {
                    ICache cache = filter.FilterSymbol(line, startChar, out bool stringConstant);
                    switch (cache)
                    {
                        case null: return null;

                        case MethodCache m:
                            builder.WriteCode($"(method) {MethodMangler.Format(m)}");
                            break;

                        case TypeCache t:
                            {
                                if (EqualityComparer<TypeCache>.Default.Equals(t, CacheManager.Null.Value))
                                {
                                    return null;
                                }

                                CreateSymbol(t, builder, stringConstant);
                                break;
                            }

                        case LocalVariableCache l:
                            builder.WriteCode($"({(l.offset < 0 ? "parameter" : "local variable")}) {CacheManager.ToFullType(l.type)} {l.name}");
                            break;

                        case FieldCache f:
                            CreateSymbol(f, builder);
                            break;

                        default:
                            {
                                SourceSyntaxItem item = filter.FilterByPositionAsItem(line, startChar);
                                switch (item)
                                {
                                    case ModifierToken m: return null;
                                    case KeywordToken: return null;
                                    case TextSymbolToken t when t.IsOperator:
                                        {
                                            bool isNew = t.Symbol == TextSymbol.New;
                                            cache = CacheReader.Active.GetOperator(
                                                isNew ? OperatorKind.New :
                                                (OperatorKind)(t.Symbol - TextSymbol.Assignment) + 2, isNew);

                                            builder.WriteCode($"(method) {MethodMangler.Format((MethodCache)cache)}");
                                            break;
                                        }
                                }

                                break;
                            }
                    }
                }
                catch (Exception ex)
                {
                    SGCLogger.WriteLine($"Could not get hover info: {ex.Message}");
                    return new() { Contents = new(CreateMarkupErrorFromException()) };
                }

                return new() { Contents = new(new MarkupContent() { Kind = MarkupKind.Markdown, Value = builder.ToString() }) };
            }
            catch (OperationCanceledException)
            {
                return new Hover() { Contents = new(CreateMarkupError()) };
            }
        }

        public override async Task<SignatureHelp?> SignatureHelp(SignatureHelpParams param, CancellationToken cancellationToken)
        {
#if DEBUG
            SGCLogger.WriteLine("{func: textDocument/signatureHelp} called.");
#endif

            using CacheLockScope scope = await TryAcquireCacheLock(true, cancellationToken);
            if (!scope.HasValidLock)
            {
                return null;
            }

            string formatted = new Uri(param.TextDocument.Uri).Unescape();
            CachedSyntaxFilter filter = new(m_documents[formatted]);  // a filter being useful here??? wow

            uint line = param.Position.Line;
            uint startChar = param.Position.Character;

            if (m_projectMode)
            {
                line++;
                startChar++;
            }

            MethodFilterEntry entry = filter.FilterMethodCall(line, startChar);
            if (entry.cache.IsDefault())
            {
                return null;
            }

            MethodCache[] overloads = CacheReader.Active.GetOverloads(entry.cache.name);
            return new()
            {
                Signatures = LangServerHelpers.GetSignatures(overloads),
                ActiveSignature = 0,
                ActiveParameter = (uint)LangServerHelpers.GetActiveParam(entry.foundNode, startChar),
            };
        }
    }
}
