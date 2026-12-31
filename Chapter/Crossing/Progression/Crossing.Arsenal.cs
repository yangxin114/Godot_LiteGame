using System;
using System.Linq;
using Godot;
using Roll=Customization.CrossingCatalog.GearRoll;
using V=Godot.Vector2;

public partial class Crossing
{
    int sheet,armIndex,skillIndex;
    Roll material;
    string feedback="";
    bool Demo=>training||screen=="gear"&&gearReturn=="train";
    Roll NewArm(int type,int quality,int trait)=>new(){
        Weapon=type,Item=-1,Quality=config.Qualities[Math.Clamp(quality,0,config.Qualities.Length-1)].Id,Trait=trait
    };
    void EnsureArm(){
        if(a.arm==null||a.arm.Weapon!=a.weapon)a.arm=NewArm(a.weapon,0,0);
    }
    string ArmName(Roll r)=>L(config.Weapons[r.Weapon].Name).Split('/')[0].Trim();
    string ArmTitle(Roll r)=>L(config.QualityOf(r).Name)+" · "+ArmName(r)+" +"+r.Forge;
    float ArmFactor(Roll r)=>(1+Rules.QualityGain*QualityRank(r)+Rules.ForgeGain*r.Forge)*(1+WithArm("weapon",r)+PowerOf(5)*a.perks[5]);
    float WeaponPower=>a.arm?.Weapon==a.weapon?ArmFactor(a.arm):1;
    float Trait(Roll r,string key){
        if(r==null||r.Trait<=0||r.Trait>Rules.Traits.Length)return 0;
        var t=Rules.Traits[r.Trait-1];
        return t.Stat==key?(Rules.TraitBase+Rules.TraitStep*QualityRank(r))*t.Scale:0;
    }
    float WithArm(string key,Roll r)=>Stat(key,false,r);
    string TraitText(Roll r){
        if(r.Trait<=0||r.Trait>Rules.Traits.Length)return "";
        var d=Rules.ById[Rules.Traits[r.Trait-1].Stat];
        return StatLabel(d)+" +"+StatValue(d,Trait(r,d.Id));
    }
    bool Ranged=>EquippedWeapon.Mode=="gun";
    float Reach=>EquippedWeapon.Reach+(a.wide?15:0);
    string Style(int id){
        var w=config.Weapons[id];
        string count=w.Shots>1||w.SpecialShots>1?$" ×{w.Shots}/×{w.SpecialShots}":"";
        return Word(w.Description,w.English)+count;
    }
    void ArmDrop(V at,int seed){
        uint u=(uint)seed;
        int type=(int)((u/7)%config.Weapons.Length);
        int tier=Math.Min(config.Qualities.Length-1,1+(int)(u%3==0?1:0)+(Depth>=2?1:0));
        ScatterGear(at,seed,NewArm(type,tier,1+(int)(u/137%(uint)Rules.Traits.Length)));
    }
    void Page(int n){
        if(n==5)comboIndex=a.weapon;
        ResetCraft();draft.Clear();statPage=pathPage=0;sheet=n;armIndex=skillIndex=cursor=0;material=donorChoice=null;feedback="";
        bagOpen=false;buttons.Clear();
    }
    void Changed(string msg){
        feedback=msg;buttons.Clear();Cue(1,1.2f,-3);
        if(!Demo)Save();
    }
    Roll CurrentArm=>armIndex==0?a.arm:a.arsenal[armIndex-1];
    void EquipArm(){
        if(armIndex==0||material!=null)return;
        var next=CurrentArm;a.arsenal[armIndex-1]=a.arm;a.arm=next;a.weapon=next.Weapon;
        ClearCombo();ResetTalent();a.beat=0;armIndex=0;material=null;
        Changed(Word("已装备 ","Equipped ")+ArmTitle(next));
    }
    int ForgeCost(Roll r)=>Rules.ForgeCosts[Math.Min(r.Forge,Rules.ForgeCosts.Length-1)];
    void ForgeArm(string temper=null){
        var r=CurrentArm;int cost=ForgeCost(r);
        if(r.Forge>=Rules.ForgeCosts.Length||a.coin<cost){feedback=r.Forge>=Rules.ForgeCosts.Length?Word("已满锻","Max forge"):L("旧币不足");return;}
        if(temper=="fang"&&!Proven)return;
        if(temper!=null){if(!Rules.TemperPaths.Any(p=>p.Id==temper))return;r.Temper=temper;}
        a.coin-=cost;r.Forge++;material=null;
        Changed(Word("锻造成功 · ","Forged · ")+ArmTitle(r));
    }
    Roll Fusion(Roll left,Roll right){
        // Base keeps its type, donor supplies the trait. Higher forge level is retained.
        var r=NewArm(left.Weapon,Math.Min(config.Qualities.Length-1,Math.Max(QualityRank(left),QualityRank(right))+(QualityRank(left)==QualityRank(right)?1:0)),
            keepTrait||right.Trait==0?left.Trait:right.Trait);
        r.Forge=Math.Max(left.Forge,right.Forge);r.Temper=string.IsNullOrEmpty(left.Temper)?right.Temper:left.Temper;
        return r;
    }
    bool keepTrait;
    void SuggestDonor(){
        donorChoice=a.arsenal.Where(r=>r!=material).OrderByDescending(r=>ChangesArm(Fusion(material,r)))
            .ThenByDescending(r=>QualityRank(r)==QualityRank(material)).ThenByDescending(r=>ArmFactor(Fusion(material,r)))
            .ThenBy(r=>r.Forge).First();
        SwitchSlot(false);
    }
    Roll donorChoice;
    bool pickingBase;
    int fusionPage;
    void BeginFusion(){
        if(a.arsenal.Count<2){feedback=Word("需要两把备用兵器 · 已穿戴兵器受保护","Two spare weapons needed · worn weapon protected");return;}
        material=armIndex>0?CurrentArm:a.arsenal[0];
        keepTrait=false;SuggestDonor();
    }
    void SwitchSlot(bool primary){
        pickingBase=primary;
        fusionPage=Math.Max(0,a.arsenal.IndexOf(primary?material:donorChoice))/5;
        feedback="";cursor=6;buttons.Clear();
    }
    void SwapMaterials(){
        (material,donorChoice)=(donorChoice,material);
        SwitchSlot(pickingBase);
    }
    void ChooseMaterial(Roll r){
        if(!a.arsenal.Contains(r))return;
        if(r==(pickingBase?donorChoice:material)){SwapMaterials();return;}
        if(pickingBase){material=r;SwitchSlot(false);}
        else donorChoice=r;
        feedback="";
    }
    void LeaveFusion(){
        armIndex=Math.Max(0,a.arsenal.IndexOf(material)+1);
        keepTrait=false;donorChoice=material=null;buttons.Clear();feedback="";cursor=0;
    }
    bool ChangesArm(Roll r)=>r.Quality!=material.Quality||r.Forge!=material.Forge||r.Trait!=material.Trait||r.Temper!=material.Temper;
    void Combine(){
        if(material==null||donorChoice==null||material==donorChoice||
           !a.arsenal.Contains(material)||!a.arsenal.Contains(donorChoice))return;
        var result=Fusion(material,donorChoice);
        if(!ChangesArm(result)){feedback=Word("成品与主材相同，已取消消耗","Unchanged result · nothing spent");return;}
        if(a.coin<FusionPrice){feedback=L("旧币不足");return;}
        a.arsenal.Remove(material);a.arsenal.Remove(donorChoice);a.arsenal.Insert(0,result);
        a.fusions++;keepTrait=false;CheckMilestones();a.coin-=FusionPrice;if(LegacyReady("scout",true))SpendLegacy();armIndex=1;material=donorChoice=null;cursor=0;
        Changed(Word("合成成功 · ","Fused · ")+ArmTitle(result));
    }
    void FusionView(){
        T(pickingBase?Word("选择主材","Pick base"):Word("选择副材","Pick donor"),49,87,12,Gold);
        int pages=(a.arsenal.Count+4)/5;
        T($"{fusionPage+1}/{pages}",231,87,10,Grey,true);
        for(int j=0;j<5;j++){
            int i=fusionPage*5+j;if(i>=a.arsenal.Count)break;
            var r=a.arsenal[i];int y=94+j*31;
            bool first=r==material,second=r==donorChoice;
            Color color=first?Gold:second?Jade:Grey;
            PanelStrip(48,y,197,28,color);
            if(cursor==buttons.Count)Rect(48,y,197,28,new Color(Jade,.17f));
            Inspect(r,new Rect2(48,y,197,28));
            Glyph(r.Weapon,new(65,y+14),22);
            string label=ArmTitle(r);
            T(label,82,y+18,Fit(label,11,131),first||second?color:Paper);
            if(first||second)T(first?Word("主","A"):Word("副","B"),227,y+18,11,color,true);
            buttons.Add((new Rect2(48,y,197,28),label,()=>ChooseMaterial(r)));
        }
        if(pages>1){
            Btn(ButtonKind.Page,"◀",49,250,65,()=>fusionPage=(fusionPage+pages-1)%pages);
            Btn(ButtonKind.Page,"▶",177,250,65,()=>fusionPage=(fusionPage+1)%pages);
        }
        void InputSlot(Roll r,int x,bool primary){
            Inspect(r,new Rect2(x,76,142,75));
            var tone=primary?Gold:Jade;
            PanelStrip(x,76,142,75,tone);
            if(pickingBase==primary||cursor==buttons.Count)Rect(x,76,142,75,new Color(tone,.12f));
            string tag=primary?Word("主材 · 留兵型","A · type"):Word("副材 · 供锻级","B · forge");
            T(tag,x+9,92,11,tone);
            string title=ArmTitle(r);T(title,x+9,110,Fit(title,12,127),Paper);
            string trait=TraitText(r),path=TemperName(r);
            T(trait==""?Word("无词缀","No trait"):trait,x+9,127,Fit(trait,10,126),Jade);
            T(path==""?Word("未淬火","No path"):path,x+9,142,Column(11,126),Grey);
            buttons.Add((new Rect2(x,76,142,75),tag,()=>SwitchSlot(primary)));
        }
        InputSlot(material,256,true);InputSlot(donorChoice,449,false);
        Btn(ButtonKind.Quiet,Word("互换","Swap"),399,99,49,SwapMaterials);
        var result=Fusion(material,donorChoice);
        ExplainArm(new Rect2(256,158,335,85),result);
        PanelStrip(256,158,335,85,Gold);
        Glyph(result.Weapon,new V(281,181),35);
        string title=Word("成品   ","Result   ")+ArmTitle(result);
        T(title,307,179,Fit(title,15,275),Gold);
        var w=config.Weapons[result.Weapon];
        float f=ArmFactor(result)*HitPower,b=ArmFactor(material)*HitPower;
        string dmg=Word("普攻 ","Hit ")+Between(w.Damage*b,w.Damage*f)+Word("   武器技 ","   Special ")+Between(w.SpecialDamage*b,w.SpecialDamage*f);
        T(dmg,307,197,Fit(dmg,11,274),Paper);
        string mods=(TraitText(result)==""?Word("无词缀","No trait"):TraitText(result))+"    "+TemperName(result);
        T(mods,268,218,Fit(mods,11,309),Jade);
        string delta=string.Join("   ",Rules.Stats.Select(d=>(stat:d,v:WithArm(d.Id,result)-WithArm(d.Id,material)))
            .Where(p=>Math.Abs(p.v)>.00001f).Select(p=>PathLabel(p.stat)+(p.v>0?" +":" −")+StatValue(p.stat,Math.Abs(p.v))));
        if(delta!="")delta=Word("较主材  ","vs base  ")+delta;
        else delta=Word("取较高锻级 · 同阶升品，异阶取高","Best forge · equal tiers rise, else higher");
        T(delta,268,235,Fit(delta,10,310),delta.Contains('−')?new Color("ffb18a"):Grey);
        bool changed=ChangesArm(result);
        string warn=!changed?Word("成品无变化 · 请换料","No change · swap inputs"):a.coin<FusionPrice?L("旧币不足"):Word("将消耗主材和副材","Both inputs consumed");
        T(warn,258,267,Fit(warn,10,164),Red);
        Btn(ButtonKind.Risk,Word("确认合成 ","Fuse ")+FusionPrice,425,249,166,Combine,changed&&a.coin>=FusionPrice);

        Btn(ButtonKind.Secondary,Word("推荐副材","Suggest"),49,294,108,SuggestDonor);
        Btn(ButtonKind.Secondary,keepTrait?Word("词缀 · 主材","Trait · base"):Word("词缀 · 副材","Trait · donor"),162,294,121,()=>keepTrait=!keepTrait);
        T(Word("同阶升品 · 异阶取高","Equal +1 · else best"),292,312,11,Jade);
        T(feedback!=""?feedback:Word("保留主材兵型与已有淬火 · 继承较高锻级 · 珍奇封顶 · 穿戴中受保护","Keep base type and temper · higher forge · Rare cap · worn protected"),49,335,Column(11,540),Grey);
        Btn(ButtonKind.Return,Word("取消合成","Cancel"),448,294,143,LeaveFusion);
    }
    void ArmStats(Roll r,int y,string label){
        Inspect(r,new Rect2(255,y-16,333,56));
        var w=config.Weapons[r.Weapon];float f=ArmFactor(r)*HitPower;
        string line=label+ArmTitle(r)+"   "+Style(r.Weapon);
        T(line,259,y,Fit(line,14,322),Gold);
        string stats=Word("普攻 ","Hit ")+$"{w.Damage*f:0.#}   {w.Interval/(1+WithArm("speed",r)):0.00}s     "+Word("武器技 ","Special ")+$"{w.SpecialDamage*f:0.#}   {w.SpecialCooldown}s";
        T(stats,259,y+19,Fit(stats,12,319),Paper);
        T(Word("武器倍率 ","Weapon ")+$"×{ArmFactor(r):0.##}     "+TraitText(r)+"   "+TemperName(r),259,y+36,Column(11,319),Jade);
    }
    void Arsenal(){
        int page=armIndex/5;
        for(int j=0;j<5;j++){
            int i=page*5+j;if(i>a.arsenal.Count)break;
            Roll r=i==0?a.arm:a.arsenal[i-1];
            int y=80+j*34;
            if(i==armIndex||buttons.Count==cursor)Rect(51,y,190,31,new Color(Gold,.16f));
            Inspect(r,new Rect2(51,y,190,31));
            Glyph(r.Weapon,new V(68,y+15),25);
            string label=(r==material?"◆ ":i==0?Word("佩戴 ","On "):"")+ArmTitle(r);
            T(label,85,y+20,Fit(label,12,150),r==a.arm?Jade:QualityColor(r));
            buttons.Add((new Rect2(51,y,190,31),label,()=>{armIndex=i;feedback="";}));
        }
        if(page>0)Btn(ButtonKind.Page,"◀",52,251,55,()=>armIndex=page*5-1);
        if(a.arsenal.Count>=page*5+5)Btn(ButtonKind.Page,"▶",182,251,55,()=>armIndex=page*5+5);
        Roll selected=CurrentArm;
        ArmStats(selected,97,Word("选中  ","Selected  "));
        ArmStats(a.arm,159,Word("佩戴  ","Worn  "));
        if(armIndex>0)Btn(ButtonKind.Primary,Word("装备","Equip"),257,211,81,EquipArm);
        if(selected.Forge>=Rules.ForgeCosts.Length)Btn(ButtonKind.Craft,Word("改铸","Retune"),342,211,101,OpenForge);else Btn(ButtonKind.Craft,Word("锻造 ","Forge ")+ForgeCost(selected),342,211,101,OpenForge);
        Btn(ButtonKind.Secondary,Word("兵器合成","Fusion"),448,211,132,BeginFusion,a.arsenal.Count>=2);
        if(config.Weapons[selected.Weapon].Id=="bow"){
            Btn(ButtonKind.Secondary,a.coatedBow?Word("淬毒 → 改穿透增伤","Venom → Pierce"):Word("穿透增伤 → 改淬毒","Pierce → Venom"),257,241,177,()=>a.coatedBow=!a.coatedBow);
            T(Word("淬毒附加 ","Venom +")+Percent(Rules.BowPoison),445,257,11,TypeInk(Element.Poison));
            T(PoisonSummary(),257,281,11,Grey);return;
        }
        string hint=Word("备用兵器 ","Spare arms ")+a.arsenal.Count+Word(" 把 · 合成需要两把，已穿戴兵器不参与"," · fusion uses two spares only");
        T(hint,257,256,Fit(hint,11,323),Grey);
        T(Word("升锻每级 +","Power per rank +")+Percent(Rules.ForgeGain)+Word(" · 最高 +"," · max +")+Rules.ForgeCosts.Length,257,274,10,Gold);
    }
    void Workshop(){
        Ledger(sheet);
        if(sheet==1&&material!=null){FusionView();return;}
        if(sheet==1){if(forging)ForgeView();else Arsenal();}else Academy();
        string msg=feedback!=""?feedback:Demo?Word("练功房试用 · 不影响远征","Practice only · progress unaffected"):forging?Word("升锻可换路线 · 仅改铸保留当前等级","Forge can change paths · retune keeps rank"):sheet==1?Word("击败精英掉落武器 · 选中后按回车装备","Elites drop weapons · Enter equips selected"):Word($"共享 {Rules.StudyCap} 点 · 三级免费试学 · 换副技退升级点",$"{Rules.StudyCap} SP · free trials at Lv3 · upgrades refunded");
        int left=sheet==2&&config.Perks.Count(p=>!string.IsNullOrEmpty(p.Skill))>=8?144:51;
        T(msg,left,312,Fit(msg,11,446-left),Jade);
        Btn(ButtonKind.Return,forging?Word("行装","Hero"):Word("返回","Back"),462,294,120,()=>Page(0));
    }
}
