using System;
using System.Collections.Generic;
using System.Linq;
using Roll=Customization.CrossingCatalog.GearRoll;

public partial class Crossing
{
    // Stable weapon IDs, not shared attack patterns.
    static readonly Dictionary<string,string[]> Signatures=new(){
        ["blade"]=new[]{"分光 · 剑气两侧各加一道 30%","收锋 · 第三击单体增伤 30%"},
        ["pike"]=new[]{"长穗 · 刺距 +15%","穿阵 · 第二名起增伤 25%"},
        ["hammer"]=new[]{"余震 · 冲击波首次命中溅射 35%","定山 · 打断后 4 秒内普攻 +45%"},
        ["ring"]=new[]{"展轮 · 第三击半径 +30%","合刃 · 扇角减半，后两刃 +15%"},
        ["rifle"]=new[]{"连膛 · 连中同敌第三发 +30%","裂隙准星 · 击中裂纹返还 20% 冷却"},
        ["scatter"]=new[]{"束砂 · 弹丸夹角缩小 35%","扫街 · 同轮命中三敌引爆 60%"},
        ["bow"]=new[]{"分羽 · 穿过两敌分裂两箭各 40%","猎首 · 首敌增伤 18%"},
        ["cannon"]=new[]{"扩膛 · 普攻溅射 30%","截火 · 打断追加 45% 隙蚀"}
    };
    static readonly Dictionary<string,string[]> SignatureEnglish=new(){
        ["blade"]=new[]{"Split · Two 30% side waves","Focus · Solo finisher +30%"},
        ["pike"]=new[]{"Reach · Range +15%","Skewer · After first target +25%"},
        ["hammer"]=new[]{"Tremor · 35% splash","Anchor · After interrupt +45%"},
        ["ring"]=new[]{"Orbit · Third hit radius +30%","Converge · Narrow arc, blades 2/3 +15%"},
        ["rifle"]=new[]{"Burst · Third hit +30%","Sight · Fracture refunds 20% CD"},
        ["scatter"]=new[]{"Choke · Spread -35%","Sweep · Blast on third target"},
        ["bow"]=new[]{"Split · Two 40% side bolts","Hunt · First enemy +18%"},
        ["cannon"]=new[]{"Splash · 30% in area","Intercept · +45% Rift on interrupt"}
    };
    string SignatureLabel(Roll r,int index){
        var id=config.Weapons[r.Weapon].Id;
        return Word(Signatures[id][index],SignatureEnglish[id][index]);
    }
    string SignatureId(Roll r,int index)=>config.Weapons[r.Weapon].Id+"."+index;
    string SignatureText(Roll r){
        if(string.IsNullOrEmpty(r.Signature)||!Signatures.TryGetValue(config.Weapons[r.Weapon].Id,out var names))return "";
        for(int i=0;i<names.Length;i++)if(r.Signature==SignatureId(r,i))return SignatureLabel(r,i);
        return "";
    }
    bool NeedsSignature(Roll r)=>QualityRank(r)>=2&&SignatureText(r)=="";
    string[] ArmKeys(Roll r){
        if(r.ArmStats is {Length:>0})return r.ArmStats;
        return r.Trait>0&&r.Trait<=Rules.Traits.Length?new[]{Rules.Traits[r.Trait-1].Stat}:Array.Empty<string>();
    }
    void SetKeys(Roll r,string[] keys){
        r.ArmStats=keys;
        r.Trait=keys.Length==0?0:Array.FindIndex(Rules.Traits,t=>t.Stat==keys[0])+1;
    }
    int CommonSlots(Roll r)=>QualityRank(r) switch {<=0=>0,1=>1,var q=>q-1};
    string[] Candidates(IEnumerable<string> keys,int seed){
        var rng=new System.Random(seed);
        return keys.Concat(Rules.Traits.Select(t=>t.Stat).OrderBy(_=>rng.Next())).Distinct().ToArray();
    }
    void FillTraits(Roll r,bool generated){
        var keys=ArmKeys(r).Where(k=>Rules.Traits.Any(t=>t.Stat==k)).Distinct().ToArray();
        SetKeys(r,Candidates(keys,r.ArmSeed).Take(Math.Max(keys.Length,CommonSlots(r))).ToArray());
        if(generated&&NeedsSignature(r))r.Signature=SignatureId(r,(int)((uint)r.ArmSeed>>5)&1);
    }
    void InitializeArmTraits(bool resume){
        var arms=a.arsenal.Prepend(a.arm).ToArray();
        if(!resume)a.arm.StarterArm=true;
        if(a.opening is {Length:>0} && (a.opening.Distinct().Count()!=2||a.opening.Any(k=>!Rules.Traits.Any(t=>t.Stat==k))))a.opening=OpeningPair();
        if(resume&&a.opening==null){
            var initial=arms.FirstOrDefault(r=>r.Weapon==a.starter&&QualityRank(r)==0&&r.Trait==0);
            if(initial!=null)initial.StarterArm=true;
            if(a.waves>=1)a.opening=OpeningPair();
        }
        a.opening??=Array.Empty<string>();
        foreach(var r in arms)FillTraits(r,false);
        foreach(var d in a.drops)if(d.gear?.Weapon>=0)FillTraits(d.gear,false);
    }
    string[] OpeningPair(){
        var rng=new System.Random(a.seed);
        string first=rng.Next(2)==0?"crit":"speed";
        var remaining=Rules.Traits.Where(t=>t.Stat!=first).ToArray();
        return new[]{first,remaining[rng.Next(remaining.Length)].Stat};
    }
    void OpeningRewards(int first,int second){
        a.opening=OpeningPair();
        int i=0;
        foreach(int type in new[]{first,second}){
            var r=NewArm(type,1,0);
            SetKeys(r,new[]{a.opening[i++]});
            r.ArmSeed=a.seed^i;
            FillTraits(r,true);
            a.arsenal.Add(r);
        }
    }
    bool CanOpen(Roll r)=>r.StarterArm&&QualityRank(r)==0&&a.opening?.Length==2;
    void Sharpen(Roll r,int index){
        if(!CanOpen(r)||index is <0 or >1||r!=a.arm&&!a.arsenal.Contains(r))return;
        r.Quality=config.Qualities[1].Id;
        SetKeys(r,new[]{a.opening[index]});
        a.opening=Array.Empty<string>();
        Changed(Word("开锋成功 · ","Honed · ")+TraitText(r));
    }
    int traitChoice;
    bool swapSignature;
    void SelectFusionTraits(Roll left,Roll right,Roll result){
        var primary=keepTrait?left:right;
        var other=keepTrait?right:left;
        result.ArmSeed=left.ArmSeed^right.ArmSeed^a.seed;
        int count=CommonSlots(result);
        var pool=ArmKeys(primary).Concat(ArmKeys(other)).Distinct().ToArray();
        var options=new List<string[]>();
        if(pool.Length<count){
            var choices=Candidates(pool,result.ArmSeed);
            var prefix=choices.Take(count-1);
            foreach(var key in choices.Skip(count-1).Take(2))options.Add(prefix.Append(key).ToArray());
        }else{
            void Pick(int start,string[] taken){
                if(taken.Length==count){options.Add(taken);return;}
                for(int i=start;i<pool.Length;i++)Pick(i+1,taken.Append(pool[i]).ToArray());
            }
            Pick(0,Array.Empty<string>());
        }
        SetKeys(result,options[traitChoice%options.Count]);
        if(QualityRank(result)<2)return;
        result.Signature=string.IsNullOrEmpty(left.Signature)?SignatureId(left,swapSignature?1:0):
            swapSignature&&left.Weapon==right.Weapon&&!string.IsNullOrEmpty(right.Signature)?right.Signature:left.Signature;
    }
    string OpeningLabel(int i){
        var t=Rules.Traits.First(t=>t.Stat==a.opening[i]);
        return StatLabel(Rules.ById[t.Stat])+" +"+Percent((Rules.TraitBase+Rules.TraitStep)*t.Scale);
    }
    string NoTraitHint(Roll r)=>r.StarterArm&&!Demo?
        Word("暂无词缀 · 第一潮后可免费开锋","Hone free after wave one"):
        Word("暂无词缀 · 可合成升品","No traits · fuse to upgrade");
    bool TraitButtons(Roll r){
        if(CanOpen(r)||NeedsSignature(r)){
            bool opening=CanOpen(r);
            for(int i=0;i<2;i++){
                int choice=i;
                string label=opening?Word("开锋 · ","Hone · ")+OpeningLabel(i):
                    SignatureLabel(r,i).Split(' ')[0];
                Btn(ButtonKind.Secondary,label,257+i*165,239,161,()=>{
                    if(opening)Sharpen(r,choice);
                    else if(NeedsSignature(r)){r.Signature=SignatureId(r,choice);Changed(SignatureText(r));}
                });
            }
            return true;
        }
        return false;
    }
}
