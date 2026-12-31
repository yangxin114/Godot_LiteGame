using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
using Godot;

namespace Content
{
    /// <summary>译文核对结果。列出的都是源文本或译文文件里的条目。</summary>
    public sealed class LocalizationReport
    {
        /// <summary>代码、场景或配置里有这句中文，译文文件里却没有对应条目。</summary>
        public List<string> Missing { get; } = new();
        /// <summary>译文文件里有这条目，但任何地方都不再使用。</summary>
        public List<string> Orphan { get; } = new();
        /// <summary>有条目但译文为空，英文界面会回退成中文。</summary>
        public List<string> Untranslated { get; } = new();
        /// <summary>条目自身有问题：重复的源文本，或译文与源文本的占位符不一致。</summary>
        public List<string> Broken { get; } = new();
    }

    /// <summary>
    /// 译文核对。收集所有会经过翻译显示的中文源文本，与译文文件逐条比对。
    /// 源文本有三处：代码里的 L 与 Tr 字面量、场景文件里的界面文字、配置与技能资源里经 L 显示的字段。
    /// </summary>
    public static class LocalizationAudit
    {
        /// <summary>Data/Crossing 下经过 L 显示的字段。带 English 或 Hint 字段的配置走 Word，不在此列。</summary>
        public static readonly Dictionary<string, string[]> ConfigFields = new()
        {
            ["actors"] = new[] { "Name", "Description" }, ["perks"] = new[] { "Name", "Description" }, ["items"] = new[] { "Name", "Description" },
            ["sites"] = new[] { "Name" }, ["weapons"] = new[] { "Name" }, ["gear"] = new[] { "Name" },
        };

        static readonly Regex CodeText = new(@"\b(?:L|Tr)\(\s*(""(?:[^""\\]|\\.)*"")", RegexOptions.Compiled);
        static readonly Regex SceneText = new(@"^\s*(?:text|tooltip_text|placeholder_text)\s*=\s*""((?:[^""\\]|\\.)*)""", RegexOptions.Compiled | RegexOptions.Multiline);

        /// <summary>执行核对。</summary>
        /// <param name="root">工程根目录，如 res://。</param>
        /// <param name="poText">译文文件内容。</param>
        /// <param name="extra">调用方补充的源文本，如技能资源里的名称与说明。</param>
        public static LocalizationReport Run(string root, string poText, IEnumerable<string> extra)
        {
            var report = new LocalizationReport();
            var sources = Sources(root);
            sources.UnionWith(extra.Where(HasChinese));
            var entries = PoFile.Parse(poText);
            var byId = new Dictionary<string, PoEntry>();
            foreach (var entry in entries)
            {
                if (entry.MsgId.Length == 0) continue;
                if (!byId.TryAdd(entry.MsgId, entry)) { report.Broken.Add("duplicate: " + entry.MsgId); continue; }
                if (entry.MsgStr.Length == 0) report.Untranslated.Add(entry.MsgId);
                if (!PlaceholdersEqual(entry.MsgId, entry.MsgStr)) report.Broken.Add("placeholders: " + entry.MsgId);
            }
            report.Missing.AddRange(sources.Where(s => !byId.ContainsKey(s)).OrderBy(s => s, StringComparer.Ordinal));
            report.Orphan.AddRange(byId.Keys.Where(id => !sources.Contains(id) && HasChinese(id)).OrderBy(id => id, StringComparer.Ordinal));
            return report;
        }

        /// <summary>译文与源文本的占位符序号必须一致；译文为空时留给译者，不报错。</summary>
        static bool PlaceholdersEqual(string id, string str) => str.Length == 0 || PoFile.Placeholders(id).SetEquals(PoFile.Placeholders(str));

        /// <summary>收集工程里会经过翻译显示的中文源文本。</summary>
        /// <param name="root">工程根目录。</param>
        public static HashSet<string> Sources(string root)
        {
            var sources = new HashSet<string>();
            foreach (var file in ContentFiles.Under(root + "/Chapter", ".cs", "Test", "Deprecated").Concat(ContentFiles.Under(root + "/Scripts", ".cs", "Test", "Deprecated")).Concat(ContentFiles.Under(root + "/UI", ".cs", "Test", "Deprecated")))
                foreach (Match m in CodeText.Matches(FileAccess.GetFileAsString(file)))
                    Add(sources, JsonSerializer.Deserialize<string>(m.Groups[1].Value));
            foreach (var file in ContentFiles.Under(root + "/Scenes", ".tscn").Concat(ContentFiles.Under(root + "/Chapter", ".tscn")).Concat(ContentFiles.Under(root + "/UI", ".tscn")))
                foreach (Match m in SceneText.Matches(FileAccess.GetFileAsString(file))) Add(sources, JsonSerializer.Deserialize<string>("\"" + m.Groups[1].Value + "\""));
            foreach (var (table, fields) in ConfigFields)
            {
                using var doc = JsonDocument.Parse(FileAccess.GetFileAsString($"{root}/Data/Crossing/{table}.json"));
                Collect(doc.RootElement, fields, sources);
            }
            return sources;
        }

        /// <summary>递归收集配置里指定字段的字符串值。</summary>
        static void Collect(JsonElement node, string[] fields, HashSet<string> sources)
        {
            if (node.ValueKind == JsonValueKind.Object)
                foreach (var property in node.EnumerateObject())
                {
                    if (fields.Contains(property.Name) && property.Value.ValueKind == JsonValueKind.String) Add(sources, property.Value.GetString());
                    Collect(property.Value, fields, sources);
                }
            else if (node.ValueKind == JsonValueKind.Array)
                foreach (var item in node.EnumerateArray()) Collect(item, fields, sources);
        }

        static void Add(HashSet<string> sources, string text)
        {
            if (HasChinese(text)) sources.Add(text);
        }

        /// <summary>是否含有汉字。纯符号或英文的源文本不进译文文件。</summary>
        static bool HasChinese(string text) => !string.IsNullOrEmpty(text) && text.Any(c => c >= 0x4e00 && c <= 0x9fff);

    }

    /// <summary>内容目录的文件枚举。</summary>
    public static class ContentFiles
    {
        /// <summary>列出目录及子目录下指定扩展名的文件，跳过隐藏文件；skip 为不进入的子目录名。</summary>
        /// <param name="dir">目录。</param>
        /// <param name="extension">扩展名，含句点。</param>
        /// <param name="skip">不进入的子目录。</param>
        public static IEnumerable<string> Under(string dir, string extension, params string[] skip)
        {
            using var access = DirAccess.Open(dir);
            if (access == null) yield break;
            access.ListDirBegin();
            for (var name = access.GetNext(); name != ""; name = access.GetNext())
            {
                if (name.StartsWith(".")) continue;
                string path = dir + "/" + name;
                if (access.CurrentIsDir()) { if (!skip.Contains(name)) foreach (var file in Under(path, extension, skip)) yield return file; }
                else if (name.EndsWith(extension, StringComparison.OrdinalIgnoreCase)) yield return path;
            }
            access.ListDirEnd();
        }
    }
}
