using Microsoft.VisualStudio.LanguageServer.Client;
using Microsoft.VisualStudio.Utilities;
using System.ComponentModel.Composition;

namespace sgc_vsix
{
#if _VS_LSP_FULLY_SUPPORTED // Visual Studio doesn't fully provide colors for all LSP semantic token types. Therefore, this side of the VSIX can no longer go on.

    internal static class SGCodeContentDefinition
    {
        [Export]
        [Name("sgc")]
        [BaseDefinition(CodeRemoteContentDefinition.CodeRemoteContentTypeName)]
        internal static ContentTypeDefinition SGCodeContentType;

        [Export]
        [FileExtension(".sc")]
        [ContentType("sgc")]
        internal static FileExtensionToContentTypeDefinition SGCodeFileExtension;
    }
#endif
}
