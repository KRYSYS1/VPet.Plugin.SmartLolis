using System.Text;

namespace VPet.Plugin.SmartLolis
{
    internal sealed class SmartLolisNarrationFilter
    {
        private bool _inside;
        internal string Feed(string text)
        {
            var output = new StringBuilder();
            foreach (char c in text ?? "")
            {
                if (c == '*')
                {
                    // Consecutive stars belong to the same delimiter (Markdown ** too).
                    if (!_lastStar) { _inside = !_inside; if (_inside) output.Append(' '); }
                    _lastStar = true;
                }
                else
                {
                    _lastStar = false;
                    if (!_inside) output.Append(c);
                }
            }
            return output.ToString();
        }
        private bool _lastStar;
        internal static string Clean(string text) => new SmartLolisNarrationFilter().Feed(text).Trim();
    }
}
