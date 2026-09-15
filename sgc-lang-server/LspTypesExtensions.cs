using LspTypes;
using System;

namespace sgc_lang_server
{
    internal static class LspTypesExtensions
    {
        extension(SemanticTokenTypes)
        {
            public static SemanticTokenTypes Default => (SemanticTokenTypes)22;
        }

        extension(SemanticTokenModifiers)
        {
            public static SemanticTokenModifiers Field => (SemanticTokenModifiers)10;

            public static SemanticTokenModifiers Local => (SemanticTokenModifiers)11;

            public static SemanticTokenModifiers Control => (SemanticTokenModifiers)12;
        }
    }
}
