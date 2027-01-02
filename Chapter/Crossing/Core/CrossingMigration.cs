using System;
using System.Collections.Generic;
using System.Linq;
using Roll=Customization.CrossingCatalog.GearRoll;

public partial class Crossing
{
    /// <summary>存档格式版本。0 为只写整数下标的旧档；1 起每个下标旁都写入内容 Id。</summary>
    const int SaveFormat=1;
    /// <summary>内容版本，供将来按内容改动迁移。数值调整不递增，删除或改义内容时递增。</summary>
    const string SaveContent="1";

    /// <summary>格式 0 存档里各下标对应的 Id，只用于解读旧档，不随配置表的顺序变化。</summary>
    static class LegacySlots
    {
        public static readonly string[] Actors={"scavenger","hunter","husk","runner","archer","bloater","guard","hundred_bones"},
            Weapons={"blade","rifle","pike","scatter","hammer","bow"},
            Items={"reed","vest","boots","springs","coil","jade"},
            Perks={"burn","recall","vigor","thunder","blades","edge","step","drone","frost","sight","fan","heal","spin","haste","breath","shock","cast_frost","cast_arc","cast_rain"};
    }

    static IEnumerable<Roll> Rolls(Run run)=>(run.gearRolls??Array.Empty<Roll>()).Concat(run.bag??new())
        .Concat(run.arsenal??new()).Append(run.arm).Concat((run.drops??new()).Select(d=>d?.gear));

    /// <summary>保存前把每个下标对应的 Id 写在旁边，之后的换序、追加或删除都不会被读成另一件内容。</summary>
    void StampContentIds(Profile profile)
    {
        profile.Format=SaveFormat;profile.Content=SaveContent;
        if(profile.active is not {} run)return;
        run.heroId=config.Actors[run.hero].Id;run.weaponId=config.Weapons[run.weapon].Id;
        run.starterId=run.starter>=0&&run.starter<config.Weapons.Length?config.Weapons[run.starter].Id:null;
        run.stockId=run.stock>=0&&run.stock<config.Items.Length?config.Items[run.stock].Id:null;
        run.huntItemId=run.huntItem>=0&&run.huntItem<config.Items.Length?config.Items[run.huntItem].Id:null;
        run.gearIds=run.gear.Select(i=>i>=0&&i<config.Items.Length?config.Items[i].Id:null).ToArray();
        run.cardIds=run.cards.Select(i=>config.Perks[i].Id).ToArray();
        foreach(var m in run.mobs??new())if(m!=null)m.kindId=m.k>=0&&m.k<config.Actors.Length?config.Actors[m.k].Id:null;
        foreach(var roll in Rolls(run)){
            if(roll==null)continue;
            roll.ItemId=roll.Item>=0&&roll.Item<config.Items.Length?config.Items[roll.Item].Id:null;
            roll.WeaponId=roll.Weapon>=0&&roll.Weapon<config.Weapons.Length?config.Weapons[roll.Weapon].Id:null;
        }
    }

    /// <summary>
    /// 把存档里的 Id 映射回当前下标。旧档没有 Id 时用冻结表补出。
    /// Id 仍在但内容已下架的装备被丢弃，这样的远征继续；下标越界又没有 Id 的是损坏数据，英雄、武器、待选卡或在途印器无法解析时同样返回 false，
    /// 调用方转而使用备份或只隔离远征，保留营地档案。
    /// </summary>
    bool ResolveContentIds(Profile profile)
    {
        if(profile.active==null)return true;
        var run=profile.active;
        if(run.gear==null||run.cards==null)return false;
        bool legacy=profile.Format<SaveFormat;bool malformed=false;
        // Returns -1 when the entry was removed from the game; flags the save as malformed when an index has no id at all.
        int Resolve<T>(T[] entries,string[] table,int index,string id) where T:Customization.CrossingCatalog.Entry{
            string known=id??(legacy&&index>=0&&index<table.Length?table[index]:null);
            if(known==null){if(index>=0)malformed=true;return -1;}
            return Array.FindIndex(entries,e=>e.Id==known);
        }
        run.hero=Resolve(config.Actors,LegacySlots.Actors,run.hero,run.heroId);
        run.weapon=Resolve(config.Weapons,LegacySlots.Weapons,run.weapon,run.weaponId);
        if(run.hero<0||config.Actors[run.hero].Kind!="hero"||run.weapon<0)return false;
        run.starter=Resolve(config.Weapons,LegacySlots.Weapons,run.starter,run.starterId);
        run.stock=Resolve(config.Items,LegacySlots.Items,run.stock,run.stockId);
        run.huntItem=Resolve(config.Items,LegacySlots.Items,run.huntItem,run.huntItemId);
        if(run.hunter!=0&&run.huntItem<0)return false;
        run.gear=Enumerable.Range(0,run.gear.Length).Select(s=>Resolve(config.Items,LegacySlots.Items,run.gear[s],run.gearIds!=null&&s<run.gearIds.Length?run.gearIds[s]:null)).ToArray();
        run.cards=Enumerable.Range(0,run.cards.Length).Select(c=>Resolve(config.Perks,LegacySlots.Perks,run.cards[c],run.cardIds!=null&&c<run.cardIds.Length?run.cardIds[c]:null)).ToArray();
        if(run.cards.Any(c=>c<0))return false;
        bool Valid(Roll roll){
            if(roll==null)return false;
            roll.Item=Resolve(config.Items,LegacySlots.Items,roll.Item,roll.ItemId);
            roll.Weapon=Resolve(config.Weapons,LegacySlots.Weapons,roll.Weapon,roll.WeaponId);
            return roll.Item>=0||roll.Weapon>=0;
        }
        run.gearRolls=run.gearRolls?.Select(r=>r!=null&&Valid(r)?r:null).ToArray()??new Roll[run.gear.Length];
        run.bag=run.bag?.Where(Valid).ToList()??new();
        if(run.gear.Length==3){
            Array.Resize(ref run.gear,5);
            run.gear[3]=run.gear[4]=-1;
            Array.Resize(ref run.gearRolls,5);
            if(run.gear[2]>=0 && config.Items[run.gear[2]].Slot==3){
                run.gear[3]=run.gear[2];run.gear[2]=-1;
                run.gearRolls[3]=run.gearRolls[2];run.gearRolls[2]=null;
            }
        }
        run.arsenal=run.arsenal?.Where(Valid).ToList()??new();
        if(run.arm!=null&&!Valid(run.arm))run.arm=null;
        foreach(var drop in run.drops??new())if(drop?.gear!=null&&!Valid(drop.gear))drop.gear=null;
        run.mobs=run.mobs?.Where(m=>{
            m.k=Resolve(config.Actors,LegacySlots.Actors,m.k,m.kindId);
            return m.k>=0&&config.Actors[m.k].Kind=="enemy";
        }).ToList()??new();
        return !malformed&&!(run.boss&&run.mobs.Count==0);
    }
}
