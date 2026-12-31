using Godot;
using System;
using System.Linq;
using System.Collections.Generic;
using Cast=Customization.CrossingCatalog.Cast;
using V=Godot.Vector2;
public partial class Crossing
{
    int Points=>Demo?99:Math.Max(0,a.level-1-a.spent);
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
        "area"=>Word("近身横扫 · 命中回灵","Sweep · hits restore mana"),
        _=>Word("火球命中爆炸 · 可联动引火符或回收线圈","Fire blast · Kindle or Recall")
    };
    void Study(Cast c,int perk){
        bool known=c==Primary||a.ranks.ContainsKey(c.Id)||Has(perk);
        if(known&&c!=Primary&&!Has(perk)){SetSecondary(perk);return;}
        if(Points==0||known&&Rank(c)>=Rules.SkillMax){feedback=Points==0?Word("升级角色可获得技能点","Level up to earn a point"):Word("等级已满","Max rank");return;}
        if(!Demo)a.spent++;
        a.ranks[c.Id]=known?Rank(c)+1:1;
        if(!known)SetSecondary(perk);
        else Changed(L(c.Data.SkillName)+"  Lv."+Rank(c));
    }
    void SetSecondary(int perk){
        if(Active>=0){
            a.ranks.TryAdd(Secondary.Id,1);
            a.perks[Active]=0;
        }
        a.perks[perk]=1;a.wind=Has(0)&&Has(6)&&(a.done[2]||Demo);
        a.haste=0;queued=Intent.None;
        Changed(Word("自动副技 · ","Auto · ")+Perks[perk]);
    }
    void Academy(){
        int[] list=new[]{-1}.Concat(config.Perks.Where(p=>!string.IsNullOrEmpty(p.Skill)).Select(p=>p.Index)).ToArray();
        Cast Get(int i)=>i<0?Primary:config.Skills[config.Perks[i].Skill];
        int start=skillIndex/8*8;
        if(list.Length>8)Btn(ButtonKind.Page,$"{start/8+1}/{(list.Length+7)/8} ▶",51,286,84,()=>skillIndex=start+8<list.Length?start+8:0);
        for(int i=start;i<Math.Min(list.Length,start+8);i++){
            int j=i,id=list[i],y=73+(i-start)*26;
            var c=Get(id);
            bool on=id<0||Has(id);
            string name=L(c.Data.SkillName);
            if(skillIndex==i||cursor==buttons.Count)Rect(51,y,193,25,new Color(Jade,.15f));
            Icon(c.Icon,new V(65,y+12),22);
            T(name,82,y+17,Fit(name,11,91),on?Jade:Paper);
            if(PendingArt(c))T("◆",231,y+17,10,Gold);
            string tag=on?SlotKey(id<0?2:3)+"  ": "";
            T(on||a.ranks.ContainsKey(c.Id)?tag+"Lv."+Rank(c):Word("未学","New"),179,y+17,10,Gold);
            buttons.Add((new Rect2(51,y,193,25),name,()=>{skillIndex=j;feedback="";}));
        }
        int perk=list[skillIndex];var cast=Get(perk);
        bool equipped=perk<0||Has(perk);
        bool learned=equipped||a.ranks.ContainsKey(cast.Id);
        string nameplate=L(cast.Data.SkillName)+(learned?"   Lv."+Rank(cast)+" / "+Rules.SkillMax:Word("   未学","   New"));
        T(nameplate,258,90,Fit(nameplate,14,182),Gold);
        string action=!learned?Word("学习并装备 · 1 点","Learn · 1 SP"):!equipped?Word("切换自动副技","Equip auto"):Word("升级 · 1 点","Rank up · 1 SP");
        if(!equipped||Rank(cast)<Rules.SkillMax)Btn(ButtonKind.Primary,action,441,71,144,()=>Study(cast,perk),Points>0||learned&&!equipped);
        string hint=CastHint(cast)+(cast.Form=="projectile"?" ×"+Shots(cast):"");
        T(hint,258,112,Fit(hint,11,325),Jade);
        string value=cast.Form switch{
            "heal"=>Word("治疗 ","Heal ")+$"{HealValue(cast):0.#}",
            "speed"=>Word("移速 ","Speed ")+$"+{HasteValue(cast):0%}  {StepTime(cast)}s",
            _=>Word("单次 ","Hit ")+$"{SkillBase(cast)*HitPower:0.#}  R {SkillArea(cast):0.#}"
        };
        value+=$"    MP {SkillCost(cast):0.#}    CD {SkillCooldown(cast):0.##}s";
        Explain(new Rect2(258,118,329,33),cast.Form=="heal"?"heal":cast.Form=="speed"?"move":"skill_power","mana_cost","cooldown");
        T(value,258,131,Fit(value,11,325),Paper);
        string next=Rank(cast)>=Rules.SkillMax?Word("已满级","Max rank"):Word("每级 +","Rank +")+(cast.Form=="speed"?Percent(Rules.RankHaste):Percent(Rules.RankPower))+"  ·  CD −"+Percent(Rules.RankCooldown);
        T(next,258,148,Fit(next,10,325),Grey);
        ArtRow(cast,false,168,learned);ArtRow(cast,true,216,learned);
        string note=Word("两行各选一项 · 切换保留等级、分支和冷却","One per row · swaps keep ranks, paths and cooldown");
        if(perk>=0)note=AutoHint(cast);
        if(!equipped&&Active>=0){
            note=Word("自动施放 · 替换 ","Auto · replaces ")+Perks[Active];
            var lost=config.Links.FirstOrDefault(r=>Linked(r)&&(r.First==Active||r.Second==Active));
            if(lost!=null)note+=Word(" · 暂停联动 "," · lose ")+LinkName(lost);
        }
        T(note,258,268,Fit(note,10,326),Gold);
    }
    void Glyph(int id,V p,float size){
        id=config.Weapons[id].Glyph;
        if(id<2){Icon(config.Weapons[id].Icon,p,size);return;}
        float s=size/28;
        void Line(float x,float y,float u,float v,Color c,float w=2)=>DrawLine(p+new V(x,y)*s,p+new V(u,v)*s,c,w*s);
        Line(-9,10,9,-9,Gold,3);
        if(id==2){Line(3,-8,11,-11,Paper,4);Line(4,-5,1,3,Red);}
        if(id==3){Line(-2,0,8,-10,Paper,5);Line(2,3,11,-6,Jade,3);}
        if(id==4)Line(-2,-11,11,2,Jade,8);
        if(id==5){Line(-9,-10,10,9,Jade,3);Line(-9,-10,-5,5,Paper,1);Line(-5,5,10,9,Paper,1);}
    }
}
