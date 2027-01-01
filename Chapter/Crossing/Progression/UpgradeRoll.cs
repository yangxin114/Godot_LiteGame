using System;
using System.Linq;
using Customization;
using Link=Customization.CrossingCatalog.Resonance;

/// <summary>
/// 升级三选一的候选抽选。只依赖目录、强化持有数、解锁门槛、等级与生命比例，不依赖场景，可单独测试。
/// 抽取顺序与随机调用次数与原实现一致，同种子结果不变。
/// </summary>
sealed class UpgradeRoll
{
    public static int[] Choose(CrossingCatalog config,int[] perks,int active,bool forge,bool library,int level,float hpRatio,int[] current,Core.RandomService random,bool redraw)
    {
        bool Has(int i)=>perks[i]>0;
        bool Linked(Link r)=>Has(r.First)&&Has(r.Second);
        bool Completes(Link r,int id)=>!Linked(r)&&(id==r.First&&Has(r.Second)||id==r.Second&&Has(r.First));
        var ids=Enumerable.Range(0,config.Perks.Length)
            .Where(i=>(!Has(i)||config.Perks[i].Repeatable) &&
                (i>1||!Has(0)&&!Has(1)) && (active<0||string.IsNullOrEmpty(config.Perks[i].Skill)) &&
                (i!=7||forge) && (i!=8||library))
            .OrderBy(_=>random.RangeInt(0,int.MaxValue)).ToList();
        if(redraw)return ids.OrderBy(i=>current.Contains(i)).ThenByDescending(i=>config.Links.Any(r=>Completes(r,i))).Take(3).ToArray();
        if(level==2)return new[]{0,1,2};
        if(level==3){
            var match=ids.Where(id=>config.Links.Any(r=>Completes(r,id)));
            return match.Concat(ids.Where(i=>!string.IsNullOrEmpty(config.Perks[i].Skill)).Take(1))
                .Concat(ids.Where(i=>string.IsNullOrEmpty(config.Perks[i].Skill)).Take(1))
                .Concat(ids).Distinct().Take(3).ToArray();
        }
        var synergy=ids.Where(id=>config.Links.Any(r=>Completes(r,id))).Take(1);
        var patch=ids.Where(id=>hpRatio<.55f?id==2:id is 14 or 13).Take(1);
        return synergy.Concat(patch).Concat(ids).Distinct().Take(3).ToArray();
    }
}
