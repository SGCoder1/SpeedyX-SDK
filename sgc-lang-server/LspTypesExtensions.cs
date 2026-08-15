using Microsoft.VisualStudio.LanguageServer.Protocol;
using System;

namespace sgc_lang_server
{
    internal static class LspTypesExtensions
    {
        extension<T1, T2, T3, T4>(SumType<T1, T2, T3, T4> type)
        {
            public static SumType<T1, T2, T3, T4> FromT4(T4 val) => new(val);
        }

        extension(SemanticTokenTypes)
        {
            public static string Default => "default";
        }

        extension(SemanticTokenModifiers)
        {
            public static string Field => "field";

            public static string Local => "local";

            public static string Control => "control";
        }
    }

    internal static class MainExtensions
    {
        extension(Uri u)
        {
            internal string Unescape() => u.GetComponents(UriComponents.AbsoluteUri, UriFormat.Unescaped);

            internal string UnescapeLocal() => u.GetComponents(UriComponents.Path, UriFormat.Unescaped);

        }
    }
}
