using System.Text;

namespace DOS.SDK.Build.Server
{
    internal class MarkupBuilder
    {
        private readonly StringBuilder m_textBuilder;
        private readonly StringBuilder m_codeBuilder;
        private readonly string m_langIdentifier;

        internal MarkupBuilder(string targetLanguageId)
        {
            m_codeBuilder = new();
            m_textBuilder = new();
            m_langIdentifier = targetLanguageId;
        }

        internal void WriteCode(string? text, bool appendNewLine = false)
        {
            m_codeBuilder.Append(text);
            if (appendNewLine)
            {
                m_codeBuilder.AppendLine();
            }
        }

        internal void WriteText(string? text, bool appendNewLine = false)
        {
            m_textBuilder.Append(text);
            if (appendNewLine)
            {
                m_textBuilder.AppendLine();
            }
        }

        public override string ToString()
        {
            string str0 = m_codeBuilder.ToString();
            string str1 = m_textBuilder.ToString();
            return $"```{m_langIdentifier}\n{str0}\n```\n{str1}";
        }
    }
}