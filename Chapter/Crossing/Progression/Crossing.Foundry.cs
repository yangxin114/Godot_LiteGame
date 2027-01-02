using Godot;
using System;
using System.Linq;
using System.Collections.Generic;
using Roll=Customization.CrossingCatalog.GearRoll;
using Mod=Customization.CrossingCatalog.Affix;
using V=Godot.Vector2;

public partial class Crossing
{
    bool forging,confirmMelt;
    int temperIndex,modIndex,recipe;
    string selectedEvolution;
    static float TemperWeight(int rank) => rank <= 3 ? rank : 3 + (rank - 3) * .5f;
    Roll craftItem;
    void ResetCraft(){
        catalogOpen=forging=confirmMelt=false;craftItem=null;temperIndex=modIndex=recipe=0;
    }
    float WeaponBonus(Roll r,string stat){
        float value=Trait(r,stat);
        if(r!=null&&r.Forge>0&&!string.IsNullOrEmpty(r.Temper))
            foreach(var p in Rules.TemperPaths)if(p.Id==r.Temper)return value+p.Bonus.GetValueOrDefault(stat)*TemperWeight(r.Forge);
        return value;
    }
    string TemperName(Roll r){
        var p=Rules.TemperPaths.FirstOrDefault(x=>x.Id==r.Temper);
        return p==null?"":Word(p.Name,p.English)+" ×"+r.Forge;
    }
    void OpenForge(){
        forging=true;material=donorChoice=null;feedback="";buttons.Clear();cursor=0;
        selectedEvolution = EvolutionOf(CurrentArm);
        temperIndex=Math.Max(0,Array.FindIndex(Rules.TemperPaths,p=>p.Id==CurrentArm.Temper));
        if (!Proven && Rules.TemperPaths[temperIndex].Id=="fang")
            temperIndex=Math.Max(0,Array.FindIndex(Rules.TemperPaths,p=>p.Id!="fang"));
    }
    void Retune(string id,string evolution=null){
        var r=CurrentArm;
        if(!Proven&&id=="fang")return;
        evolution ??= EvolutionOf(r);
        if (!config.Weapons[r.Weapon].Evolutions.Contains(evolution)) return;
        if(r.Forge<1||(id==r.Temper && evolution==EvolutionOf(r))||!Rules.TemperPaths.Any(p=>p.Id==id))return;
        if(a.coin<Rules.TemperCost){feedback=L("旧币不足");return;}
        a.coin-=Rules.TemperCost;r.Temper=id;r.Evolution=evolution;Changed(Word("改铸完成 · ","Retuned · ")+TemperName(r));
    }
    void ForgeView(){
        var r=CurrentArm;var paths=Rules.TemperPaths;var selected=paths[temperIndex];
        bool locked=!Proven&&selected.Id=="fang";
        bool max=r.Forge>=Rules.ForgeCosts.Length;
        var next=r.Copy();next.Temper=selected.Id;if(!max)next.Forge++;
        bool changing = r.Temper != selected.Id || EvolutionOf(r) != selectedEvolution;
        Inspect(r,new Rect2(50,76,192,60));
        Glyph(r.Weapon,new V(83,112),52);
        T(L(config.QualityOf(r).Name),115,90,Column(11,123),QualityColor(r));
        T(ArmName(r)+" +"+r.Forge,115,107,Column(13,124),Gold);
        var current = r.Forge == 0 ? Word("尚未淬火","Untempered") : TemperName(r)+" · "+EvolutionName(EvolutionOf(r));
        T(current,115,126,Fit(current,11,124),Jade);
        for(int rank=1;rank<=Rules.ForgeCosts.Length;rank++){
            int height=rank%3==0?8:4;
            Rect(51+(rank-1)*21,141-height,18,height,rank<=r.Forge?Gold:rank==next.Forge?Jade:new Color(Grey,.3f));
        }
        int page=temperIndex/3;
        for(int j=0;j<3;j++){
            int i=page*3+j;if(i>=paths.Length)break;
            var path=paths[i];int y=147+j*39;
            Explain(new Rect2(50,y,192,35),path.Bonus.Keys.ToArray());
            PanelStrip(50,y,192,35,i==temperIndex?Gold:Grey);
            if(cursor==buttons.Count)Rect(50,y,192,35,new Color(Jade,.13f));
            T((i==temperIndex?"◆ ":"")+Word(path.Name,path.English),61,y+14,12,i==temperIndex?Gold:Paper);
            var bonus=string.Join("   ",path.Bonus.Select(b=>PathLabel(Rules.ById[b.Key])+" +"+StatValue(Rules.ById[b.Key],b.Value)));
            T(bonus,61,y+29,Fit(bonus,10,174),Jade);
            buttons.Add((new Rect2(50,y,192,35),path.Id,()=>{temperIndex=i;feedback="";}));
        }
        if(paths.Length>3)Btn(ButtonKind.Page,"▶",202,110,42,()=>temperIndex=(page*3+3)%paths.Length);
        PanelStrip(253,77,336,105,Jade);
        T(Word("淬火预览   ","Temper   ")+Word(selected.Name,selected.English)+"   +"+r.Forge+" → +"+next.Forge,267,98,Column(15,307),Gold);
        var w=config.Weapons[r.Weapon];
        string damage=Word("普攻 ","Hit ")+Between(w.Damage*ArmFactor(r)*HitPower,w.Damage*ArmFactor(next)*HitPower)+
            Word("     武器技 ","   Special ")+Between(w.SpecialDamage*ArmFactor(r)*HitPower,w.SpecialDamage*ArmFactor(next)*HitPower);
        T(damage,267,121,Fit(damage,12,311),Paper);
        string Bonuses(Roll x)=>string.Join("  ",Rules.TemperPaths.Where(p=>p.Id==x.Temper).SelectMany(p=>p.Bonus)
            .Select(b=>PathLabel(Rules.ById[b.Key])+" +"+StatValue(Rules.ById[b.Key],b.Value*TemperWeight(x.Forge))));
        string from=Word("现有   ","Now   ")+(Bonuses(r)==""?"—":Bonuses(r)),to=Word("锻后   ","After   ")+Bonuses(next);
        Explain(new Rect2(253,129,336,33),selected.Bonus.Keys.ToArray());
        T(from,267,138,Fit(from,11,307),Grey);T(to,267,154,Fit(to,11,307),Jade);
        string note=Word("每锻威力 +","Power / rank +")+Percent(Rules.ForgeGain)+Word(" · 第4锻起淬火每级收益减半"," · Half temper gains after +3");
        if(!max&&r.Forge>0&&r.Temper!=selected.Id){
            var sameRank=r.Copy();sameRank.Temper=selected.Id;
            note=Word("仅改铸  ","Retune  ")+Bonuses(sameRank);
        }
        T(note,267,173,Fit(note,11,310),Grey);
        for (int i=0; i<w.Evolutions.Length; i++)
        {
            var branch = w.Evolutions[i];
            bool chosen = selectedEvolution == branch;
            Btn(chosen ? ButtonKind.Craft : ButtonKind.Secondary,
                (chosen ? "◆ " : "") + EvolutionName(branch), 255+i*166,185,160,
                ()=>{selectedEvolution=branch;feedback="";});
        }
        var action=Word("进化触发 · ","Trigger · ")+ComboAction(ComboFor(w.Id));
        T(action,257,228,Fit(action,11,322),Gold);
        for(int stage=1; stage<=3; stage++)
        {
            string milestone=stage==1?Word("进化","Evolve"):stage==2?Word("精通","Master"):Word("觉醒","Awaken");
            string effect=$"+{stage*3} {milestone}  "+EvolutionEffect(selectedEvolution,stage);
            T(effect,257,229+stage*15,Fit(effect,11,322),next.Forge>=stage*3?Jade:Grey);
        }
        if(locked)T(Word("裂甲需猎灯、诱闸或击败精英","Hunt, trap or kill an elite"),257,292,11,Gold);
        else if(!max)Btn(ButtonKind.Primary,Word("升锻并淬火 ","Forge ")+ForgeCost(r),255,279,155,()=>ForgeArm(selected.Id,selectedEvolution),a.coin>=ForgeCost(r));
        if(!locked&&r.Forge>0&&changing)Btn(ButtonKind.Craft,Word("仅改铸 ","Retune ")+Rules.TemperCost,416,279,163,()=>Retune(selected.Id,selectedEvolution),a.coin>=Rules.TemperCost);
        else if(max&&!locked)T(Word("已满锻 · 可改选其他路线","Max rank · choose a new path"),267,296,11,Jade);
        Btn(ButtonKind.Return,Word("返回兵器","Weapons"),50,268,192,PageBackForge);
    }
    void PageBackForge(){forging=false;feedback="";buttons.Clear();cursor=0;}
    void PanelStrip(float x,float y,float w,float h,Color c){
        Rect(x,y,w,h,new Color(c,.075f));Rect(x,y,2,h,c);
        Rect(x+3,y+h-1,w-3,1,new Color(c,.16f));
    }
    void OpenCraft(Roll r){
        if(r==null)return;
        ResetCraft();craftItem=r;feedback="";buttons.Clear();cursor=0;
    }
    void CloseCraft(){ResetCraft();buttons.Clear();cursor=0;feedback="";}
    int MeltValue(Roll r)=>Rules.SalvageBase+Rules.SalvageStep*Math.Max(0,QualityRank(r));
    void Melt(){
        var r=craftItem;
        if(r==null||!a.bag.Contains(r)||r.Seal>0)return;
        if(!confirmMelt){confirmMelt=true;feedback=Word("拆解会永久消耗此物，再按一次确认","This destroys the item. Press again to confirm.");return;}
        a.bag.Remove(r);a.coin+=MeltValue(r);CloseCraft();Changed(Word("已拆解 · 旧币 +","Salvaged +")+MeltValue(r));
    }
    Mod[] Recipes(Roll r)=>config.Affixes.Where(m=>(m.Slots==null||m.Slots.Length==0||m.Slots.Contains(config.Items[r.Item].Slot))
        &&(!IsElement(m.Stat)||!r.Affixes.Where((_,i)=>i!=modIndex).Any(id=>config.AffixById.TryGetValue(id,out var other)&&IsElement(other.Stat)))
        &&(Demo||r.Challenge||r.Seal>0||m.Stat is not ("metal_edge" or "wood_edge" or "breach" or "elite" or "execute" or "bleed"))&&!r.Affixes.Contains(m.Id)).ToArray();
    float RollValue(Mod m,float value)=>Math.Clamp(m.Stat=="max_hp"?MathF.Round(value):MathF.Round(value,4),m.Min,m.Max);
    float EtchValue(Mod m)=>RollValue(m,m.Min+(m.Max-m.Min)*Rules.EtchRoll);
    float Polished(Mod m,float current)=>RollValue(m,current+(m.Max-m.Min)*Rules.PolishStep);
    int PolishPrice=>LegacyReady("salvage")?0:Rules.PolishCost;
    void Rework(bool polish){
        var r=craftItem;
        if(r==null||(!a.bag.Contains(r)&&!a.gearRolls.Contains(r)))return;
        var pool=Recipes(r);bool empty=r.Affixes.Length==0;
        if((!polish&&(recipe<0||recipe>=pool.Length))||(polish&&empty))return;
        int cost=polish?PolishPrice:EtchPrice;
        if(a.coin<cost){feedback=L("旧币不足");return;}
        Mod m;float value;
        if(polish){
            if(!config.AffixById.TryGetValue(r.Affixes[modIndex],out m))return;
            value=Polished(m,r.Values[modIndex]);
            if(value<=r.Values[modIndex]){feedback=Word("已达上限","At cap");return;}
        }else{m=pool[recipe];value=EtchValue(m);}
        var updated=r.Copy();
        if(empty){updated.Affixes=new string[1];updated.Values=new float[1];}
        updated.Affixes[modIndex]=m.Id;updated.Values[modIndex]=value;
        int slot=Array.IndexOf(a.gearRolls,r);
        if(slot>=0)Equip(slot,updated);else a.bag[a.bag.IndexOf(r)]=updated;
        if(LegacyReady("salvage",!polish))SpendLegacy();
        int keep=modIndex;
        a.coin-=cost;OpenCraft(updated);modIndex=keep;
        Changed(Word("灯火重塑 · ","Remade · ")+AffixText(m,value));
    }
    void CraftView(){
        var r=craftItem;var pool=Recipes(r);
        if(catalogOpen){RecipeView(pool);return;}
        Inspect(r,new Rect2(49,77,248,53));
        bool empty=r.Affixes.Length==0;
        KitIcon(r.Item,new V(70,106),35);
        string title=GearTitle(r);T(title,94,102,Fit(title,14,204),QualityColor(r));
        T(a.bag.Contains(r)?Word("行囊中","In bag"):Word("已穿戴 · 立即生效","Worn · live change"),94,119,11,Jade);
        T(Word("选一条词缀 · 其余与刻印保留","Select a mod · other mods and seal stay"),51,148,10,Grey);
        for(int i=0;i<Math.Max(1,r.Affixes.Length);i++){
            int ix=i,y=157+i*31;bool active=i==modIndex;
            PanelStrip(51,y,239,28,active?Gold:Grey);
            if(active){Rect(51,y,4,28,Gold);Rect(55,y+27,235,1,new Color(Gold,.6f));}
            if(cursor==buttons.Count)Rect(51,y,239,28,new Color(Jade,.13f));
            string line=empty?Word("空白 · 可刻入首条词缀","Blank · etch first mod"):config.AffixById.TryGetValue(r.Affixes[i],out var m)?AffixText(m,r.Values[i]):"—";
            if(!empty&&config.AffixById.TryGetValue(r.Affixes[i],out var shown))ModRow(shown,r.Values[i],59,y+18,223);
            else T(line,62,y+18,Fit(line,11,216),active?Gold:Paper);
            buttons.Add((new Rect2(51,y,239,28),line,()=>{modIndex=ix;recipe=0;confirmMelt=false;feedback="";}));
        }
        PanelStrip(302,80,286,97,Jade);
        T(Word("磨砺 · 提升现有词缀","Polish · improve mod"),315,100,Column(14,260),Jade);
        if(!empty&&config.AffixById.TryGetValue(r.Affixes[modIndex],out var current)){
            Explain(new Rect2(302,80,286,52),current.Stat);
            float v=r.Values[modIndex],next=Polished(current,v);
            string value=ModLabel(current)+"   Lv."+ModLevel(current,v)+" "+ModNumber(current,v)+" → Lv."+ModLevel(current,next)+" "+ModNumber(current,next);
            T(value,315,122,Fit(value,12,259),Paper);
            if(next>v)Btn(ButtonKind.Craft,Word("磨砺 ","Polish ")+PolishPrice,315,136,122,()=>Rework(true),a.coin>=PolishPrice);
            else T(Word("已达上限","At cap"),315,155,11,Gold);
            string cap=Word("上限 ","Cap ")+"Lv."+ModCap(current)+" "+ModNumber(current,current.Max);
            T(cap,443,154,Fit(cap,10,134),Grey);
        }else T(Word("请先刻入词缀","Etch a mod first"),315,130,11,Paper);
        if(pool.Length>0){
            PanelStrip(302,183,286,90,Gold);
            T(Word("换纹 · 定向替换","Etch · choose replacement"),315,203,Column(14,260),Gold);
            var note=Word($"可选 {pool.Length} 条 · 仅确认后扣除 {EtchPrice} 旧币",$"{pool.Length} choices · {EtchPrice} coins on confirm");
            T(note,315,224,Fit(note,11,256),Paper);
            Btn(ButtonKind.Craft,Word("选择新词缀","Browse mods"),315,236,259,()=>ShowRecipes(true));
        }
        if(a.bag.Contains(r)&&r.Seal==0)Btn(confirmMelt?ButtonKind.ConfirmRisk:ButtonKind.Risk,(confirmMelt?Word("确认拆解 +","Destroy +"):Word("拆解 +","Salvage +"))+MeltValue(r),51,259,144,Melt);
        else T(Word("穿戴中或带印，禁止拆解","Worn or sealed · protected"),51,274,10,Grey);
        Btn(ButtonKind.Return,Word("返回行囊","Bag"),464,294,122,CloseCraft);
        CraftFooter();
    }
    void CraftFooter(){
        var msg=feedback!=""?feedback:Word("花费本趟旧币 · 改动永久保留 · 品质不变","Run coins · Changes kept · Same tier");
        T(msg,51,311,Fit(msg,11,404),confirmMelt?Red:Jade);
    }
}
