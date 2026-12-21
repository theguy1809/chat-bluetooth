using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace BluetoothChat
{
    /// <summary>One clickable link occurrence inside a message.</summary>
    public sealed class TextLink
    {
        public int Start { get; set; }
        public int Length { get; set; }
        /// <summary>The text as typed in the message (for display).</summary>
        public string Display { get; set; }
        /// <summary>The absolute URL opened in the browser.</summary>
        public string Url { get; set; }
        public int End { get { return Start + Length; } }
    }

    /// <summary>Finds http(s):// and www. links in plain chat text.</summary>
    public static class LinkDetector
    {
        private static readonly Regex Pattern = new Regex(
            @"(?i)\b(?:https?://|www\.)[^\s<>""']+",
            RegexOptions.Compiled | RegexOptions.CultureInvariant);

        private const string TrailingPunctuation = ".,;:!?)]}>\"'";

        public static IReadOnlyList<TextLink> FindLinks(string text)
        {
            var result = new List<TextLink>();
            if (string.IsNullOrEmpty(text)) return result;

            foreach (Match match in Pattern.Matches(text))
            {
                string display = match.Value;
                int end = match.Index + match.Length;

                // Strip sentence punctuation and unbalanced closing brackets from the end.
                while (display.Length > 0)
                {
                    char last = display[display.Length - 1];
                    if (TrailingPunctuation.IndexOf(last) < 0) break;

                    if (last == ')' && Count(display, '(') >= Count(display, ')')) break;
                    if (last == ']' && Count(display, '[') >= Count(display, ']')) break;

                    display = display.Substring(0, display.Length - 1);
                    end--;
                }

                if (display.Length == 0) continue;
                string lower = display.ToLowerInvariant();
                if (lower == "http://" || lower == "https://" || lower == "www.") continue;

                string url = lower.StartsWith("www.", StringComparison.Ordinal) ? "https://" + display : display;
                result.Add(new TextLink
                {
                    Start = match.Index,
                    Length = display.Length,
                    Display = display,
                    Url = url
                });
            }

            return result;
        }

        private static int Count(string text, char c)
        {
            int n = 0;
            for (int i = 0; i < text.Length; i++) if (text[i] == c) n++;
            return n;
        }
    }
}
