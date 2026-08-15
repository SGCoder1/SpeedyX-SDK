using DOS.SDK.Build.Syntax;
using DOS.SDK.Build.Syntax.Noding;
using DOS.SDK.Build.Syntax.Stream;

namespace DOS.SDK.Build.Server.Filters
{
    internal static class FilterUtilities
    {
        internal static bool IsPositionOnOrAfter(this SourceSyntaxItem item, uint line, uint startChar)
        {
            int charBase = item.StartChar;
            if (item.Line >= line && item.StartChar >= startChar)
            {
                return true;
            }

            switch (item)
            {
                case Node n:
                    {
                        int increment = GetNodeChars(n);

                        if (item is MethodCallStatementNode)
                            increment++;

                        return item.Line >= line && charBase + increment >= startChar;
                    }

                case Token t: return item.Line >= line && charBase + t.Name.Length >= startChar;
            }

            return false;
        }

        private static int GetNodeChars(Node node)
        {
            int position = 0;
            foreach (var child in node.GetChildren())
            {
                switch (child)
                {
                    case Token t:
                        position += t.Name.Length;
                        break;

                    case ArgumentNode arg:
                        {
                            if (node is MethodCallStatementNode m &&
                                m.Arguments.IndexOf(arg) != m.Arguments.Length - 1)
                            {
                                position++;
                            }

                            position += GetNodeChars(arg);
                            break;
                        }
                    case Node n:
                        position += GetNodeChars(n);
                        break;
                }
            }

            return position;
        }
    }
}
