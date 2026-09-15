using LspTypes;
using System;
using System.Collections.Generic;
using System.Text;

namespace sgasm_lang_server
{
    internal static class LspTypesExtensions
    {
        extension(SemanticTokenTypes)
        {
            public static SemanticTokenTypes Register => (SemanticTokenTypes)22;

            public static SemanticTokenTypes Directive => (SemanticTokenTypes)23;

            public static SemanticTokenTypes Default => (SemanticTokenTypes)24;
        }

        extension(SemanticTokenModifiers)
        {
            public static SemanticTokenModifiers Field => (SemanticTokenModifiers)10;

            public static SemanticTokenModifiers Local => (SemanticTokenModifiers)11;

            public static SemanticTokenModifiers Control => (SemanticTokenModifiers)12;
        }
    }
}
