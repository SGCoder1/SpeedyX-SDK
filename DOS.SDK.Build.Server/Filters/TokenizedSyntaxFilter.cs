using System;
using System.Collections.Generic;
using System.Text;

namespace DOS.SDK.Build.Server.Filters
{
    internal class TokenizedSyntaxFilter
    {
        private UriSyntaxDocument m_document;

        internal TokenizedSyntaxFilter(UriSyntaxDocument document) => m_document = document;
    }
}
