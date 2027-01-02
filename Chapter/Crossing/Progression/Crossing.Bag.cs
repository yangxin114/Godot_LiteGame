using Godot;
using System;
using System.Linq;
using Roll=Customization.CrossingCatalog.GearRoll;
using V=Godot.Vector2;

public partial class Crossing
{
    bool bagOpen;
    int bagIndex;
    const int BagColumns=5,PageSize=BagColumns*3;
    int bagOrder,bagQuality=-1;
    int[] BagRows(){
        var rows=Enumerable.Range(0,a.bag.Count).Where(i=>
            (bagSlot<0||config.Items[a.bag[i].Item].Slot==bagSlot)&&
            (bagQuality<0||QualityRank(a.bag[i])==bagQuality));
        return bagOrder switch{
            1=>rows.OrderByDescending(i=>QualityRank(a.bag[i])).ToArray(),
            2=>rows.OrderBy(i=>config.Items[a.bag[i].Item].Slot).ToArray(),
            _=>rows.ToArray()
        };
    }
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
        LedgerGlow(.2);
        Cue(1,1.38f,-4);Cue(3,.86f,-4);
        if(gearReturn!="train")Save();
    }
    void ScatterGear(V origin,int seed,Roll supplied=null){
        if(training||a.boss)return;
        var roll=supplied??WorkshopDrop(seed);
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
    readonly System.Collections.Generic.List<(string label,double until)> pickupFeed=new();
    Roll latestPickup;
    void CollectNotice(Roll item){
        latestPickup=item;
        pickupFeed.Insert(0,(GearTitle(item)+"  ["+KeyName(item.Weapon>=0?12:11)+"]",clock+3));
        if(pickupFeed.Count>3)pickupFeed.RemoveAt(3);
    }
    bool CollectGear(V? mouse=null){
        var d=NearbyGear(mouse);if(d==null)return false;
        if(lootPin==d)MarkLoot(null);
        a.drops.Remove(d);
        if(d.gear.Weapon>=0)a.arsenal.Insert(0,d.gear);else { a.bag.Insert(0,d.gear);profile.discoveredSlots.Add(config.Items[d.gear.Item].Slot); }
        Flash(d.p,0,QualityColor(d.gear),"",a.p);Pop(3,a.p,48);
        CollectNotice(d.gear);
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
            if(d.gear.Weapon>=0)title+=" · "+(SignatureText(d.gear)==""?TraitText(d.gear):SignatureText(d.gear).Split(' ')[0]);
            V at=new V(p.X,Math.Min(p.Y-34,a.p.Y-cam.Y-45)).Clamp(new V(92,80),new V(548,284));
            Wash(at.X-89,at.Y-16,178,23);
            T(title,at.X,at.Y,Fit(title,11,162),QualityColor(d.gear),true);
    }
    static readonly int[] SlotOrder={0,4,1,3,2};
    int bagSlot=-1;
    bool bagCompare;
    void FilterBag(int slot){
        bagQuality=-1;bagSlot=slot;bagCompare=false;feedback="";
        bagIndex=a.bag.FindIndex(x=>slot<0||config.Items[x.Item].Slot==slot);
        cursor=bagIndex<0?6:FirstBagRow;buttons.Clear();
    }

    const int FirstBagRow=12; // six ledger tabs and six filters
    bool MoveBag(int step){
        var rows=BagRows();
        if(rows.Length==0)return false;
        int pos=Mathf.PosMod(Array.IndexOf(rows,bagIndex)+step,rows.Length);
        bagIndex=rows[pos];cursor=FirstBagRow+pos%PageSize;
        buttons.Clear();Cue(3,1.55f,-9);return true;
    }
    void CloseComparison(){
        bagCompare=false;cursor=FirstBagRow+Math.Max(0,Array.IndexOf(BagRows(),bagIndex))%PageSize;buttons.Clear();
    }
    void GearDetails(Roll item,int x,int y,int width,int height,string label,Color tone){
        LedgerPanel(x,y,width,height,tone);
        if(!bagCompare)Inspect(item,new Rect2(x,y,width,height));
        string title=label+"   "+(item==null?Word("空置","Empty"):GearTitle(item));
        if(item!=null)KitIcon(item.Item,new V(x+20,y+18),27);
        T(title,x+39,y+22,Fit(title,14,width-49),tone);
        if(item==null)return;
        string effect=ItemEffect(item.Item);
        T(effect,x+11,y+44,Fit(effect,12,width-22),Paper);
        Rect(x+11,y+52,width-22,1,new Color(tone,.23f));
        if(item.Affixes.Length==0&&!bagCompare)T(Word("只有底材效果 · 暂无随机词缀","Base effect only · No affixes"),x+11,y+78,11,Grey);
        if(!bagCompare)for(int i=0;i<Math.Min(item.Affixes.Length,item.Values.Length);i++)
            if(config.AffixById.TryGetValue(item.Affixes[i],out var mod))
                ModRow(mod,item.Values[i],x+11,y+69+i*22,width-22);
        if(item.Seal>0){
            string seal=SealName(item.Seal)+" · "+SealEffect(item.Seal);
            T(seal,x+11,y+height-12,Fit(seal,11,width-22),Gold);
        }
    }
    string GearImpact(int slot,Roll next,out bool loss){
        var combo=ComboFor(EquippedWeapon.Id);
        var items=(int[])a.gear.Clone();
        items[slot]=next?.Item??-1;
        bool Provides(string key){
            if(Customization.CrossingCatalog.EffectStack.ContainsKey(key)&&config.Equipped(items,key,0)>0)return true;
            for(int i=0;i<items.Length;i++)
                if(((i==slot?next:EquippedRoll(i))?.Stat(config,key)??0)>0)return true;
            return false;
        }
        bool before=ComboGear(combo),after=Provides(combo.StatA)||Provides(combo.StatB);
        loss=before&&!after;
        return Word(combo.Name,combo.English)+" · "+(loss?Word("失去强化装备条件，基础招保留","Boost requirement lost, base combo remains"):
            !before&&after?Word("新增强化装备条件","Boost gear requirement gained"):
            after?Word("强化装备条件保留","Boost gear requirement kept"):Word("仍缺强化属性","Boost gear requirement missing"));
    }
    void CompareAffixes(Roll worn,Roll chosen){
        var keys=(worn?.Affixes??Array.Empty<string>()).Union(chosen.Affixes)
            .Where(config.AffixById.ContainsKey).Select(id=>config.AffixById[id]).DistinctBy(m=>m.Stat).ToArray();
        if(keys.Length==0)T(Word("两件均无随机词缀","No random affixes"),320,170,12,Grey,true);
        for(int i=0;i<keys.Length;i++){
            var mod=keys[i];
            int y=130+i*18;
            float old=worn?.Stat(config,mod.Stat)??0,next=chosen.Stat(config,mod.Stat);
            string label=ModLabel(mod);
            var tone=next>old?Jade:next<old?Red:Grey;
            string change=next==old?"＝":next>old?"↑":"↓";
            for(int side=0;side<2;side++){
                int x=side==0?42:326;
                float v=side==0?old:next;
                Rect(x,y,272,17,new Color(side==0?Grey:tone,i%2==0?.11f:.05f));
                T(label,x+8,y+13,Fit(label,12,135),v==0?Grey:Paper);
                string value=v==0?"—":ModNumber(mod,v);
                T(value,x+150,y+13,Fit(value,12,85),side==0?Paper:tone);
                if(side==1)T(change,x+248,y+13,13,tone);
                Explain(new Rect2(x,y,272,17),mod.Stat);
            }
        }
    }
    void Bag(){
        if(craftItem!=null){Ledger(4);CraftView();return;}
        var rows=BagRows();
        int pos=Array.IndexOf(rows,bagIndex);
        if(pos<0){bagCompare=false;pos=0;bagIndex=rows.Length==0?-1:rows[0];}
        Roll chosen=rows.Length==0?null:a.bag[bagIndex];
        int slot=chosen==null?bagSlot:config.Items[chosen.Item].Slot;
        var worn=slot<0?null:Worn(slot);
        if(bagCompare&&chosen!=null){
            Rect(0,0,640,360,new Color("050b12ed"));Box(21,13,598,333,Gold);
            T(Word("行囊   /   换装预览   /   ","Bag   /   Compare   /   ")+SlotName(slot),46,53,16,Gold);
            GearDetails(worn,36,69,282,191,Word("身上","Worn"),Jade);
            GearDetails(chosen,322,69,282,191,Word("候选","Candidate"),Gold);
            var impact=GearImpact(slot,chosen,out bool loss);
            CompareAffixes(worn,chosen);
            T(Word("箭头比较词缀原值","Arrows compare affix rolls"),485,52,11,Grey,true);
            T(impact,320,278,Fit(impact,13,530),loss?Red:Jade,true);
            Btn(ButtonKind.Return,Word("返回","Back"),46,286,110,CloseComparison);
            Btn(ButtonKind.Craft,Word("候选送灯炉","Rework"),165,286,124,()=>OpenCraft(chosen));
            Btn(ButtonKind.Primary,Word("换上 ","Equip ")+Gear[chosen.Item],386,286,206,()=>{
                if(bagIndex>=0&&bagIndex<a.bag.Count&&a.bag[bagIndex]==chosen)WearSelected();
                CloseComparison();
            });
            return;
        }
        Ledger(4);
        LedgerPanel(39,107,258,166,Gold);
        for(int i=0;i<6;i++){
            int filter=i==0?-1:SlotOrder[i-1];
            string name=i==0?Word("全部","All"):SlotName(filter);
            Btn(filter==bagSlot?ButtonKind.Secondary:ButtonKind.Quiet,(filter==bagSlot?"◆ ":"")+name,47+i*92,73,86,()=>FilterBag(filter));
        }
        int page=pos/PageSize;
        for(int j=0;j<PageSize&&page*PageSize+j<rows.Length;j++)BagCell(rows[page*PageSize+j],j);
        if(rows.Length==0)T(Word("暂无备用 · 试试其他部位","No spares · Try another slot"),168,175,11,Grey,true);
        if(chosen!=null){
            GearDetails(chosen,300,109,293,144,SlotName(slot),Gold);
            var impact=GearImpact(slot,chosen,out bool loss);
            T(impact,303,270,Fit(impact,11,286),loss?Red:Jade);
            Btn(ButtonKind.Primary,Word("比较穿戴","Compare"),457,282,135,()=>{bagCompare=true;cursor=0;buttons.Clear();});
        }else if(worn!=null)GearDetails(worn,300,109,293,148,Word("已穿戴","Worn"),Jade);
        else T(Word("拾取装备后可在此比较","Collect gear to compare"),420,176,13,Grey,true);
        if(chosen!=null)Btn(ButtonKind.Craft,Word("送灯炉","Rework"),259,282,105,()=>OpenCraft(chosen));
        else if(worn!=null&&EquippedRoll(slot)!=null)Btn(ButtonKind.Craft,Word("身上重铸","Rework worn"),259,282,105,()=>OpenCraft(worn));
        if(worn!=null){
            Btn(ButtonKind.Secondary,Word("卸身上","Remove"),369,282,83,()=>{SwapBag(-1,slot);buttons.Clear();});
        }
        if(chosen==null&&worn!=null){
            string remove=GearImpact(slot,null,out bool loss);
            T(remove,303,270,Fit(remove,11,286),loss?Red:Jade);
        }
        string quality=bagQuality<0?Word("品质 · 全部","All tiers"):L(config.Qualities[bagQuality].Name);
        Btn(ButtonKind.Secondary,quality,43,276,102,()=>{
            bagQuality=(bagQuality+2)%(config.Qualities.Length+1)-1;feedback="";buttons.Clear();
        });
        string[] sort={Word("原序","Default"),Word("按品质","Quality"),Word("按部位","Slot")};
        Btn(ButtonKind.Secondary,sort[bagOrder],148,276,99,()=>bagOrder=(bagOrder+1)%sort.Length);
        if(page>0)Btn(ButtonKind.Page,"◀",44,306,44,()=>{bagIndex=rows[(page-1)*PageSize];cursor=FirstBagRow;});
        if((page+1)*PageSize<rows.Length)Btn(ButtonKind.Page,"▶",92,306,44,()=>{bagIndex=rows[(page+1)*PageSize];cursor=FirstBagRow;});
        Btn(ButtonKind.Return,Word("返回","Back"),147,306,98,ReturnBag);
        string hint=feedback!=""?feedback:Demo?Word("练功房试配 · 不带出","Practice only"):
            Word("永久保留 · ","Gear kept · ")+(worn==null?Word("当前空位","Empty slot"):Word("身上 ","Worn ")+GearTitle(worn))+"   "+(pos+1).ToString()+"/"+rows.Length;
        T(rows.Length==0&&feedback==""?Word("选择部位可管理身上装备","Choose a slot to manage gear"):hint,254,326,Fit(hint,11,339),Grey);
    }
}
