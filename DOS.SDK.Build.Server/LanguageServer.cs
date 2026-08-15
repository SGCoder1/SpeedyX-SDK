using DOS.SDK.Build.Server.MissingProtocol;
using DOS.SDK.Build.Syntax;
using DOS.SDK.Build.Syntax.Emit;
using DOS.SDK.Build.Syntax.Stream;
using Microsoft.VisualStudio.LanguageServer.Protocol;
using StreamJsonRpc;

namespace DOS.SDK.Build.Server
{
    internal abstract class LanguageServer
    {
        protected JsonRpc connection;

        protected LanguageServer(JsonRpc connection) => this.connection = connection ?? throw new ArgumentNullException(nameof(connection));

        [JsonRpcMethod("initialize", UseSingleObjectParameterDeserialization = true)]
        public virtual Task<InitializeResult> Initialize(InitializeParams param) { return Task.FromResult(new InitializeResult()); }

        [JsonRpcMethod("initialized")]
        public virtual Task Initialized() => Task.CompletedTask;

        [JsonRpcMethod("shutdown")]
        public virtual Task Shutdown() => Task.CompletedTask;

        [JsonRpcMethod("textDocument/completion", UseSingleObjectParameterDeserialization = true)]
        public virtual Task<CompletionList> Completion(CompletionParams param) { return Task.FromResult(new CompletionList()); }

        [JsonRpcMethod("textDocument/didChange", UseSingleObjectParameterDeserialization = true)]
        public virtual Task DocumentChange(DidChangeTextDocumentParams param) => Task.CompletedTask;

        [JsonRpcMethod("textDocument/semanticTokens/full", UseSingleObjectParameterDeserialization = true)]
        public virtual Task<SemanticTokens> FullSemanticTokens(SemanticTokensParams param) => Task.FromResult(new SemanticTokens());

        [JsonRpcMethod("textDocument/hover", UseSingleObjectParameterDeserialization = true)]
        public virtual Task<Hover> Hover(TextDocumentPositionParams param) => Task.FromResult(new Hover());

        [JsonRpcMethod("textDocument/signatureHelp", UseSingleObjectParameterDeserialization = true)]
        public virtual Task<SignatureHelp> SignatureHelp(SignatureHelpParams param) => Task.FromResult(new SignatureHelp());

        protected Diagnostic[] ConvertProblems(ReadOnlySpan<Problem> problems)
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
            Position start = new(problem.SyntaxItem.Line - 1, problem.SyntaxItem.StartChar);
            Position end = new(start.Line, start.Character + problem.ReportedTextLength);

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
                Severity = severity
            };

            return diagnostic;
        }

        protected bool NotifyDiagnostics(PublishDiagnosticParams param)
        {
            _ = connection.NotifyWithParameterObjectAsync("textDocument/publishDiagnostics", param);
            return param.Diagnostics.Length != 0;
        }

        protected UIProgressWorker CreateUIProgress() => new(connection);

        protected void NotifyProgress(ProgressParams param)
        {
            _ = connection.NotifyWithParameterObjectAsync("$/progress", param);
        }

        protected void NotifyProgressBegin(Guid guid, WorkDoneProgressBegin begin) => NotifyProgress(new() { Token = guid.ToString(), Value = begin });

        protected void NotifyProgressEnd(Guid guid, WorkDoneProgressEnd end) => NotifyProgress(new() { Token = guid.ToString(), Value = end });

        protected void NotifyProgressReport(Guid guid, WorkDoneProgressReport report) => NotifyProgress(new() { Token = guid.ToString(), Value = report });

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
