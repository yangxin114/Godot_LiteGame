using Godot;
using System;
using System.Linq;
using System.Collections.Generic;

public partial class Crossing
{
    enum LedgerBook { None, Honors, Gaze }
    LedgerBook openLedger;
    void OpenBook(LedgerBook target){
        openLedger=target;settings=target!=LedgerBook.None;cursor=0;buttons.Clear();
    }
    string GazeName(int n)=>n switch{
        0=>Word("赤瞳","Red eye"),1=>Word("听潮","Undertow"),2=>Word("石心","Stone heart"),_=>Word("未受注视","Unbound")
    };
    int GazePower(int id,int rank)=>Rules.GazeSteps[id].Power*rank;
    int GazeCost(int id,int rank)=>Rules.GazeSteps[id].Cost*rank;
    float GazeRate(int id)=>a.gaze==id?GazeCost(id,a.gazeRank)/100f:0;
    string GazeText(int n,int rank)=>n switch{
        0=>Word($"敌人半血以下增伤 {GazePower(n,rank)}%  ·  自身承伤 +{GazeCost(n,rank)}%",$"+{GazePower(n,rank)}% vs low HP  ·  take +{GazeCost(n,rank)}% damage"),
        1=>Word($"术法威力 +{GazePower(n,rank)}%  ·  自然回灵减慢 {GazeCost(n,rank)}%",$"+{GazePower(n,rank)}% spells  ·  −{GazeCost(n,rank)}% passive MP regen"),
        _=>Word($"灯盾容量 +{GazePower(n,rank)}  ·  闪避恢复时间 +{GazeCost(n,rank)}%",$"+{GazePower(n,rank)} shield  ·  +{GazeCost(n,rank)}% dodge recovery")
    };
    float GazeBonus(string key)=>a.gaze switch{
        1 when key=="skill_power"=>GazePower(1,a.gazeRank)/100f,2 when key=="barrier"=>GazePower(2,a.gazeRank),_=>0
    };
    int BoundRank(int id)=>id<0?0:profile.desiredRank<=0?profile.gazes[id]:Math.Min(profile.desiredRank,profile.gazes[id]);
    void SetRunGaze(int id){
        a.gaze=id;a.gazeRank=BoundRank(id);a.mirror=id>=0;
        a.barrierHp=Math.Min(a.barrierHp,Stat("barrier"));
    }
    string VowTask(int id)=>id switch{
        0=>Word("武器技打断百骸蓄势","Interrupt the boss"),
        1=>Word("走出骨鸣圈","Escape the echo"),
        _=>Word("截江时站入安全带，勿闪避","Walk into the safe lane")
    };
    void FinishVow(int id){
        if(Demo||!a.boss||a.vow!=id||a.vowDone||profile.active!=a)return;
        a.vowDone=true;saveSealDrop=true;
        Flash(a.p,40,Gold,Word("试炼达成 · 回营解锁","Trial complete"));
    }
    void SettleVow(){
        if(a.vow is <0 or >2||!a.vowDone)return;
        int id=a.vow;
        profile.gazes[id]=Math.Min(Rules.GazeCap,profile.gazes[id]+1);
        if(profile.selectedGaze==id)profile.desiredRank=a.gazeRank;
    }
    void BindGaze(int id){
        if(a.pending!=Site("mirror").ToString()||a.done[Site("mirror")]||Demo||profile.active!=a||id is <0 or >2)return;
        if(profile.gazes[id]==0)profile.gazes[id]=1;
        else if(profile.gazes[id]<Rules.GazeCap)a.vow=id;
        if(profile.selectedGaze!=id)profile.desiredRank=0;
        profile.selectedGaze=id;SetRunGaze(id);a.done[Site("mirror")]=true;a.pending="";
        CheckMilestones();Sound(6);Save();Say(a.vow>=0?VowTask(id):GazeName(id)+" "+a.gazeRank);
    }
    void ChooseGaze(int id){
        if(profile.active!=null||id is <0 or >2||profile.gazes[id]<=0)return;
        int prior=profile.selectedGaze,old=profile.desiredRank;profile.desiredRank=0;
        profile.selectedGaze=prior==id?-1:id;
        if(!Save()){profile.selectedGaze=prior;profile.desiredRank=old;}else Sound(6);
    }
    void DrawCampStatus(){
        Btn(ButtonKind.Quiet,Word("功业录 ","Feats ")+HonorCount+"/"+feats.Length,321,13,124,()=>OpenBook(LedgerBook.Honors));
        int id=profile.active?.gaze??profile.selectedGaze;
        string current=id<0?GazeName(-1):GazeName(id)+" "+(profile.active?.gazeRank??BoundRank(id));
        string label=Word("注视 · ","Gaze · ")+current;
        Wash(318,41,130,23);T(label,383,56,Fit(label,11,122),id<0?Grey:Gold,true);
    }
    void DrawRecords(){
        Box(24,14,592,332,Gold);
        bool honors=openLedger==LedgerBook.Honors;
        T(honors?Word("功业录  ·  ","Feats  ·  ")+HonorCount+"/"+feats.Length:Word("观测者  ·  照骨镜","Seer  ·  Mirror"),50,47,17,Gold);
        string intro=honors?Word("远征中自动记录，败退仍保留。试剑不计入功业。","Recorded on expeditions, even in defeat. Practice does not count."):
            Word("首次刻印得一阶。再访镜面接下试炼，达成后回营解锁下一阶。","First binding grants rank I. Complete a mirror trial to deepen it.");
        T(intro,50,71,Fit(intro,12,538),Paper);
        if(honors){
            for(int i=0;i<feats.Length;i++){
                var f=feats[i];bool earned=profile.honors.Contains(f.id);
                int x=50+i%2*271,y=81+i/2*44;
                PanelStrip(x,y,261,42,earned?Gold:Grey);
                Icon(earned?24:11,new(x+20,y+22),22);
                T(Word(f.name,f.en),x+39,y+18,Column(13,210),earned?Gold:Grey);
                string desc=Word(f.desc,f.info);T(desc,x+39,y+35,Fit(desc,11,214),Paper);
            }
        }else{
            for(int i=0;i<3;i++){
                int index=i,y=88+60*i,rank=profile.gazes[i];bool active=profile.selectedGaze==i;
                PanelStrip(49,y,540,55,active?Jade:Grey);
                if(active&&rank>1&&profile.active==null){
                    Btn(ButtonKind.Quiet,Word("调阶 ","Rank ")+BoundRank(i),330,y+3,98,()=>{int old=profile.desiredRank;profile.desiredRank=BoundRank(index)%rank+1;if(!Save())profile.desiredRank=old;});
                    rank=BoundRank(i);
                }
                T(GazeName(i)+$"   {rank}/{Rules.GazeCap}"+(active?Word("   ◆ 生效","   ◆ Active"):""),63,y+21,13,active?Jade:Gold);
                string label=(rank==0?Word("初阶 · ","I · "):"")+GazeText(i,Math.Max(1,rank));
                T(label,63,y+42,Fit(label,12,366),Paper);
                string action=rank==0?Word("尚未刻印","Unbound"):profile.active!=null?Word("远征中","In run"):active?Word("封存","Seal"):Word("启用","Equip");
                Btn(ButtonKind.Secondary,action,448,y+14,123,()=>ChooseGaze(index),rank>0&&profile.active==null);
            }
            T(Word("调阶 · 赤瞳追闸 / 听潮避骨鸣回灵 / 石心走入截江回盾","Red tracks · Echo restores MP · Crosscut restores ward"),50,284,Column(11,534),Grey);
        }
        Btn(ButtonKind.Return,Word("返回","Back"),460,298,126,()=>OpenBook(LedgerBook.None));
    }
    static readonly (string id,string name,string en,string desc,string info)[] feats={
        ("power","长夜初灯","Lightkeeper","接通一处电源","Power a site"),
        ("chain","百鬼辟易","Unbroken","单局连斩达到 30","Reach a chain of 30"),
        ("trap","借刀","Trap master","单局借闸门或火带击杀 10 敌","10 terrain kills in one run"),
        ("dodge","掠影","Afterimage","单局完美闪避 5 次","5 perfect dodges in one run"),
        ("interrupt","破阵","Breaker","打断一次蓄力冲锋","Interrupt a windup"),
        ("fusion","双刃归一","Reforged","完成一次兵器合成","Fuse two weapons"),
        ("mirror","镜中人","Reflected","接受照骨镜的注视","Accept a gaze"),
        ("react","初试连招","Confluence","首次用霜环消耗裂纹或用踏焰引燃生纹","Trigger a reaction"),
        ("plain","白刃过闸","Unbound","无注视击败百骸","Win without a gaze"),
        ("win","荒村过客","Crossing","击败百骸","Defeat the gatekeeper")
    };
    int HonorCount=>feats.Count(f=>profile.honors.Contains(f.id));
    readonly Queue<string> honorQueue=new();
    bool honorDirty;
    double honorUntil;
    string honorLabel="";
    void Grant(string id){
        if(!profile.honors.Add(id))return;
        honorDirty=true;
        honorQueue.Enqueue(id);
    }
    void CheckMilestones(){
        if(profile.active!=a||Demo)return;
        if(a.cleared>0)Grant("power");
        if(a.bestChain>=30)Grant("chain");
        if(a.terrainKills>=10)Grant("trap");
        if(a.dodges>=5)Grant("dodge");
        if(a.interrupts>0)Grant("interrupt");
        if(a.fusions>0)Grant("fusion");
        if(a.gaze>=0)Grant("mirror");
        if(a.reactions>0)Grant("react");
    }
    void RecordHonors(bool won){CheckMilestones();if(won){Grant("win");if(a.gaze<0)Grant("plain");}}
    void DrawHonorToast(){
        if(settings||mapOpen||quitAsk||screen is not ("play" or "camp")||a.pending!=""||talk>=0||title||a.boss&&screen=="play")return;
        if(clock>=honorUntil){
            if(!honorQueue.TryDequeue(out var id))return;
            var f=feats.First(x=>x.id==id);honorLabel=Word("功业达成 · ","Feat · ")+Word(f.name,f.en);
            honorUntil=clock+2;Cue(3,1.3f,-7);
        }
        Wash(451,74,181,26);T(honorLabel,541,91,Fit(honorLabel,11,166),Gold,true);
    }
}