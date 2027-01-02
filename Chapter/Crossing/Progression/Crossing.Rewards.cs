using Godot;
using System;
using V=Godot.Vector2;
using C=Godot.Color;

public partial class Crossing
{
    void AimNow(){
        V delta=GetLocalMousePosition()+cam-a.p;
        if(delta.LengthSquared()>1)a.aim=delta.Normalized();
    }
    Texture2D kitIcons;
    void KitIcon(int item,V center,float size){
        int icon=config.Items[item].Icon;
        if(icon<0||icon>=6){ Icon(15,center,size);return; }
        var cell=kitIcons.GetSize()/new V(3,2);
        DrawTextureRectRegion(kitIcons,new Rect2(center-V.One*size/2,V.One*size),
            new Rect2(new V(icon%3,icon/3)*cell,cell));
    }

    double xpTime=-10, rankTime=-10, lastKill=-10;
    float xpFrom;
    int xpGain;
    float XpFill(){
        float progress=Math.Clamp((float)(clock-xpTime)*3.5f,0,1);
        return Mathf.Lerp(xpFrom,a.level>=8?100:Math.Min(100,a.xp),1-Mathf.Pow(1-progress,3));
    }
    void Earn(int n){
        n=Math.Min(n,(8-a.level)*100-a.xp);
        if(n<=0)return;
        xpFrom=XpFill();
        xpGain=clock-xpTime<.38?xpGain+n:n;
        xpTime=clock;a.xp+=n;
    }
    void KillReward(V at,int value){
        int before=a.xp;
        Earn(value);
        int gain=a.xp-before;
        if(clock-lastKill>.16){
            if(gain>0)fx.Add(new(at+new V(23,-21),V.Zero,0,Jade,clock+.55,"+"+gain+" XP",.55f));
            Cue(6,1.08f+.04f*Math.Min(a.chain,9),-8);
            lastKill=clock;
        }
    }
    void Experience(){
        float fill=XpFill();
        float pulse=Math.Clamp(1-(float)(clock-xpTime)/.72f,0,1);
        float up=Math.Clamp(1-(float)(clock-rankTime)/1.25f,0,1);
        Wash(0,48,199,30);
        string label=a.level>=8?Word("满级","MAX"):$"{Math.Min(100,a.xp)}/100";
        T("XP",16,67,10,Gold);
        Rect(37,60,100,6,Ink);
        if(fill>0)Rect(37,60,fill,6,Jade);
        if(pulse>0){
            float x=37+fill;
            Rect(37+xpFrom,60,Math.Max(0,fill-xpFrom),6,new C(Gold,pulse));
            Rect(x-1,58,2,10,new C(Paper,pulse));
            for(int i=0;i<7;i++){
                float t=1-pulse;
                Rect(x+Mathf.Cos(i*2.3f)*14*t,62-(8+i*2)*t,2,2,new C(Gold,pulse));
            }
            T("+"+xpGain+" XP",86,82-(1-pulse)*6,10,new C(Jade,pulse),true);
        }
        T(label,141,67,10,Paper);
        if(up>0){
            Rect(37,60,100,6,new C(Gold,up*up));
            DrawArc(new V(30,32),20+9*(1-up),0,Mathf.Tau,32,new C(Gold,up),2);
        }
    }
    void VolumeRow(bool effects,int y){
        int current=effects?opt.sfx:opt.music;
        void Set(int delta){
            int value=Math.Clamp(current+delta,0,100);
            if(effects)opt.sfx=value;else opt.music=value;
            ApplyOptions();
            if(effects && value>0)Cue(1,1.06f,-2);
        }
        Btn(ButtonKind.Step,"−",53,y,43,()=>Set(-10),current>0);Btn(ButtonKind.Step,"+",256,y,43,()=>Set(10),current<100);
        if(effects && muted)T(Word("静音中","Muted")+" ["+KeyName(10)+"]",173,264,11,Gold,true);
        string name=effects?Word("音效","Effects"):Word("音乐","Music");
        T(name+"   "+current+"%",176,y+13,11,current==0?Red:Paper,true);
        Bar(108,y+18,136,current/100f,effects?Jade:Gold);
    }
    void WearSelected(){
        if(bagIndex<0||bagIndex>=a.bag.Count)return;
        SwapBag(bagIndex,config.Items[a.bag[bagIndex].Item].Slot);
        buttons.Clear();
    }
    void BagRow(int index,int y){
        var roll=a.bag[index];
        var bounds=new Rect2(47,y,204,32);
        Inspect(roll,bounds);
        bool selected=index==bagIndex;
        var color=QualityColor(roll);
        if(selected||cursor==buttons.Count)Rect(47,y,204,32,new C(color,selected?.17f:.08f));
        Rect(47,y+3,selected?3:1,26,color);
        Rect(52,y+31,198,1,new C(Grey,.2f));
        KitIcon(roll.Item,new V(68,y+15),27);
        string label=(roll.Seal>0?"◆ "+SealName(roll.Seal)+" · ":"")+Gear[roll.Item];
        T(label,90,y+14,Fit(label,12,139),roll.Seal>0?Gold:color);
        string rarity=config.QualityOf(roll)?.Name;
        T((rarity==null?Word("基础","Base"):L(rarity))+"   "+roll.Affixes.Length+Word(" 词缀"," mods"),90,y+27,10,Grey);
        if(selected)T("◆",232,y+20,10,Gold);
        buttons.Add((bounds,GearTitle(roll),()=>{feedback="";bagIndex=index;bagCompare=true;cursor=0;buttons.Clear();Cue(3,1.55f,-9);}));
    }
}
