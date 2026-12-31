using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace Content
{
    /// <summary>译文文件里的一条记录。</summary>
    public sealed record PoEntry(string MsgId, string MsgStr);

    /// <summary>gettext 译文文件的读写。支持多行字符串与注释，不支持复数与上下文。</summary>
    public static class PoFile
    {
        /// <summary>解析译文文件，按出现顺序返回全部记录，含文件头的空 Id 记录。</summary>
        /// <param name="text">文件内容。</param>
        public static List<PoEntry> Parse(string text)
        {
            var entries = new List<PoEntry>();
            string id = null, str = null;
            var idLines = new StringBuilder();
            var strLines = new StringBuilder();
            bool inId = false, inStr = false, seenStr = false;
            void Flush()
            {
                if (seenStr) entries.Add(new PoEntry(idLines.ToString(), strLines.ToString()));
                idLines.Clear(); strLines.Clear(); inId = inStr = seenStr = false;
            }
            foreach (var raw in text.Split('\n'))
            {
                var line = raw.Trim();
                if (line.Length == 0 || line.StartsWith("#")) { Flush(); continue; }
                if (line.StartsWith("msgid ")) { Flush(); inId = true; idLines.Append(Unescape(line.Substring(6))); continue; }
                if (line.StartsWith("msgstr ")) { inId = false; inStr = true; seenStr = true; strLines.Append(Unescape(line.Substring(7))); continue; }
                if (line.StartsWith("msgid_plural") || line.StartsWith("msgctxt")) throw new InvalidOperationException($"Unsupported po line: {line}");
                if (line.StartsWith("\""))
                {
                    if (inId) idLines.Append(Unescape(line));
                    else if (inStr) strLines.Append(Unescape(line));
                    else throw new InvalidOperationException($"Unexpected po line: {line}");
                }
                else throw new InvalidOperationException($"Invalid po line: {line}");
            }
            Flush();
            return entries;
        }

        /// <summary>把缺失的源文本追加到文件末尾，译文留空。已有内容原样保留，沿用原文件的换行符。</summary>
        /// <param name="text">文件内容。</param>
        /// <param name="missing">要追加的源文本。</param>
        public static string Append(string text, IEnumerable<string> missing)
        {
            string nl = text.Contains("\r\n") ? "\r\n" : "\n";
            var result = new StringBuilder(text);
            while (result.Length > 0 && (result[^1] == '\n' || result[^1] == '\r')) result.Length--;
            foreach (var id in missing) result.Append(nl + nl).Append("msgid \"" + Escape(id) + "\"" + nl + "msgstr \"\"");
            return result + nl;
        }

        /// <summary>取出文本里的格式占位符序号，如 {0} 与 {1:0.#} 记为 0 和 1。</summary>
        /// <param name="text">源文本或译文。</param>
        public static HashSet<int> Placeholders(string text)
        {
            var found = new HashSet<int>();
            for (int i = 0; i < text.Length - 1; i++)
            {
                if (text[i] != '{' || !char.IsDigit(text[i + 1])) continue;
                int end = text.IndexOf('}', i);
                if (end < 0) continue;
                int colon = text.IndexOf(':', i);
                found.Add(int.Parse(text.Substring(i + 1, (colon > 0 && colon < end ? colon : end) - i - 1)));
                i = end;
            }
            return found;
        }

        static string Unescape(string quoted)
        {
            if (quoted.Length < 2 || quoted[0] != '"' || quoted[^1] != '"') throw new InvalidOperationException($"Invalid po string: {quoted}");
            var text = new StringBuilder();
            for (int i = 1; i < quoted.Length - 1; i++)
            {
                char c = quoted[i];
                if (c != '\\') { text.Append(c); continue; }
                if (++i >= quoted.Length - 1) throw new InvalidOperationException($"Invalid po escape: {quoted}");
                text.Append(quoted[i] switch { 'n' => '\n', 't' => '\t', '"' => '"', '\\' => '\\', _ => throw new InvalidOperationException($"Invalid po escape: {quoted}") });
            }
            return text.ToString();
        }

        /// <summary>按译文文件的写法转义源文本。</summary>
        /// <param name="text">源文本。</param>
        public static string Escape(string text) => text.Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\n", "\\n");
    }
}
