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
        if(width<220&&m.Stat=="ward")name=Word("投射减伤","Shot ward");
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
    void BeginGearHover(){
        hoverGear=null;
        hoveredStats=null;
    }
    readonly System.Collections.Generic.List<(Roll item,Rect2 area,System.Action select,System.Action equip,System.Action details)> itemTargets=new();
    Roll pressedItem;
    System.Action quickDetails;
    System.Action quickEquip;
    void RegisterItem(Roll item,Rect2 area,System.Action select,System.Action equip,System.Action details){
        itemTargets.Add((item,area,select,equip,details));
    }
    void CloseQuick(){
        quickDetails=quickEquip=null;cursor=0;buttons.Clear();
    }
    bool ItemPress(V mouse,InputEventMouseButton press){
        var previous=pressedItem;
        pressedItem=null;
        if(buttons.Count==0)return true;
        if(quickDetails!=null){
            if(press.ButtonIndex!=MouseButton.Right)return false;
            CloseQuick();return true;
        }
        foreach(var target in itemTargets){
            if(!target.area.HasPoint(mouse))continue;
            target.select();
            buttons.Clear();
            if(press.ButtonIndex==MouseButton.Left){
                pressedItem=target.item;
                if(press.DoubleClick&&previous==target.item)target.equip?.Invoke();
            }else{
                quickDetails=target.details;quickEquip=target.equip;cursor=0;
            }
            return true;
        }
        return press.ButtonIndex==MouseButton.Right;
    }
    void QuickMenu(){
        buttons.Clear();hoverGear=null;hoveredStats=null;
        Rect(0,0,640,360,new Color("030c11a6"));
        LedgerPanel(207,111,226,139,Gold);
        T(Word("物品操作","Item actions"),320,132,14,Gold,true);
        void Run(System.Action action){CloseQuick();action();}
        if(quickEquip!=null)Btn(ButtonKind.Primary,Word("装备","Equip"),222,140,196,()=>Run(quickEquip));
        Btn(ButtonKind.Secondary,bagOpen?Word("灯炉加工","Rework"):Word("查看详情","Details"),222,174,196,()=>Run(quickDetails));
        Btn(ButtonKind.Return,Word("返回","Back"),222,208,196,CloseQuick);
    }
    double ledgerGlowDuration,ledgerGlowUntil;
    void LedgerGlow(double duration){
        ledgerGlowDuration=duration;ledgerGlowUntil=clock+duration;
    }
    void DrawGear(){
        itemTargets.Clear();
        var last=hoverGear;var bounds=hoverBounds;
        BeginGearHover();
        DrawLedger();
        if(quickDetails!=null){QuickMenu();return;}
        if(clock<ledgerGlowUntil){
            float glow=(float)((ledgerGlowUntil-clock)/ledgerGlowDuration);
            Rect(35,66,570,1,new Color(Gold,glow*.74f));
            Rect(35,69,570,222,new Color(Gold,glow*.055f));
        }
        if(hoverGear==null)return;
        // Item details own the hover surface, including their stat rows.
        hoveredStats=null;
        ulong now=Time.GetTicksMsec();
        if(last==null||bounds!=hoverBounds||last.Item!=hoverGear.Item||last.Weapon!=hoverGear.Weapon)inspectSince=now;
        if(previewPointer.HasValue||now-inspectSince>=170){
            GearTip(hoverGear);
            hoveredStats=null;
        }
    }
    string TraitLine(Roll r,string key){
        var stat=Rules.ById[key];
        float flat=0,increased=0;
        engine?.Modifiers(key,out flat,out increased);
        float raw=(stat.Base+GearSum(key)+Cultivation(key)+Other(key,r))*(1+increased);
        float value=Trait(r,key)*(1+increased);
        float wasted=Math.Clamp(raw-stat.Cap,0,value);
        string line=StatLabel(stat)+" +"+StatValue(stat,value);
        if(wasted>.0001f)line+=Word(" · 溢出 "," · Over cap ")+StatValue(stat,wasted);
        float delta=WithArm(key,r)-Stat(key);
        if(Math.Abs(delta)>.0001f)line+=(delta>0?"   ↑ ":"   ↓ ")+StatValue(stat,Math.Abs(delta));
        return line;
    }
    void GearTip(Roll r){
        bool arm=r.Weapon>=0;
        bool on=arm?r==a.arm:a.gearRolls.Contains(r)||!a.bag.Contains(r);
        int n=Math.Min(r.Affixes.Length,r.Values.Length);
        int w=bagOpen&&hoverBounds.End.X<=252?332:287,h=arm?254:90+Math.Max(1,n)*30+(r.Seal>0?17:0);
        int x=hoverBounds.Position.X>=250?12:337,y=Math.Clamp((int)hoverBounds.GetCenter().Y-h/2,70,340-h);
        if(sheet==0&&!bagOpen){
            x=15;w=234;
        }else if(bagOpen&&craftItem==null&&hoverBounds.End.X<=297){
            x=300;w=298;y=93;
        }else if(hoverBounds.End.X<=252){
            x=258;
            y=bagOpen&&craftItem==null?Math.Max(10,196-h):75;
        }
        Color edge=on?Jade:Gold;
        Rect(x+2,y+4,w,h,new Color("04090825"));
        Rect(x,y,w,h,new Color("081418fc"));Rect(x,y,w,2,edge);Rect(x,y+h-1,w,1,new Color(edge,.65f));
        Rect(x,y+2,w,37,new Color(edge,.09f));
        if(arm)Glyph(r.Weapon,new(x+21,y+21),28);else KitIcon(r.Item,new(x+21,y+21),27);
        string title=arm?ArmTitle(r):GearTitle(r);
        T(title,x+40,y+18,Fit(title,14,w-52),QualityColor(r));
        string state=on?Word("已穿戴","Equipped"):Word("未穿戴","In reserve");
        state+=arm?Word(" · 本趟"," · Run"):Word($" · 保留 · {n} 条词缀",$" · Kept · {n} mods");
        T(state,x+40,y+34,Fit(state,11,w-50),edge);
        if(arm){
            var weapon=config.Weapons[r.Weapon];var combo=ComboFor(weapon.Id);float f=ArmFactor(r)*HitPower;
            var lines=new System.Collections.Generic.List<string>{Style(r.Weapon),
                Word("普攻 ","Hit ")+$"{weapon.Damage*f:0.#}   /   {weapon.Interval/(1+WithArm("speed",r)):0.00}s",
                Word("武器技 ","Special ")+$"{weapon.SpecialDamage*f:0.#}   /   {weapon.SpecialCooldown:0.##}s",
                Word("词缀   ","Trait   ")+(r.Trait==0?NoTraitHint(r):TraitLine(r,ArmKeys(r)[0])),
                $"×{ArmFactor(r):0.##}   "+(NeedsSignature(r)?Word("待选专属","Choose signature"):SignatureText(r)),
                Word("淬火   ","Temper   ")+(TemperName(r)==""?"—":TemperName(r)),
                (r.Forge<3?"+3 ":"")+EvolutionName(EvolutionOf(r))+" · "+ComboAction(combo)+" · "+EvolutionEffect(EvolutionOf(r),Math.Max(1,r.Forge/3)),
                Word("武器技首中 · ","Special first hit · ")+ImprintText(r.Imprint),
                Word(combo.Name,combo.English)+" · "+L(config.Skills[combo.First].Data.SkillName)+Word(" 或 "," or ")+L(config.Skills[combo.Second].Data.SkillName)+" → "+ComboAction(combo)};
            lines.InsertRange(4,ArmKeys(r).Skip(1).Select(k=>TraitLine(r,k)));
            for(int i=0;i<lines.Count;i++)T(lines[i],x+14,y+55+i*18,Fit(lines[i],11,w-28),i>=3?Jade:Paper);
            return;
        }
        var effect=ItemEffect(r.Item);T(effect,x+13,y+56,Fit(effect,11,w-26),Paper);
        int top=y+61;
        if(r.Seal>0){string seal=SealName(r.Seal)+" · "+SealEffect(r.Seal);T(seal,x+13,top+11,Fit(seal,10,w-26),Gold);top+=17;}
        if(n==0)T(Word("暂无随机词缀","No random modifiers"),x+13,top+22,11,Grey);
        for(int i=0;i<n;i++){
            if(!config.AffixById.TryGetValue(r.Affixes[i],out var m))continue;
            float v=r.Values[i];int by=top+i*30+15;
            ModRow(m,v,x+13,by,w-26);
            string prefix=m.Id.StartsWith("stat_")?Word("范围 ","Range "):L(m.Name)+"   ";
            string range=prefix+ModNumber(m,m.Min)+" ~ "+ModNumber(m,m.Max);
            int left=RemainingPolish(m,v);
            string text=range+"    "+(left==0?Word("已满级","Max"):Word($"还能磨砺 {left} 次",$"{left} polishes left"));
            T(text,x+13,by+13,Fit(text,10,w-26),Grey);
        }
        string footer=Word("词缀等级按当前数值计算 · 金色为满级","Rank follows roll value · gold means max");
        var active=ComboFor(EquippedWeapon.Id);
        if(r.Stat(config,active.StatA)>0||r.Stat(config,active.StatB)>0)footer=Word("匹配","Matches ")+Word(active.Name,active.English)+" · "+ComboDescription(active).Bonus;
        T(footer,x+13,y+h-8,Fit(footer,10,w-26),edge);
    }
}
