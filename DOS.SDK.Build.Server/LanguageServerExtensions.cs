using System;

namespace DOS.SDK.Build.Server
{
    internal static class LanguageServerExtensions
    {
        extension(Uri u)
        {
            internal string Unescape() => u.GetComponents(UriComponents.AbsoluteUri, UriFormat.Unescaped);

            internal string UnescapeLocal() => u.GetComponents(UriComponents.Path, UriFormat.Unescaped);
        }
    }
}
