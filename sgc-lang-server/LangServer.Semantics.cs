using DOS.SDK.Build;
using DOS.SDK.Build.Binary;
using DOS.SDK.Build.Server;
using DOS.SDK.Build.Server.Filters;
using DOS.SDK.Build.Syntax.Emit;
using DOS.SDK.Build.Syntax.Noding;
using DOS.SDK.Build.Syntax.Stream;
using LspTypes;
using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace sgc_lang_server
{
    partial class SGCodeLangServer
    {
        private void TokenizeOne(Uri uri)
        {
            string formatted = uri.Unescape();
            if (!m_documents.TryGetValue(formatted, out UriSyntaxDocument document))
            {
                document = new() { text = File.ReadAllText(uri.UnescapeLocal()) };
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

        private async Task _DoDocChange(Uri uri, CancellationTokenSource source)
        {
            try
            {
                await Task.Delay(100, source.Token);

                SetCacheCancellationToken(source.Token);
                m_uriDocuments = [.. m_documents.Values];
                m_cacheDirtyEvent.Set();
            }
            catch (OperationCanceledException)
            {
                if (m_diags.TryGetValue(uri.Unescape(), out var list))
                {
                    list.Clear();
                }
            }
            catch (Exception ex)
            {
                LogMessage(new() { MessageType = MessageType.Error, Message = "Something went wrong when changing documents." });
                LogMessage(new() { MessageType = MessageType.Error, Message = ex.ToString() });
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
            return NotifyDiagnostics(new() { Uri = uri.Unescape(), Diagnostics = diagnostics });
        }

        private async Task<bool> PushAll()
        {
            if (m_diags.Count == 0)
            {
                return false;
            }

            foreach (var kv in m_diags)
            {
                _PushDiagnostics(new(kv.Key));
            }

            return true;
        }

        private static void CreateSymbol(TypeCache cache, MarkupBuilder builder, bool stringConstant = false)
        {
            if (!KeywordParser.IsDefaultDataType(cache.name, out uint size))
            {
                size = CacheReader.Active.GetClassSize(cache.name);
            }

            if (stringConstant)
            {
                size = 2;
            }

            builder.WriteCode(stringConstant ? $"{CacheManager.AsPointer(cache)}" : $"{(cache.IsStruct || cache.IsPrimitive ? "struct" : "class")} {cache.name}");
            builder.WriteText($"Type size: {size} byte{(size != 1 ? "s" : "")}");
        }

        private static void CreateSymbol(FieldCache cache, MarkupBuilder builder)
        {
            TypeCache ptrCache = CacheManager.ToPointer(in cache.type);
            builder.WriteCode($"(field) {(cache.inline ? CacheManager.AsPointer(ptrCache) : CacheManager.ToFullType(cache.type))} {cache.name}");
        }

        private static MarkupContent CreateMarkupError() => new() { Kind = MarkupKind.PlainText, Value = "IntelliSense is currently busy." };

        private static MarkupContent CreateMarkupErrorFromException() => new() { Kind = MarkupKind.PlainText, Value = "Could not get hover info." };

        private readonly struct SemanticTokenLockScope : IDisposable
        {
            private static readonly SemaphoreSlim m_signal = new(1, 1);

            internal static SemanticTokenLockScope AcquireLock()
            {
                m_signal.Wait();
                return default;
            }

            internal static async Task<SemanticTokenLockScope> AcquireLockAsync()
            {
                await m_signal.WaitAsync();
                return default;
            }

            internal static async Task<SemanticTokenLockScope> AcquireLockAsync(CancellationToken token)
            {
                await m_signal.WaitAsync(token);
                return default;
            }

            internal static void Dispose()
            {
                m_signal.Release();
            }

            void IDisposable.Dispose() => Dispose();
        }
    }
}
