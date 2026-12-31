using System;
using System.Collections.Generic;
using System.Linq;
using Content;
using Customization;
using Godot;

public partial class Crossing
{
    /// <summary>crossing-l10n 命令：核对英译文件，带 --write 时补上缺失的条目。有问题即以 1 退出。</summary>
    void L10n(bool write){
        LoadCatalog();
        var report=ContentTools.Localization(write,SkillTexts());
        if(write)report=ContentTools.Localization(false,SkillTexts());
        int problems=report.Missing.Count+report.Broken.Count;
        GD.Print($"CROSSING L10N {(problems==0?"PASS":"FAIL")} missing={report.Missing.Count} untranslated={report.Untranslated.Count} unused={report.Orphan.Count} broken={report.Broken.Count}");
        GetTree().Quit(problems==0?0:1);
    }
    /// <summary>技能资源的名称与说明经过 L 显示，不在配置表里，需单独提供给译文核对。</summary>
    IEnumerable<string> SkillTexts()=>config.Skills.Values.Select(c=>c.Data).SelectMany(d=>new[]{d.SkillName,d.Description});

    /// <summary>
    /// 内容工具第 5 步自检：译文文件覆盖全部源文本且无损坏条目，空译文在英文下回退为中文，Data 目录文件全部有加载方，
    /// 配置引用的资源存在，天赋规则与角色一一对应。任一项不符即抛异常。
    /// </summary>
    void CheckContent(){
        string po=JsonConfigLoader.ReadAllText(ContentTools.PoPath);
        var report=LocalizationAudit.Run("res://",po,SkillTexts());
        if(report.Missing.Count>0)throw new Exception("l10n missing: "+report.Missing[0]);
        if(report.Broken.Count>0)throw new Exception("l10n broken: "+report.Broken[0]);
        // 英文下每条源文本都有显示结果：空译文回退为中文，不会显示空白
        string locale=TranslationServer.GetLocale();
        try{
            TranslationServer.SetLocale("en");
            foreach(var entry in PoFile.Parse(po)){
                if(entry.MsgId.Length==0)continue;
                string shown=TranslationServer.Translate(entry.MsgId);
                if(shown!=entry.MsgId&&(entry.MsgStr.Length==0||shown!=entry.MsgStr))throw new Exception("l10n en: "+entry.MsgId+" -> "+shown);
            }
        }
        finally{TranslationServer.SetLocale(locale);}
        var unloaded=ContentTools.UnloadedFiles();
        if(unloaded.Count>0)throw new Exception("unloaded data files: "+string.Join(", ",unloaded));
        var missing=ContentTools.MissingResources();
        if(missing.Count>0)throw new Exception("missing resources: "+string.Join(", ",missing));
        // 天赋规则与角色一一对应
        var stats=ContentLoader.LoadStats();var tags=ContentLoader.LoadTags();
        var rules=ContentLoader.ValidateRules(stats,tags,new ContentRefs{Skills=config.Skills.Keys.ToHashSet(),Weapons=config.Weapons.Select(w=>w.Id).ToHashSet()});
        var talents=rules.Where(r=>r.Source.Type=="talent").Select(r=>r.Id).ToArray();
        var owners=config.Actors.Select(x=>x.Talent).Where(t=>talents.Contains(t)).ToArray();
        if(talents.Length!=owners.Length||talents.Distinct().Count()!=owners.Length||owners.Except(talents).Any()||talents.Except(owners).Any())
            throw new Exception("talent owners: "+string.Join(",",talents)+" vs "+string.Join(",",owners));
    }
}
