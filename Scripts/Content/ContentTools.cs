using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Customization;
using Godot;
using Logs;

namespace Content
{
    /// <summary>
    /// 内容工具：译文核对与同步、Data 目录文件登记、资源引用检查。供 crossing-l10n 命令与 crossing-test 调用，不参与游戏运行时。
    /// </summary>
    public static class ContentTools
    {
        /// <summary>英译文件路径。</summary>
        public const string PoPath = "res://Data/Localization/crossing.en.po";

        static readonly Regex ResourcePath = new("\"res://[^\"]+\"", RegexOptions.Compiled);
        static readonly Regex[] Loaded =
        {
            new(@"^Data/Crossing/(actors|balance|dialogue|gear|items|loot|perks|resonances|sites|skills|weapons)\.json$", RegexOptions.Compiled),
            new(@"^Data/Content/(stats|tags|skills)\.json$", RegexOptions.Compiled),
            new(@"^Data/Content/rules/[^/]+\.json$", RegexOptions.Compiled),
            new(@"^Data/Localization/[^/]+\.po$", RegexOptions.Compiled),
            new(@"^Data/(Skills|Growth)/[^/]+\.tres$", RegexOptions.Compiled),
        };

        /// <summary>核对译文文件。write 为真时把缺失的源文本追加为空译文并写回。返回核对结果。</summary>
        /// <param name="write">是否把缺失的源文本写入译文文件。</param>
        /// <param name="extra">代码与配置之外会经过翻译显示的文本，如技能资源的名称与说明。</param>
        public static LocalizationReport Localization(bool write, IEnumerable<string> extra)
        {
            string text = JsonConfigLoader.ReadAllText(PoPath) ?? throw new InvalidOperationException(PoPath);
            var report = LocalizationAudit.Run("res://", text, extra);
            Logger2.Info("Localization: {0} missing, {1} untranslated, {2} unused, {3} broken", report.Missing.Count, report.Untranslated.Count, report.Orphan.Count, report.Broken.Count);
            foreach (var item in report.Missing) Logger2.Warn("Localization missing: {0}", item);
            foreach (var item in report.Broken) Logger2.Error("Localization {0}", item);
            if (write && report.Missing.Count > 0)
            {
                using var file = FileAccess.Open(PoPath, FileAccess.ModeFlags.Write);
                if (file == null) throw new InvalidOperationException("Cannot write " + PoPath);
                file.StoreString(PoFile.Append(text, report.Missing));
                Logger2.Info("Localization: appended {0} entries", report.Missing.Count);
            }
            return report;
        }

        /// <summary>Data 目录下每个文件都应由某个加载方读取。返回没有登记的文件，以及登记了却不存在的配置表。</summary>
        public static List<string> UnloadedFiles()
        {
            var problems = new List<string>();
            foreach (var file in ContentFiles.Under("res://Data", ""))
            {
                if (file.EndsWith(".md") || file.EndsWith(".import") || file.EndsWith(".uid")) continue;
                string relative = file["res://".Length..];
                if (!Loaded.Any(pattern => pattern.IsMatch(relative))) problems.Add(relative);
            }
            foreach (var table in LocalizationAudit.ConfigFields.Keys.Concat(new[] { "balance", "dialogue", "loot", "resonances", "skills" }))
                if (!FileAccess.FileExists($"res://Data/Crossing/{table}.json")) problems.Add("Data/Crossing/" + table + ".json");
            foreach (var name in new[] { "stats", "tags", "skills" })
                if (!FileAccess.FileExists($"res://Data/Content/{name}.json")) problems.Add("Data/Content/" + name + ".json");
            return problems;
        }

        /// <summary>配置里写出的 res:// 路径必须指向存在的文件。返回指向不存在文件的配置项。</summary>
        public static List<string> MissingResources()
        {
            var problems = new List<string>();
            foreach (var file in ContentFiles.Under("res://Data/Crossing", ".json").Concat(ContentFiles.Under("res://Data/Content", ".json")))
                foreach (Match m in ResourcePath.Matches(FileAccess.GetFileAsString(file)))
                {
                    string path = m.Value[1..^1];
                    if (!ResourceLoader.Exists(path) && !FileAccess.FileExists(path)) problems.Add(file + " -> " + path);
                }
            return problems;
        }
    }
}
