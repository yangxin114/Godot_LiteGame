using System;
using System.Collections.Generic;
using System.Linq;
using Content;

/// <summary>记录引擎触发的效果执行器，只记触发器 Id 与目标上限。</summary>
sealed class RuleRecorder : IRuleEffects
{
    public readonly List<(string Trigger, int? Targets)> Fired = new();
    public IReadOnlyCollection<string> Effects => RuleSchema.Effects;
    public void Apply(EffectDef effect, RuleFiring firing) => Fired.Add((firing.Trigger.Id, firing.Targets));
    public string Names => string.Join(",", Fired.Select(f => f.Trigger).OrderBy(x => x, StringComparer.Ordinal));
    public void Reset() => Fired.Clear();
}

public partial class Crossing
{
    /// <summary>
    /// 规则引擎第 2 步自检：15 条校验各自的拒绝用例、设计文档示例可通过校验，
    /// 以及引擎的条件、计数、限制、触发器上限、前置与单一潮型。任一项不符即抛异常。
    /// </summary>
    void CheckRuleEngineRules(){
        var stats=ContentLoader.LoadStats();var tags=ContentLoader.LoadTags();
        var refs=new ContentRefs{Skills=config.Skills.Keys.ToHashSet(),Weapons=config.Weapons.Select(w=>w.Id).ToHashSet()};
        var skill=config.Skills.Keys.First();var other=config.Skills.Keys.Skip(1).First();
        List<RuleDef> Parse(params string[] rules)=>ContentValidator.Validate(new[]{("t.json","{\"Rules\":["+string.Join(",",rules)+"]}")},stats,tags,refs);
        void Reject(string text,params string[] rules){
            try{Parse(rules);}
            catch(InvalidOperationException e){if(!e.Message.Contains(text))throw new Exception("validator: "+e.Message);return;}
            throw new Exception("validator accepted "+text);
        }
        string Rule(string id,string source,string triggers,string more="")=>$"{{\"Id\":\"{id}\",\"Name\":\"{id}\",\"English\":\"{id}\",\"Source\":{source},\"Triggers\":[{triggers}]{more}}}";
        string Hit(string id,string more="")=>$"{{\"Id\":\"{id}\",\"On\":\"on_hit\",\"Do\":[{{\"Effect\":\"mana\",\"Value\":1}}]{more}}}";
        const string Perk="{\"Type\":\"perk\"}";
        // 读取真实规则目录（目前只有两名角色的天赋）并确认反序列化结果
        ContentLoader.ValidateRules(stats,tags,refs);
        var parsed=Parse(Rule("base",Perk,Hit("t",",\"Limit\":{\"Cooldown\":1}"),",\"Mods\":[{\"Stat\":\"ward\",\"Op\":\"increased\",\"Value\":0.1}]"));
        if(parsed[0].Mods[0].Op!=ModOp.Increased||parsed[0].Triggers[0].Limit.Cooldown!=1)throw new Exception("rule parse");
        // 设计文档 3.1 与 3.7 的示例必须通过校验
        Parse(
            "{\"Id\":\"burn\",\"Source\":{\"Type\":\"perk\"},\"Triggers\":[{\"On\":\"on_hit\",\"Where\":[{\"Check\":\"skill_is\",\"Is\":\""+skill+"\"}],\"Limit\":{\"OncePerCast\":true},\"Do\":[{\"Effect\":\"zone\",\"Tag\":\"fire\",\"Duration\":3,\"Radius\":38,\"Power\":8,\"Element\":\"ember\"}]}]}",
            "{\"Id\":\"kindle\",\"Source\":{\"Type\":\"resonance\",\"Requires\":[\"burn\"]},\"Mods\":[{\"Stat\":\"fire_edge\",\"Op\":\"increased\",\"Value\":0.1}],\"Triggers\":[{\"Id\":\"detonate\",\"On\":\"on_dash_through_zone\",\"Where\":[{\"Check\":\"zone_tag\",\"Is\":\"fire\"},{\"Check\":\"zone_owner\",\"Is\":\"self\"}],\"Limit\":{\"Cooldown\":0.5},\"Do\":[{\"Effect\":\"damage_area\",\"Radius\":88,\"Power\":46,\"Element\":\"ember\"},{\"Effect\":\"remove_zone\"}]}]}",
            "{\"Id\":\"seal_metal\",\"Source\":{\"Type\":\"seal\"},\"Triggers\":[{\"On\":\"on_perfect_dodge\",\"Do\":[{\"Effect\":\"buff\",\"Stat\":\"all_ward\",\"Op\":\"increased\",\"Value\":0.18,\"Duration\":4,\"ConsumeOn\":\"on_hurt\"}]}]}",
            "{\"Id\":\"talent_scavenger\",\"Source\":{\"Type\":\"talent\"},\"Path\":\"anomaly\",\"Triggers\":[{\"On\":\"on_dash_through_enemy\",\"Do\":[{\"Effect\":\"mark\",\"Tag\":\"echo_ready\",\"Duration\":3}]},{\"On\":\"on_hit\",\"Where\":[{\"Check\":\"manual\"},{\"Check\":\"self_has_mark\",\"Is\":\"echo_ready\"}],\"Do\":[{\"Effect\":\"damage_target\",\"Power\":20,\"ConsumeMark\":\"echo_ready\"}]}]}",
            "{\"Id\":\"conduct\",\"Source\":{\"Type\":\"reaction\"},\"Triggers\":[{\"On\":\"on_hit\",\"Where\":[{\"Check\":\"element_is\",\"Is\":\"shock\"},{\"Check\":\"target_status\",\"Is\":\"chill\"}],\"Limit\":{\"PerTargetCooldown\":1.5},\"Do\":[{\"Effect\":\"buff\",\"Stat\":\"shock_power\",\"Op\":\"more\",\"Value\":0.2,\"ConsumeOn\":\"on_hit\"}]}]}");
        // 1. Id 唯一
        Reject("duplicate rule dup",Rule("dup",Perk,Hit("t")),Rule("dup",Perk,Hit("t")));
        Reject("without Id","{\"Source\":{\"Type\":\"perk\"}}");
        // 2. 前置存在且无循环
        Reject("requires unknown rule ghost",Rule("a","{\"Type\":\"perk\",\"Requires\":[\"ghost\"]}",Hit("t")));
        Reject("Requires cycle",Rule("a","{\"Type\":\"perk\",\"Requires\":[\"b\"]}",Hit("t")),Rule("b","{\"Type\":\"perk\",\"Requires\":[\"a\"]}",Hit("t")));
        // 3. 属性存在
        Reject("unknown stat nope",Rule("a",Perk,Hit("t"),",\"Mods\":[{\"Stat\":\"nope\",\"Op\":\"flat\",\"Value\":1}]"));
        Reject("buff stat nope",Rule("a",Perk,"{\"Id\":\"t\",\"On\":\"on_hit\",\"Do\":[{\"Effect\":\"buff\",\"Stat\":\"nope\",\"Op\":\"flat\",\"Value\":1}]}"));
        // 4. 事件、条件、效果、来源、运算已知
        Reject("unknown event on_teleport",Rule("a",Perk,"{\"Id\":\"t\",\"On\":\"on_teleport\"}"));
        Reject("unknown check vibes",Rule("a",Perk,Hit("t",",\"Where\":[{\"Check\":\"vibes\"}]")));
        Reject("unknown effect explode",Rule("a",Perk,"{\"Id\":\"t\",\"On\":\"on_hit\",\"Do\":[{\"Effect\":\"explode\"}]}"));
        Reject("unknown source curse",Rule("a","{\"Type\":\"curse\"}",Hit("t")));
        try{Parse(Rule("a",Perk,Hit("t"),",\"Mods\":[{\"Stat\":\"ward\",\"Op\":\"times\",\"Value\":1}]"));throw new Exception("validator accepted unknown Op");}
        catch(InvalidOperationException e){if(!e.Message.Contains("invalid JSON"))throw;}
        // 5. 引用的技能、武器、状态、伤害类型、区域与标记存在
        Reject("unknown skill_is NoSkill",Rule("a",Perk,Hit("t",",\"Where\":[{\"Check\":\"skill_is\",\"Is\":\"NoSkill\"}]")));
        Reject("unknown weapon_is club",Rule("a",Perk,Hit("t",",\"Where\":[{\"Check\":\"weapon_is\",\"Is\":\"club\"}]")));
        Reject("unknown target_status sleepy",Rule("a",Perk,Hit("t",",\"Where\":[{\"Check\":\"target_status\",\"Is\":\"sleepy\"}]")));
        Reject("unknown skill Nope",Rule("a",Perk,"{\"Id\":\"t\",\"On\":\"on_hit\",\"Do\":[{\"Effect\":\"cast_skill\",\"Skill\":\"Nope\"}]}"));
        Reject("unknown Element void",Rule("a",Perk,"{\"Id\":\"t\",\"On\":\"on_hit\",\"Do\":[{\"Effect\":\"damage_area\",\"Element\":\"void\"}]}"));
        Reject("unknown zone_tag fire",Rule("a",Perk,Hit("t",",\"Where\":[{\"Check\":\"zone_tag\",\"Is\":\"fire\"}]")));
        Reject("unknown mark echo_ready",Rule("a",Perk,"{\"Id\":\"t\",\"On\":\"on_hit\",\"Do\":[{\"Effect\":\"damage_target\",\"ConsumeMark\":\"echo_ready\"}]}"));
        // 6. 不超过上限
        Reject("above cap",Rule("a",Perk,Hit("t"),",\"Mods\":[{\"Stat\":\"all_ward\",\"Op\":\"flat\",\"Value\":0.5}]"));
        Parse(Rule("a",Perk,Hit("t"),",\"Mods\":[{\"Stat\":\"all_ward\",\"Op\":\"flat\",\"Value\":0.3}]"));
        // 7. 计数必须带窗口且只有一种形态
        Reject("Count needs Window",Rule("a",Perk,Hit("t",",\"Count\":{\"Events\":3}")));
        Reject("exactly one of Events or Skills",Rule("a",Perk,Hit("t",",\"Count\":{\"Events\":3,\"Skills\":[\""+skill+"\"],\"Window\":3}")));
        Reject("Events must be at least 1",Rule("a",Perk,Hit("t",",\"Count\":{\"Events\":0,\"Window\":3}")));
        // 9. 类型成对
        try{tags.Validate(new StatCatalog(stats.Stats.Where(s=>s.Id!="ember_resist")));throw new Exception("type pairing not checked");}
        catch(InvalidOperationException e){if(!e.Message.Contains("ember"))throw;}
        // 11. 注视与异变收益与代价成对；异变第二章起
        Reject("gaze rules need both",Rule("a","{\"Type\":\"gaze\"}",Hit("t")));
        Reject("mutation rules need both",Rule("a","{\"Type\":\"mutation\"}",Hit("t",",\"Cost\":true"),",\"Chapter\":2"));
        Parse(Rule("a","{\"Type\":\"mutation\"}",Hit("t")+",{\"Id\":\"c\",\"On\":\"on_hurt\",\"Cost\":true}",",\"Chapter\":2,\"Costs\":[{\"Stat\":\"speed\",\"Op\":\"increased\",\"Value\":-0.1}]"));
        Reject("mutation rules start at chapter 2",Rule("a","{\"Type\":\"mutation\"}",Hit("t")+",{\"Id\":\"c\",\"On\":\"on_hurt\",\"Cost\":true}"));
        Parse(Rule("a","{\"Type\":\"gaze\"}",Hit("t")+",{\"Id\":\"c\",\"On\":\"on_hurt\",\"Cost\":true}"));
        // 12. 可知层级不超前
        Reject("Lore L2 cannot appear in chapter 1",Rule("a",Perk,Hit("t"),",\"Lore\":\"L2\""));
        Reject("unknown Lore L5",Rule("a",Perk,Hit("t"),",\"Lore\":\"L5\""));
        Parse(Rule("a",Perk,Hit("t"),",\"Lore\":\"L4\",\"Chapter\":6"));
        // 13. 血源第四章起
        Reject("blood path rules start at chapter 4",Rule("a",Perk,Hit("t"),",\"Path\":\"blood\""));
        Reject("unknown path feast",Rule("a",Perk,Hit("t"),",\"Path\":\"feast\""));
        Parse(Rule("a",Perk,Hit("t"),",\"Path\":\"blood\",\"Chapter\":4"));
        // 14. 潮型规则必须声明合法潮型
        Reject("tide rule needs a valid Tide",Rule("a","{\"Type\":\"tide\"}",Hit("t")));
        Reject("tide rule needs a valid Tide",Rule("a","{\"Type\":\"tide\",\"Tide\":\"storm\"}",Hit("t")));
        Parse(Rule("a","{\"Type\":\"tide\",\"Tide\":\"calm\"}",Hit("t")));
        // 15. 禁用词
        Reject("banned term",Rule("a",Perk,Hit("t")).Replace("\"Name\":\"a\"","\"Name\":\"抵抗入侵\""));
        // 文件级错误
        try{ContentValidator.Validate(new[]{("bad.json","{")},stats,tags,refs);throw new Exception("validator accepted broken JSON");}
        catch(InvalidOperationException e){if(!e.Message.Contains("bad.json"))throw;}

        // 引擎：每个场景用独立引擎，避免规则互相干扰
        var rec=new RuleRecorder();var block=new StatBlock(stats);
        RuleEngine New(params string[] rules){var e=new RuleEngine(block,rec);foreach(var r in Parse(rules))e.Add(r);rec.Reset();return e;}
        EventContext Ctx(string e,float t=0)=>new EventContext{Event=e,Time=t};
        void Expect(RuleEngine e,EventContext ctx,string expected){e.Handle(ctx);if(rec.Names!=expected)throw new Exception($"engine {ctx.Event}@{ctx.Time}: fired [{rec.Names}] expected [{expected}]");rec.Reset();}
        // 条件筛选与规则修饰符
        var cond=New(Rule("a",Perk,Hit("ember",",\"Where\":[{\"Check\":\"element_is\",\"Is\":\"ember\"}]"),",\"Mods\":[{\"Stat\":\"ward\",\"Op\":\"flat\",\"Value\":0.1}]"),
            Rule("cond",Perk,"{\"Id\":\"cond\",\"On\":\"on_hit\",\"Where\":[{\"Check\":\"manual\"},{\"Check\":\"reaction\",\"Is\":\"false\"},{\"Check\":\"player_hp_below\",\"Value\":0.5},{\"Check\":\"souls_carried_min\",\"Value\":2},{\"Check\":\"has_rule\",\"Is\":\"a\"}],\"Do\":[{\"Effect\":\"mana\",\"Value\":1}]}"));
        if(cond.TriggerCount!=2||!cond.ActiveRules.Contains("a")||Math.Abs(block.Get("ward")-(stats["ward"].Base+.1f))>1e-6f)throw new Exception("engine add");
        Expect(cond,Ctx("on_hit").With("element","ember"),"ember");
        Expect(cond,Ctx("on_hit").With("element","frost"),"");
        Expect(cond,Ctx("on_kill").With("element","ember"),"");
        Expect(cond,new EventContext{Event="on_hit",Manual=true}.WithNumber("hp_ratio",.6f).WithNumber("souls",3),"");
        Expect(cond,new EventContext{Event="on_hit",Manual=true}.WithNumber("hp_ratio",.4f).WithNumber("souls",3),"cond");
        Expect(cond,new EventContext{Event="on_hit",Manual=true}.WithNumber("hp_ratio",.4f).WithNumber("souls",1),"");
        Expect(cond,new EventContext{Event="on_hit",Manual=true,Reaction=true}.WithNumber("hp_ratio",.4f).WithNumber("souls",3),"");
        Expect(cond,new EventContext{Event="on_hit"}.WithNumber("hp_ratio",.4f).WithNumber("souls",3),"");
        if(!cond.Remove("a")||cond.Remove("a")||Math.Abs(block.Get("ward")-stats["ward"].Base)>1e-6f||cond.TriggerCount!=1)throw new Exception("engine remove");
        Expect(cond,new EventContext{Event="on_hit",Manual=true}.WithNumber("hp_ratio",.4f).WithNumber("souls",3),"");
        cond.Clear();if(cond.TriggerCount!=0||cond.ActiveRules.Any())throw new Exception("engine clear");
        // 冷却
        var cd=New(Rule("r",Perk,"{\"Id\":\"cd\",\"On\":\"on_kill\",\"Limit\":{\"Cooldown\":1},\"Do\":[{\"Effect\":\"mana\",\"Value\":1}]}"));
        Expect(cd,Ctx("on_kill"),"cd");Expect(cd,Ctx("on_kill",.5f),"");Expect(cd,Ctx("on_kill",1),"cd");
        // 累计次数：间隔不足不计，窗口过期清零，触发后重新累计
        var cnt=New(Rule("r",Perk,"{\"Id\":\"cnt\",\"On\":\"on_cast\",\"Count\":{\"Events\":3,\"Window\":2,\"MinGap\":0.3},\"Do\":[{\"Effect\":\"mana\",\"Value\":1}]}"));
        foreach(float t in new[]{0f,.2f,.4f,.5f})Expect(cnt,Ctx("on_cast",t),"");
        Expect(cnt,Ctx("on_cast",1),"cnt");
        foreach(float t in new[]{1.3f,1.7f})Expect(cnt,Ctx("on_cast",t),"");
        Expect(cnt,Ctx("on_cast",2.1f),"cnt");
        foreach(float t in new[]{2.1f,5f,5.3f})Expect(cnt,Ctx("on_cast",t),"");
        // ResetOn
        var rst=New(Rule("r",Perk,"{\"Id\":\"rst\",\"On\":\"on_cast\",\"Count\":{\"Events\":2,\"Window\":10,\"ResetOn\":[\"on_hurt\"]},\"Do\":[{\"Effect\":\"mana\",\"Value\":1}]}"));
        Expect(rst,Ctx("on_cast",6),"");Expect(rst,Ctx("on_hurt",6.5f),"");Expect(rst,Ctx("on_cast",7),"");Expect(rst,Ctx("on_cast",7.5f),"rst");
        // 依次完成：顺序无关，超时重来，列表外的技能不计
        var seq=New(Rule("r",Perk,"{\"Id\":\"seq\",\"On\":\"on_cast\",\"Count\":{\"Skills\":[\""+skill+"\",\""+other+"\"],\"Window\":2},\"Do\":[{\"Effect\":\"mana\",\"Value\":1}]}"));
        Expect(seq,Ctx("on_cast",10).With("skill",skill),"");Expect(seq,Ctx("on_cast",10.5f).With("skill",other),"seq");
        Expect(seq,Ctx("on_cast",20).With("skill",other),"");Expect(seq,Ctx("on_cast",20.5f).With("skill",skill),"seq");
        Expect(seq,Ctx("on_cast",30).With("skill",skill),"");Expect(seq,Ctx("on_cast",33).With("skill",skill),"");Expect(seq,Ctx("on_cast",33.5f).With("skill",other),"seq");
        Expect(seq,Ctx("on_cast",40).With("skill",skill),"");Expect(seq,Ctx("on_cast",40.5f).With("skill","NoSkill"),"");
        // 目标冷却、每次施放、窗口次数、需要目标、目标上限
        var lim=New(Rule("r",Perk,Hit("ptc",",\"Limit\":{\"PerTargetCooldown\":1}")),Rule("r2",Perk,Hit("opc",",\"Limit\":{\"OncePerCast\":true}")),
            Rule("r3",Perk,Hit("pw",",\"Limit\":{\"PerWindow\":2,\"Window\":10}")),Rule("r4",Perk,Hit("nt",",\"Limit\":{\"NeedsTarget\":true,\"Targets\":2}")));
        var o1=new object();var o2=new object();
        EventContext On(object target,float t)=>new EventContext{Event="on_hit",Time=t,Target=target};
        lim.Handle(On(o1,50));
        if(rec.Names!="nt,opc,ptc,pw"||!rec.Fired.Any(f=>f.Trigger=="nt"&&f.Targets==2))throw new Exception("target limit not passed: ["+rec.Names+"]");rec.Reset();
        Expect(lim,On(o1,50),"nt,opc,pw");
        Expect(lim,On(o2,50.5f),"nt,opc,ptc");
        Expect(lim,On(o1,50.9f).WithNumber("cast_id",1),"nt,opc");
        Expect(lim,On(o1,51.1f).WithNumber("cast_id",1),"nt,ptc");
        Expect(lim,On(o1,51.2f).WithNumber("cast_id",2),"nt,opc");
        Expect(lim,Ctx("on_hit",55),"opc,ptc");
        Expect(lim,On(o1,61),"nt,opc,ptc,pw");
        // 10. 联动不触发联动，其他规则照常
        var mix=New(Rule("react","{\"Type\":\"reaction\"}",Hit("react")),Rule("p",Perk,Hit("p")));
        Expect(mix,new EventContext{Event="on_hit",Reaction=true},"p");
        Expect(mix,Ctx("on_hit"),"p,react");
        // 2. 前置必须已激活
        try{new RuleEngine(block,rec).Add(new RuleDef("b","b","b",new SourceDef("perk",new List<string>{"missing"},null),null,null,null,null,null,1));throw new Exception("engine accepted missing requires");}
        catch(InvalidOperationException e){if(!e.Message.Contains("requires missing"))throw;}
        // 8. 触发器上限 64
        string Hits(string prefix,int n)=>string.Join(",",Enumerable.Range(0,n).Select(i=>Hit(prefix+i)));
        var big=New(Rule("big",Perk,Hits("t",60)));
        if(big.TriggerCount!=60)throw new Exception("trigger count");
        try{New(Rule("big",Perk,Hits("t",60)),Rule("over",Perk,Hits("u",5)));throw new Exception("engine accepted over 64 triggers");}
        catch(InvalidOperationException e){if(!e.Message.Contains("exceeds"))throw;}
        New(Rule("big",Perk,Hits("t",60)),Rule("fit",Perk,Hits("u",4)));
        // 14. 一次远征只有一种潮型；tide_is 条件
        var tide=New(Rule("calm","{\"Type\":\"tide\",\"Tide\":\"calm\"}",Hit("t")));
        if(tide.Tide!="calm")throw new Exception("tide set");
        try{tide.Add(Parse(Rule("bounty","{\"Type\":\"tide\",\"Tide\":\"bounty\"}",Hit("t")))[0]);throw new Exception("engine accepted second tide");}
        catch(InvalidOperationException e){if(!e.Message.Contains("needs tide bounty"))throw;}
        tide.Add(Parse(Rule("tc",Perk,Hit("tc",",\"Where\":[{\"Check\":\"tide_is\",\"Is\":\"bounty\"}]")))[0]);
        Expect(tide,Ctx("on_hit"),"t");
        tide.Remove("tc");tide.Add(Parse(Rule("tc",Perk,Hit("tc",",\"Where\":[{\"Check\":\"tide_is\",\"Is\":\"calm\"}]")))[0]);
        Expect(tide,Ctx("on_hit"),"t,tc");
        tide.Clear();if(tide.Tide!=null)throw new Exception("tide reset");
    }
}
