using System;
using System.Linq;
using Godot;
using ComboRule=Customization.CrossingBalance.Combo;

public partial class Crossing
{
    int comboIndex;
    string WeaponPattern(string id) => id != null && config.WeaponById.TryGetValue(id, out var weapon) ? weapon.Pattern : id;
    ComboRule ComboFor(string id)=>Rules.Combos.First(c=>c.Weapon==id);
    void ValidateCombos(){
        if(!float.IsFinite(Rules.ScatterRefund)||Rules.ScatterRefund<0||Rules.ScatterRefund>=Rules.RollTime||Rules.Combos==null||!Rules.Combos.Select(c=>c.Weapon).Order().SequenceEqual(config.Weapons.Select(w=>w.Id).Order())||
           !float.IsFinite(Rules.ComboCost)||Rules.ComboCost is <=0 or >100||
           Rules.Combos.Any(c=>c.First==c.Second||c.StatA==c.StatB||!config.Skills.ContainsKey(c.First)||!config.Skills.ContainsKey(c.Second)||
              !Rules.ById.ContainsKey(c.StatA)||!Rules.ById.ContainsKey(c.StatB)||string.IsNullOrWhiteSpace(c.Name)||string.IsNullOrWhiteSpace(c.English)||
              new[]{c.Window,c.Cooldown,c.Value,c.Power,c.Radius}.Any(v=>!float.IsFinite(v)||v<0)||
              c.Window<=0||c.Cooldown<=0||c.Value<=0||WeaponPattern(c.Weapon)!="bow"&&c.Radius<=0||WeaponPattern(c.Weapon)!="blade"&&c.Power<=0||
              WeaponPattern(c.Weapon)=="rifle"&&(c.Value>8||c.Value!=(int)c.Value)))throw new InvalidOperationException("Invalid weapon combos");
    }
    bool ComboSlot(string id)=>Primary.Id==id||Secondary?.Id==id;
    bool ComboGear(ComboRule c)=>GearSum(c.StatA)>0||GearSum(c.StatB)>0;
    void ClearCombo(){a.comboArt="";a.comboUntil=0;}
    void PrimeCombo(string id){
        var c=ComboFor(EquippedWeapon.Id);
        if(a.time<a.comboReady||id!=c.First&&id!=c.Second||!ComboSlot(id))return;
        a.comboArt=id;a.comboUntil=a.time+c.Window;a.comboVolley=a.volleyId;
        Flash(a.p+Vector2.Up*19,0,Jade,Word(c.Name,c.English)+" · "+ComboAction(c));
    }
    string ComboAction(ComboRule c)=>WeaponPattern(c.Weapon) switch{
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
        var pattern=WeaponPattern(weaponId);
        if((pattern is "bow" or "rifle")&&target.hp<=0||pattern=="hammer"&&a.barrierHp>=Stat("barrier"))boosted=false;
        if(boosted)a.mp-=Rules.ComboCost;
        float power=c.Power*(1+Stat("skill_power"));
        var center=target.p;
        void Burst(float radius){
            Pop(2,center,radius*2);
            telemetry.Via("skill",()=>Area(center,radius,power,element:ComboType(pattern)));
        }
        switch(pattern){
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
                a.zones.Add(new Zone{kind=5,element=ComboType(pattern),p=center,t=c.Value,r=c.Radius,power=power,comboBlast=true});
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
        var pattern=WeaponPattern(c.Weapon);
        string hit=$"{c.Power*(1+Stat("skill_power"))*HitPower*TypeScale(ComboType(pattern)):0.#}";
        return pattern switch{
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
        LedgerPanel(36,73,179,227,Gold);
        const int perPage=5;
        int first=comboIndex/perPage*perPage;
        int count=config.Weapons.Length;
        for(int i=first;i<Math.Min(count,first+perPage);i++){
            int index=i,y=76+(i-first)*38;var w=config.Weapons[i];var rule=ComboFor(w.Id);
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
        if(count>perPage){
            Btn(ButtonKind.Page,"◀",46,269,48,()=>comboIndex=first==0?(count-1)/perPage*perPage:first-perPage);
            T($"{1+first/perPage}/{1+(count-1)/perPage}",127,287,11,Gold,true);
            Btn(ButtonKind.Page,"▶",161,269,48,()=>comboIndex=first+perPage>=count?0:first+perPage);
        }
        var c=ComboFor(config.Weapons[comboIndex].Id);
        bool current=comboIndex==a.weapon, ready=ComboSlot(c.First)||ComboSlot(c.Second),gear=ComboGear(c);
        var info=ComboDescription(c);
        LedgerPanel(220,73,382,227,Jade);
        Rect(231,104,359,64,new Color(Jade,.055f));
        Rect(231,178,359,70,new Color(Gold,.055f));
        void Line(int y,string s,Color color,int size=12)=>T(s,234,y,Fit(s,size,346),color);
        string SkillName(string id)=>(ComboSlot(id)?"◆ ":"◇ ")+L(config.Skills[id].Data.SkillName);
        string need=!current?Word("先换武器","Equip weapon"):!ready?Word("缺起手术法","Equip opener"):
            a.comboReady>a.time?Word("冷却中 ","Cooldown ")+$"{a.comboReady-a.time:0.0}s":
            a.comboUntil>a.time?Word("待接招 ","Primed ")+$"{a.comboUntil-a.time:0.0}s":Word("可以起手","Ready");
        string header=Word(c.Name,c.English)+"   ·   "+need;
        T(header,234,96,Fit(header,15,250),Gold);
        string duration=Word("冷却 ","CD ")+c.Cooldown+"s";
        T(duration,540,95,Fit(duration,11,90),Grey,true);
        Rect(230,106,2,60,ready&&current?Jade:Grey);
        Rect(230,178,2,70,gear?Gold:Grey);
        void Node(int x,int icon,string label,bool met,Action go,bool arm=false){
            var area=new Rect2(x,106,113,31);
            var color=met?Jade:Grey;
            DrawRect(area,new Color(color,cursor==buttons.Count?.28f:.1f));
            DrawRect(area,color,false);
            if(arm)Glyph(icon,new(x+15,121),25);else Icon(icon,new(x+15,121),24);
            T(label,x+30,126,Fit(label,11,80),met?Jade:Paper);
            buttons.Add((area,label,go));
        }
        void OpenArt(string id){
            Page(2);skillIndex=0;
            if(id==Natural.Id)return;
            var skills=config.Perks.Where(p=>!string.IsNullOrEmpty(p.Skill)&&p.Skill!=Natural.Id).ToArray();
            skillIndex=Math.Max(0,Array.FindIndex(skills,p=>p.Skill==id)+1);
        }
        Node(235,config.Skills[c.First].Icon,SkillName(c.First),ComboSlot(c.First),()=>OpenArt(c.First));
        Node(359,config.Skills[c.Second].Icon,SkillName(c.Second),ComboSlot(c.Second),()=>OpenArt(c.Second));
        Node(477,comboIndex,L(config.Weapons[comboIndex].Name).Split('/')[0],current,()=>{
            int index=a.arsenal.FindIndex(r=>r.Weapon==comboIndex);
            OpenArms(current?0:index+1);
            if(!current&&index<0)feedback=Word("本趟尚未持有该兵型","Weapon unavailable this run");
        },true);
        T(Word("或","/"),353,125,9,Gold,true);
        Line(150,Word($"起手 → {c.Window} 秒内  ",$"Cast → within {c.Window}s  ")+ComboAction(c),Paper,11);
        Line(165,Word("基础  ","Base  ")+info.Basic,Jade);
        Rect(234,174,346,1,new Color(Gold,.35f));
        string StatNeed(string key)=>(GearSum(key)>0?"◆ ":"◇ ")+StatLabel(Rules.ById[key]);
        Line(194,Word("装备词缀  ·  ","Gear affix  ·  ")+StatNeed(c.StatA)+Word(" 或 "," or ")+StatNeed(c.StatB),gear?Jade:Gold);
        Explain(new Rect2(230,178,356,22),c.StatA,c.StatB);
        Line(214,Word("强化  ","Boost  ")+info.Bonus,Paper);
        string status=a.conserve?Word("仅基础招 · 可开启自动强化","Basic only · Enable boost"):
            !gear?Word("缺上列属性之一","Need either stat"):
            a.mp<Rules.ComboCost?Word("灵力不足 · 仅基础招","Low MP · Basic only"):
            !current||!ready?Word("先满足起手条件","Meet opener requirements"):Word("已满足强化消耗","Boost cost covered");
        Line(237,Word($"灵力 {a.mp:0.#} / 消耗 {Rules.ComboCost}    ",$"MP {a.mp:0.#} / cost {Rules.ComboCost}   ")+status,
            !a.conserve&&gear&&a.mp>=Rules.ComboCost?Jade:Gold,11);
        Btn(ButtonKind.Secondary,a.conserve?Word("开启自动强化","Enable boost"):Word("关闭自动强化","Disable boost"),235,256,148,()=>{a.conserve=!a.conserve;Changed("");});
        Btn(ButtonKind.Quiet,Word("查看术法","Skills"),392,256,90,()=>Page(2));
        Btn(ButtonKind.Quiet,Word("查行囊","Bag"),488,256,90,()=>{Page(0);bagOpen=true;});
        string note=Word("◆ 已满足　◇ 未满足　·　本趟合招次数 ","◆ Met  ◇ Missing  ·  Run triggers ")+a.comboHits;
        T(note,46,322,Fit(note,11,396),Grey);
        Btn(ButtonKind.Return,Word("返回行装","Overview"),461,304,126,()=>Page(0));
    }
}
