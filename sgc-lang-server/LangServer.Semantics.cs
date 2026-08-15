using DOS.SDK.Build.Binary;
using DOS.SDK.Build.Server.Filters;
using DOS.SDK.Build.Syntax;
using DOS.SDK.Build.Syntax.Emit;
using DOS.SDK.Build.Syntax.Noding;
using DOS.SDK.Build.Syntax.Stream;
using Microsoft.VisualStudio.LanguageServer.Protocol;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace sgc_lang_server
{
    partial class SGCodeLangServer
    {
        private void TokenizeOne(Uri uri)
        {
            string formatted = uri.GetComponents(UriComponents.AbsoluteUri, UriFormat.Unescaped);
            if (!m_documents.TryGetValue(formatted, out UriSyntaxDocument document))
            {
                document = new() { text = File.ReadAllText(formatted) };
                m_documents.Add(formatted, document);
            }

            document.stream = TokenStream.Tokenize(document.text, Language.SGCode, out var problems);
            if (problems.Length != 0)
            {
                _WriteErrors(problems);
                _PushDiagnostics(uri);
                return;
            }

            try
            {
                document.tree = SyntaxTree.Create(document.stream, out problems);
                _WriteErrors(problems);
            }
            catch (Exception ex)  // default
            {
                SGCLogger.WriteLine($"AST creation failed in file: {formatted}.");
                SGCLogger.WriteLine("Exception: " + ex.ToString());
                return;
            }

            m_documents[formatted] = document;
        }


        private void _WriteErrors(ReadOnlySpan<Problem> problems)
        {
            for (int i = 0; i < problems.Length; i++)
            {
                Problem problem = problems[i];
                string key = problem.SourceFile;

                if (!m_diags.TryGetValue(key, out List<Diagnostic>? value))
                {
                    value = [];
                    m_diags.Add(key, value);
                }

                value?.Add(CreateDiagnostic(problem));
            }
        }

        private async Task _DoDocChange(Uri uri, UriSyntaxDocument document, CancellationToken token)
        {
            try
            {
                await Task.Delay(300, token);

                if (token.IsCancellationRequested)
                    return;

                m_uriDocuments = [.. m_documents.Values];
                m_cacheDirtyEvent.Set();
                _ = PushAll();
            }
            catch (OperationCanceledException)
            {
                m_diags.Clear(); // diagnostics from old AST begone
            }
        }

        private bool _PushDiagnostics(Uri uri)
        {
            string path = uri.UnescapeLocal();
            if (!m_diags.TryGetValue(path, out var diagsToPublish))
            {
                return false;
            }

            Diagnostic[] diagnostics = [.. diagsToPublish];
            diagsToPublish.Clear();
            return NotifyDiagnostics(new() { Uri = uri, Diagnostics = diagnostics });
        }

        private async Task<bool> PushAll()
        {
            while (!await AcquireCacheLock())
            {
            }

            if (m_diags.Count == 0)
            {
                ReleaseCacheLock();
                return false;
            }

            foreach (var kv in m_diags)
            {
                _PushDiagnostics(new(kv.Key));
            }

            ReleaseCacheLock();
            return true;
        }

        private static MarkupContent CreateSymbol(DataTypeNode type)
        {
            try
            {
                StringBuilder builder = new();
                TypeCache cache = CacheManager.GetTypeFromNode(type);
                uint size = CacheReader.Active.GetClassSize(cache.name);

                builder.AppendLine($"{(cache.IsStruct ? "struct" : "class")} {cache.name}");
                builder.AppendLine($"Type size: {size} bytes");
                return new() { Kind = MarkupKind.Markdown, Value = builder.ToString() };
            }
            catch
            {
                return CreateMarkupErrorFromException();
            }
        }

        private static MarkupContent CreateMarkupCode(string content) => new() { Kind = MarkupKind.Markdown, Value = $"```sgc\n{content}\n```" };

        private static MarkupContent CreateMarkupError() => new() { Kind = MarkupKind.PlainText, Value = "IntelliSense is currently busy." };

        private static MarkupContent CreateMarkupErrorFromException() => new() { Kind = MarkupKind.PlainText, Value = "Could not get hover info." };
    }
}
