using System;
using System.Diagnostics;
using Godot;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using Content;
using Core;
using Skills;
using Customization;

public partial class Crossing
{
    /// <summary>
    /// 合成目录：在真实表之上追加英雄、装备、主动技能与被动强化到目标规模，用来做引用检查与容量压测。
    /// 追加的英雄复用现有图集与天赋，装备只引用已登记效果，技能复制火球的资源与积木。不写入任何文件。
    /// </summary>
    sealed class SyntheticCatalog : IDisposable
    {
        public readonly CrossingCatalog Catalog;
        readonly string realActors=JsonConfigLoader.ReadAllText("res://Data/Crossing/actors.json"),realItems=JsonConfigLoader.ReadAllText("res://Data/Crossing/items.json"),
            realSkills=JsonConfigLoader.ReadAllText("res://Data/Crossing/skills.json"),realPerks=JsonConfigLoader.ReadAllText("res://Data/Crossing/perks.json"),
            realPlans=JsonConfigLoader.ReadAllText("res://Data/Content/skills.json");
        public SyntheticCatalog(int heroes,int items,int skills,int perks){
            var actors=JsonNode.Parse(realActors).AsArray();
            var talents=new[]{"talent_hunter","talent_scavenger"};
            var weapons=JsonNode.Parse(JsonConfigLoader.ReadAllText("res://Data/Crossing/weapons.json")).AsArray().Select(n=>n["Id"].GetValue<string>()).ToArray();
            int next=actors.Count;
            for(int i=2;i<heroes;i++)actors.Add(new JsonObject{["Index"]=next+i-2,["Id"]=$"hero_{i}",["Kind"]="hero",["Name"]=$"试作角色 {i}",["Sheet"]="res://Asserts/Crossing/hunter.png",
                ["Stats"]=new JsonObject{["hp"]=100,["speed"]=102,["damage"]=0},["Description"]="合成",["Talent"]=talents[i%2],["Abilities"]=new JsonArray("FireBallSkill"),["Weapon"]=weapons[i%weapons.Length]});
            var table=JsonNode.Parse(realItems).AsArray();var effects=new[]{"move_bonus","fire_seconds","extra_chain","dash_speed","rapid_guard","first_guard"};
            var values=new[]{0.1f,1f,1f,400f,0.7f,0.6f};
            for(int i=table.Count;i<items;i++)table.Add(new JsonObject{["Index"]=i,["Icon"]=i%32,["Id"]=$"item_{i}",["Name"]=$"试作装备 {i}",["Slot"]=i%3,["Value"]=values[i%6],["Effect"]=effects[i%6]});
            var casts=JsonNode.Parse(realSkills).AsArray();var plans=JsonNode.Parse(realPlans);
            for(int i=casts.Count;i<skills;i++){
                casts.Add(new JsonObject{["Id"]=$"skill_{i}",["Icon"]=2,["Form"]="projectile",["Damage"]="ember",["Spread"]=0.32,["Power"]=38,["Radius"]=54,["Speed"]=235,["Cue"]=7});
                plans["Skills"].AsArray().Add(new JsonObject{["Id"]=$"skill_{i}",["Targeting"]="direction",["Reach"]="projectile",
                    ["Blocks"]=new JsonArray(new JsonObject{["Block"]="fan",["Count"]="shots",["Power"]="power",["Speed"]="speed",["Spread"]="spread",["Radius"]="area",["Detonate"]=new JsonObject{["Branch"]=3}})});
                SkillRegistry.Register(new SkillData{SkillId=$"skill_{i}",SkillName=$"试作技能 {i}",Cooldown=2,ManaCost=10,ProjectileCount=3});
            }
            var list=JsonNode.Parse(realPerks).AsArray();
            for(int i=list.Count;i<perks;i++)list.Add(new JsonObject{["Index"]=i,["Icon"]=i%32,["Id"]=$"perk_{i}",["Name"]=$"试作强化 {i}",["Description"]="合成",["Value"]=1});
            string actorsJson=actors.ToJsonString(),itemsJson=table.ToJsonString(),skillsJson=casts.ToJsonString(),perksJson=list.ToJsonString();
            SkillPlansJson=plans.ToJsonString();
            CrossingCatalog.ReadText=path=>path.EndsWith("actors.json")?actorsJson:path.EndsWith("items.json")?itemsJson:path.EndsWith("perks.json")?perksJson:path.EndsWith("skills.json")&&!path.Contains("Content")?skillsJson:JsonConfigLoader.ReadAllText(path);
            Catalog=new CrossingCatalog();
        }
        public void Dispose(){CrossingCatalog.ReadText=JsonConfigLoader.ReadAllText;SkillPlansJson=null;}
    }

    /// <summary>
    /// 容量压测：两档合成目录各自通过目录校验与逐条引用检查，并记录目录构建、抽选、属性、装备聚合与存读档的耗时；
    /// 规模翻倍时抽选与属性的耗时增长必须接近线性。结果以 SCALE 行输出。任一项不符即抛异常。
    /// </summary>
    void CheckContentScale(){
        var real=config;double[] roll=new double[2],stat=new double[2],equip=new double[2],save=new double[2];
        int[][] scales={[100,500,500,500],[200,1000,1000,1000]};
        for(int s=0;s<scales.Length;s++){
            int heroes=scales[s][0],items=scales[s][1],skills=scales[s][2],perks=scales[s][3];
            using var synthetic=new SyntheticCatalog(heroes,items,skills,perks);
            var watch=Stopwatch.StartNew();
            config=synthetic.Catalog;
            try{
                LoadCatalog();
                double catalogMs=watch.Elapsed.TotalMilliseconds;
                if(config.Heroes.Length!=heroes||config.Items.Length!=items||config.Skills.Count!=skills||config.Perks.Length!=perks)throw new Exception("synthetic counts");
                // Every entry resolves to something the game can use: a weapon per hero, an effect per item, a resource and plan per skill.
                if(config.Heroes.Any(h=>!config.WeaponById.ContainsKey(h.Weapon))||config.Items.Any(i=>!i.AllEffects.Any(e=>CrossingCatalog.EffectStack.ContainsKey(e.Effect)))||
                   config.Skills.Values.Any(c=>c.Data==null||Plan(c)==null))throw new Exception("synthetic references");
                var random=new RandomService();random.Seed(1);
                int[] owned=new int[perks];
                watch.Restart();for(int i=0;i<200;i++)UpgradeRoll.Choose(config,owned,-1,true,true,7,1,Array.Empty<int>(),random,false);roll[s]=watch.Elapsed.TotalMilliseconds/200;
                Begin();ClearEnemies();
                watch.Restart();for(int i=0;i<2000;i++)Stat("damage");stat[s]=watch.Elapsed.TotalMilliseconds/2000;
                int[] gear={items-1,items-2,items-3};
                watch.Restart();for(int i=0;i<2000;i++)config.Equipped(gear,"move_bonus");equip[s]=watch.Elapsed.TotalMilliseconds/2000;
                for(int i=0;i<500;i++)a.bag.Add(config.RollGear(i,config.Items[i%items]));
                watch.Restart();StampContentIds(profile);var copy=JsonSerializer.Deserialize<Profile>(JsonSerializer.SerializeToUtf8Bytes(profile,json),json);ResolveContentIds(copy);save[s]=watch.Elapsed.TotalMilliseconds;
                if(copy.active.bag.Count!=500)throw new Exception("bag round trip");
                GD.Print($"SCALE heroes={heroes} items={items} skills={skills} perks={perks} catalog={catalogMs:0}ms roll={roll[s]:0.###}ms stat={stat[s]:0.####}ms equip={equip[s]:0.####}ms save500={save[s]:0}ms");
            }
            finally{DetachActors();ClearEnemies();config=real;LoadCatalog();profile=new Profile();}
        }
        // Doubling every table may not triple the per-call cost of the roll or the stat read.
        if(roll[1]>Math.Max(roll[0]*3.5,roll[0]+2)||stat[1]>Math.Max(stat[0]*3.5,stat[0]+.01))throw new Exception($"superlinear growth roll {roll[0]:0.###}->{roll[1]:0.###} stat {stat[0]:0.####}->{stat[1]:0.####}");
    }

    /// <summary>crossing-content 命令：目录、规则、译文与资源的一次性批量检查，再做两档合成目录的引用检查与容量压测。</summary>
    void ContentReport(){
        try{
            LoadCatalog();
            var stats=ContentLoader.LoadStats();var tags=ContentLoader.LoadTags();
            var rules=ContentLoader.ValidateRules(stats,tags,RuleRefs());
            var unloaded=ContentTools.UnloadedFiles();var missing=ContentTools.MissingResources();
            var report=ContentTools.Localization(false,config.Skills.Values.Select(c=>c.Data).SelectMany(d=>new[]{d.SkillName,d.Description}));
            if(unloaded.Count>0)throw new Exception("unloaded data files: "+string.Join(", ",unloaded));
            if(missing.Count>0)throw new Exception("missing resources: "+string.Join(", ",missing));
            if(report.Missing.Count>0||report.Broken.Count>0)throw new Exception("l10n problems: "+string.Join(", ",report.Missing.Concat(report.Broken).Take(5)));
            GD.Print($"CONTENT actors={config.Actors.Length} heroes={config.Heroes.Length} enemies={config.Actors.Length-config.Heroes.Length} weapons={config.Weapons.Length} items={config.Items.Length} perks={config.Perks.Length} skills={config.Skills.Count} sites={config.Sites.Length} rules={rules.Count} l10n untranslated={report.Untranslated.Count}");
            CheckContentScale();
            GD.Print("CROSSING CONTENT PASS");GetTree().Quit(0);
        }
        catch(Exception e){GD.PrintErr(e);GetTree().Quit(1);}
    }
    /// <summary>crossing-sim 命令：六套试配在固定种子下的木桩输出、全程演练通关率、受击与对照，以 SIM 行输出供调平参考。</summary>
    void SimReport(){
        try{
            testing=true;LoadCatalog();profile=new Profile();Begin();EnterTraining();CheckCombos();
            int[] seeds={1001,1002,1003};
            for(int i=0;i<Trials.Length;i++){
                float dps=0;int cleared=0,control=0,hits=0;float best=0,worst=float.MaxValue;
                foreach(int seed in seeds){
                    var m=TrialMetrics(i,seed);dps+=m.D30/30;cleared+=m.Cleared?1:0;control+=m.Stationary?1:0;hits+=m.Hits;
                    best=Math.Max(best,m.D30/30);worst=Math.Min(worst,m.D30/30);
                    GD.Print($"SIM {Trials[i].Label} seed={seed} dmg2s={m.D2:0} dmg8s={m.D8:0} dmg30s={m.D30:0} cleared={m.Cleared} hits={m.Hits} control={m.Stationary}");
                }
                GD.Print($"SIMSUMMARY {Trials[i].Label} trials={seeds.Length} dps30={dps/seeds.Length:0.#} min={worst:0.#} max={best:0.#} cleared={cleared}/{seeds.Length} control={control}/{seeds.Length} avgHits={hits/(float)seeds.Length:0.#}");
            }
            GD.Print("CROSSING SIM PASS");GetTree().Quit(0);
        }
        catch(Exception e){GD.PrintErr(e);GetTree().Quit(1);}
    }
}
