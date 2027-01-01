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
    void Ledger(int tab){
        Rect(0,0,640,360,new("050b12e0"));Box(21,13,598,333,Gold);
        Rect(46,65,548,1,new Color(Gold,.35f));
        string[] tabs={Word("行装","Hero"),Word("兵器","Arms"),Word("术法","Skills")+" "+Points+(PendingArts?" ◆":""),Word("修行","Paths")+" "+(TrainingPoints-draft.Values.Sum()),Word("行囊","Bag")+" "+a.bag.Count,Word("合招","Combos")};
        for(int i=0;i<tabs.Length;i++){
            int index=i,x=46+76*i;
            bool active=tab==i;
            var bounds=new Rect2(x,31,74,32);
            if(active||cursor==buttons.Count)Rect(x,31,74,32,new Color(active?Gold:Jade,active?.16f:.07f));
            if(active){Rect(x+5,62,64,2,Gold);Rect(x+34,59,7,3,Gold);}
            T(tabs[i],x+37,52,Fit(tabs[i],13,72),active?Gold:Paper,true);
            buttons.Add((bounds,tabs[i],()=>{if(tab==index&&craftItem==null&&!forging&&material==null)return;Page(index==4?0:index);bagOpen=index==4;}));
        }
        T(Word("旧币 ","Coins ")+a.coin,544,52,12,Gold,true);
    }
    void DrawLedger(){
        if(sheet==5){ComboView();return;}
        if(sheet==3){StatsView();return;}
        if(sheet!=0){Workshop();return;}
        if(bagOpen){Bag();return;}
        Ledger(0);
        PanelStrip(46,77,201,194,Jade);
        T(L(config.Actors[a.hero].Name)+"    Lv."+a.level,146,97,13,Gold,true);
        Orbit(new(146,142),34,new Color(Gold,.35f));
        Orbit(new(146,142),39,new Color(Jade,.2f));
        Stand(a.hero,new(146,142),79,Colors.White);
        void Meter(int y,string title,float n,float max,Color c){
            T(title,59,y,10,c);Bar(83,y-7,86,n/max,c);
            T($"{n:0}/{max:0}",176,y,10,Paper);
        }
        Meter(197,"HP",a.hp,a.max,Red);Meter(215,"MP",a.mp,100,Jade);
        Meter(233,"XP",a.level>=8?100:a.xp,100,Gold);
        string tally=Word("斩 ","Kills ")+a.kills+Word("   闪避 ","   Dodge ")+a.dodges+Word("   受击 ","   Hit ")+a.hitsTaken;
        T(tally,146,258,Fit(tally,10,185),Grey,true);
        void SlotCard(int y,string title,string text,Color color,Action open){
            PanelStrip(258,y,335,38,color);
            if(buttons.Count==cursor)Rect(258,y,335,38,new Color(Jade,.1f));
            T(title,302,y+15,Fit(title,13,261),color);
            T(text,302,y+31,Fit(text,11,274),Paper);
            T("›",580,y+21,14,Gold);
            buttons.Add((new Rect2(258,y,335,38),title,open));
        }
        var w=EquippedWeapon;
        string dmg=Word("普攻 ","Hit ")+$"{w.Damage*WeaponPower*HitPower:0.#}  / {AttackInterval():0.00}s    "+Word("武器技 ","Special ")+$"{w.SpecialDamage*WeaponPower*HitPower:0.#}    "+Word("会心 ","Crit ")+Percent(CritChance);
        SlotCard(77,ArmTitle(a.arm)+"   "+TemperName(a.arm),dmg,Gold,()=>Page(1));
        Inspect(a.arm,new Rect2(258,77,335,38));
        Explain(new Rect2(302,94,282,21),"weapon","speed","crit");
        Glyph(a.weapon,new(280,96),30);
        string[] slots={Word("衣甲","Armor"),Word("足具","Boots"),Word("饰物","Charm")};
        for(int i=0;i<3;i++){
            int slot=i,y=119+42*i;var r=Worn(i);
            string title=slots[i]+"   "+(r==null?Word("空置","Empty"):GearTitle(r));
            string text=r==null?Word("打开行囊查看可用装备","Open bag for gear"):ItemEffect(r.Item)+(r.Seal>0?" · "+SealEffect(r.Seal):"");
            SlotCard(y,title,text,r==null?Grey:Jade,()=>{
                Page(0);bagOpen=true;
                bagIndex=Math.Max(0,a.bag.FindIndex(x=>config.Items[x.Item].Slot==slot));
                if(EquippedRoll(slot)!=null)OpenCraft(EquippedRoll(slot));
            });
            Inspect(r,new Rect2(258,y,335,38));
            if(r!=null)KitIcon(r.Item,new(280,y+19),28);else T("＋",280,y+23,16,Grey,true);
        }
        var links=string.Join(" / ",config.Links.Where(Linked).Select(LinkName));
        string skills=SlotKey(2)+"  "+L(Primary.Data.SkillName)+" · "+Rank(Primary)+"     "+(Secondary==null?"":SlotKey(3)+"  ")+
            (Secondary==null?Word("待选副技","Select art"):L(Secondary.Data.SkillName)+" · "+Rank(Secondary));
        T(skills,260,264,Fit(skills,12,330),Gold);
        string build=string.Join(" · ",Enumerable.Range(0,config.Perks.Length).Where(Has).Select(i=>Perks[i]+(a.perks[i]>1?" ×"+a.perks[i]:"")));
        if(links!="")build="◆ "+links+"   |   "+build;
        T(build==""?Word("尚未获得强化","No upgrades yet"):build,47,289,Column(11,540),Jade);
        var hint=Demo?Word("练功房试配 · 不会改变远征行装","Practice · your run is safe"):Word("点击兵器淬火 · 点击已穿戴装备重铸","Select a weapon to forge or worn gear to rework");
        if(a.gaze>=0)hint=GazeName(a.gaze)+" "+a.gazeRank+"  ·  "+GazeText(a.gaze,a.gazeRank);
        T(hint,47,315,Fit(hint,11,398),a.gaze>=0?Gold:Grey);
        Btn(ButtonKind.Return,Word("返回","Back"),466,296,126,()=>screen=gearReturn);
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
                link=Word("打断破势 · 裂纹转隙蚀 · ","Interrupt · Rift vs fracture · ")+(w.Id switch{
                    "blade"=>Word("三连后立刻剑气 +","After combo +")+Percent(w.Technique),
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
