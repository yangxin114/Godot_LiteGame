using System;
using System.Linq;
using Godot;
using Core;
using Characters;
using Components;
using Customization;
using Skills;
using Entities;
using V = Godot.Vector2;

public partial class Crossing
{
    CrossingCatalog config;
    int kindHusk,kindRunner,kindArcher,kindBloater,kindGuard;
    int Site(string kind)=>config.SiteOf[kind];
    string KindOf(int site)=>config.Sites[site].Kind;
    string ActorRole(int k)=>k>=0&&k<config.Actors.Length?config.Actors[k].Role:"";
    bool Boss(Mob m)=>config.Actors[m.k].Role=="boss";
    bool Elite(Mob m)=>config.Actors[m.k].Role=="elite";
    /// <summary>精英与首领：不可击退、不吃小兵控制，命中率与增伤按重甲结算。</summary>
    bool Heavy(Mob m)=>Boss(m)||Elite(m);
    RandomService RandomSource => GameRoot.I.Random;
    CrossingInputComponent controlsInput;
    CrossingCombatComponent timers;
    readonly static EventBus<Slain> kills = new();
    readonly record struct Slain(int Id, V Position);
    bool consumedLeft;

    void ClearEnemies()
    {
        foreach(var mob in a.mobs) mob.Release();
        a.mobs.Clear();
    }
    void DetachActors()
    {
        foreach(var mob in a.mobs) mob.Release();
        a.Release();
        timers=null; controlsInput=null;
    }
    void AttachActors()
    {
        a.Attach(this,true);
        controlsInput=a.Node.GetComponent<CrossingInputComponent>();
        timers=a.Combat;
        timers.StartCooldown("Q",a.q);
        timers.StartCooldown("E",a.e);
        foreach(var mob in a.mobs) mob.Attach(this,false);
    }
    float EquippedValue(string effect,float fallback=0)=>config.Equipped(a.gear,effect,fallback);
    CrossingCatalog.GearRoll EquippedRoll(int slot)
    {
        if(a.gearRolls==null || slot<0 || slot>=a.gearRolls.Length || slot>=a.gear.Length || a.gear[slot]<0) return null;
        var roll=a.gearRolls[slot];
        return roll!=null && roll.Item==a.gear[slot] ? roll : null;
    }
    float GearSum(string stat)
    {
        float sum=Customization.CrossingCatalog.EffectStack.ContainsKey(stat)?EquippedValue(stat):0;
        for(int slot=0;slot<a.gear.Length;slot++) sum+=EquippedRoll(slot)?.Stat(config,stat) ?? 0;
        return sum;
    }
    // Dmg stays as the entry class defines it; combat and detail text read these instead.
    float HitPower => Dmg*(1+Stat("damage"));
    float CritChance => Stat("crit");
    float SkillBase(CrossingCatalog.Cast cast) => cast.Power*Growth(cast)*(1+Stat("skill_power"));
    float SkillCost(CrossingCatalog.Cast cast) => cast.Data.ManaCost*(School(cast)==2?1-Rules.FlowCost:1)*(a.burst>0?.5f:1)*(1-Stat("mana_cost"));
    // Burst already advances timers 1.5x, so only affixes apply here; display divides by burst separately.
    float SkillCooldown(CrossingCatalog.Cast cast) => cast.Data.Cooldown*(School(cast)==2?1-Rules.FlowCooldown:1)*(1-Stat("cooldown"))*(1-Rules.RankCooldown*(Rank(cast)-1));
    float SkillArea(CrossingCatalog.Cast cast) => cast.Radius*(cast.Form=="area"&&School(cast)==1?1+Rules.ShapeArea:1)*(1+Stat("area"));
    float PowerOf(int i) => config.Perks[i].Value;
    CrossingCatalog.Weapon EquippedWeapon => config.Weapons[a.weapon];
    CrossingCatalog.Cast Natural=>config.Skills[config.Actors[a.hero].Abilities[0]];
    CrossingCatalog.Cast Innate=>config.Skills.TryGetValue(a.mainArt??"",out var art)&&CrossingCatalog.Swappable(art)?art:Natural;
    CrossingCatalog.Cast Learned => Active<0?null:config.Skills[config.Perks[Active].Skill];
    bool Swapped=>a.swapArts&&CrossingCatalog.Swappable(Learned);
    CrossingCatalog.Cast Primary=>Swapped?Learned:Innate;
    CrossingCatalog.Cast Secondary=>Swapped?Innate:Learned;
    void SwapArts()=>SwapArts(true);
    void SwapArts(bool notify){
        if(!CrossingCatalog.Swappable(Learned))return;
        a.swapArts=!a.swapArts;a.autoMode=2;a.requestAuto=false;
        a.q=a.e=Math.Max(a.q,a.e);
        timers.StartCooldown("Q",a.q);timers.StartCooldown("E",a.e);
        queued=Intent.None;
        if(notify)Changed(SlotKey(2)+" · "+L(Primary.Data.SkillName));
    }
    void LoadCatalog()
    {
        config??=new CrossingCatalog();
        ValidateCombos();
        foreach(var weapon in config.Weapons)
            if(!Signatures.TryGetValue(weapon.Id,out var names)||names.Length!=2||
               !SignatureEnglish.TryGetValue(weapon.Id,out var english)||english.Length!=2)
                throw new InvalidOperationException("Missing weapon signatures: "+weapon.Id);
        // Enemy kinds the combat code treats specially, resolved by id so the table can be reordered or extended.
        int Kind(string id)=>config.ActorById.TryGetValue(id,out var actor)?actor.Index:throw new InvalidOperationException($"Missing enemy {id}");
        instructor.k=config.Boss.Index;telemetry.IsElite=Elite;
        kindHusk=Kind("husk");kindRunner=Kind("runner");kindArcher=Kind("archer");kindBloater=Kind("bloater");kindGuard=Kind("guard");
        foreach(var t in Rules.Trials){
            if(t.Hero<0||t.Hero>=config.Actors.Length||config.Actors[t.Hero].Kind!="hero"||
                !config.Weapons.Any(w=>w.Id==t.Weapon)||!config.PerkById.ContainsKey(t.Talent)||
                !config.Skills.ContainsKey(t.Main)||!config.Perks.Any(p=>p.Skill==t.Auto)||
                t.Main!=config.Actors[t.Hero].Abilities[0]&&!CrossingCatalog.Swappable(config.Skills[t.Main])||
                !Rules.Paths.Any(p=>p.Id==t.Path1)||!Rules.Paths.Any(p=>p.Id==t.Path2))
                throw new InvalidOperationException("Invalid trial "+t.Label);
        }
        RelayNames = new[] { L("断桥 · 放电"), L("车道 · 诱闸"), L("古庙 · 回春") };
        controls = new[] { L("上移"), L("下移"), L("左移"), L("右移"), Word("主术","Primary"), Word("副术","Secondary"), L("闪避"), L("源质爆发"), L("交互确认"), L("区域图"), L("静音"), Word("背包","Bag"), Word("行装","Gear") };
        Icons=config.Sites.Select(x=>x.Icon).ToArray();
        Sites=config.Sites.Select(x=>L(x.Name)).ToArray();
        Gear=config.Items.Select(x=>L(x.Name)).ToArray();
        Perks=config.Perks.Select(x=>L(x.Name)).ToArray();
        Desc=config.Perks.Select(x=>L(x.Description)).ToArray();
    }

    string Safety => a.gaze>=0?GazeName(a.gaze)+" "+a.gazeRank:a.mirror ? L("被注视") : L("安全");
    string L(string source) => Tr(source);
    string L(string source,params object[] values)
    {
        try { return string.Format(Tr(source),values); }
        catch(FormatException) { return string.Format(source,values); }
    }
    static string[] Languages => TranslationServer.GetLoadedLocales().Prepend("zh").Distinct().ToArray();
    void NextLanguage()
    {
        var options=Languages;
        SetLanguage(options[(Array.IndexOf(options,opt.locale)+1)%options.Length]);
    }
    void SetLanguage(string locale)
    {
        opt.locale=Languages.Contains(locale)?locale:"zh";
        TranslationServer.SetLocale(opt.locale);
        LoadCatalog();
        notice=0;
    }
}
