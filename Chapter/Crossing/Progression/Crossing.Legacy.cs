using Godot;
using System;
using System.Linq;
using Study=Customization.CrossingBalance.LegacyOption;

public partial class Crossing
{
    bool legacyOpen;
    string legacyNotice="";
    bool LegacyReady(string id,bool alternate=false)=>!Demo&&a.legacy==id&&a.alternate==alternate&&a.charges>0;
    void SpendLegacy(){
        if(Demo||a.charges<=0||profile.active!=a)return;
        a.charges--;
        profile.mastered.Add(a.legacy);
    }
    void SwapLegacyMode(string id){
        if(profile.active!=null||!profile.mastered.Contains(id)||profile.legacy!=id)return;
        bool prior=profile.variants.Contains(id);
        if(prior)profile.variants.Remove(id);else profile.variants.Add(id);
        if(!Save()){
            if(prior)profile.variants.Add(id);else profile.variants.Remove(id);
        }
        buttons.Clear();legacyNotice="";
    }
    string VariantText(string id)=>id switch{
        "salvage"=>Word("首次换纹半价，放弃免费磨砺","First etch half price instead of free polish"),
        "scribe"=>Word("首次改选术式或灵契免费，放弃重抽","First art change free instead of redraw"),
        _=>Word("首次合成免费，猎灯无额外兵器","First fusion free instead of a lantern weapon")
    };
    int EtchPrice=>LegacyReady("salvage",true)?Rules.EtchCost/2:Rules.EtchCost;
    int ArtPrice=>LegacyReady("scribe",true)?0:Rules.RespecCost;
    int FusionPrice=>LegacyReady("scout",true)?0:Rules.FusionCost;
    bool CanRedraw=>profile.redraw||LegacyReady("scribe");
    void OpenLegacy(){
        settings=legacyOpen=true;buttons.Clear();cursor=0;legacyNotice="";
    }
    void CloseLegacy(){
        settings=legacyOpen=false;buttons.Clear();cursor=0;
    }
    string LegacyLabel(Study study)=>Word(study.Name,study.English);
    string LegacyEffect(Study study)=>study.Id switch{
        "salvage"=>Word($"每局前 {study.Value} 次有效磨砺免费，换纹仍需旧币。",$"First {study.Value} successful polish free per run. Etching still costs coins."),
        "scribe"=>Word($"每局可重抽升级选项 {study.Value} 次，优先于消耗符。",$"{study.Value} free upgrade redraw per run, before using your token."),
        _=>Word($"每局前 {study.Value} 次猎杀持灯者，额外掉落一把兵器。",$"First {study.Value} lantern hunt per run drops an extra weapon.")
    };
    void PickLegacy(Study study){
        if(profile.active!=null)return;
        bool owned=profile.studies.Contains(study.Id);
        if(!owned&&profile.lamps<study.Cost){legacyNotice=L("灯芯不足");return;}
        string prior=profile.legacy;
        if(!owned){profile.lamps-=study.Cost;profile.studies.Add(study.Id);}
        profile.legacy=prior==study.Id?"":study.Id;
        if(!Save()){
            profile.legacy=prior;
            if(!owned){profile.lamps+=study.Cost;profile.studies.Remove(study.Id);}
            return;
        }
        Sound(6);legacyNotice=profile.legacy==""?Word("已卸下传承","Unequipped"):Word("下次远征 · ","Next run · ")+LegacyLabel(study);
    }
    void StartLegacy(){
        var study=Rules.Legacy.FirstOrDefault(s=>s.Id==profile.legacy&&profile.studies.Contains(s.Id));
        if(study==null)return;
        a.legacy=study.Id;a.alternate=profile.variants.Contains(study.Id);a.charges=a.alternate?1:study.Value;
    }
    void DrawLegacy(){
        Box(24,14,592,332,Gold);
        T(Word("归墟传承","Legacy"),53,49,17,Gold);
        T(Word("灯芯  ","Wicks  ")+profile.lamps,510,49,14,Gold,true);
        string tip=profile.active!=null?Word("远征进行中 · 结束后可切换","Finish the active run to switch"):
            Word("灯芯永久解锁 · 每局只带一项 · 已解锁可免费切换","Unlock once with wicks · one per run · switch freely between runs");
        T(tip,54,73,Fit(tip,12,519),Jade);
        int i=0;
        foreach(var study in Rules.Legacy){
            int y=87+i*55;
            bool equipped=profile.legacy==study.Id,known=profile.studies.Contains(study.Id);
            Color tint=equipped?Jade:known?Gold:Grey;
            PanelStrip(51,y,539,50,tint);
            Icon(new[]{13,24,19}[i++],new(75,y+24),31);
            string label=LegacyLabel(study)+(equipped?Word("  ◆ 已携带","  ◆ Active"):known?Word("   已解锁","   Owned"):"");
            T(label,101,y+19,Column(14,200),tint);
            bool alt=profile.variants.Contains(study.Id);
            string detail=alt?VariantText(study.Id):LegacyEffect(study);
            if(equipped&&profile.active==null&&profile.mastered.Contains(study.Id))Btn(ButtonKind.Quiet,alt?Word("恢复原式","Original"):Word("换传承分支","Variant"),309,y+1,120,()=>SwapLegacyMode(study.Id));T(detail,101,y+39,Fit(detail,12,332),Paper);
            string action=equipped?Word("卸下","Remove"):known?Word("携带","Equip"):Word("解锁  ","Unlock  ")+study.Cost;
            if(profile.active==null)Btn(known?ButtonKind.Secondary:ButtonKind.Craft,action,444,y+11,133,()=>PickLegacy(study),known||profile.lamps>=study.Cost);
            else if(profile.active.legacy==study.Id)T(Word("剩余 ","Uses left ")+profile.active.charges,504,y+29,11,Gold,true);
        }
        var selected=Rules.Legacy.FirstOrDefault(x=>x.Id==profile.legacy);
        if(selected!=null){
            string usage;
            if(!profile.mastered.Contains(selected.Id))usage=Word("成功使用一次后解锁分支 · ","Use once to unlock · ")+VariantText(selected.Id);
            else if(profile.variants.Contains(selected.Id))usage=LegacyEffect(selected);
            else usage=VariantText(selected.Id);
            usage=Word("备选 · ","Alternative · ")+usage;
            T(usage,53,287,Fit(usage,11,518),Paper);
        }
        string track=Word("工坊 ","Forge ")+(profile.forge?"◆":"5")+Word("    藏架 ","    Archive ")+(profile.library?"◆":"6")+
            Word("    通关 ","    Wins ")+profile.wins+"    "+TideName(HighestTide);
        T(track,53,271,Fit(track,11,518),Jade);
        string hint=legacyNotice!=""?legacyNotice:Word("前两处供电各得 1 灯芯 · 通关有额外奖励","First two power sites give one wick each · more for victory");
        T(hint,53,309,Fit(hint,11,367),Grey);
        Btn(ButtonKind.Return,Word("返回","Back"),444,291,133,CloseLegacy);
    }
}
