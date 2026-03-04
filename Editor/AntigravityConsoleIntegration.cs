using System.Text.RegularExpressions;

namespace Melozing.Editor
{
    public static class AntigravityConsoleIntegration
    {
        private static readonly Regex StackTraceRegex = new Regex(
            @"(?:at\s+.+\s+in\s+)?(?<path>[A-Za-z]:[\\/][^\s:]+\.cs|Assets[\\/][^\s:]+\.cs):(?:line\s+)?(?<line>\d+)",
            RegexOptions.Compiled | RegexOptions.IgnoreCase);

        private static readonly Regex SimplePathRegex = new Regex(
            @"\(at\s+(?<path>[^:]+):(?<line>\d+)\)", RegexOptions.Compiled);

        public static bool TryParseStackTrace(string stackTrace, out string filePath, out int lineNumber)
        {
            filePath = null; lineNumber = 0;
            if (string.IsNullOrEmpty(stackTrace)) return false;

            var m = SimplePathRegex.Match(stackTrace);
            if (m.Success)
            {
                filePath   = m.Groups["path"].Value;
                lineNumber = int.Parse(m.Groups["line"].Value);
                if (filePath.StartsWith("Assets")) filePath = System.IO.Path.GetFullPath(filePath);
                return true;
            }

            m = StackTraceRegex.Match(stackTrace);
            if (m.Success) { filePath = m.Groups["path"].Value; lineNumber = int.Parse(m.Groups["line"].Value); return true; }
            return false;
        }
    }
}
