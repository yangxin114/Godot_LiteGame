using Godot;
using System;
using System.Linq;
using System.Collections.Generic;
using Cast=Customization.CrossingCatalog.Cast;
using V=Godot.Vector2;
public partial class Crossing
{
    int Points=>Demo?99:Math.Max(0,Math.Min(Rules.StudyCap,a.level-1)-a.spent);
    int Rank(Cast c)=>a.ranks.GetValueOrDefault(c.Id,1);
    float Growth(Cast c)=>1+Rules.RankPower*(Rank(c)-1);
    float HealValue(Cast c)=>c.Data.Effects[0].BaseValue*(School(c)==1?1+Rules.ShapePower:1)*(1+Stat("heal"))*Growth(c);
    float HasteValue(Cast c)=>c.Data.Effects[0].BaseValue+Rules.RankHaste*(Rank(c)-1);
    string CastHint(Cast c)=>c.Form switch{
        "arc"=>Word("瞬发雷击 · 目标上限 ","Instant thunder · targets ")+ArcCount(c),
        "frost"=>Word("近身冰环 · 移速减半 ","Frost nova · slow 50% ")+(c.Duration+ShapeTime(c))+"s",
        "rain"=>Word("轰击 ","Waves ")+Waves(c)+Word(" 轮 · 最远 "," · range ")+c.Range,
        "speed"=>Word("提高移动速度","Increase movement speed"),
        "heal"=>Word("恢复自身生命","Heal yourself"),
        "area"=>Word("近身横扫 · 手动直击可回灵","Sweep · manual hits restore MP"),
        _=>Word("同次施法重叠爆炸伤害 ","Overlapping bursts deal ")+Percent(Rules.RepeatBlast)
    };
    void Study(Cast c,int perk){
        bool known=c==Innate||a.ranks.ContainsKey(c.Id)||Has(perk);
        if(known&&c!=Innate&&!Has(perk)){SetSecondary(perk);return;}
        if(!known&&a.level<3&&!Demo){feedback=Word("三级免费试学","Free at level 3");return;}
        if(!known){a.ranks[c.Id]=1;SetSecondary(perk);return;}
        if(Points==0||Rank(c)>=Rules.SkillMax){feedback=Points==0?Word("升级角色可获得技能点","Level up to earn a point"):Word("等级已满","Max rank");return;}
        if(!Demo)a.spent++;
        a.ranks[c.Id]=Rank(c)+1;
        Changed(L(c.Data.SkillName)+"  Lv."+Rank(c));
    }
    void RefundArt(Cast retired){
        if(!Demo)a.spent=Math.Max(0,a.spent-Rank(retired)+1);
        a.ranks[retired.Id]=1;
    }
    void RestoreFireball(){
        if(Swapped)SwapArts(false);
        if(Innate==Natural)return;
        RefundArt(Innate);a.mainArt="";skillIndex=0;queued=Intent.None;
        Changed(Word("火球已归位 · 原主术退点","Fireball restored · main refunded"));
    }
    void SetSecondary(int perk){
        if(config.Perks[perk].Skill==Primary.Id)return;
        if(Active>=0){
            RefundArt(Secondary);
            if(Swapped){a.mainArt=Primary.Id;a.swapArts=false;}
            a.perks[Active]=0;
        }
        a.perks[perk]=1;a.wind=Has(0)&&Has(6)&&(a.done[Site("shrine")]||Demo);
        a.haste=0;queued=Intent.None;
        Changed(Word("自动副技 · ","Auto · ")+Perks[perk]);
    }
    void Academy(){
        LedgerPanel(39,71,208,200,Gold);
        LedgerPanel(251,70,348,224,Jade);
        int[] list=new[]{-1}.Concat(config.Perks.Where(p=>!string.IsNullOrEmpty(p.Skill)&&p.Skill!=Innate.Id).Select(p=>p.Index)).ToArray();
        Cast Get(int i)=>i<0?Innate:config.Skills[config.Perks[i].Skill];
        skillIndex=Math.Clamp(skillIndex,0,list.Length-1);
        int start=skillIndex/8*8;
        if(list.Length>8)Btn(ButtonKind.Page,$"{start/8+1}/{(list.Length+7)/8} ▶",51,298,84,()=>skillIndex=start+8<list.Length?start+8:0);
        for(int i=start;i<Math.Min(list.Length,start+8);i++){
            int j=i,id=list[i],y=73+(i-start)*26;
            var c=Get(id);
            bool on=id<0||Has(id);
            string name=L(c.Data.SkillName);
            if(skillIndex==i||cursor==buttons.Count)Rect(51,y,193,25,new Color(Jade,.15f));
            if(skillIndex==i)Rect(46,y,3,24,Gold);
            Icon(c.Icon,new V(65,y+12),22);
            T(name,82,y+17,Fit(name,12,91),on?Jade:Paper);
            if(PendingArt(c))T("◆",231,y+17,10,Gold);
            string tag=on?SlotKey(c==Primary?2:3)+"  ": "";
            T(on||a.ranks.ContainsKey(c.Id)?tag+"Lv."+Rank(c):Word("未学","New"),179,y+17,10,Gold);
            buttons.Add((new Rect2(51,y,193,25),name,()=>{skillIndex=j;feedback="";}));
        }
        int perk=list[skillIndex];var cast=Get(perk);
        bool equipped=perk<0||Has(perk);
        bool learned=equipped||a.ranks.ContainsKey(cast.Id);
        string nameplate=L(cast.Data.SkillName)+(learned?"   Lv."+Rank(cast)+" / "+Rules.SkillMax:Word("   未学","   New"));
        T(nameplate,258,89,Fit(nameplate,15,177),Gold);
        int step=170/Rules.SkillMax;
        for(int level=1;level<=Rules.SkillMax;level++){
            bool node=level==Rules.BranchRank||level==Rules.AwakenRank;
            Rect(258+(level-1)*step,96,step-2,node?5:3,learned&&level<=Rank(cast)?(node?Gold:Jade):new Color(Grey,.3f));
        }
        string action=!learned&&(a.level>=3||Demo)?Word("免费试学","Try free"):!learned?Word("三级开放","Lv3 required"):!equipped?Word("切换自动副技","Equip auto"):Word("升级 · 1 点","Rank up · 1 SP");
        if(!equipped||Rank(cast)<Rules.SkillMax)Btn(ButtonKind.Primary,action,441,71,144,()=>Study(cast,perk),equipped?Points>0:learned||a.level>=3||Demo);
        string hint=CastHint(cast)+(cast.Form=="projectile"?" ×"+Shots(cast):"");
        var matches=Rules.Combos.Where(c=>c.First==cast.Id||c.Second==cast.Id).Select(c=>Word(c.Name,c.English)).ToArray();
        if(matches.Length>0)hint+=Word(" · 合招 "," · Combo ")+string.Join("/",matches);
        T(hint,258,112,Fit(hint,12,325),Jade);
        string[] related=cast.Form switch{
            "heal"=>new[]{"heal","barrier"},
            "speed"=>new[]{"move","dash_cd"},
            "frost"=>new[]{"water_edge","metal_edge","area"},
            "projectile"=>new[]{"fire_edge","area","crit"},
            _=>new[]{"area","crit","siphon","wood_edge"}
        };
        Explain(new Rect2(258,97,329,20),related);
        string value=cast.Form switch{
            "heal"=>Word("治疗 ","Heal ")+$"{HealValue(cast):0.#}",
            "speed"=>Word("移速 ","Speed ")+$"+{HasteValue(cast):0%}  {StepTime(cast)}s",
            _=>SpellTitle(cast)+$" {SpellShown(cast):0.#}"
        };
        string cost=Word("灵力 ","MP ")+$"{SkillCost(cast):0.#}";
        string reuse=Word("冷却 ","CD ")+$"{SkillCooldown(cast):0.##}s";
        Explain(new Rect2(258,118,329,33),cast.Form=="heal"?"heal":cast.Form=="speed"?"move":"skill_power","mana_cost","cooldown");
        if(SpellType(cast)!=Element.Plain)Explain(new Rect2(258,118,329,33),TypeKey(SpellType(cast))+"_power","skill_power","mana_cost","cooldown");
        Rect(255,117,334,18,new Color(Jade,.08f));
        T(value,258,131,Fit(value,13,111),cast.Form is "heal" or "speed"?Jade:TypeInk(SpellType(cast)));
        if(cast.Form is not ("heal" or "speed"))T(Word("范围 ","Radius ")+$"{SkillArea(cast):0.#}",373,131,Column(11,66),Paper);
        T(cost,444,131,Column(11,61),Jade);
        T(reuse,510,131,Column(11,76),Gold);
        string next=Rank(cast)>=Rules.SkillMax?Word("已满级","Max rank"):Word("每级 +","Rank +")+(cast.Form=="speed"?Percent(Rules.RankHaste):Percent(Rules.RankPower))+Word("  ·  冷却 −","  ·  CD −")+Percent(Rules.RankCooldown);
        T(next,258,148,Fit(next,11,325),Grey);
        ArtRow(cast,false,168,learned);ArtRow(cast,true,216,learned);
        string note=Word("共享研习点 · 换副技返还升级点，保留冷却","Swap refunds upgrades, keeps cooldown");
        if(cast==Secondary)note=AutoHint(cast);
        if(!equipped&&Swapped){note=Word("保留当前主术 · 替换自动技并退点","Keeps main, refunds auto skill");}
        else if(!equipped&&Active>=0){
            note=Word("返还升级点 · 替换 ","Auto · replaces ")+Perks[Active];
            var lost=config.Links.FirstOrDefault(r=>Linked(r)&&(r.First==Active||r.Second==Active));
            if(lost!=null)note+=Word(" · 暂停联动 "," · lose ")+LinkName(lost);
        }
        if(PoisonArt(cast)){
            string poison=cast.Id=="WhirlSlash"?Word($"毒刃附加 {Percent(Rules.BladePoison)} 毒伤",$"Venom +{Percent(Rules.BladePoison)}")+" · "+PoisonSummary():
                Word($"毒爆消耗余毒 · 本体 {Percent(Rules.PoisonMain)} · 邻近 {Rules.BlastTargets} 敌各 {Percent(Rules.PoisonSplash)}",$"Burst · {Percent(Rules.PoisonMain)} + {Rules.BlastTargets} nearby × {Percent(Rules.PoisonSplash)}");
            T(poison,258,255,Fit(poison,10,326),TypeInk(Element.Poison));
        }
        T(note,258,268,Fit(note,11,326),Gold);
        void Option(int x,int w,string label,Action click){
            var rect=new Godot.Rect2(x,272,w,20);
            Rect(x,272,w,20,new Godot.Color(Jade,cursor==buttons.Count?.32f:.13f));
            T(label,x+w/2,286,Fit(label,10,w-4),Jade,true);
            buttons.Add((rect,label,click));
        }
        if(Innate!=Natural)Option(149,97,Word("恢复火球","Fireball"),RestoreFireball);
        if(equipped&&Rank(cast)>1&&!Demo&&a.spent>0)
            Option(52,94,Word("退回一级 · 返还 1 点","Refund 1 SP"),()=>{
                if(Rank(cast)<=1||a.spent<=0)return;
                a.ranks[cast.Id]=Rank(cast)-1;a.spent--;
                Changed(Word("已退还研习点 · 保留术式选择","Refunded · school remembered"));
            });
        if(Proven)Option(258,105,a.specialty switch{
            1=>Word("聚势 · 集中","Focused"),2=>Word("破甲凝霜","Frost break"),
            3=>Word("三击踏焰","Bloom burst"),_=>Word("扩散 · 多敌","Wide")
        },()=>{
            a.specialty=(a.specialty+1)%4;
            Changed(a.specialty switch{
                1=>Word("联动收束，伤害增强","Concentrated damage"),
                2=>Word($"打断后{Rules.MarkSeconds}s内手动霜环消耗裂纹，破势延长{Rules.ReactionWindow}s",$"Manual Frost within {Rules.MarkSeconds}s of interrupt adds {Rules.ReactionWindow}s stagger"),
                3=>Word($"同敌三击改为标记，{Rules.MarkSeconds}s内踏焰追加{Percent(Rules.BloomGain)}伤害",$"3 hits mark for {Rules.MarkSeconds}s. Firestep deals +{Percent(Rules.BloomGain)}"),
                _=>Word("扩大范围，追加跳跃","Area and jumps")
            });
        });
        if(Learned?.Form is "rain" or "frost")Option(367,103,Word("主副互换","Swap slots"),SwapArts);
        if(Secondary!=null)Option(474,108,a.autoMode switch{1=>Word("积极施放","Aggressive"),2=>Word("暂停副技","Paused"),_=>Word("预留灵力","Reserve")},()=>{a.autoMode=(a.autoMode+1)%3;Changed(a.autoMode==2?Word("已暂停自动施法","Auto paused"):AutoHint(Secondary));});
    }
    void Glyph(int id,V p,float size){
        id=config.Weapons[id].Glyph;
        if(id<2){Icon(config.Weapons[id].Icon,p,size);return;}
        float s=size/28;
        void Line(float x,float y,float u,float v,Color c,float w=2)=>DrawLine(p+new V(x,y)*s,p+new V(u,v)*s,c,w*s);
        if(id==6){
            DrawArc(p,10*s,0,Mathf.Tau,24,Gold,3*s);
            DrawArc(p,6*s,0,Mathf.Pi,12,Jade,2*s);
            return;
        }
        if(id==7){
            Line(-5,4,8,-9,Gold,8);
            Line(-8,11,-6,3,Paper,5);
            Line(4,-12,11,-5,Jade,3);
            return;
        }
        Line(-9,10,9,-9,Gold,3);
        if(id==2){Line(3,-8,11,-11,Paper,4);Line(4,-5,1,3,Red);}
        if(id==3){Line(-2,0,8,-10,Paper,5);Line(2,3,11,-6,Jade,3);}
        if(id==4)Line(-2,-11,11,2,Jade,8);
        if(id==5){Line(-9,-10,10,9,Jade,3);Line(-9,-10,-5,5,Paper,1);Line(-5,5,10,9,Paper,1);}
    }
}
