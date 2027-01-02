using System;
using System.Linq;
using System.Collections.Generic;
using System.Text.Json;

namespace Customization;
public sealed class CrossingBalance
{
    public static readonly string[] TypeKeys={"frost","shock","ember","riftbite","poison","soul"};
    public sealed record Stat(string Id,string Name,string English,float Base,float Cap,bool Flat,string Hint,string Info);
    public sealed record Path(string Id,string Name,string English,Dictionary<string,float> Bonus);
    public sealed record Trait(string Stat,float Scale);
    public Trait[] Traits {get;init;}
    public sealed record GazeStep(int Power,int Cost);
    public GazeStep[] GazeSteps {get;init;}
    public int[] WavePack,WaveLimit,ShopPrices;
    public sealed record Trial(string Name,string Label,string Weapon,string Talent,string Main,string Auto,int Focus,int Hero,bool MainMax,string Path1,string Path2);
    public Trial[] Trials;
    /// <summary>本章首领的 Actor Id，由 CrossingCatalog 对照 actors.json 校验。</summary>
    public string Boss;
    public sealed record Combo(string Weapon,string Name,string English,string First,string Second,string StatA,string StatB,float Window,float Cooldown,float Radius,float Value,float Power);
    public Combo[] Combos;
    public int PoisonTicks, PoisonLimit, BlastTargets, BleedTicks;
    public float PoisonInterval, BowPoison, BladePoison, BloodSpeed, PoisonMain, PoisonSplash, PoisonRadius;
    public float CinderTime,CinderBoost,CinderRefund,DischargeBoost,ReactDelay;
    public float ComboCost,ScatterRefund;
    public float RepeatBlast;
    public float CounterWard,BoneGuard;
    public float ReactionDelay;
    public float RelayRetry,SealGuard,RootHeal,TideDash;
    public float ReactionWindow,BloomGain;
    public int[] PathLevels;
    public int StudyCap,HuntWindow;
    public int ScoutPack,ShopRefresh,GazeCap;
    public float BoneEchoDelay,BoneEchoPower;
    public float AutoHealAt,AutoRange;
    public float StaggerSeconds,Finisher;
    public Path[] TemperPaths {get;init;}
    public int TransferCost,TemperCost,EtchCost,PolishCost,SalvageBase,SalvageStep,BranchRank,AwakenRank,RespecCost,ShapeTargets,ShapeWaves,ShapeShots;
    public float FlowCost,FlowCooldown,ShapeArea,ShapePower,ShapeDuration,AwakenCharge,AwakenRoll,PolishStep,EtchRoll;
    public sealed record Group(string Name,string English,string[] Keys);
    public sealed record LegacyOption(string Id,string Name,string English,int Cost,int Value);
    public Group[] StatGroups {get;init;}
    public LegacyOption[] Legacy {get;init;}
    public float BossFinalAt,BossLastTempo,CrossWarning,CrossDamage,CrossSafeHalf,BossPressure,WaveHeal,GateHeal,RouteWindow;
    public Stat[] Stats {get;init;}
    public Path[] Paths {get;init;}
    public int[] ForgeCosts {get;init;}
    public int PointsPerLevel,PathCap,SkillMax,FusionCost;
    public float FodderSeconds,FodderMin,FodderMax;
    public int EnvironmentCoin,EnvironmentCharge,EnvironmentBonus,BonusKills;
    public float EmberSeconds,EmberRadius,TwinAngle,TwinDamage,ThunderRadius,ThunderDamage;
    public int ThunderTargets;
    public float SeedInterval,SeedMana,MarkSeconds,ThawDelay,StrikeDelay,StrikeMana,StrikeCharge,CriticalCharge,FirstGuard,FractureBonus;
    public float ArmorScale,ReductionCap,ExecuteAt,DrainLimit,BarrierDelay,BarrierRate,RollTime,
        StaggerBonus,HeavyReduction,LevelDamage,RankPower,RankHaste,RankCooldown,ForgeGain,QualityGain,TraitBase,TraitStep;
    public Dictionary<string,Stat> ById {get;private set;}
    public static CrossingBalance Load(){
        const string file="res://Data/Crossing/balance.json";
        var data=JsonSerializer.Deserialize<CrossingBalance>(JsonConfigLoader.ReadAllText(file),new JsonSerializerOptions{IncludeFields=true});
        data.Validate();
        return data;
    }
    public void Validate(){
        if(PoisonTicks is <1 or >60 || PoisonLimit is <1 or >10 || BlastTargets is <1 or >20 || BleedTicks is <1 or >60 ||
           new[]{PoisonInterval,BowPoison,BladePoison,BloodSpeed,PoisonMain,PoisonSplash,PoisonRadius}.Any(v=>!float.IsFinite(v)||v<=0)||
           PoisonInterval<.1f||BloodSpeed is <1 or >5||PoisonMain>1||PoisonSplash>1)throw new InvalidOperationException("Invalid poison settings");
        if(AutoHealAt is <=0 or >1||AutoRange<=0||StaggerSeconds<=0||Finisher<=0||Traits==null||Traits.Length==0||ThunderTargets<1||new[]{EmberSeconds,EmberRadius,TwinAngle,TwinDamage,ThunderRadius,ThunderDamage}.Any(v=>v<=0)||
            Stats==null||Paths==null||Paths.Length==0||ForgeCosts==null||ForgeCosts.Length!=9||ForgeCosts.Any(c=>c<=0)||TransferCost<0
            || new[]{SeedInterval,MarkSeconds,ThawDelay,StrikeDelay,ArmorScale,RollTime}.Any(v=>!float.IsFinite(v)||v<=0)
            || new[]{SeedMana,StrikeMana,StrikeCharge,CriticalCharge,FirstGuard,FractureBonus,DrainLimit,ReductionCap}.Any(v=>!float.IsFinite(v)||v<0)
            || FirstGuard>=1||FractureBonus>1|| ArmorScale<=0||RollTime<=0||ReductionCap is <0 or >=1||ExecuteAt is <0 or >1||DrainLimit<0||
            BarrierDelay<0||BarrierRate<=0||HeavyReduction is <0 or >1||SkillMax<1||RankCooldown<0||
            RankCooldown*(SkillMax-1)>=1||PointsPerLevel<0||PathCap<=0||FusionCost<0||
            FodderSeconds<=0||FodderMin<=0||FodderMax<FodderMin||EnvironmentCoin<0||EnvironmentCharge<0||EnvironmentBonus<0||BonusKills<1||
            new[]{StaggerBonus,LevelDamage,RankPower,RankHaste,ForgeGain,QualityGain,TraitBase,TraitStep}.Any(v=>v<0))
            throw new InvalidOperationException("Invalid balance limits");
        if(TemperPaths==null||TemperPaths.Length==0||TemperPaths.Select(p=>p.Id).Distinct().Count()!=TemperPaths.Length||
            new[]{TemperCost,EtchCost,PolishCost,SalvageBase,SalvageStep,RespecCost}.Any(v=>v<0)||
            BranchRank<1||AwakenRank<=BranchRank||FlowCost is <0 or >=1||FlowCooldown is <0 or >=1||
            ShapeTargets is <1 or >32||ShapeWaves is <1 or >20||ShapeShots is <1 or >16||
            new[]{ShapeArea,ShapePower,ShapeDuration,AwakenCharge,AwakenRoll}.Any(v=>v<=0)||
            PolishStep is <=0 or >1||EtchRoll is <0 or >1)
            throw new InvalidOperationException("Invalid workshop settings");
        if(BossFinalAt is <=0 or >=.5f||BossLastTempo<1||CrossWarning<1||CrossDamage<=0||
           CrossSafeHalf is <30 or >65||BossPressure<=0||WaveHeal<0||GateHeal<0||RouteWindow<=0||
           StatGroups==null||StatGroups.Length is <1 or >8||StatGroups.Any(g=>g.Keys.Length is <1 or >8)||
           !StatGroups.SelectMany(g=>g.Keys).OrderBy(k=>k).SequenceEqual(Stats.Select(s=>s.Id).OrderBy(k=>k))||
           Legacy==null||!Legacy.Select(l=>l.Id).OrderBy(s=>s).SequenceEqual(new[]{"salvage","scout","scribe"})||
           Legacy.Any(l=>l.Cost<1||l.Value<1))
            throw new InvalidOperationException("Invalid chapter, legacy or stat groups");
        ById=Stats.ToDictionary(s=>s.Id);
        if(new[]{CinderTime,CinderBoost,CinderRefund,DischargeBoost,ReactDelay}.Any(v=>!float.IsFinite(v)||v<=0)||CinderBoost>1||DischargeBoost>1||CinderRefund>=ReactDelay||
            TypeKeys.Any(k=>!ById.ContainsKey(k+"_power")||!ById.TryGetValue(k+"_resist",out var r)||r.Cap>1))throw new InvalidOperationException("Invalid damage types");
        if(GazeSteps?.Length!=3||GazeSteps.Any(x=>x==null||x.Power<1||x.Cost<1)||GazeSteps[1].Cost*GazeCap>=100||
           WavePack?.Length!=2||WaveLimit?.Length!=2||WavePack.Any(x=>x<1)||WaveLimit.Any(x=>x<1)||RepeatBlast is <0 or >1||Trials==null||Trials.Length==0||Trials.Any(t=>t==null||t.Hero<0||t.Main==t.Auto||t.Focus is <0 or >3||t.Path1==t.Path2)||CounterWard<=0||BoneGuard is <0 or >=1||ReactionDelay is <0 or >1||RelayRetry<=0||SealGuard is <=0 or >=1||RootHeal<=0||TideDash<=0||ReactionWindow<=0||BloomGain<=0||PathLevels==null||PathLevels.Length==0||PathLevels.Any(x=>x<2||x>8)||PathLevels.Distinct().Count()!=PathLevels.Length||StudyCap<1||HuntWindow<1||ScoutPack<1||
           BoneEchoDelay<.75f||BoneEchoPower<=0||ShopPrices?.Length!=8||ShopPrices.Any(x=>x<=0)||ShopRefresh<1||GazeCap is <1 or >5||
           "metal wood water fire earth".Split(' ').Any(k=>!ById.ContainsKey(k+"_edge")||!ById.ContainsKey(k+"_ward")))
            throw new InvalidOperationException("Invalid encounter rules");
        string[] required="weapon skill_power crit crit_power breach execute elite speed armor ward rift barrier siphon mana_regen charge_gain dash_cd move cooldown mana_cost area heal damage bleed".Split(' ');
        if(required.Any(k=>!ById.ContainsKey(k))||ById.Count!=required.Length+10+2*TypeKeys.Length||
           Stats.Any(s=>!float.IsFinite(s.Cap)||!float.IsFinite(s.Base)||string.IsNullOrWhiteSpace(s.Hint)||string.IsNullOrWhiteSpace(s.Info)||s.Id.EndsWith("_ward")&&s.Cap>1||s.Cap<s.Base||s.Base<0||string.IsNullOrWhiteSpace(s.Name))||
           new[]{"ward","rift","crit","breach"}.Any(k=>ById[k].Cap>1)||
           new[]{"dash_cd","cooldown","mana_cost"}.Any(k=>ById[k].Cap>=1)||
           Traits.Any(t=>!ById.ContainsKey(t.Stat)||t.Scale<=0)||
           Paths.Select(p=>p.Id).Distinct().Count()!=Paths.Length||
           Paths.Concat(TemperPaths).Any(p=>string.IsNullOrWhiteSpace(p.Id)||p.Bonus==null||p.Bonus.Count==0||
               p.Bonus.Any(b=>!ById.ContainsKey(b.Key)||b.Value<=0)))
            throw new InvalidOperationException("Invalid stat or path in balance.json");
    }
}
