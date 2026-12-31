using System;
using System.Collections.Generic;
using Content;
using Godot;

public partial class Crossing
{
    /// <summary>
    /// 规则引擎第 1 步自检：属性表与 balance.json 数值一致、修饰符运算、条件标签、到期、覆盖，
    /// 标签表交叉校验，以及两个新增事件的发出。任一项不符即抛异常。
    /// </summary>
    void CheckRuleEngine(){
        // 属性表：数量、新增项、与现行平衡表逐项一致
        var stats=ContentLoader.ValidateAll();
        if(stats.Stats.Count!=Rules.Stats.Length+1||!stats.Contains("all_ward")||stats["all_ward"].Cap!=.3f)throw new Exception("content stats count or all_ward");
        foreach(var s in Rules.Stats){
            var d=stats[s.Id];
            if(d.Base!=s.Base||d.Cap!=s.Cap||d.Name!=s.Name)throw new Exception("content stat drift "+s.Id);
        }
        // 修饰符运算：加数值、加算、乘算、上限
        var block=new StatBlock(stats);
        block.Add("weapon",ModOp.Flat,.2f);block.Add("weapon",ModOp.Increased,.5f);block.Add("weapon",ModOp.More,.2f);
        if(Math.Abs(block.Get("weapon")-.36f)>1e-5f)throw new Exception("modifier order");
        block.Add("weapon",ModOp.Flat,5);
        if(block.Get("weapon")!=stats["weapon"].Cap)throw new Exception("stat cap");
        block.Clear();
        if(block.Get("weapon")!=0||block.Get("crit_power")!=1.5f)throw new Exception("stat reset");
        // 条件修饰符：只在上下文含全部所需标签时生效
        var conditional=block.Add("ember_power",ModOp.Flat,.1f,tags:new[]{"element:ember","hit:direct"});
        if(block.Get("ember_power")!=0||block.Get("ember_power",new[]{"element:ember"})!=0||block.Get("ember_power",new[]{"element:ember","hit:direct"})!=.1f)throw new Exception("conditional modifier");
        block.Remove(conditional);
        // 到期与来源移除
        var seal=new object();
        block.Add("all_ward",ModOp.Flat,.18f,4,source:seal);
        block.Tick(3.9f);
        if(block.Get("all_ward")!=.18f)throw new Exception("buff expired early");
        block.Tick(.2f);
        if(block.Get("all_ward")!=0||block.Count!=0)throw new Exception("buff did not expire");
        block.Add("ward",ModOp.Flat,.1f,source:seal);block.Add("rift",ModOp.Flat,.1f,source:seal);block.Add("ward",ModOp.Flat,.1f);
        if(block.RemoveBySource(seal)!=2||block.Get("ward")!=.1f||block.Get("rift")!=0)throw new Exception("remove by source");
        // 覆盖与基值
        var over=block.Add("crit",ModOp.Override,0);
        if(block.Get("crit")!=0)throw new Exception("override");
        block.Remove(over);block.SetBase("crit",.5f);
        if(block.Get("crit")!=.5f)throw new Exception("base override");
        // 标签表：类型与前缀、成对属性、事件、禁用词
        var tags=ContentLoader.LoadTags();
        if(tags.PrefixOf("rift")!="riftbite"||tags.PrefixOf("plain")!=""||!tags.Has("status","ember_mark")||tags.Has("status","shock"))throw new Exception("tag catalog");
        if(tags.Events.Count!=24||!tags.IsEvent("on_projectile_return")||!tags.IsEvent("on_dash_through_enemy"))throw new Exception("event list");
        if(tags.BannedTermIn("它们入侵了地球")!="入侵"||tags.BannedTermIn("从活下来开始")!=null)throw new Exception("banned terms");
        // 事件上下文
        var ctx=new EventContext{Event="on_hit",Manual=true}.With("element","ember").OnTarget("status","chill");
        if(!ctx.Has("element:ember")||ctx.Has("status:chill")||!ctx.TargetHas("status:chill"))throw new Exception("context tags");
        // 总线：重复订阅幂等、分发使用订阅快照、退订
        int seen=0,subscribers=ruleEvents.Count;Action<EventContext> count=_=>seen++,fresh=_=>seen+=10,late=null;
        late=_=>ruleEvents.Subscribe(fresh);
        ruleEvents.Subscribe(count);ruleEvents.Subscribe(count);ruleEvents.Subscribe(late);
        ruleEvents.Publish(ctx);
        if(seen!=1||ruleEvents.Count!=subscribers+3)throw new Exception("bus idempotent subscribe or snapshot");
        ruleEvents.Publish(ctx);
        if(seen!=12||ruleEvents.Count!=subscribers+3)throw new Exception("bus late subscriber");
        ruleEvents.Unsubscribe(late);ruleEvents.Unsubscribe(fresh);ruleEvents.Unsubscribe(count);
        ruleEvents.Publish(ctx);
        if(seen!=12||ruleEvents.Count!=subscribers)throw new Exception("bus unsubscribe");
        // 新增事件一：投射物折返
        EventContext got=null;Action<EventContext> capture=e=>got=e;
        ruleEvents.Subscribe(capture);
        chosenTide=0;Begin();ClearEnemies();
        Recall(new Shot{kind=1,element=Element.Ember,p=a.p+Vector2.Right*60,radius=20});
        if(got==null||got.Event!="on_projectile_return"||!got.Has("element:ember")||!got.Has("source:skill")||!got.Has("hit:projectile")||!got.Manual)throw new Exception("projectile return event");
        // 新增事件二：闪避穿过敌人，一次闪避内每个敌人只发一次，新一次闪避重新发出
        got=null;Spawn(6,a.p);
        foreach(var m in a.mobs)m.p=a.p+(m==a.mobs[0]?Vector2.Zero:Vector2.Right*400);
        var mob=a.mobs[0];mob.hp=1;a.dashTime=.1f;
        EmitDashThrough();
        if(got==null||got.Event!="on_dash_through_enemy"||got.Target!=mob||!got.Has("self:in_dash")||!got.TargetHas("role:elite"))throw new Exception("dash through event");
        got=null;EmitDashThrough();
        if(got!=null)throw new Exception("dash event repeats within one dodge");
        a.dashTime=0;EmitDashThrough();got=null;a.dashTime=.1f;EmitDashThrough();
        if(got==null)throw new Exception("dash events do not reset per dodge");
        ruleEvents.Unsubscribe(capture);
        ClearEnemies();
    }
}
