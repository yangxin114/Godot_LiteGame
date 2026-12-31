using Godot;
using System;
using System.Linq;
using Roll=Customization.CrossingCatalog.GearRoll;
using V=Godot.Vector2;

public partial class Crossing
{
    bool bagOpen;
    int bagIndex;
    const int PageSize=5;
    Roll Worn(int slot)=>a.gear[slot]<0?null:EquippedRoll(slot)??new Roll{Item=a.gear[slot]};
    void SwapBag(int index,int slot){
        var previous=Worn(slot);
        if(index>=0){
            var roll=a.bag[index];
            if(config.Items[roll.Item].Slot!=slot)return;
            a.bag.RemoveAt(index);
            Equip(slot,roll);
        }else if(previous!=null){
            float ratio=a.hp/a.max; a.max-=previous.Stat(config,"max_hp"); a.hp=ratio*a.max;
            a.gear[slot]=-1;
            if(a.gearRolls!=null && a.gearRolls.Length>slot)a.gearRolls[slot]=null;
        }else return;
        a.barrierHp=Math.Min(a.barrierHp,Stat("barrier"));
        if(previous!=null)a.bag.Insert(index<0?0:index,previous);
        bagIndex=Math.Clamp(index,0,Math.Max(0,a.bag.Count-1));
        Cue(1,1.38f,-4);Cue(3,.86f,-4);
        if(gearReturn!="train")Save();
    }
    void ScatterGear(V origin,int seed,Roll supplied=null){
        if(training||a.boss)return;
        var roll=supplied;
        if(roll==null){
            var pool=config.Items.Where(item=>(!item.NeedsForge||profile.forge)&&
                (string.IsNullOrEmpty(item.Requires)||Has(config.PerkById[item.Requires].Index))).ToArray();
            roll=config.RollGear(seed,pool[(int)((uint)seed%pool.Length)],skilled:Proven);
        }
        V at=map.NearestFree(origin+V.Right.Rotated(seed%31*.2f)*17,6);
        a.drops.Add(new Prize{p=at,gear=roll,icon=15});
        Pop(3,at,36);Cue(2,QualityRank(roll)>=2?1.35f:.85f);
    }
    Prize NearbyGear(V? mouse=null){
        if(!InVillage || screen!="play" || a.pending!="")return null;
        Prize best=null;float range=mouse.HasValue?24:64;
        foreach(var d in a.drops){
            if(d.gear==null || d.age<.25f)continue;
            float dist=d.p.DistanceTo(a.p);
            float score=mouse.HasValue?mouse.Value.DistanceTo(d.p-cam):dist;
            if(dist>64 || score>range || !map.Line(a.p,d.p,1))continue;
            range=score;best=d;
        }
        return best;
    }
    bool CollectGear(V? mouse=null){
        var d=NearbyGear(mouse);if(d==null)return false;
        if(lootPin==d)MarkLoot(null);
        a.drops.Remove(d);
        if(d.gear.Weapon>=0)a.arsenal.Insert(0,d.gear);else a.bag.Insert(0,d.gear);
        Flash(d.p,0,QualityColor(d.gear),"",a.p);Pop(3,a.p,48);
        Say((d.gear.Weapon>=0?Word("收入兵器栏 · ","Arsenal · "):Word("收入背包 · ","Packed · "))+GearTitle(d.gear)+"  ["+KeyName(d.gear.Weapon>=0?12:11)+"]");
        Cue(3,1.25f);Save();return true;
    }
    void DrawLoot(Prize d,V pos){
        float t=Math.Min(1,d.age/.32f);
        V p=(pos+V.Up*(3+Mathf.Sin(t*Mathf.Pi)*14)).Round();
        if(d.gear==null){
            DrawCircle(p,9,new("fbd67832"));Icon(LootFor(d).Icon,p,14);return;
        }
        var c=QualityColor(d.gear);
        DrawLine(p,p+V.Up*16,new Color(c,.48f),1);
        DrawCircle(p,7,Ink);Orbit(p,7,c);if(d.gear.Seal>0)Orbit(p,9,Gold);if(d.gear.Weapon>=0)Glyph(d.gear.Weapon,p,15);else KitIcon(d.gear.Item,p,14);
    }
    void LootLabel(Prize d){
            V p=d.p-cam;
            string title=KeyName(8)+" · "+GearTitle(d.gear);
            V at=new V(p.X,Math.Min(p.Y-34,a.p.Y-cam.Y-45)).Clamp(new V(92,80),new V(548,284));
            Wash(at.X-89,at.Y-16,178,23);
            T(title,at.X,at.Y,Fit(title,11,162),QualityColor(d.gear),true);
    }
    void Bag(){
        Ledger(4);
        if(craftItem!=null){CraftView();return;}
        bagIndex=Math.Clamp(bagIndex,0,Math.Max(0,a.bag.Count-1));
        int page=bagIndex/PageSize;
        string[] slots={Word("衣甲","Armor"),Word("足具","Boots"),Word("饰物","Charm")};
        for(int i=0;i<3;i++){
            int slot=i,x=47+183*i;var worn=Worn(i);
            PanelStrip(x,74,178,32,worn==null?Grey:Jade);
            Inspect(worn,new Rect2(x,74,119,32));
            if(cursor==buttons.Count)Rect(x,74,119,32,new Color(Jade,.12f));
            if(worn!=null)KitIcon(worn.Item,new V(x+19,90),25);
            string label=worn==null?slots[i]+"  —":Gear[worn.Item];
            T(label,x+35,94,Fit(label,11,82),worn==null?Grey:Jade);
            buttons.Add((new Rect2(x,74,119,32),label,()=>{if(EquippedRoll(slot)!=null)OpenCraft(EquippedRoll(slot));}));
        }
        for(int j=0;j<PageSize;j++){
            int index=page*PageSize+j;
            if(index>=a.bag.Count)break;
            BagRow(index,111+j*32);
        }
        for(int i=0;i<3;i++){
            int slot=i;if(Worn(i)!=null)Btn(ButtonKind.Quiet,Word("卸下","Off"),166+i*183,76,56,()=>SwapBag(-1,slot));
        }
        void Detail(Roll r,int y,string caption,bool worn=false){
            Color accent=worn?Jade:Gold;
            PanelStrip(259,y,330,81,accent);
            Inspect(r,new Rect2(259,y,330,81));
            if(r!=null)KitIcon(r.Item,new V(276,y+15),24);
            string heading=caption+"   "+(r==null?"—":GearTitle(r));
            T(heading,294,y+17,Fit(heading,12,286),accent);
            if(r==null)return;
            var effect=ItemEffect(r.Item)+(r.Seal>0?"  ·  "+SealEffect(r.Seal):"");
            T(effect,268,y+33,Fit(effect,10,310),Paper);
            for(int i=0;i<Math.Min(r.Affixes.Length,r.Values.Length);i++)
                if(config.AffixById.TryGetValue(r.Affixes[i],out var mod)){
                    ModRow(mod,r.Values[i],268,y+47+i*14,309);
                }
        }
        if(a.bag.Count>0){
            var chosen=a.bag[bagIndex];int slot=config.Items[chosen.Item].Slot;
            Detail(chosen,111,Word("选中 · ","Selected · ")+slots[slot]);Detail(Worn(slot),196,Word("已穿戴","Worn"),true);
            string wear=Word("回车","Enter");
            Btn(ButtonKind.Craft,Word("灯炉重铸","Rework"),259,285,148,()=>OpenCraft(chosen));
            Btn(ButtonKind.Primary,Word("穿戴 / 替换 ","Equip ")+"["+wear+"]",412,285,175,WearSelected);
        }else{
            T(Word("行囊尚空","Bag empty"),320,170,17,Gold,true);
            T(Word("点击上方已穿戴装备可重铸 · 在战场拾取新装备","Select worn gear above to rework it, or collect loot in battle"),320,198,11,Paper,true);
        }
        if(page>0)Btn(ButtonKind.Page,"◀",47,282,48,()=>bagIndex-=PageSize);
        if((page+1)*PageSize<a.bag.Count)Btn(ButtonKind.Page,"▶",98,282,48,()=>bagIndex=(page+1)*PageSize);
        Btn(ButtonKind.Return,Word("返回","Back"),153,282,94,()=>screen=gearReturn);
        string hint=feedback!=""?feedback:Demo?Word("练功房试配 · 装备与旧币不带出","Practice gear and coins stay here"):Word("悬停查看词缀范围 · 金色为满级 · 点击已穿戴装备重铸","Hover for ranges · gold means max · select worn gear to rework");
        T(hint,320,326,Fit(hint,10,532),Grey,true);
    }
}
