using Godot;
using System;
using System.Linq;
using Mod=Customization.CrossingCatalog.Affix;
using Roll=Customization.CrossingCatalog.GearRoll;
using V=Godot.Vector2;

public partial class Crossing
{
    // Grade is derived from the roll, including old saves. Simulate the same rounding as Polish.
    int RemainingPolish(Mod mod,float value){
        int n=0;
        while(value<mod.Max&&n<100){
            float next=Polished(mod,value);
            if(next<=value)break;
            n++;value=next;
        }
        return n;
    }
    int ModCap(Mod m)=>RemainingPolish(m,m.Min)+1;
    int ModLevel(Mod m,float value)=>Math.Max(1,ModCap(m)-RemainingPolish(m,value));
    string ModLabel(Mod m)=>m.Stat=="max_hp"?Word("生命上限","Max HP"):StatLabel(Rules.ById[m.Stat]);
    string ModNumber(Mod m,float v)=>(m.Stat is "mana_cost" or "cooldown"?"−":"+")+
        (m.Stat=="max_hp"?v.ToString("0.#"):Rules.ById[m.Stat].Flat?v.ToString("0.##"):$"{100*v:0.##}%");
    string ModLine(Mod m,float v)=>ModLabel(m)+" "+ModNumber(m,v);
    static bool IsElement(string id)=>id.EndsWith("_edge")||id.EndsWith("_ward");
    int ModCategory(Mod m)=>(m.Stat.EndsWith("_ward")||m.Stat.EndsWith("_resist"))?2:m.Stat=="fire_edge"?3:m.Stat switch{
        "max_hp" or "armor" or "ward" or "rift" or "barrier" or "heal" or "siphon"=>2,
        "mana_regen" or "mana_cost" or "cooldown" or "area" or "charge_gain" or "skill_power"=>3,
        "move" or "dash_cd"=>4,_=>1
    };
    Color ModTint(Mod m)=>AttributeType(m.Stat)!=Element.Plain?TypeInk(AttributeType(m.Stat)):ModCategory(m) switch{1=>new("f7b98b"),2=>Jade,3=>new("91c7f5"),_=>new("cbb4ec")};
    void ModRow(Mod m,float v,int x,int baseline,int width){
        Explain(new Rect2(x,baseline-10,width,14),m.Stat);
        var c=ModTint(m);int level=ModLevel(m,v),cap=ModCap(m);
        string rank="Lv."+level;
        Rect(x,baseline-10,30,13,new Color(c,.13f));
        T(rank,x+15,baseline,Fit(rank,10,29),level==cap?Gold:c,true);
        var name=ModLabel(m);
        T(name,x+36,baseline,Fit(name,11,width-141),Paper);
        T(ModNumber(m,v),x+width-102,baseline,12,c);
        int parts=Math.Min(8,cap);
        for(int i=0;i<parts;i++)
            Rect(x+width-48+i*48/parts,baseline-6,48/parts-2,4,
                i*cap<level*parts?(level==cap?Gold:c):new Color(Grey,.32f));
    }

    Roll hoverGear;
    Rect2 hoverBounds;
    V? previewPointer;
    ulong inspectSince;
    V InspectPointer=>previewPointer??GetLocalMousePosition();
    void Inspect(Roll roll,Rect2 bounds){
        if(roll==null||!bounds.HasPoint(InspectPointer))return;
        hoverGear=roll;hoverBounds=bounds;
        if(roll.Weapon>=0)ExplainArm(bounds,roll);
        else if(hoveredStats==null)Explain(bounds,roll.Affixes.Where(config.AffixById.ContainsKey).Select(id=>config.AffixById[id].Stat).ToArray());
    }
    void DrawGear(){
        var last=hoverGear;var bounds=hoverBounds;
        hoverGear=null;
        DrawLedger();
        if(hoverGear==null)return;
        ulong now=Time.GetTicksMsec();
        if(last==null||bounds!=hoverBounds||last.Item!=hoverGear.Item||last.Weapon!=hoverGear.Weapon)inspectSince=now;
        if(previewPointer.HasValue||now-inspectSince>=170)GearTip(hoverGear);
    }
    void GearTip(Roll r){
        bool arm=r.Weapon>=0;
        bool on=arm?r==a.arm:a.gearRolls.Contains(r)||!a.bag.Contains(r);
        int n=Math.Min(r.Affixes.Length,r.Values.Length);
        int w=bagOpen&&hoverBounds.End.X<=252?332:287,h=arm?170:90+Math.Max(1,n)*30+(r.Seal>0?17:0);
        int x=InspectPointer.X<320?337:16,y=Math.Clamp((int)hoverBounds.GetCenter().Y-h/2,70,340-h);
        if(hoverBounds.End.X<=252){
            x=258;
            y=bagOpen&&craftItem==null?Math.Max(10,196-h):75;
        }
        Color edge=on?Jade:Gold;
        Rect(x+2,y+4,w,h,new Color("04090825"));
        Rect(x,y,w,h,new Color("081418c8"));Rect(x,y,w,2,edge);Rect(x,y+h-1,w,1,new Color(edge,.65f));
        Rect(x,y+2,w,37,new Color(edge,.09f));
        if(arm)Glyph(r.Weapon,new(x+21,y+21),28);else KitIcon(r.Item,new(x+21,y+21),27);
        string title=GearTitle(r);
        T(title,x+40,y+18,Fit(title,14,w-52),QualityColor(r));
        T(on?Word("已穿戴","Equipped"):Word("未穿戴","In reserve"),x+40,y+34,11,edge);
        if(arm){
            var weapon=config.Weapons[r.Weapon];var combo=ComboFor(weapon.Id);float f=ArmFactor(r)*HitPower;
            string[] lines={Style(r.Weapon),
                Word("普攻 ","Hit ")+$"{weapon.Damage*f:0.#}   /   {weapon.Interval/(1+WithArm("speed",r)):0.00}s",
                Word("武器技 ","Special ")+$"{weapon.SpecialDamage*f:0.#}   /   {weapon.SpecialCooldown:0.##}s",
                Word("词缀   ","Trait   ")+(r.Trait==0?"—":TraitText(r)),
                Word("淬火   ","Temper   ")+(TemperName(r)==""?"—":TemperName(r)),
                Word(combo.Name,combo.English)+" · "+L(config.Skills[combo.First].Data.SkillName)+Word(" 或 "," or ")+L(config.Skills[combo.Second].Data.SkillName)+" → "+ComboAction(combo)};
            for(int i=0;i<lines.Length;i++)T(lines[i],x+14,y+58+i*20,Fit(lines[i],11,w-28),i>=3?Jade:Paper);
            return;
        }
        var effect=ItemEffect(r.Item);T(effect,x+13,y+56,Fit(effect,11,w-26),Paper);
        int top=y+61;
        if(r.Seal>0){string seal=SealName(r.Seal)+" · "+SealEffect(r.Seal);T(seal,x+13,top+11,Fit(seal,10,w-26),Gold);top+=17;}
        if(n==0)T(Word("暂无词缀 · 可在灯炉刻入","No mods · etch at the forge"),x+13,top+22,11,Grey);
        for(int i=0;i<n;i++){
            if(!config.AffixById.TryGetValue(r.Affixes[i],out var m))continue;
            float v=r.Values[i];int by=top+i*30+15;
            ModRow(m,v,x+13,by,w-26);
            string prefix=m.Id.StartsWith("stat_")?Word("范围 ","Range "):L(m.Name)+"   ";
            string range=prefix+ModNumber(m,m.Min)+" ~ "+ModNumber(m,m.Max);
            int left=RemainingPolish(m,v);
            string text=range+"    "+(left==0?Word("已满级","Max"):Word($"还能磨砺 {left} 次",$"{left} polishes left"));
            T(text,x+49,by+12,Fit(text,9,w-62),Grey);
        }
        string footer=Word("词缀等级按当前数值计算 · 金色为满级","Rank follows roll value · gold means max");
        var active=ComboFor(EquippedWeapon.Id);
        if(r.Stat(config,active.StatA)>0||r.Stat(config,active.StatB)>0)footer=Word("匹配","Matches ")+Word(active.Name,active.English)+" · "+ComboDescription(active).Bonus;
        T(footer,x+13,y+h-8,Fit(footer,10,w-26),edge);
    }
}
