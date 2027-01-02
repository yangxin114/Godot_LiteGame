using System;
using System.Linq;
using Godot;
using Roll=Customization.CrossingCatalog.GearRoll;
using V=Godot.Vector2;

public partial class Crossing
{
    int sheet,armIndex,skillIndex,armDetail;
    Roll material;
    string feedback="";
    bool Demo=>training||screen=="gear"&&gearReturn=="train";
    Roll NewArm(int type,int quality,int trait)=>new(){
        Weapon=type,Item=-1,Quality=quality==4?"legendary":config.Qualities[Math.Clamp(quality,0,config.Qualities.Length-1)].Id,Trait=trait
    };
    void EnsureArm(){
        if(a.arm==null||a.arm.Weapon!=a.weapon)a.arm=NewArm(a.weapon,0,0);
    }
    string ArmName(Roll r)=>L(config.Weapons[r.Weapon].Name).Split('/')[0].Trim();
    string ArmTitle(Roll r)=>L(config.QualityOf(r).Name)+" · "+ArmName(r)+" +"+r.Forge;
    float ArmFactor(Roll r)=>(1+Rules.QualityGain*Math.Min(3,QualityRank(r))+Rules.ForgeGain*r.Forge)*(1+WithArm("weapon",r)+PowerOf(5)*a.perks[5]);
    float WeaponPower=>a.arm?.Weapon==a.weapon?ArmFactor(a.arm):1;
    float Trait(Roll r,string key){
        if(r==null||r.Trait==0||!ArmKeys(r).Contains(key))return 0;
        var t=Rules.Traits.First(t=>t.Stat==key);
        return (Rules.TraitBase+Rules.TraitStep*Math.Min(3,QualityRank(r)))*t.Scale;
    }
    float WithArm(string key,Roll r)=>Stat(key,false,r);
    string TraitText(Roll r){
        return string.Join(" · ",ArmKeys(r).Select(k=>StatLabel(Rules.ById[k])+" +"+StatValue(Rules.ById[k],Trait(r,k))));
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
        var drop=NewArm(type,tier,1+(int)(u/137%(uint)Rules.Traits.Length));
        drop.ArmSeed=seed;
        FillTraits(drop,true);
        ScatterGear(at,seed,drop);
    }
    void Page(int n){
        pressedItem=null;LedgerGlow(.15);
        bagCompare=false;showBuild=false;bagFromOverview=false;
        ResetCraft();draft.Clear();sheet=n;cursor=0;
        armIndex=Math.Clamp(armIndex,0,a.arsenal.Count);material=donorChoice=null;feedback="";
        bagOpen=false;buttons.Clear();
    }
    void Changed(string msg){
        if(screen=="gear")LedgerGlow(.35);
        feedback=msg;buttons.Clear();Cue(1,1.2f,-3);
        if(!Demo)Save();
    }
    Roll CurrentArm=>armIndex==0?a.arm:a.arsenal[armIndex-1];
    void EquipArm(){
        if(armIndex==0||material!=null)return;
        var next=CurrentArm;a.arsenal[armIndex-1]=a.arm;a.arm=next;a.weapon=next.Weapon;
        ResetArmStreak();ClearCombo();ResetTalent();a.beat=0;armIndex=0;material=null;
        Changed(Word("已装备 ","Equipped ")+ArmTitle(next));
    }
    int ForgeCost(Roll r)=>Rules.ForgeCosts[Math.Min(r.Forge,Rules.ForgeCosts.Length-1)];
    void TransferAndEquip()
    {
        if (armIndex <= 0 || material != null || CurrentArm.Forge >= a.arm.Forge) return;
        if (a.coin < Rules.TransferCost) { feedback = L("旧币不足"); return; }
        var next = CurrentArm;
        (next.Forge, a.arm.Forge) = (a.arm.Forge, next.Forge);
        (next.Temper, a.arm.Temper) = (a.arm.Temper, next.Temper);
        a.coin -= Rules.TransferCost;
        EquipArm();
    }
    void ForgeArm(string temper=null,string evolution=null){
        var r=CurrentArm;int cost=ForgeCost(r);
        if(r.Forge>=Rules.ForgeCosts.Length||a.coin<cost){feedback=r.Forge>=Rules.ForgeCosts.Length?Word("已满锻","Max forge"):L("旧币不足");return;}
        if(temper=="fang"&&!Proven)return;
        if (evolution != null && !config.Weapons[r.Weapon].Evolutions.Contains(evolution)) return;
        if(temper!=null){if(!Rules.TemperPaths.Any(p=>p.Id==temper))return;r.Temper=temper;}
        a.coin-=cost;r.Forge++;material=null;
        if (evolution != null) r.Evolution = evolution;
        string milestone = r.Forge switch
        {
            3 => Word("进化","Evolved"),
            6 => Word("精通","Mastered"),
            9 => Word("觉醒","Awakened"),
            _ => ""
        };
        Changed(milestone == "" ? Word("锻造成功 · ","Forged · ")+ArmTitle(r)
            : milestone+" · "+EvolutionName(EvolutionOf(r))+" · "+EvolutionEffect(EvolutionOf(r),r.Forge/3));
    }
    Roll Fusion(Roll left,Roll right){
        int baseRank=QualityRank(left), donorRank=QualityRank(right);
        int higher=Math.Max(baseRank,donorRank);
        int cap=Demo||higher==4?4:3;
        var r=NewArm(left.Weapon,Math.Min(cap,higher+(baseRank==donorRank?1:0)),0);
        SelectFusionTraits(left,right,r);
        r.Forge=Math.Max(left.Forge,right.Forge);r.Temper=string.IsNullOrEmpty(left.Temper)?right.Temper:left.Temper;
        r.Evolution = left.Evolution;
        r.Imprint = keepImprint ? left.Imprint : config.Weapons[right.Weapon].Imprint;
        return r;
    }
    bool keepTrait, keepImprint;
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
        traitChoice=0;swapSignature=false;keepTrait=true;keepImprint=!string.IsNullOrEmpty(material.Imprint);SuggestDonor();
    }
    void SwitchSlot(bool primary){
        swapSignature=false;traitChoice=0;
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
        else {donorChoice=r;traitChoice=0;swapSignature=false;}
        feedback="";
    }
    void LeaveFusion(){
        armIndex=Math.Max(0,a.arsenal.IndexOf(material)+1);
        keepTrait=keepImprint=false;donorChoice=material=null;buttons.Clear();feedback="";cursor=0;
    }
    bool ChangesArm(Roll r)=>r.Quality!=material.Quality||r.Forge!=material.Forge||r.Signature!=material.Signature||!ArmKeys(r).ToHashSet().SetEquals(ArmKeys(material))||r.Temper!=material.Temper||r.Imprint!=material.Imprint;
    void Combine(){
        if(material==null||donorChoice==null||material==donorChoice||
           !a.arsenal.Contains(material)||!a.arsenal.Contains(donorChoice))return;
        if(NeedsSignature(material)||NeedsSignature(donorChoice)){feedback=Word("请先选定专属词缀","Select signatures first");return;}
        var result=Fusion(material,donorChoice);
        if(!ChangesArm(result)){feedback=Word("成品与主材相同，已取消消耗","Unchanged result · nothing spent");return;}
        if(a.coin<FusionPrice){feedback=L("旧币不足");return;}
        if(material.StarterArm||donorChoice.StarterArm)a.opening=Array.Empty<string>();
        a.arsenal.Remove(material);a.arsenal.Remove(donorChoice);a.arsenal.Insert(0,result);
        a.fusions++;keepTrait=keepImprint=false;CheckMilestones();a.coin-=FusionPrice;if(LegacyReady("scout",true))SpendLegacy();armIndex=1;material=donorChoice=null;cursor=0;
        Changed(Word("合成成功 · ","Fused · ")+ArmTitle(result));
        LedgerGlow(.5);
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
        Inspect(result,new Rect2(256,158,335,85));
        PanelStrip(256,158,335,85,Gold);
        Glyph(result.Weapon,new V(281,181),35);
        string title=Word("成品   ","Result   ")+ArmTitle(result);
        T(title,307,179,Fit(title,15,275),Gold);
        var w=config.Weapons[result.Weapon];
        float f=ArmFactor(result)*HitPower,b=ArmFactor(material)*HitPower;
        string dmg=Word("普攻 ","Hit ")+Between(w.Damage*b,w.Damage*f)+Word("   武器技 ","   Special ")+Between(w.SpecialDamage*b,w.SpecialDamage*f);
        T(dmg,307,197,Fit(dmg,11,274),Paper);
        string mods=TraitText(result)+"   "+SignatureText(result);
        T(mods,268,212,Fit(mods,10,309),Jade);
        string imprint=Word("武器技首中 · ","Special first hit · ")+ImprintText(result.Imprint);
        T(imprint,268,226,Fit(imprint,10,309),Gold);
        string delta=string.Join("   ",Rules.Stats.Select(d=>(stat:d,v:WithArm(d.Id,result)-WithArm(d.Id,material)))
            .Where(p=>Math.Abs(p.v)>.00001f).Select(p=>PathLabel(p.stat)+(p.v>0?" +":" −")+StatValue(p.stat,Math.Abs(p.v))));
        if(delta!="")delta=Word("较主材  ","vs base  ")+delta;
        else delta=Word("取较高锻级 · 同阶升品，异阶取高","Best forge · equal tiers rise, else higher");
        T(delta,268,239,Fit(delta,10,310),delta.Contains('−')?new Color("ffb18a"):Grey);
        bool changed=ChangesArm(result)&&!NeedsSignature(material)&&!NeedsSignature(donorChoice);
        string warn=!changed?Word("成品无变化 · 请换料","No change · swap inputs"):a.coin<FusionPrice?L("旧币不足"):Word("消耗两把 · 成品入备用","Use both · Result in reserve");
        if(material.StarterArm&&QualityRank(material)==0||donorChoice.StarterArm&&QualityRank(donorChoice)==0)warn=Word("消耗出发兵器将失去开锋","Lose starting weapon");
        if(NeedsSignature(material)||NeedsSignature(donorChoice))warn=Word("请先选定专属词缀","Select signatures first");
        T(warn,258,259,Fit(warn,10,164),Red);
        if(QualityRank(result)>=2){
            bool selectable=string.IsNullOrEmpty(material.Signature)||material.Weapon==donorChoice.Weapon&&
                !string.IsNullOrEmpty(donorChoice.Signature)&&material.Signature!=donorChoice.Signature;
            Btn(ButtonKind.Secondary,selectable?Word("切换专属","Signature"):Word("保留主材专属","Keep signature"),257,264,155,()=>swapSignature=!swapSignature,selectable);
        }
        Btn(ButtonKind.Risk,Word("确认合成 ","Fuse ")+FusionPrice,425,249,166,Combine,changed&&a.coin>=FusionPrice);

        Btn(ButtonKind.Secondary,Word("推荐副材","Suggest"),49,294,108,SuggestDonor);
        int choices=CommonSlots(result),available=ArmKeys(material).Union(ArmKeys(donorChoice)).Count();
        bool cycle=choices>0&&available!=choices;
        Btn(ButtonKind.Secondary,cycle?Word("切换通用词缀","Cycle traits"):Word("通用已保留","Traits kept"),162,294,121,()=>traitChoice++,cycle);
        Btn(ButtonKind.Secondary,keepImprint?Word("特性 · 保留","Keep imprint"):Word("特性 · 副材","Take imprint"),288,294,150,()=>keepImprint=!keepImprint);
        var lost=ArmKeys(material).Union(ArmKeys(donorChoice)).Except(ArmKeys(result)).Select(k=>StatLabel(Rules.ById[k]));
        string note=material.Weapon!=donorChoice.Weapon&&SignatureText(donorChoice)!=""?
            Word("兵型不同，副材专属不能继承","Donor signature requires matching weapon"):Word("保留主材兵型与进化","Keep base weapon and evolution");
        if(lost.Any())note+=Word(" · 舍弃 "," · Lose ")+string.Join("/",lost);
        T(feedback!=""?feedback:note,49,335,Column(11,540),Grey);
        Btn(ButtonKind.Return,Word("取消合成","Cancel"),448,294,143,LeaveFusion);
    }
    void ArmStats(Roll r,int y,string label){
        Inspect(r,new Rect2(255,y-16,333,56));
        var w=config.Weapons[r.Weapon];float f=ArmFactor(r)*HitPower;
        string line=label+ArmTitle(r)+"   "+(r.Forge>=3?EvolutionName(EvolutionOf(r))+" · ":"")+Style(r.Weapon);
        T(line,259,y,Fit(line,14,322),Gold);
        string stats=Word("普攻 ","Hit ")+$"{w.Damage*f:0.#}   {w.Interval/(1+WithArm("speed",r)):0.00}s     "+Word("武器技 ","Special ")+$"{w.SpecialDamage*f:0.#}   {w.SpecialCooldown}s";
        T(stats,259,y+19,Fit(stats,12,319),Paper);
        string traits=CanOpen(r)?Word("第一潮奖励 · 选中此兵器免费开锋","Wave one · Select this weapon to hone"):NeedsSignature(r)?Word("待选专属 · ","Pick signature · ")+TraitText(r):
            r.Trait==0?NoTraitHint(r):TraitText(r)+(armIndex==0?"":"   "+SignatureText(r).Split('·')[0]);
        T(traits,259,y+36,Fit(traits,11,320),Jade);
    }
    void ArmDetailTabs(Roll selected){
        string[] names={armIndex==0?Word("招式","Moves"):Word("比较","Compare"),Word("词缀","Traits"),Word("成长","Growth")};
        for(int i=0;i<names.Length;i++){
            int index=i,x=43+67*i;
            bool active=i==armDetail;
            Rect(x,280,65,22,new Color(Gold,active?.18f:.04f));
            if(active)Rect(x+5,301,55,1,Gold);
            if(cursor==buttons.Count)Rect(x,281,2,19,Jade);
            T(names[i],x+32,295,Fit(names[i],12,62),active?Gold:Paper,true);
            buttons.Add((new Rect2(x,280,65,23),names[i],()=>armDetail=index));
        }
        if(armDetail==0)return;
        string name=ArmTitle(selected);
        T(name,261,92,Fit(name,14,212),Gold);
        Rect(261,99,326,1,new Color(Gold,.24f));
        string[] keys=ArmKeys(selected);
        string sig=SignatureText(selected);
        if(armDetail==1){
            string capacity=Word("词缀 ","Traits ")+(keys.Length+(sig==""?0:1))+"/"+QualityRank(selected);
            T(capacity,527,91,Fit(capacity,11,100),Jade,true);
            if(keys.Length==0){
                string hint=CanOpen(selected)?Word("选择下方词缀免费开锋","Pick a free trait below"):NoTraitHint(selected);
                T(hint,261,124,Fit(hint,12,326),Paper);
                T(Word("升锻增加威力，不增加词缀","Forging adds power, not traits"),261,146,12,Grey);
            }
            for(int k=0;k<keys.Length;k++){
                string line=TraitLine(selected,keys[k]);
                int y=119+k*20;
                T("◆",263,y,10,Jade);
                T(line,280,y,Fit(line,12,307),Paper);
                Explain(new Rect2(260,y-14,327,19),keys[k]);
            }
            string desc=sig!=""?Word("专属  ","Unique  ")+sig:NeedsSignature(selected)?
                Word("待选专属","Choose a signature"):Word("精工起可获得兵型专属","Signature unlocked at Fine");
            T(desc,261,190,Fit(desc,12,326),Gold);
        }else{
            var evo=EvolutionOf(selected);
            string path=selected.Forge>0?TemperName(selected):Word("未淬火","Untempered");
            T(path,530,91,Fit(path,11,111),Jade,true);
            string trigger=EvolutionName(evo)+" · "+ComboAction(ComboFor(config.Weapons[selected.Weapon].Id));
            T(trigger,261,116,Fit(trigger,12,326),Paper);
            for(int n=1;n<=3;n++){
                bool met=selected.Forge>=3*n;
                string line=(met?"◆ ":"◇ ")+"+"+3*n+"   "+EvolutionEffect(evo,n);
                T(line,261,134+17*(n-1),Fit(line,11,325),met?Jade:Grey);
            }
            string imprint=Word("融合特性  ","Fusion  ")+ImprintText(selected.Imprint);
            T(imprint,261,191,Fit(imprint,11,325),Gold);
        }
    }
    int armOrder;
    int[] ArmRows(){
        var indices=Enumerable.Range(1,a.arsenal.Count);
        return armOrder switch{
            1=>indices.OrderByDescending(i=>QualityRank(a.arsenal[i-1])).ToArray(),
            2=>indices.OrderByDescending(i=>a.arsenal[i-1].Forge).ToArray(),
            3=>indices.OrderBy(i=>a.arsenal[i-1].Weapon).ToArray(),
            _=>indices.ToArray()
        };
    }
    void Arsenal(){
        LedgerPanel(39,73,130,175,Gold);
        LedgerPanel(172,73,75,175,Jade);
        var rows=ArmRows();
        int page=Math.Max(0,Array.IndexOf(rows,armIndex))/4;
        for(int j=0;j<5;j++){
            int pos=page*4+j-1;
            if(pos>=rows.Length)break;
            int i=j==0?0:rows[pos];
            Roll r=i==0?a.arm:a.arsenal[i-1];
            int y=77+j*34;
            var area=new Rect2(42,y,125,31);
            if(i==armIndex||buttons.Count==cursor)Rect(42,y,125,31,new Color(Gold,.16f));
            Inspect(r,area);
            Glyph(r.Weapon,new V(56,y+15),24);
            string label=ArmName(r)+" +"+r.Forge;
            T(label,71,y+13,Fit(label,11,94),r==a.arm?Jade:QualityColor(r));
            string tag=r==latestPickup?Word("新获得","New"):CanOpen(r)?Word("免费开锋","Free honing"):i==0?Word("持用","Equipped"):L(config.QualityOf(r)?.Name??"");
            T(tag,71,y+26,Fit(tag,10,91),CanOpen(r)?Gold:Grey);
            void SelectArm(){armIndex=i;feedback="";}
            RegisterItem(r,area,SelectArm,i==0?null:EquipArm,()=>armDetail=1);
            buttons.Add((area,label,SelectArm));
        }
        var selected=CurrentArm;
        T(Word("锻级","Forge")+" +"+selected.Forge,209,93,11,Gold,true);
        DrawCircle(new(209,133),31,new Color(Jade,.08f));
        Glyph(selected.Weapon,new(209,133),60);
        for(int rank=1;rank<=Rules.ForgeCosts.Length;rank++)
            Rect(179+7*(rank-1),172,5,rank%3==0?9:5,rank<=selected.Forge?Gold:new Color(Grey,.28f));
        T(Word("下一阶段","Next"),209,198,10,Grey,true);
        string stage=selected.Forge<3?Word("+3 进化","+3 Evolve"):selected.Forge<6?Word("+6 精通","+6 Master"):Word("+9 觉醒","+9 Awaken");
        T(stage,209,215,Fit(stage,11,71),Gold,true);
        string[] order={Word("排序 · 原序","Default"),Word("按品质","Quality"),Word("按锻级","Rank"),Word("按兵型","Type")};
        Btn(ButtonKind.Quiet,order[armOrder],175,220,69,()=>armOrder=(armOrder+1)%order.Length);
        if(rows.Length==0){
            T(Word("暂无备用兵器","No spare arms"),104,149,12,Gold,true);
            T(Word("首潮后获得备用","After wave one"),104,171,11,Paper,true);
        }
        if(Demo){
            Btn(ButtonKind.Secondary,Word("试配词缀","Traits"),110,251,71,()=>{
                var sample=CurrentArm;
                if(sample.Quality!="legendary"){
                    sample.Quality="legendary";FillTraits(sample,true);sample.Signature=SignatureId(sample,0);
                }else if(sample.Signature==SignatureId(sample,0))sample.Signature=SignatureId(sample,1);
                else {sample.Quality="rough";SetKeys(sample,Array.Empty<string>());sample.Signature="";}
                ResetArmStreak();Changed(Word("练功房 · 传世两种专属 / 粗制对照","Practice · both legendary options / rough"));
            });
        }
        if(page>0)Btn(ButtonKind.Page,"◀",52,251,55,()=>armIndex=rows[(page-1)*4]);
        if(rows.Length>(page+1)*4)Btn(ButtonKind.Page,"▶",182,251,55,()=>armIndex=rows[(page+1)*4]);
        LedgerPanel(251,73,349,131,Jade);
        ArmDetailTabs(selected);
        if(armDetail==0){
            ArmStats(selected,94,selected==a.arm?Word("持用  ","Worn  "):Word("候选  ","Candidate  "));
            if(selected!=a.arm)ArmStats(a.arm,155,Word("持用  ","Worn  "));
            else{
                string signature=SignatureText(selected);
                var combo=ComboFor(EquippedWeapon.Id);
                string trigger=Word("合招  ","Combo  ")+Word(combo.Name,combo.English)+" · "+ComboAction(combo);
                T(trigger,259,154,Fit(trigger,12,322),Gold);
                string special=signature==""?Word("精工起可获得兵型专属","Signature unlocked at Fine"):signature;
                T(special,259,174,Fit(special,12,322),Jade);
                string route=TemperName(selected)+"  "+(selected.Forge>=3?EvolutionName(EvolutionOf(selected)):Word("+3 开启进化","Evolve at +3"));
                T(route,259,194,Fit(route,11,322),Paper);
            }
        }
        if(armIndex>0)Btn(ButtonKind.Primary,Word("装备","Equip"),257,211,81,EquipArm);
        if(selected.Forge>=Rules.ForgeCosts.Length)Btn(ButtonKind.Craft,Word("改铸","Retune"),342,211,101,OpenForge);else Btn(ButtonKind.Craft,Word("锻造 ","Forge ")+ForgeCost(selected),342,211,101,OpenForge);
        Btn(ButtonKind.Secondary,Word("兵器合成","Fusion"),448,211,132,BeginFusion,a.arsenal.Count>=2);
        if (armIndex>0 && selected.Forge<a.arm.Forge)
        {
            Btn(ButtonKind.Craft,Word($"互换锻级与淬火并装备 · {Rules.TransferCost}",$"Swap rank + temper and equip · {Rules.TransferCost}"),
                257,268,323,TransferAndEquip,a.coin>=Rules.TransferCost);
        }
        if(TraitButtons(selected)){
            if(NeedsSignature(selected)&&(armIndex==0||selected.Forge>=a.arm.Forge)){
                var choices=SignatureLabel(selected,0)+" / "+SignatureLabel(selected,1);
                T(choices,257,281,Fit(choices,10,323),Grey);
            }
            return;
        }
        if(config.Weapons[selected.Weapon].Pattern=="bow"){
            Btn(ButtonKind.Secondary,a.coatedBow?Word("淬毒 → 改穿透增伤","Venom → Pierce"):Word("穿透增伤 → 改淬毒","Pierce → Venom"),257,241,177,()=>a.coatedBow=!a.coatedBow);
            T(Word("淬毒附加 ","Venom +")+Percent(Rules.BowPoison),445,257,11,TypeInk(Element.Poison));
            if (armIndex==0 || selected.Forge>=a.arm.Forge) T(PoisonSummary(),257,281,11,Grey);return;
        }
        string hint=string.IsNullOrEmpty(selected.Imprint)
            ? Word("备用兵器 ","Spare arms ")+a.arsenal.Count+Word(" 把 · 两把备用可合成"," · fuse two spares")
            : Word("武器技首中 · ","First special hit · ")+ImprintText(selected.Imprint);
        T(hint,257,256,Fit(hint,11,323),Grey);
        if (armIndex==0 || selected.Forge>=a.arm.Forge)
            T(Word("+3 进化 · +6 精通 · +9 觉醒","+3 Evolve · +6 Master · +9 Awaken"),257,277,11,Gold);
    }
    void Workshop(){
        Ledger(sheet);
        if(sheet==1&&material!=null){FusionView();return;}
        if(sheet==1){if(forging)ForgeView();else Arsenal();}else Academy();
        string msg=feedback!=""?feedback:Demo?Word("练功房试用 · 不影响远征","Practice only · progress unaffected"):forging?Word("升锻可换路线 · 仅改铸保留当前等级","Forge can change paths · retune keeps rank"):sheet==1?Word("兵器仅本趟有效 · 选中备用后点击装备","Run only · Select a spare, then Equip"):Word($"共享 {Rules.StudyCap} 点 · 三级开放双槽 · 替换返还研习点",$"{Rules.StudyCap} SP · free trials at Lv3 · upgrades refunded");
        int left=sheet==2&&config.Perks.Count(p=>!string.IsNullOrEmpty(p.Skill))>=8?144:51;
        if(sheet==1&&!forging&&a.arsenal.Any(CanOpen))msg=Word("选中备用栏里的出发武器，可免费开锋","Select your starting weapon to hone");
        T(msg,left,forging?325:sheet==1?323:316,Fit(msg,11,446-left),Jade);
        Btn(ButtonKind.Return,forging?Word("返回兵器","Weapons"):Word("返回行装","Overview"),462,forging?309:300,120,()=>{if(forging)PageBackForge();else Page(0);});
    }
}
