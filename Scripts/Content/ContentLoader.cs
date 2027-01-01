using System;
using System.Collections.Generic;
using System.Text.Json;
using System.Text.Json.Serialization;
using Customization;

namespace Content
{
    /// <summary>
    /// 内容加载入口。读取 res://Data/Content 下的属性表与标签表并执行交叉校验。
    /// </summary>
    public static class ContentLoader
    {
        const string StatsPath = "res://Data/Content/stats.json";
        const string TagsPath = "res://Data/Content/tags.json";
        const string RulesDir = "res://Data/Content/rules";

        /// <summary>加载属性表。</summary>
        public static StatCatalog LoadStats() => StatCatalog.FromJson(JsonConfigLoader.ReadAllText(StatsPath));

        /// <summary>加载标签表。</summary>
        public static TagCatalog LoadTags() => TagCatalog.FromJson(JsonConfigLoader.ReadAllText(TagsPath));

        /// <summary>
        /// 加载属性表与标签表并交叉校验。任何一条失败都抛出异常。
        /// </summary>
        /// <returns>校验通过的属性表。</returns>
        public static StatCatalog ValidateAll()
        {
            var stats = LoadStats();
            var tags = LoadTags();
            if (tags.Events.Count == 0) throw new InvalidOperationException("tags.json has no events");
            tags.Validate(stats);
            return stats;
        }

        /// <summary>规则与积木文件的反序列化选项：枚举按名称书写，积木参数可写成数字或表达式。</summary>
        public static JsonSerializerOptions JsonOptions { get; } = new(JsonSerializerDefaults.General)
        { Converters = { new JsonStringEnumConverter(allowIntegerValues: false), new BlockValueJson() } };

        const string SkillsPath = "res://Data/Content/skills.json";

        /// <summary>
        /// 加载并校验积木表，要求与技能目录一一对应。
        /// </summary>
        /// <param name="skillIds">技能目录里的术法 Id。</param>
        /// <returns>按术法 Id 索引的积木组合。</returns>
        public static IReadOnlyDictionary<string, SkillPlan> ValidateSkills(IEnumerable<string> skillIds, string json = null)
        {
            var catalog = SkillCatalog.FromJson(json ?? JsonConfigLoader.ReadAllText(SkillsPath) ?? throw new InvalidOperationException(SkillsPath));
            catalog.Cover(skillIds);
            return catalog.ById;
        }

        /// <summary>读取规则目录下的全部文件内容，目录不存在时为空表。</summary>
        /// <returns>文件名与内容。</returns>
        public static List<(string File, string Json)> ReadRuleFiles()
        {
            var files = new List<(string, string)>();
            foreach (var name in JsonConfigLoader.ListJsonFiles(RulesDir))
                files.Add((name, JsonConfigLoader.ReadAllText(RulesDir + "/" + name) ?? ""));
            return files;
        }

        /// <summary>
        /// 加载并校验全部规则文件。
        /// </summary>
        /// <param name="stats">属性表。</param>
        /// <param name="tags">标签表。</param>
        /// <param name="refs">已注册的技能与武器 Id。</param>
        /// <returns>校验通过的规则。</returns>
        public static List<RuleDef> ValidateRules(StatCatalog stats, TagCatalog tags, ContentRefs refs)
            => ContentValidator.Validate(ReadRuleFiles(), stats, tags, refs);
    }
}
