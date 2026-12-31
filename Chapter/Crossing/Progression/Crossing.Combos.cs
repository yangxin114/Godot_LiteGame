using System;
using System.Linq;
using Godot;
using ComboRule=Customization.CrossingBalance.Combo;

public partial class Crossing
{
    int comboIndex;
    ComboRule ComboFor(string id)=>Rules.Combos.First(c=>c.Weapon==id);
    void ValidateCombos(){
        if(!float.IsFinite(Rules.ScatterRefund)||Rules.ScatterRefund<0||Rules.ScatterRefund>=Rules.RollTime||Rules.Combos==null||!Rules.Combos.Select(c=>c.Weapon).Order().SequenceEqual(config.Weapons.Select(w=>w.Id).Order())||
           !float.IsFinite(Rules.ComboCost)||Rules.ComboCost is <=0 or >100||
           Rules.Combos.Any(c=>c.First==c.Second||c.StatA==c.StatB||!config.Skills.ContainsKey(c.First)||!config.Skills.ContainsKey(c.Second)||
              !Rules.ById.ContainsKey(c.StatA)||!Rules.ById.ContainsKey(c.StatB)||string.IsNullOrWhiteSpace(c.Name)||string.IsNullOrWhiteSpace(c.English)||
              new[]{c.Window,c.Cooldown,c.Value,c.Power,c.Radius}.Any(v=>!float.IsFinite(v)||v<0)||
              c.Window<=0||c.Cooldown<=0||c.Value<=0||c.Weapon!="bow"&&c.Radius<=0||c.Weapon!="blade"&&c.Power<=0||
              c.Weapon=="rifle"&&(c.Value>8||c.Value!=(int)c.Value)))throw new InvalidOperationException("Invalid weapon combos");
    }
    bool ComboSlot(string id)=>Primary.Id==id||Secondary?.Id==id&&a.autoMode!=2;
    bool ComboGear(ComboRule c)=>GearSum(c.StatA)>0||GearSum(c.StatB)>0;
    void ClearCombo(){a.comboArt="";a.comboUntil=0;}
    void PrimeCombo(string id){
        var c=ComboFor(EquippedWeapon.Id);
        if(a.time<a.comboReady||id!=c.First&&id!=c.Second||!ComboSlot(id))return;
        a.comboArt=id;a.comboUntil=a.time+c.Window;a.comboVolley=a.volleyId;
        Flash(a.p+Vector2.Up*19,0,Jade,Word(c.Name,c.English)+" · "+ComboAction(c));
    }
    string ComboAction(ComboRule c)=>c.Weapon switch{
        "blade"=>Word("普攻第三击","Third slash"),
        "pike"=>Word("枪尖命中","Tip hit"),
        "scatter"=>Word("同轮两弹命中","Two pellets"),
        "bow"=>Word("穿二敌或武器技","Pierce two or special"),
        _=>Word("武器技命中","Special hit")
    };
    void ResolveCombo(Mob target,string weaponId){
        if(a.comboUntil<=a.time||weaponId!=EquippedWeapon.Id||!ComboSlot(a.comboArt))return;
        var c=ComboFor(weaponId);
        if(a.comboArt!=c.First&&a.comboArt!=c.Second)return;
        ClearCombo();a.comboReady=a.time+c.Cooldown;a.comboHits++;
        bool boosted=!a.conserve&&a.mp>=Rules.ComboCost&&ComboGear(c);
        if((weaponId is "bow" or "rifle")&&target.hp<=0||weaponId=="hammer"&&a.barrierHp>=Stat("barrier"))boosted=false;
        if(boosted)a.mp-=Rules.ComboCost;
        float power=c.Power*(1+Stat("skill_power"));
        var center=target.p;
        void Burst(float radius){
            Pop(2,center,radius*2);
            telemetry.Via("skill",()=>Area(center,radius,power,element:ComboType(weaponId)));
        }
        switch(weaponId){
            case "blade":
                a.zones.Add(new Zone{kind=1,p=center,t=c.Value,r=c.Radius*(boosted?1.5f:1)});
                break;
            case "rifle":
                if(boosted)telemetry.Via("skill",()=>Hit(target,power,element:Element.Shock));
                Arc(center,(int)c.Value,c.Radius,power);
                break;
            case "pike":
                foreach(var m in a.mobs)if(m.hp>0&&m.p.DistanceTo(center)<c.Radius)m.slow=Math.Max(m.slow,c.Value);
                if(boosted)Burst(c.Radius);else Pop(3,center,c.Radius*2);
                break;
            case "scatter":
                if(a.rolls<2)a.roll=Math.Max(0,a.roll-Rules.ScatterRefund);
                a.zones.Add(new Zone{kind=5,element=ComboType(weaponId),p=center,t=c.Value,r=c.Radius,power=power,comboBlast=true});
                if(boosted)Burst(c.Radius);
                break;
            case "hammer":
                Burst(c.Radius);
                if(boosted)a.barrierHp=Math.Min(Stat("barrier"),a.barrierHp+c.Value);
                break;
            case "bow":
                Heal(c.Value*(1+Stat("heal")));
                if(boosted)telemetry.Via("skill",()=>Hit(target,power));
                break;
        }
        Flash(center,20,boosted?Gold:Jade,Word(c.Name,c.English)+(boosted?" +":""));
    }

    static Element ComboType(string id)=>id switch{"pike"=>Element.Frost,"rifle"=>Element.Shock,"scatter"=>Element.Rift,_=>Element.Plain};
    (string Basic,string Bonus) ComboDescription(ComboRule c){
        string hit=$"{c.Power*(1+Stat("skill_power"))*HitPower*TypeScale(ComboType(c.Weapon)):0.#}";
        return c.Weapon switch{
            "blade"=>(Word($"留下半径{c.Radius}火带{c.Value}s。有引火符时闪避穿过可引爆。",$"Trail radius {c.Radius} for {c.Value}s. Dash through with ignition."),Word("火带半径扩大50%","50% larger trail radius")),
            "rifle"=>(Word($"弹射至附近最多{c.Value}敌，每敌{hit}伤害",$"Arc to up to {c.Value} nearby foes for {hit} each"),Word($"先对存活目标追加{hit}伤害",$"Hit surviving target first for {hit}")),
            "pike"=>(Word($"半径{c.Radius}内敌人减速50%，持续{c.Value}s",$"Slow foes within {c.Radius} by 50% for {c.Value}s"),Word($"减速后追加{hit}范围伤害",$"Then deal {hit} area damage")),
            "scatter"=>(Word($"同敌两弹，{c.Value}s后原地炸{hit}伤害，闪避冷却−{Rules.ScatterRefund}s",$"Same foe. Blast {hit} after {c.Value}s, dodge CD −{Rules.ScatterRefund}s"),Word($"立即额外爆炸一次，造成{hit}伤害",$"Extra instant blast for {hit}")),
            "hammer"=>(Word($"震击半径{c.Radius}，造成{hit}范围伤害",$"Shockwave radius {c.Radius} hits for {hit}"),Word($"灯盾未满时补{c.Value}点，需灯盾上限",$"Restore {c.Value} missing ward. Needs capacity")),
            _=>(Word($"一箭穿两敌或武器技命中，回复{c.Value*(1+Stat("heal")):0.#}生命",$"Pierce two or land a special. Heal {c.Value*(1+Stat("heal")):0.#} HP"),Word($"对存活目标追加{hit}伤害",$"Deal {hit} to a surviving target"))
        };
    }
    void ComboView(){
        Ledger(5);
        for(int i=0;i<config.Weapons.Length;i++){
            int index=i,y=76+i*38;var w=config.Weapons[i];var rule=ComboFor(w.Id);
            var color=i==a.weapon?Jade:Paper;
            PanelStrip(46,y,163,35,i==comboIndex?Gold:Grey);
            if(i==comboIndex||cursor==buttons.Count)Rect(46,y,163,35,new Color(Gold,.14f));
            Glyph(i,new Vector2(64,y+17),28);
            var title=Word(rule.Name,rule.English);
            T(title,85,y+15,Column(13,100),color);
            string arm=L(w.Name).Split('/')[0].Trim();
            T(arm,85,y+29,Fit(arm,10,112),Grey);
            if(i==a.weapon)T("◆",188,y+16,10,Jade);
            buttons.Add((new Rect2(46,y,163,35),title,()=>comboIndex=index));
        }
        var c=ComboFor(config.Weapons[comboIndex].Id);
        bool current=comboIndex==a.weapon, ready=ComboSlot(c.First)||ComboSlot(c.Second),gear=ComboGear(c);
        var info=ComboDescription(c);
        PanelStrip(220,76,374,226,Jade);
        void Line(int y,string s,Color color,int size=12)=>T(s,234,y,Fit(s,size,346),color);
        string SkillName(string id)=>(ComboSlot(id)?"◆ ":"◇ ")+L(config.Skills[id].Data.SkillName);
        string need=!current?Word("先换武器","Equip weapon"):!ready?Word("缺起手术法或副技已暂停","Equip opener or resume auto"):
            a.comboReady>a.time?Word("冷却中 ","Cooldown ")+$"{a.comboReady-a.time:0.0}s":
            a.comboUntil>a.time?Word("待接招 ","Primed ")+$"{a.comboUntil-a.time:0.0}s":Word("可以起手","Ready");
        Line(96,Word(c.Name,c.English)+"   ·   "+need,Gold,14);
        Line(120,Word("① 施放 ","1 Cast ")+SkillName(c.First)+Word(" 或 "," or ")+SkillName(c.Second),ready?Jade:Paper);
        Line(141,$"② {c.Window}s  →  "+ComboAction(c)+Word("   触发后冷却 ","   Cooldown ")+c.Cooldown+"s",Paper);
        Line(162,info.Basic,Jade);
        Rect(234,174,346,1,new Color(Gold,.35f));
        string StatNeed(string key)=>(GearSum(key)>0?"◆ ":"◇ ")+StatLabel(Rules.ById[key]);
        Line(194,Word("衣甲 / 足具 / 饰物  ·  ","Gear affix  ·  ")+StatNeed(c.StatA)+Word(" 或 "," or ")+StatNeed(c.StatB),gear?Jade:Gold);
        Explain(new Rect2(230,178,356,22),c.StatA,c.StatB);
        Line(214,info.Bonus,Paper);
        Line(236,Word($"强化耗{Rules.ComboCost}灵力。缺词缀或灵力时只出基础招。",$"Boost costs {Rules.ComboCost} MP. Missing affix or MP gives base only."),Grey);
        Btn(ButtonKind.Secondary,a.conserve?Word("全局 · 仅基础","All · Basic"):Word("全局 · 自动强化","All · Boost"),235,256,148,()=>{a.conserve=!a.conserve;Changed("");});
        Btn(ButtonKind.Quiet,Word("查看术法","Skills"),392,256,90,()=>Page(2));
        Btn(ButtonKind.Quiet,Word("查行囊","Bag"),488,256,90,()=>{Page(0);bagOpen=true;});
        string note=Word("◆ 已满足  ·  主副技均可起手，限接一次。伤害未计敌方状态。触发 ","◆ Ready · Main or auto. One follow-up per cast. Before enemy modifiers. Uses ")+a.comboHits;
        T(note,47,323,Fit(note,11,540),Grey);
    }
}
