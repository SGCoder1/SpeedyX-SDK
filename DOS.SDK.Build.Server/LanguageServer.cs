using DOS.SDK.Build.Syntax;
using DOS.SDK.Build.Syntax.Emit;
using DOS.SDK.Build.Syntax.Stream;
using LspTypes;
using StreamJsonRpc;
using System;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;

namespace DOS.SDK.Build.Server
{
    internal abstract class LanguageServer
    {
        protected JsonRpc connection;

        protected LanguageServer(JsonRpc connection) => this.connection = connection ?? throw new ArgumentNullException(nameof(connection));

        protected LanguageServer(JsonRpc connection, bool useDebugMode)
        {
            this.connection = connection ?? throw new ArgumentNullException(nameof(connection));
            if (useDebugMode)
            {
                connection.TraceSource.Switch.Level = SourceLevels.Information;
                connection.TraceSource.Listeners.Add(new ConsoleTraceListener(true));
            }
        }

        [JsonRpcMethod("initialize", UseSingleObjectParameterDeserialization = true)]
        public virtual Task<InitializeResult> Initialize(InitializeParams param) => Task.FromResult(new InitializeResult());

        [JsonRpcMethod("initialized")]
        public virtual Task Initialized() => Task.CompletedTask;

        [JsonRpcMethod("shutdown")]
        public virtual Task Shutdown() => Task.CompletedTask;

        [JsonRpcMethod("textDocument/codeAction", UseSingleObjectParameterDeserialization = true)]
        public virtual Task<SumType<Command, CodeAction>[]?> CodeAction(CodeActionParams param, CancellationToken cancellationToken = default) =>
            Task.FromResult<SumType<Command, CodeAction>[]?>(null);

        [JsonRpcMethod("textDocument/completion", UseSingleObjectParameterDeserialization = true)]
        public virtual Task<CompletionList?> Completion(CompletionParams param, CancellationToken cancellationToken = default) => Task.FromResult<CompletionList?>(null);

        [JsonRpcMethod("textDocument/didChange", UseSingleObjectParameterDeserialization = true)]
        public virtual Task DidChange(DidChangeTextDocumentParams param) => Task.CompletedTask;

        [JsonRpcMethod("textDocument/didOpen", UseSingleObjectParameterDeserialization = true)]
        public virtual Task DidOpen(DidOpenTextDocumentParams param) => Task.CompletedTask;

        [JsonRpcMethod("textDocument/definition", UseSingleObjectParameterDeserialization = true)]
        public virtual Task<SumType<Location, Location[], LocationLink[]>?> Definition(TypeDefinitionParams param) =>
            Task.FromResult<SumType<Location, Location[], LocationLink[]>?>(null);

        [JsonRpcMethod("textDocument/documentColor", UseSingleObjectParameterDeserialization = true)]
        public virtual Task<ColorInformation[]> DocumentColor(DocumentColorParams param, CancellationToken cancellationToken = default) =>
            Task.FromResult<ColorInformation[]>([]);

        [JsonRpcMethod("textDocument/documentHighlight", UseSingleObjectParameterDeserialization = true)]
        public virtual Task<DocumentHighlight[]?> DocumentHighlight(DocumentHighlightParams param, CancellationToken cancellationToken = default) =>
            Task.FromResult<DocumentHighlight[]?>(null);

        [JsonRpcMethod("textDocument/documentSymbol", UseSingleObjectParameterDeserialization = true)]
        public virtual Task<SumType<DocumentSymbol[], SymbolInformation[]>?> DocumentSymbol(DocumentSymbolParams param, CancellationToken cancellationToken = default) =>
            Task.FromResult<SumType<DocumentSymbol[], SymbolInformation[]>?>(null);

        [JsonRpcMethod("textDocument/foldingRange", UseSingleObjectParameterDeserialization = true)]
        public virtual Task<FoldingRange?> FoldingRange(FoldingRangeParams param, CancellationToken cancellationToken) =>
            Task.FromResult<FoldingRange?>(null);

        [JsonRpcMethod("textDocument/semanticTokens/full", UseSingleObjectParameterDeserialization = true)]
        public virtual Task<SemanticTokens?> FullSemanticTokens(SemanticTokensParams param, CancellationToken cancellationToken) => Task.FromResult<SemanticTokens?>(null);

        [JsonRpcMethod("textDocument/hover", UseSingleObjectParameterDeserialization = true)]
        public virtual Task<Hover?> Hover(TextDocumentPositionParams param, CancellationToken cancellationToken = default) => Task.FromResult<Hover?>(null);

        [JsonRpcMethod("textDocument/signatureHelp", UseSingleObjectParameterDeserialization = true)]
        public virtual Task<SignatureHelp?> SignatureHelp(SignatureHelpParams param, CancellationToken cancellationToken) => Task.FromResult<SignatureHelp?>(null);

        [JsonRpcMethod("workspace/willRenameFiles", UseSingleObjectParameterDeserialization = true)]
        public virtual Task<WorkspaceEdit?> WillRenameFiles(RenameFilesParams param) => Task.FromResult<WorkspaceEdit?>(null);

        [JsonRpcMethod("workspace/didRenameFiles", UseSingleObjectParameterDeserialization = true)]
        public virtual Task DidRenameFiles(RenameFilesParams param) => Task.CompletedTask;

        [JsonRpcMethod("workspace/didChangeWatchedFiles", UseSingleObjectParameterDeserialization = true)]
        public virtual Task DidChangeWatchedFiles(DidOpenTextDocumentParams param) => Task.CompletedTask;

        public void LogMessage(LogMessageParams param)
        {
            NamedArgs arg = NamedArgs.Create(param);
            _ = connection.NotifyWithParameterObjectAsync("window/logMessage", arg);
        }

        public void LogTrace(LogTraceParams param)
        {
            NamedArgs arg = NamedArgs.Create(param);
            _ = connection.NotifyWithParameterObjectAsync("$/logTrace", arg);
        }

        protected static Diagnostic[] ConvertProblems(ReadOnlySpan<Problem> problems)
        {
            Diagnostic[] diagnostics = new Diagnostic[problems.Length];
            for (int i = 0; i < problems.Length; i++)
            {
                diagnostics[i] = CreateDiagnostic(problems[i]);
            }

            return diagnostics;
        }

        protected static Diagnostic CreateDiagnostic(Problem problem)
        {
            Position start = new((uint)problem.SyntaxItem.Line - 1, (uint)problem.SyntaxItem.StartChar - 1);
            Position end = new(start.Line, (uint)(start.Character + problem.ReportedTextLength));

            DiagnosticSeverity severity = problem.Kind switch
            {
                ProblemKind.Error => DiagnosticSeverity.Error,
                ProblemKind.Warning => DiagnosticSeverity.Warning,
                ProblemKind.Suggestion => DiagnosticSeverity.Information,
                _ => 0
            };

            Diagnostic diagnostic = new()
            {
                Code = $"{PR.GetPrefix(Language.SGCode)}{problem.Code:X2}",
                Source = "sgcode",
                Message = problem.Message,
                Range = new() { Start = start, End = end },
                Severity = severity,
            };

            return diagnostic;
        }

        protected bool NotifyDiagnostics(PublishDiagnosticParams param)
        {
            NamedArgs arg = NamedArgs.Create(param);
            _ = connection.NotifyWithParameterObjectAsync("textDocument/publishDiagnostics", arg);
            return param.Diagnostics.Length != 0;
        }

        protected UIProgressWorker CreateUIProgress(bool useCamelCase = false) => new(connection, useCamelCase);

        protected void ShowWindowMessage(ShowMessageParams param)
        {
            NamedArgs arg = NamedArgs.Create(param);
            _ = connection.NotifyWithParameterObjectAsync("window/showMessage", arg);
        }

        protected Task<MessageActionItem?> ShowWindowMessageRequest(ShowMessageRequestParams param)
        {
            NamedArgs arg = NamedArgs.Create(param);
            return connection.InvokeWithParameterObjectAsync<MessageActionItem?>("window/showMessageRequest", arg);
        }

        protected static FileOperationFilter CreateOperationFilter(string globMatch) => CreateOperationFilter(globMatch, FileOperationPatternKind.File);

        protected static FileOperationFilter CreateOperationFilter(string globMatch, FileOperationPatternKind kind) =>
            CreateOperationFilter(globMatch, kind, false);

        protected static FileOperationFilter CreateOperationFilter(string globMatch, FileOperationPatternKind kind, bool ignoreCase) =>
            new() { Pattern = new() { Glob = globMatch, Matches = kind, Options = new() { IgnoreCase = ignoreCase } } };

        protected static int CalculateDeltaStartChar(uint deltaLine, SourceSyntaxItem? last, SourceSyntaxItem curr)
        {
            if (last is null)
            {
                return curr.StartChar;
            }

            return deltaLine == 0 ? curr.StartChar - last.StartChar : curr.StartChar;
        }
    }
}
