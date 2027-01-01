using System;
using System.Collections.Generic;
using System.Linq;
using Content;
using V=Godot.Vector2;

public partial class Crossing
{
    /// <summary>
    /// 规则运行时自检：天赋来源只接受执行器能解释的效果，施放编号让每次施放独立计数，新局与续局都从空的天赋状态开始。任一项不符即抛异常。
    /// </summary>
    void CheckRuleRuntime(){
        var stats=ContentLoader.LoadStats();var tags=ContentLoader.LoadTags();
        List<RuleDef> Parse(string rule,ContentRefs refs)=>ContentValidator.Validate(new[]{("t.json","{\"Rules\":["+rule+"]}")},stats,tags,refs);
        string Rule(string triggers)=>"{\"Id\":\"probe\",\"Source\":{\"Type\":\"talent\"},\"Triggers\":["+triggers+"]}";
        const string Zone="{\"Id\":\"t\",\"On\":\"on_hit\",\"Do\":[{\"Effect\":\"zone\",\"Tag\":\"fire\",\"Radius\":30,\"Power\":5}]}";
        const string Mana="{\"Id\":\"t\",\"On\":\"on_hit\",\"Limit\":{\"OncePerCast\":true},\"Do\":[{\"Effect\":\"mana\",\"Value\":1}]}";
        // 校验：天赋规则里的效果没有执行器时，加载即拒绝并指出文件、规则、触发器与效果
        try{Parse(Rule(Zone),RuleRefs());throw new Exception("validator accepted talent zone");}
        catch(InvalidOperationException e){if(e.Message!="t.json: rule probe: trigger t: talent rules have no executor for effect zone")throw new Exception("executor message: "+e.Message);}
        var mana=Parse(Rule(Mana),RuleRefs())[0];
        // 引擎：绕过校验的规则在装载时同样被拒绝
        try{new RuleEngine(new StatBlock(stats),new TalentEffects(this)).Add(Parse(Rule(Zone),new ContentRefs())[0]);throw new Exception("engine accepted effect without executor");}
        catch(InvalidOperationException e){if(e.Message!="Rule probe trigger t: no executor for effect zone")throw new Exception("engine executor message: "+e.Message);}
        // 实战：同一来源连续三次施放、每次两段命中，每次施放只触发一次的回灵共触发三次
        int hero=a.hero,weapon=a.weapon,chosen=this.hero,picked=this.weapon;float time=a.time,burst=a.burst,dash=a.dashTime;var aim=a.aim;var run=a;
        try{
            ClearEnemies();Spawn(2,a.p);var m=a.mobs[0];
            a.hero=1;a.weapon=config.Weapons.ToList().FindIndex(w=>w.Mode=="gun");a.burst=0;a.dashTime=0;a.aim=V.Right;m.hp=1000;
            ResetTalent();EmitCast(false,false);engine.Add(mana);
            a.mp=0;a.regen=1;
            for(int cast=0;cast<3;cast++){
                BeginCast();EmitCast(false,false);
                for(int hit=0;hit<2;hit++){a.regen=1;volleyFirst=hit==0?m:null;Hit(m,5,true);}
            }
            if(a.mp!=3)throw new Exception("once per cast fired "+a.mp+" times, expected 3");
            // 新局：旧局 10、11 秒的两次首发命中不带入。新局 1、2、3 秒的三次首发命中应在第三次触发
            ResetTalent();a.mp=0;a.time=10;volleyFirst=m;Hit(m,5,true);a.time=11;volleyFirst=m;Hit(m,5,true);
            if(a.marks.ContainsKey("pierce_ready"))throw new Exception("hunter counted early");
            this.hero=1;this.weapon=a.weapon;profile=new Profile();Begin(false);
            m=a.mobs[0];m.hp=1000;a.regen=1;
            if(talentHero!=a.hero||engine.ActiveRules.Any(r=>r=="probe"))throw new Exception("new run kept talent rules");
            for(int i=1;i<=3;i++){a.time=i;volleyFirst=m;Hit(m,5,true);}
            if(!a.marks.ContainsKey("pierce_ready"))throw new Exception("talent counters leaked into the new run");
            // 续局：标记与计数同样从空开始，返回营地继续与退出重启一致
            a.marks["lingers"]=1;a.time=5;volleyFirst=m;Hit(m,5,true);volleyFirst=m;Hit(m,5,true);
            DetachActors();Begin(true);
            if(a.marks.Count!=0||engine.ActiveRules.Contains("probe"))throw new Exception("resume kept talent state");
            m=a.mobs[0];m.hp=1000;a.regen=1;
            for(int i=1;i<=3;i++){a.time=i;volleyFirst=m;Hit(m,5,true);}
            if(!a.marks.ContainsKey("pierce_ready"))throw new Exception("resume did not reload talent");
        }
        finally{
            a.hero=hero;this.weapon=picked;this.hero=chosen;a.burst=burst;a.time=time;a.dashTime=dash;a.aim=aim;volleyFirst=null;
            if(!ReferenceEquals(a,run)){DetachActors();a=run;AttachActors();}
            ResetTalent();ClearEnemies();
        }
    }
}
