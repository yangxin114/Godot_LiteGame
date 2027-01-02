using Godot;
using System;
using System.Linq;

public partial class Crossing
{
    int sky;
    double weatherChange;
    string WeatherName()=>opt.weather switch {
        1=>Word("晴夜","Clear"), 2=>Word("细雨","Rain"), 3=>Word("落雪","Snow"),
        _=>Word("自动","Auto")
    };
    void SetWeather()
    {
        sky=opt.weather==0 ? sky%3+1 : opt.weather;
        weatherChange=clock+105;
        void Toggle(string name,bool enabled){
            var emitter=campMap.GetNode<CpuParticles2D>(name);
            emitter.Visible=emitter.Emitting=enabled;
            if(enabled) emitter.Restart();
        }
        Toggle("MistRain",sky==2);
        Toggle("SnowFar",sky==3);
        Toggle("SnowNear",sky==3);
        air.SetShaderParameter("snowfall",sky==3?1f:0f);
        air.SetShaderParameter("rainfall",sky==2?1f:0f);
    }

    // Every base effect of a piece, in table order. A piece may carry several.
    string ItemEffect(int index)=>string.Join(" · ",config.Items[index].AllEffects.Select(e=>EffectText(e.Effect,e.Value)));
    string EffectText(string effect,float v)=>effect switch {
            "rapid_guard"=>Word("1 秒内连击减伤 ","Hits within 1s reduced by ")+$"{100*(1-v):0.#}%",
            "first_guard"=>Word("5 秒无伤后首击减伤 ","After 5s unhurt, reduce next hit ")+$"{100*(1-v):0.#}%",
            "move_bonus"=>Word("移动速度 ","Move speed ")+$"+{v*100:0.#}%",
            "dash_speed"=>Word("闪避距离 ","Dash range ")+$"{380*.18f:0.#} → {v*.18f:0.#}",
            "extra_chain"=>Perks[3]+Word(" · 跳跃目标 "," · targets ")+$"+{v}",
            "fire_seconds"=>Perks[0]+Word(" · 火带持续 "," · fire trail ")+$"+{v}s",
            "shock_power"=>Word("闪电伤害 ","Lightning ")+Percent(v),
            "ember_power"=>Word("火焰伤害 ","Fire ")+Percent(v),
            _=>L(config.Items.First(i=>i.AllEffects.Any(e=>e.Effect==effect)).Description)
        };

    void NextPracticeSkill()
    {
        var choices=config.Perks.Where(p=>!string.IsNullOrEmpty(p.Skill)&&p.Skill!=Innate.Id).Select(p=>p.Index).ToArray();
        if(choices.Length==0)return;
        if(Swapped)SwapArts();
        int next=(Array.IndexOf(choices,Active)+1)%choices.Length;
        foreach(int id in choices)a.perks[id]=0;
        a.perks[choices[next]]=1;
        a.haste=0;
        a.wind=Has(0)&&Has(6);
        if(training){
            if(preset>=0 && !Linked(config.Links[preset])){
                int skill=Active;
                a.perks=(int[])practiceBase.Clone();
                foreach(int id in choices)a.perks[id]=0;
                a.perks[skill]=1;
                a.max=basePracticeHp+GearSum("max_hp");
                a.wind=Has(0)&&Has(6);
                preset=-1;drill=false;
            }
            ResetPractice();
        }
        Say(Word("攻击时自动施放 · ","Auto on attack · ")+Perks[Active]);
    }

    string gearReturn;
    void OpenGear(){
        Page(0);queued=Intent.None;bagOpen=false;bagIndex=0;gearReturn=screen; screen="gear"; buttons.Clear();
    }
    void LedgerPanel(int x,int y,int width,int height,Color tone){
        Rect(x,y,width,height,new Color("0b191bef"));
        Rect(x,y,width,1,new Color(tone,.36f));
        Rect(x,y,24,2,tone);
        Rect(x,y+height-1,width,1,new Color(tone,.2f));
    }
    void Ledger(int tab){
        Rect(0,0,640,360,new Color("050b12ca"));
        Box(17,11,606,338,Gold);
        Rect(26,18,588,323,new Color("091617e8"));
        string[] guides={
            Word("查看穿戴与合招 · 悬停读属性，点部位换装","Hover for details · Choose a slot to compare"),
            Word("本趟兵器 · 选备用看差异，两把备用可合成","Run weapons · Select a spare to compare"),
            Word("主技手动释放，副技自动施放","Manual primary · Automatic secondary"),
            Word("左侧试加点，右侧查看实际生效值","Allocate on the left · Preview totals on the right"),
            Word("五部位永久保留 · 点物品比较，再决定是否穿戴","Gear persists · Select an item to compare"),
            Word("先放术法，再用指定攻击接招","Open with a spell, then follow with a weapon hit")
        };
        string guide=forging?Word("九级锻造 · 预览淬火与进化","Forge · Preview temper and evolution"):
            material!=null?Word("兵器合成 · 主材决定兵型，成品进入备用","Fusion · Base determines type, result goes to reserve"):
            craftItem!=null?Word("灯炉 · 花费本趟旧币，保留装备改动","Forge · Spend run coins on lasting gear"):guides[tab];
        T(guide,40,33,Fit(guide,11,410),Grey);
        string mode=Demo?Word("练功房 · 不带出","Practice only"):Word("本趟旧币 ","Run coins ")+a.coin;
        if(Demo)mode+="  "+a.coin;
        T(mode,531,33,Fit(mode,11,148),Gold,true);
        Rect(34,39,572,27,new Color("18292a"));
        string[] tabs={Word("行装","Hero"),Word("兵器","Arms"),Word("术法","Skills")+" "+Points+(PendingArts?" ◆":""),Word("修行","Paths")+" "+(TrainingPoints-draft.Values.Sum()),Word("行囊","Bag")+" "+a.bag.Count,Word("合招","Combos")};
        int[] order={0,1,4,2,5,3};
        for(int i=0;i<tabs.Length;i++){
            int index=order[i],x=35+95*i;
            bool active=tab==index;
            var bounds=new Rect2(x,39,94,27);
            if(active||cursor==buttons.Count)Rect(x,39,94,27,new Color(active?Gold:Jade,active?.16f:.07f));
            if(active){Rect(x+9,64,76,2,Gold);Rect(x+44,62,6,2,Gold);}
            T(tabs[index],x+47,57,Fit(tabs[index],14,90),active?Gold:Paper,true);
            buttons.Add((bounds,tabs[index],()=>{if(tab==index&&craftItem==null&&!forging&&material==null)return;Page(index==4?0:index);bagOpen=index==4;}));
        }

    }
    bool showBuild;
    void DrawLedger(){
        if(sheet==5){ComboView();return;}
        if(sheet==3){StatsView();return;}
        if(sheet!=0){Workshop();return;}
        if(bagOpen){Bag();return;}
        Ledger(0);
        LedgerPanel(35,73,205,219,Jade);
        LedgerPanel(248,73,356,219,Gold);
        string hero=L(config.Actors[a.hero].Name)+"   Lv."+a.level;
        T(hero,137,95,Fit(hero,16,187),Gold,true);
        Orbit(new(137,142),39,new Color(Gold,.25f));
        Orbit(new(137,142),41,new Color(Jade,.8f),a.hp/a.max);
        Stand(a.hero,new(137,142),90,Colors.White);
        void Meter(int y,string title,float n,float max,Color c){
            T(title,46,y,11,c);
            Bar(79,y-7,82,Math.Clamp(n/max,0,1),c);
            string value=$"{n:0}/{max:0}";
            T(value,169,y,Fit(value,11,65),Paper);
        }
        Meter(199,Word("生命","HP"),a.hp,a.max,Red);
        Meter(218,Word("灵力","MP"),a.mp,100,Jade);
        Meter(237,Word("经验","XP"),a.level>=8?100:a.xp,100,Gold);
        Rect(46,247,181,1,new Color(Gold,.26f));
        string skills=L(Primary.Data.SkillName)+"  /  "+(Secondary==null?Word("待选副技","No auto"):L(Secondary.Data.SkillName));
        T(skills,137,265,Fit(skills,12,187),Paper,true);
        string tally=Word("击杀 ","Kills ")+a.kills+Word("   闪避 ","   Dodge ")+a.dodges+Word("   受击 ","   Hit ")+a.hitsTaken;
        T(tally,137,283,Fit(tally,11,185),Grey,true);
        var weaponArea=new Rect2(252,76,348,42);
        if(cursor==buttons.Count||weaponArea.HasPoint(InspectPointer))Rect(252,76,348,42,new Color(Gold,.12f));
        Glyph(a.weapon,new(274,96),32);
        string weaponName=ArmTitle(a.arm);
        T(weaponName,299,93,Fit(weaponName,15,218),Gold);
        T(Word("本趟  ›","Run  ›"),566,92,11,Gold,true);
        int traits=ArmKeys(a.arm).Length+(SignatureText(a.arm)==""?0:1);
        string summary=CanOpen(a.arm)?Word("首潮已过 · 免费开锋，保留两把备用","Free honing · Keep both spares"):
            traits==0?NoTraitHint(a.arm):Word("词缀 ","Traits ")+traits+"/"+QualityRank(a.arm)+"   "+SignatureText(a.arm).Split('·')[0]+
            Word("   普攻 ","   Hit ")+$"{EquippedWeapon.Damage*WeaponPower*HitPower:0.#} / {AttackInterval():0.00}s";
        T(summary,299,111,Fit(summary,11,293),Paper);
        buttons.Add((weaponArea,weaponName,()=>Page(1)));
        Inspect(a.arm,weaponArea);
        string[] slots={Word("衣甲","Armor"),Word("足具","Boots"),Word("戒指","Ring"),Word("项链","Pendant"),Word("护手","Gloves")};
        for(int i=0;i<SlotOrder.Length;i++){
            int slot=SlotOrder[i],y=119+27*i;
            var item=Worn(slot);
            int count=a.bag.Count(r=>config.Items[r.Item].Slot==slot);
            var area=new Rect2(252,y,348,27);
            bool focus=cursor==buttons.Count||area.HasPoint(InspectPointer);
            Rect(252,y,348,26,new Color(Jade,focus?.17f:i%2==0?.06f:.025f));
            if(focus)Rect(252,y,2,26,Gold);
            if(item!=null)KitIcon(item.Item,new(269,y+13),23);
            else T("＋",269,y+18,15,Grey,true);
            T(slots[slot],286,y+17,Fit(slots[slot],11,47),Grey);
            string name=item==null?Word("空位","Empty"):GearTitle(item);
            T(name,335,y+18,Fit(name,12,109),item==null?Grey:QualityColor(item));
            string effect=item==null?(count>0?Word("可穿戴","Available"):Word("暂无备用","No spare")):ItemEffect(item.Item);
            if(item!=null&&TextWidth(effect,10)>116)
                effect=Word($"词缀 {item.Affixes.Length} 条 · 详情",$"{item.Affixes.Length} mods · Details");
            T(effect,448,y+17,Fit(effect,11,116),Paper);
            T(count>0?$"{count} ›":"›",581,y+17,11,count>0?Gold:Grey,true);
            buttons.Add((area,slots[slot]+" "+name,()=>{Page(0);bagOpen=true;FilterBag(slot);}));
            Inspect(item,area);
        }
        var combo=ComboFor(EquippedWeapon.Id);
        string state=!ComboSlot(combo.First)&&!ComboSlot(combo.Second)?Word("缺起手术法","Missing opener"):
            !ComboGear(combo)?Word("基础招 · 缺强化属性","Basic · Needs gear"):a.conserve?Word("自动强化已关","Boost off"):
            a.mp<Rules.ComboCost?Word("灵力不足","Low MP"):Word("强化条件齐备","Boost available");
        Btn(ButtonKind.Secondary,Word("合招  ","Combo  ")+Word(combo.Name,combo.English)+"   ·   "+state+"  ›",256,258,340,()=>Page(5));
        string links=string.Join(" / ",config.Links.Where(Linked).Select(LinkName));
        string hint=a.gaze>=0?GazeName(a.gaze)+" "+a.gazeRank+" · "+GazeText(a.gaze,a.gazeRank):
            links!=""?Word("联动  ","Links  ")+links:Word("装备永久保留 · 右侧数字为可替换件数","Gear persists · Counts show spares");
        if(showBuild){
            var perks=Enumerable.Range(0,config.Perks.Length).Where(Has).ToArray();
            Rect(36,75,203,215,new Color("0b191b"));
            T(Word("本趟强化","Run upgrades")+"  "+perks.Length,47,96,14,Gold);
            if(perks.Length==0)T(Word("升级后选择强化","Choose upgrades on level up"),47,134,12,Grey);
            int rows=Math.Max(1,(perks.Length+1)/2);
            int spacing=Math.Min(24,178/rows);
            for(int i=0;i<perks.Length;i++){
                int id=perks[i],x=45+i%2*95,y=117+i/2*spacing;
                string perk=Perks[id]+(a.perks[id]>1?" ×"+a.perks[id]:"");
                T(perk,x,y,Fit(perk,11,91),Jade);
            }
        }
        T(hint,39,319,Fit(hint,11,215),Grey);
        Btn(ButtonKind.Secondary,showBuild?Word("看角色","Hero"):Word("看强化","Perks"),260,300,89,()=>showBuild=!showBuild);
        Btn(ButtonKind.Quiet,Word("全部属性","Stats"),355,300,111,()=>Page(3));
        Btn(ButtonKind.Return,Word("返回","Back"),475,300,125,()=>screen=gearReturn);
    }
    string DamageType(string id) => id switch {
        "Physical"=>Word("物理","Physical"), "Fire"=>Word("火焰","Fire"), "Cold"=>Word("冰霜","Cold"),
        "Lightning"=>Word("雷电","Lightning"), "Poison"=>Word("毒素","Poison"), "Arcane"=>Word("奥术","Arcane"),
        "Heal"=>Word("治疗","Heal"), _=>Word("增益","Buff")
    };
    string DamageLine(float basis,float extra=1) {
        float mult=HitPower*extra;
        return Word("基础 ","Base ")+$"{basis:0.#} → "+Word("面板 ","Shown ")+$"{basis*mult:0.#}   ×{mult:0.##}";
    }
    // Collapses to a single number when nothing modifies it.
    string Between(float basis,float actual,string unit="") =>
        Math.Abs(basis-actual)<.01f?$"{actual:0.#}{unit}":$"{basis:0.#} → {actual:0.#}{unit}";
    string State(bool on) => on?Word(" · 已激活"," · active"):Word(" · 未激活"," · inactive");
    (string effect,string link,string footer) SkillDetail(int slot,float cd,float total,string desc)
    {
        string effect=desc,link="",cost="";
        float interval=total;
        var w=EquippedWeapon;
        switch(slot){
            case 0:
                effect=DamageType("Physical")+" · "+Word("伤害 ","Damage ")+DamageLine(w.Damage,WeaponPower)+(!Ranged?Word("   第三击 ","   Third hit ")+$"{w.Damage*WeaponPower*Rules.Finisher*HitPower:0.#}":Word("   连射 · 命中回灵","   Rapid fire · hits restore mana"));
                interval=AttackInterval();
                if(a.weapon>=2)link=Style(a.weapon);
                else link=Word("完美闪避后攻击 · 返刃范围伤害 ","Perfect dodge → attack · AoE ")+ $"{(28+(Linked(config.Links[2])&&!Ranged?WeaponPower*EquippedWeapon.Damage:0))*HitPower:0.#} + {26*HitPower:0.#}"+Word(" 飞刃"," blade")+(Linked(config.Links[2])&&!Ranged?Word(" · 回盾 "," · ward +")+Rules.CounterWard:"")+State(a.counter>0);
                break;
            case 1:
                effect=DamageType("Physical")+" · "+Word("伤害 ","Damage ")+DamageLine(w.SpecialDamage,WeaponPower)+Word(" · 穿透沿途敌人"," · pierces enemies");
                link=Word("打断破势 · 裂纹转隙蚀 · ","Interrupt · Rift vs fracture · ")+(w.Pattern switch{
                    "blade"=>Word("三连后立刻施放 +","After combo +")+Percent(w.Technique),
                    "rifle"=>Word("重弹命中裂纹 +","Heavy vs fracture +")+Percent(w.Technique),
                    "pike"=>Word("普攻枪尖 +","Tip attack +")+Percent(w.Technique),
                    "scatter"=>Word("同敌第 3 丸起威力 ","Pellet 3+ ")+Percent(w.Technique),
                    "hammer"=>Word("额外硬直 ","Extra stagger ")+w.Technique+"s",
                    "bow" when a.coatedBow=>Word("淬毒 · 附加毒伤 ","Venom +")+Percent(Rules.BowPoison),
                    "bow"=>Word("每穿一敌 +","Per pierce +")+Percent(w.Technique)+Word(" · 至多三层"," · max 3"),
                    _=>Rules.StaggerSeconds+"s"
                });
                break;
            case 2: case 3:
                var cast=slot==2?Primary:Secondary;
                if(cast==null) {link=Word("行装 → 术法 · 三级免费试学副技","Gear → Skills · free trial from Lv3");break;}
                var data=cast.Data;
                interval=SkillCooldown(cast)/(a.burst>0?1.5f:1);
                cost=Word("灵力 ","MP ")+Between(data.ManaCost,SkillCost(cast))+"   ·   ";
                effect=cast.Form switch {
                    "speed"=>DamageType("Buff")+" · "+Word("移速 ","Speed ")+$"+{100*HasteValue(cast):0.#}%   ·   {StepTime(cast)}s",
                    "heal"=>DamageType("Heal")+" · "+Word("回复生命 ","Restore HP ")+$"{data.Effects[0].BaseValue:0.#} → {HealValue(cast):0.#}",
                    _=>SpellTitle(cast)+" · "+DamageLine(cast.Power,Growth(cast)*(1+Stat("skill_power"))*TypeScale(SpellType(cast)))+(cast.Form=="projectile" && Shots(cast)>1?Word("   弹数 ","   Shots ")+Shots(cast):"")+Word("   范围 ","   Radius ")+$"{SkillArea(cast):0.#}"
                };
                link=cast.Form is "arc" or "frost" or "rain"?CastHint(cast):cast.Form=="projectile"?
                    (Has(1)?Perks[1]+Word(" · 折返再爆炸"," · return explosion")+" · ":"")+(Has(0)?Word("已联动 · ","Active · "):Word("需 ","Needs "))+Perks[0]+Word(" → 留下火带 "," → fire trail ")+$"{PowerOf(0)+EquippedValue("fire_seconds")}s":
                    cast.Form=="area"?(Has(3)?Word("已联动 · ","Active · "):Word("需 ","Needs "))+Perks[3]+Word(" → 每 2 秒引雷，额外目标 "," → chain every 2s, targets ")+(2+EquippedValue("extra_chain")):
                    Word("源质爆发 → 灵耗减半，冷却恢复 +50%","Burst → half MP cost, cooldown recovery +50%")+State(a.burst>0);
                break;
            case 4:
                effect=desc+Word("   距离 ","   Range ")+$"{EquippedValue("dash_speed",380)*.18f:0.#}";
                link=Word("完美闪避 → 返刃与源质 +8","Perfect dodge → riposte and +8 essence");
                cd=a.rolls<2?a.roll:0;break;
            case 5:
                effect=Word("8 秒 · 攻速 +40%   移速 +20%","8s · Attack speed +40%   Move speed +20%");
                link=Word("主动技能灵耗减半，冷却恢复 +50%","Active skills · half MP cost, cooldown recovery +50%")+State(a.burst>0);
                break;
        }
        bool skill=slot is 2 or 3;
        var footer=slot==5?Word("源质 ","Essence ")+$"{a.charge:0}/100":slot==3&&Secondary==null?"":cost+Word(skill?"冷却 ":"间隔 ",skill?"Cooldown ":"Interval ")+Between(total,interval,"s")+"   "+(cd>0?Word("剩余 ","Left ")+$"{cd:0.0}s":L("就绪"));
        if(slot==3&&Secondary!=null)link=AutoHint(Secondary);
        return (effect,link,footer);
    }
    void SkillNote(int slot,float x,string label,string key,float cd,float total,string desc)
    {
        var (effect,link,footer)=SkillDetail(slot,cd,total,desc);
        float left=Math.Clamp(x-178,6,278);
        Box(left,170,356,132,Jade);
        float start=left+22;
        var art=slot==2?Primary:slot==3?Secondary:null;
        if(art!=null&&!label.EndsWith("Lv."+Rank(art)))label+="  Lv."+Rank(art);
        T(label,start,198,Fit(label,15,229),Gold);
        T("[ "+key+" ]",left+277,198,11,Paper);
        Rect(start,205,312,1,new Color(Jade,.35f));
        void Row(string text,int y,Color tint){
            int size=Fit(text,12,311);
            float pos=start;
            foreach(string part in System.Text.RegularExpressions.Regex.Split(text,@"([+−-]?\d+(?:\.\d+)?[%s]?)")){
                if(part.Length==0)continue;
                if(part.Contains(Word("范围 ","Radius ")) || part.Contains(Word("弹数 ","Shots ")))tint=Gold;
                T(part,pos,y,size,part.Any(char.IsDigit)?tint:Paper);
                pos+=font.GetStringSize(part,HorizontalAlignment.Left,-1,size).X;
            }
        }
        bool damage=slot<2 || art!=null&&art.Form is not ("heal" or "speed");
        Row(effect,225,art!=null&&SpellType(art)!=Element.Plain?TypeInk(SpellType(art)):damage?new Color("ff946b"):Jade);
        Row(link,248,Jade);
        Rect(start,258,312,1,new Color(Jade,.26f));
        Row(footer,279,cd>0?Gold:Jade);
    }
}
