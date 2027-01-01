using System;
using System.Collections.Generic;
using System.Linq;
using Content;

public partial class Crossing
{
    /// <summary>规则事件总线。本章发出的全部触发事件经此分发给规则引擎。</summary>
    readonly RuleEvents ruleEvents=new();
    /// <summary>本次闪避已经发出过穿过事件的敌人，避免逐帧重复发出。</summary>
    readonly HashSet<int> dashThrough=new();
    /// <summary>天赋规则引擎。首次发出事件时按当前角色载入天赋。</summary>
    RuleEngine engine;
    /// <summary>引擎里当前载入天赋的角色下标，-1 表示已清空、下次事件时重新载入。</summary>
    int talentHero=-1;
    /// <summary>规则文件里的全部规则，与语言无关，每次会话只读一次。</summary>
    List<RuleDef> talentRules;
    /// <summary>天赋效果把本轮齐射改为贯穿，每次攻击开始时清空。</summary>
    bool volleyPierce;
    /// <summary>即将结算的这次命中的来源，读取一次后回到普通攻击。</summary>
    string hitSource="weapon_basic";
    /// <summary>即将结算的这次命中若是一轮齐射对目标的首个命中，记下目标；读取一次后清空。</summary>
    Mob volleyFirst;
    /// <summary>本次命中事件里天赋追击了目标，调用方据此结束本次命中。</summary>
    bool talentStruck;
    /// <summary>规则引擎已订阅，或天赋尚待载入。载入前没有订阅者，事件仍需发出一次才能完成载入。</summary>
    bool RulesLive=>ruleEvents.Count!=0||talentHero!=a.hero;
    /// <summary>施放编号。每次攻击或施放在起点分配一个新编号，随弹体传播到命中，OncePerCast 据此判重。</summary>
    int castSeq,currentCast;
    void BeginCast()=>currentCast=++castSeq;

    /// <summary>发出一个规则事件。无订阅者时直接返回。</summary>
    /// <param name="ctx">结算上下文。</param>
    void Emit(EventContext ctx){
        if(!RulesLive)return;
        SyncTalent();
        ruleEvents.Publish(ctx);
    }

    /// <summary>规则校验用的引用表：技能、武器 Id，以及天赋执行器能解释的效果。</summary>
    ContentRefs RuleRefs()=>new(){
        Skills=config.Skills.Keys.ToHashSet(),Weapons=config.Weapons.Select(w=>w.Id).ToHashSet(),
        Executors=new(){["talent"]=TalentEffects.Supported}};

    /// <summary>保证规则引擎里只有当前角色的天赋。角色变化或重置后重新载入，计数随之清空。</summary>
    void SyncTalent(){
        if(talentHero==a.hero)return;
        engine?.Clear();
        talentHero=a.hero;
        string talent=config.Actors[a.hero].Talent;
        if(string.IsNullOrEmpty(talent))return;
        if(engine==null){
            engine=new RuleEngine(new StatBlock(ContentLoader.LoadStats()),new TalentEffects(this));
            ruleEvents.Subscribe(engine.Handle);
        }
        talentRules??=ContentLoader.ValidateRules(ContentLoader.LoadStats(),ContentLoader.LoadTags(),RuleRefs());
        var rule=talentRules.FirstOrDefault(r=>r.Id==talent)??throw new InvalidOperationException($"Unknown talent {talent}");
        engine.Add(rule);
    }

    /// <summary>清空天赋的计数与标记。换武器、重置训练时调用，天赋在下次事件时重新载入。</summary>
    // Loads the hero's talent right away so its modifiers apply before the first event, not only after it.
    void ResetTalent(){engine?.Clear();talentHero=-1;a.marks.Clear();volleyPierce=false;volleyFirst=null;SyncTalent();}

    /// <summary>给自己添加标记。duration 为空时一直保留，直到被效果移除或重置。</summary>
    /// <param name="tag">标记名。</param>
    /// <param name="duration">持续秒数。</param>
    void Mark(string tag,float? duration)=>a.marks[tag]=duration is float seconds?a.time+seconds:float.PositiveInfinity;

    /// <summary>移除自己的标记。</summary>
    /// <param name="tag">标记名。</param>
    void Unmark(string tag)=>a.marks.Remove(tag);

    /// <summary>把仍然有效的自身标记写入事件，过期的顺手清掉。</summary>
    /// <param name="ctx">结算上下文。</param>
    void TagMarks(EventContext ctx){
        foreach(var tag in a.marks.Where(p=>p.Value<=a.time).Select(p=>p.Key).ToArray())a.marks.Remove(tag);
        foreach(var tag in a.marks.Keys)ctx.With("mark",tag);
    }

    /// <summary>敌人身份：首领、精英、提灯者或普通。</summary>
    /// <param name="m">敌人。</param>
    /// <returns>role 标签取值。</returns>
    string RoleOf(Mob m)=>Boss(m)?"boss":Elite(m)?"elite":a.lantern!=0&&a.lantern==m.id?"lantern":"normal";

    /// <summary>把弹体翻译为事件标签：命中方式、伤害类型、来源、施放编号。</summary>
    /// <param name="name">事件名。</param>
    /// <param name="s">弹体。</param>
    EventContext ShotEvent(string name,Shot s){
        var ctx=new EventContext{Event=name,Time=a.time,Manual=!s.automatic,Source=s}.WithNumber("cast_id",s.castId);
        ctx.With("hit","projectile").With("element",s.element.ToString().ToLowerInvariant());
        ctx.With("source",s.kind==1?"skill":s.weaponId!=null?"weapon_special":"weapon_basic");
        return ctx;
    }

    /// <summary>
    /// 手动直击结算到天赋位置时发出 on_hit。标签：伤害类型、来源、命中方式、武器门类、自身状态与标记、目标身份与种类。
    /// </summary>
    /// <param name="m">命中的敌人。</param>
    /// <param name="element">伤害类型。</param>
    /// <returns>天赋是否追击了目标。</returns>
    bool EmitHit(Mob m,Element element){
        talentStruck=false;
        if(!RulesLive){volleyFirst=null;return false;}
        var ctx=new EventContext{Event="on_hit",Time=a.time,Manual=true,Source=a,Target=m}.WithNumber("cast_id",currentCast)
            .With("element",element.ToString().ToLowerInvariant()).With("source",hitSource)
            .With("hit",ReferenceEquals(volleyFirst,m)?"volley_first":"direct")
            .With("weapon_class",Ranged?"ranged":"melee").OnTarget("role",RoleOf(m)).OnTarget("kind",config.Actors[m.k].Id);
        volleyFirst=null;hitSource="weapon_basic";
        if(a.burst>0)ctx.With("self","burst");
        if(a.dashTime>0)ctx.With("self","in_dash");
        TagMarks(ctx);
        Emit(ctx);
        return talentStruck;
    }

    /// <summary>远程或重击攻击在确定本轮是否贯穿之前发出 on_cast，天赋据此修改本轮齐射。</summary>
    /// <param name="heavy">是否武器技。</param>
    /// <param name="piercing">武器或招式本身已贯穿。</param>
    void EmitCast(bool heavy,bool piercing){
        volleyPierce=false;
        if(!RulesLive)return;
        var ctx=new EventContext{Event="on_cast",Time=a.time,Manual=true,Source=a}.WithNumber("cast_id",currentCast)
            .With("source",heavy?"weapon_special":"weapon_basic").With("weapon_class",Ranged?"ranged":"melee");
        if(a.burst>0)ctx.With("self","burst");
        if(piercing)ctx.With("volley","pierce");
        TagMarks(ctx);
        Emit(ctx);
    }

    /// <summary>
    /// 闪避期间逐个记录穿过的存活敌人并发出 on_dash_through_enemy。每个敌人在一次闪避内只发一次。
    /// </summary>
    void EmitDashThrough(){
        if(a.dashTime<=0){dashThrough.Clear();return;}
        foreach(var m in a.mobs){
            if(m.hp<=0||a.p.DistanceTo(m.p)>=23||!dashThrough.Add(m.id))continue;
            var ctx=new EventContext{Event="on_dash_through_enemy",Time=a.time,Target=m};
            ctx.With("self","in_dash").OnTarget("role",RoleOf(m));
            Emit(ctx);
        }
    }

    /// <summary>闪避中与任一敌人贴身时每帧发出一次不带目标的 on_dash_through_enemy，刚倒下尚未移除的敌人也算。</summary>
    void EmitDashClose(){
        if(!RulesLive||a.dashTime<=0||!a.mobs.Any(m=>a.p.DistanceTo(m.p)<23))return;
        Emit(new EventContext{Event="on_dash_through_enemy",Time=a.time}.With("self","in_dash"));
    }

    /// <summary>天赋规则的效果执行。引擎只决定何时触发，这里把效果翻译成战斗动作。</summary>
    sealed class TalentEffects : IRuleEffects
    {
        readonly Crossing game;
        /// <summary>天赋执行器能解释的效果。规则校验与引擎装载都以此为界。</summary>
        public static readonly HashSet<string> Supported=new(){"mark","unmark","volley","projectile","damage_target","mana"};
        public IReadOnlyCollection<string> Effects=>Supported;
        public TalentEffects(Crossing crossing){game=crossing;}
        /// <summary>执行一个效果。</summary>
        /// <param name="effect">效果定义。</param>
        /// <param name="firing">本次触发的上下文。</param>
        public void Apply(EffectDef effect,RuleFiring firing){
            var g=game;
            switch(effect.Effect){
                case "mark":g.Mark(effect.Tag,effect.Duration);break;
                case "unmark":g.Unmark(effect.Tag);break;
                case "volley":if(effect.Pierce==true)g.volleyPierce=true;break;
                case "projectile":g.Shoot(g.a.p,g.a.aim,effect.Pierce==true?3:0,effect.Power.Value,effect.Speed.Value);break;
                case "mana":g.a.mp=Math.Min(100,g.a.mp+(effect.Value??effect.Power??0));break;
                case "damage_target":{
                    // 目标已被本击击倒时只消耗标记，不再追击
                    if(effect.ConsumeMark!=null)g.Unmark(effect.ConsumeMark);
                    var m=firing.Context.Target as Mob;
                    if(m!=null&&m.hp>0){g.Hit(m,effect.Power.Value);g.Flash(m.p,18,Jade);g.talentStruck=true;}
                    break;}
                default:throw new InvalidOperationException("Unknown talent effect "+effect.Effect);
            }
        }
    }
}
