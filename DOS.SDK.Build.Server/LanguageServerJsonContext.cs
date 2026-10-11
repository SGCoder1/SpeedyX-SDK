using DOS.SDK.Build.Server.MissingProtocol.Converters;
using LspTypes;
using System;
using System.Text.Json.Serialization;

namespace DOS.SDK.Build.Server
{
    [JsonSerializable(typeof(Diagnostic))]

    [JsonSerializable(typeof(DidChangeTextDocumentParams))]
    [JsonSerializable(typeof(DidChangeWatchedFilesParams))]
    [JsonSerializable(typeof(DidOpenTextDocumentParams))]

    [JsonSerializable(typeof(CodeAction))]
    [JsonSerializable(typeof(CodeActionParams))]
    [JsonSerializable(typeof(ColorInformation))]
    [JsonSerializable(typeof(Command))]
    [JsonSerializable(typeof(CompletionItem))]
    [JsonSerializable(typeof(CompletionParams))]
    [JsonSerializable(typeof(CompletionList))]

    [JsonSerializable(typeof(DocumentColorParams))]
    [JsonSerializable(typeof(DocumentHighlight))]
    [JsonSerializable(typeof(DocumentHighlightParams))]
    [JsonSerializable(typeof(DocumentSymbol))]
    [JsonSerializable(typeof(DocumentSymbolParams))]

    [JsonSerializable(typeof(FoldingRange))]
    [JsonSerializable(typeof(FoldingRangeParams))]

    [JsonSerializable(typeof(Hover))]
    [JsonSerializable(typeof(HoverParams))]

    [JsonSerializable(typeof(InitializeParams))]
    [JsonSerializable(typeof(InitializeResult))]

    [JsonSerializable(typeof(MarkedString))]
    [JsonSerializable(typeof(MarkedString[]))]

    [JsonSerializable(typeof(MarkupContent))]

    [JsonSerializable(typeof(ProgressParams<SumType<WorkDoneProgressBegin, WorkDoneProgressReport, WorkDoneProgressEnd>>))]
    [JsonSerializable(typeof(PublishDiagnosticParams))]

    [JsonSerializable(typeof(RenameFilesParams))]
    [JsonSerializable(typeof(RenameParams))]

    [JsonSerializable(typeof(SemanticTokens))]
    [JsonSerializable(typeof(SemanticTokensOptions))]
    [JsonSerializable(typeof(SemanticTokensRegistrationOptions))]
    [JsonSerializable(typeof(SemanticTokensLegend))]
    [JsonSerializable(typeof(SemanticTokensParams))]
    [JsonSerializable(typeof(SignatureHelp))]
    [JsonSerializable(typeof(SignatureHelpParams))]
    [JsonSerializable(typeof(SymbolInformation))]

    [JsonSerializable(typeof(TextDocumentPositionParams))]
    [JsonSerializable(typeof(TextDocumentSyncKind))]
    [JsonSerializable(typeof(TextDocumentSyncOptions))]
    [JsonSerializable(typeof(Tuple<uint, uint>))]
    [JsonSerializable(typeof(TypeDefinitionParams))]

    [JsonSerializable(typeof(WorkDoneProgressCreateParams))]
    [JsonSerializable(typeof(WorkDoneProgressBegin))]
    [JsonSerializable(typeof(WorkDoneProgressEnd))]
    [JsonSerializable(typeof(WorkDoneProgressReport))]
    [JsonSerializable(typeof(WorkspaceEdit))]
    [JsonSourceGenerationOptions(
        PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, 
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingDefault,
        Converters = [
            typeof(EnumValueCamelCaseConverter<CodeActionKind>),
            typeof(EnumValueCamelCaseConverter<CompletionItemTag>),
            typeof(EnumValueCamelCaseConverter<DiagnosticSeverity>),
            typeof(EnumValueCamelCaseConverter<DiagnosticTag>),
            typeof(EnumValueCamelCaseConverter<MarkupKind>)]
        )]
    internal partial class LanguageServerJsonContext : JsonSerializerContext
    {
    }
}