using DOS.SDK.Build.Binary;
using DOS.SDK.Build.Syntax.Emit;
using DOS.SDK.Build.Syntax.Noding;
using DOS.SDK.Build.Syntax.Stream;
using Microsoft.VisualStudio.LanguageServer.Protocol;
using sgc_lang_server.Filters;
using StreamJsonRpc;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

namespace sgc_lang_server
{
    internal class LangServer
    {
        private bool _first;
        private Dictionary<string, string> _docs = [];
        private CacheReader _reader = default!;
        private TypeCacheManager _manager = new();
        private TokenStream _stream = default!;
        private SyntaxTree _tree = default!;
        private CompilerCache _cache;
        private readonly JsonRpc _connection;
        private readonly List<Diagnostic> _diags = [];

        internal LangServer(JsonRpc rpc)
        {
            _first = true;
            _connection = rpc;
        }

        [JsonRpcMethod("initialize", UseSingleObjectParameterDeserialization = true)]
        public InitializeResult Init(InitializeParams param)
        {
#if DEBUG
            Debugger.Launch();
#endif

            _docs = [];
            LangServerHelpers._Init();
            Logger.WriteLine("Language server initialized.");

            return new()
            {
                Capabilities = new ServerCapabilities
                {
                    TextDocumentSync = new() { Change = TextDocumentSyncKind.Full },
                    CompletionProvider = new CompletionOptions { ResolveProvider = false, TriggerCharacters = [">", "."] },
                    DefinitionProvider = true,
                    HoverProvider = true,
                    SemanticTokensOptions = new()
                    {
                        Full = true,
                        Legend = new()
                        {
                            TokenTypes = LangServerHelpers.TokenTypes,
                            TokenModifiers = LangServerHelpers.TokenModifiers,
                        },
                    }
                }
            };
        }

        [JsonRpcMethod("textDocument/completion", UseSingleObjectParameterDeserialization = true)]
        public CompletionList Completion(CompletionParams param)
        {
#if DEBUG
            Logger.WriteLine("{func: textDocument/completion} called.");
#endif

            List<CompletionItem> items = [];
            items.AddRange(LangServerHelpers.Keywords);

            if (_tree is null)
            {
                Logger.WriteLine("Couldn't get full completion because the language server failed to parse the current file.");
                goto _end;
            }

            CachedSyntaxFilter filter = new(_tree);

            switch (param.Context?.TriggerCharacter)
            {
                case ".":
                case ">":
                    {
                        ClassCache cache = filter.FilterMemberAccess(param.Position.Line, param.Position.Character);
                        break;
                    }

                default:
                    {
                        ICache[] filtered = filter.FilterByPosition(param.Position.Line, param.Position.Character);

                        for (int i = 0; i < filtered.Length; i++)
                        {
                            switch (filtered[i])
                            {
                                case ClassCache c:
                                    {
                                        for (int j = 0; j < c.fields.Length; j++)
                                        {
                                            FieldCache field = c.fields[j];
                                            items.Add(new() { Label = field.name, Kind = CompletionItemKind.Field });
                                        }

                                        for (int j = 0; j < c.methods.Length; j++)
                                        {
                                            MethodCache method = c.methods[j];
                                            items.Add(new() { Label = method.name, Kind = CompletionItemKind.Method });
                                        }

                                        break;
                                    }

                                case MethodCache method:
                                    items.Add(new() { Label = method.name, Kind = CompletionItemKind.Method });
                                    break;
                            }
                        }

                        break;
                    }
            }


            for (int i = 0; i < _cache.classes?.Length; i++)
            {
                ClassCache cache = _cache.classes[i];
                items.Add(new() { Label = cache.name, Kind = cache.structure ? CompletionItemKind.Struct : CompletionItemKind.Class });
            }

            for (int i = 0; i < _cache.globalMethods?.Length; i++)
            {
                MethodCache cache = _cache.globalMethods[i];
                items.Add(new() { Label = cache.name, Kind = CompletionItemKind.Function });
            }

        _end:
            return new CompletionList
            {
                Items = [.. items],
            };
        }

        [JsonRpcMethod("textDocument/didOpen", UseSingleObjectParameterDeserialization = true)]
        public void DocOpen(DidOpenTextDocumentParams param)
        {
#if DEBUG
            Logger.WriteLine("{func: textDocument/didOpen} called.");
#endif

            _docs.Add(param.TextDocument.Uri.AbsolutePath, param.TextDocument.Text);
        }

        [JsonRpcMethod("textDocument/didChangeWatchedFiles", UseSingleObjectParameterDeserialization = true)]
        public void DocWatch(DidOpenTextDocumentParams param)
        {
#if DEBUG
            Logger.WriteLine("{func: textDocument/didChangeWatchedFiles} called.");
#endif

            _docs.Add(param.TextDocument.Uri.AbsolutePath, param.TextDocument.Text);
        }

        [JsonRpcMethod("textDocument/didChange", UseSingleObjectParameterDeserialization = true)]
        public async Task DocChange(DidChangeTextDocumentParams param)
        {
#if DEBUG
            Logger.WriteLine("{func: textDocument/didChange} called.");
#endif
            Uri u = param.TextDocument.Uri;

            string formatted = u.GetComponents(UriComponents.AbsoluteUri, UriFormat.Unescaped);
            _docs[formatted] = param.ContentChanges[0].Text;

            _Tokenize(u);
        }

        [JsonRpcMethod("textDocument/semanticTokens/full", UseSingleObjectParameterDeserialization = true)]
        public SemanticTokens GetTokens(SemanticTokensParams param)
        {
#if DEBUG
            Logger.WriteLine("{func: textDocument/semanticTokens/full} called.");
#endif

            if (_first)
            {
                string absUri = param.TextDocument.Uri.AbsoluteUri;
                if (!_docs.TryGetValue(absUri, out string? text))
                {
                    string path = param.TextDocument.Uri.AbsolutePath;
                    text = File.ReadAllText(path);
                    _docs.Add(absUri, text);
                }

                _Tokenize(param.TextDocument.Uri);
                _first = false;
            }

            List<int> data = [];
            try
            {
                _manager = new();
                _cache = CacheManager.ConstructCache(_tree, param.TextDocument.Uri.AbsoluteUri);
                _reader = new(_cache);

                for (int i = 0; i < _tree.Length; i++)
                {
                    int[] semanticData = LangServerHelpers.GetSemanticData(_tree[i]);
                    data.AddRange(semanticData);
                }


                CheckAndPushDiagnostics(_cache.problems, param.TextDocument.Uri);
                LangServerHelpers.ResetSemanticPosition();
                goto _end;
            }
            catch (Exception ex)  // default
            {
                Logger.WriteLine($"AST creation failed in file: {param.TextDocument.Uri.AbsoluteUri}.");
                Logger.WriteLine("Exception: " + ex.ToString());

                _tree = null!;
                _reader = null!;
                _cache = default;
            }

            for (int i = 0; i < _stream.Length; i++)
            {
                Token last = i - 1 >= 0 ? _stream[i - 1] : null!;
                Token token = _stream[i];

                int index = LangServerHelpers.GetTokenNum(token);
                if (index < 0)
                {
                    Debugger.Break();
                    continue;
                }

                int deltaLine = last != null ? token.Line - last.Line : 0;
                int deltaStart = LangServerHelpers.CalculateDeltaStartChar(deltaLine, last, token);

                data.AddRange([
                    deltaLine,
                        deltaStart,
                        token.Name.Length,
                        index,
                        0
                ]);
            }

        _end:
            return new SemanticTokens
            {
                Data = [.. data],
            };
        }

        [JsonRpcMethod("textDocument/hover", UseSingleObjectParameterDeserialization = true)]
        public Hover _Hover(TextDocumentPositionParams param)
        {
            return new() { Contents = new MarkupContent() { Kind = MarkupKind.Markdown, Value = "This region is marked!" } };
        }

        private void _Tokenize(Uri uri)
        {
            string formatted = uri.GetComponents(UriComponents.AbsoluteUri, UriFormat.Unescaped);
            if (!_docs.TryGetValue(formatted, out string? text))
            {
                text = File.ReadAllText(formatted);
                _docs.Add(formatted, text);
            }

            _stream = TokenStream.Tokenize(text, Language.SGCode, out var problems);
            if (problems.Any())
            {
                _stream = null!;
                _tree = null!;
                _cache = default;
                CheckAndPushDiagnostics(problems, uri);
            }

            try
            {
                _tree = SyntaxTree.Create(_stream, out problems);
                if (problems.Any())
                {
                    CheckAndPushDiagnostics(problems, uri);
                }

                LangServerHelpers.ResetSemanticPosition();
                return;
            }
            catch (Exception ex)  // default
            {
                Logger.WriteLine($"AST creation failed in file: {formatted}.");
                Logger.WriteLine("Exception: " + ex.ToString());

                _tree = null!;
                _reader = null!;
                _cache = default;
            }
        }

        private void WriteError(Problem problem)
        {
            Position start = new(problem.SyntaxItem.Line, problem.SyntaxItem.StartChar);
            Position end = new(start.Line, start.Character + 2);

            Diagnostic diagnostic = new()
            {
                Code = problem.Code,
                Source = problem.SourceFile,
                Message = problem.Message,
                Range = new() { Start = start, End = end },
                Severity = problem.IsWarning ? DiagnosticSeverity.Warning : DiagnosticSeverity.Error
            };

            _diags.Add(diagnostic);
        }

        private bool CheckAndPushDiagnostics(IEnumerable<Problem> problems, Uri uri)
        {
            foreach (var p in problems)
            {
                WriteError(p);
            }

            PublishDiagnosticParams publish = new()
            {
                Uri = uri,
                Diagnostics = [.. _diags]
            };

            _diags.Clear();
            _connection.NotifyAsync("textDocument/publishDiagnostics", publish);
            return publish.Diagnostics.Length != 0;
        }
    }
}
