using System;
using System.Collections.Generic;
using System.Linq;
using Content;
using V=Godot.Vector2;

public partial class Crossing
{
    /// <summary>
    /// 天赋数据化第 4 步自检：新增效果、条件与计数重置的校验和引擎行为，真实天赋文件与两名角色的对应，
    /// 以及天赋在实战路径上的表现与原来的写死逻辑一致。任一项不符即抛异常。
    /// </summary>
    void CheckTalents(){
        var stats=ContentLoader.LoadStats();var tags=ContentLoader.LoadTags();
        var refs=new ContentRefs{Skills=config.Skills.Keys.ToHashSet(),Weapons=config.Weapons.Select(w=>w.Id).ToHashSet()};
        List<RuleDef> Parse(params string[] rules)=>ContentValidator.Validate(new[]{("t.json","{\"Rules\":["+string.Join(",",rules)+"]}")},stats,tags,refs);
        const string Talent="{\"Type\":\"talent\"}";
        string Rule(string id,string triggers)=>$"{{\"Id\":\"{id}\",\"Source\":{Talent},\"Triggers\":[{triggers}]}}";
        string Trigger(string id,string more="")=>$"{{\"Id\":\"{id}\",\"On\":\"on_hit\",\"Do\":[{{\"Effect\":\"mana\",\"Value\":1}}]{more}}}";
        void Reject(string text,string rule){
            try{Parse(rule);}
            catch(InvalidOperationException e){if(!e.Message.Contains(text))throw new Exception("talent validator: "+e.Message);return;}
            throw new Exception("talent validator accepted "+text);
        }
        // 校验：弹幕需要威力与速度，移除标记与重置项必须指向已有的标记、事件与触发器
        Reject("projectile Power or Speed",Rule("a",Trigger("t",",\"Do\":[{\"Effect\":\"projectile\",\"Power\":14}]")));
        Reject("mark ghost",Rule("a","{\"Id\":\"t\",\"On\":\"on_cast\",\"Where\":[{\"Check\":\"self_has_mark\",\"Is\":\"ghost\"}],\"Do\":[{\"Effect\":\"unmark\",\"Tag\":\"ghost\"}]}"));
        Reject("unknown ResetOn #ghost",Rule("a",Trigger("t",",\"Count\":{\"Events\":2,\"Window\":5,\"ResetOn\":[\"#ghost\"]}")));
        Reject("unknown ResetOn",Rule("a",Trigger("t",",\"Count\":{\"Events\":2,\"Window\":5,\"ResetOn\":[\"on_cast|volley:nope\"]}")));
        Reject("unknown weapon_class_is blade",Rule("a",Trigger("t",",\"Where\":[{\"Check\":\"weapon_class_is\",\"Is\":\"blade\"}]")));
        // 引擎：条件取反
        var rec=new RuleRecorder();
        var negate=new RuleEngine(new StatBlock(stats),rec);const string Pursuit="{\"Id\":\"m\",\"On\":\"on_kill\",\"Do\":[{\"Effect\":\"mark\",\"Tag\":\"pursuit\"}]}";
        negate.Add(Parse(Rule("n",Trigger("t",",\"Where\":[{\"Check\":\"manual\",\"Not\":true},{\"Check\":\"self_has_mark\",\"Is\":\"pursuit\",\"Not\":true}]")+","+Pursuit))[0]);
        negate.Handle(new EventContext{Event="on_hit"}.With("mark","pursuit"));if(rec.Names!="")throw new Exception("talent Not mark");
        negate.Handle(new EventContext{Event="on_hit"});if(rec.Names!="t")throw new Exception("talent Not");
        rec.Reset();negate.Handle(new EventContext{Event="on_hit",Manual=true});if(rec.Names!="")throw new Exception("talent Not manual");
        // 引擎：计数在带标签的事件、同规则另一触发器触发后清零
        var reset=new RuleEngine(new StatBlock(stats),rec);
        reset.Add(Parse(Rule("r",Trigger("cnt",",\"Count\":{\"Events\":3,\"Window\":10,\"ResetOn\":[\"on_cast|volley:pierce\",\"#other\"]}")+","+Trigger("other").Replace("\"On\":\"on_hit\"","\"On\":\"on_kill\"")))[0]);
        void Expect(string fired,EventContext ctx){rec.Reset();reset.Handle(ctx);if(rec.Names!=fired)throw new Exception($"talent reset: fired [{rec.Names}] expected [{fired}]");}
        EventContext HitCtx()=>new EventContext{Event="on_hit"};
        Expect("",HitCtx());Expect("",HitCtx());
        Expect("",new EventContext{Event="on_cast"});
        Expect("cnt",HitCtx());
        Expect("",HitCtx());Expect("",HitCtx());
        Expect("",new EventContext{Event="on_cast"}.With("volley","pierce"));
        Expect("",HitCtx());Expect("",HitCtx());Expect("cnt",HitCtx());
        Expect("",HitCtx());Expect("",HitCtx());
        Expect("other",new EventContext{Event="on_kill"});
        Expect("",HitCtx());Expect("",HitCtx());Expect("cnt",HitCtx());
        // 真实文件：两名角色各引用一条天赋规则
        var real=ContentLoader.ValidateRules(stats,tags,RuleRefs());
        if(config.Actors[0].Talent!="talent_scavenger"||config.Actors[1].Talent!="talent_hunter"
           ||config.Actors.Take(2).Any(x=>!real.Any(r=>r.Id==x.Talent&&r.Source.Type=="talent")))
            throw new Exception("talent files");
        // 实战：拾荒者
        int hero=a.hero,weapon=a.weapon,shots=a.shots.Count;float burst=a.burst,time=a.time,dash=a.dashTime;var aim=a.aim;
        int gun=config.Weapons.ToList().FindIndex(w=>w.Mode=="gun"),blade=config.Weapons.ToList().FindIndex(w=>w.Mode!="gun");
        try{
            ClearEnemies();Spawn(2,a.p);var m=a.mobs[0];
            a.aim=V.Right;a.burst=0;a.dashTime=0;
            void Fresh(int h,int w,int hp){a.hero=h;a.weapon=w;ResetTalent();a.burst=0;a.dashTime=0;volleyPierce=false;m.hp=hp;}
            float Strike(int power){float start=m.hp;Hit(m,power,true);return start-m.hp;}
            Fresh(0,blade,1000);float plain=Strike(5);
            if(a.marks.Count!=0)throw new Exception("scavenger mark without dash");
            Fresh(0,blade,1000);a.dashTime=.1f;EmitDashClose();a.dashTime=0;
            if(!a.marks.ContainsKey("pursuit"))throw new Exception("scavenger dash");
            float pursuit=Strike(5);
            if(pursuit<=plain||a.marks.ContainsKey("pursuit"))throw new Exception("scavenger strike");
            Fresh(0,blade,1000);a.dashTime=.1f;EmitDashThrough();a.dashTime=0;
            if(!a.marks.ContainsKey("pursuit"))throw new Exception("scavenger dash through");
            EmitCast(false,false);if(!a.marks.ContainsKey("pursuit"))throw new Exception("scavenger kept ready");
            EmitCast(false,true);if(a.marks.ContainsKey("pursuit"))throw new Exception("scavenger lose ready");
            Fresh(0,blade,1000);a.burst=1;
            if(Strike(5)<=plain)throw new Exception("scavenger burst");
            // 实战：猎人远程，三轮齐射各自的首个命中后下一轮贯穿
            Fresh(1,gun,1000);
            for(int i=0;i<2;i++){volleyFirst=m;Hit(m,5,true);}
            if(a.marks.ContainsKey("pierce_ready"))throw new Exception("hunter early");
            volleyFirst=null;Hit(m,5,true);
            if(a.marks.ContainsKey("pierce_ready"))throw new Exception("hunter counted later hit");
            volleyFirst=m;Hit(m,5,true);
            if(!a.marks.ContainsKey("pierce_ready"))throw new Exception("hunter ready");
            EmitCast(false,false);
            if(!volleyPierce||a.marks.ContainsKey("pierce_ready"))throw new Exception("hunter pierce");
            EmitCast(false,false);
            if(volleyPierce)throw new Exception("hunter pierce again");
            // 实战：猎人近战，三次手动命中放出一枚贯穿弹
            Fresh(1,blade,1000);shots=a.shots.Count;
            Hit(m,5,true);Hit(m,5,true);
            if(a.shots.Count!=shots)throw new Exception("hunter wave early");
            Hit(m,5,true);
            var shot=a.shots.Count==shots+1?a.shots[^1]:null;
            if(shot==null||shot.kind!=3||shot.dmg!=14||shot.v.Length()!=295)throw new Exception("hunter wave");
            Hit(m,5,true);Hit(m,5,true);EmitCast(true,true);Hit(m,5,true);
            if(a.shots.Count!=shots+1)throw new Exception("hunter wave reset");
            Hit(m,5,true);Hit(m,5,true);
            if(a.shots.Count!=shots+2)throw new Exception("hunter wave after reset");
            Fresh(1,blade,1000);a.burst=1;EmitCast(false,false);
            if(!volleyPierce)throw new Exception("hunter burst pierce");
            // 标记到期
            a.burst=0;Mark("brief",.5f);a.time+=1;
            var probe=new EventContext{Event="on_hit"};TagMarks(probe);
            if(probe.Has("mark:brief")||a.marks.ContainsKey("brief"))throw new Exception("mark expiry");
        }
        finally{
            a.hero=hero;a.weapon=weapon;a.burst=burst;a.time=time;a.dashTime=dash;a.aim=aim;volleyPierce=false;volleyFirst=null;
            if(a.shots.Count>shots)a.shots.RemoveRange(shots,a.shots.Count-shots);
            ResetTalent();ClearEnemies();
        }
    }
}
