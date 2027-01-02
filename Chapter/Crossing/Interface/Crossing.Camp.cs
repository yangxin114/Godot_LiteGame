using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using V=Godot.Vector2;
using C=Godot.Color;

public partial class Crossing
{
    AudioStreamPlayer bed;
    float mix=1;
    int[] conversations=new int[14];
    int lineIndex;
    string[][] dialogue;
    Texture2D people;
    Font brushFont;
    bool title=true;
    int talk=-1,approach=-1,closest=-1;
    V walker=new(397,302),view,goal,look=V.Down;
    bool travel;
    float stride,fade,hit;

    V[] spots,groundBorder;
    Node2D campMap;
    readonly string[] names={"守灯人","老铁匠","说书人","兵器师","观测者","教习","守碑人","纸傀师","游方医者","失序者","试剑桩","远征门","拾荒者","旧世猎人"};
    const int CampRoles=12;
    string Word(string zh,string en)=>opt.locale=="en"?en:L(zh);
    string Who(int i)=>i>=CampRoles?L(config.Heroes[i-CampRoles].Name):Word(names[i],new[]{"Keeper","Smith","Scholar","Armorer","Seer","Trainer","Warden","Puppeteer","Healer","Lost soul","Dummy","Depart"}[i]);
    // The active hero's stand is skipped while walking; Selected is the hero's position among playable heroes.
    int Selected=>profile.active?.hero??hero;
    int SelectedSlot=>config.Heroes.TakeWhile(h=>h.Index!=Selected).Count();
    int WeaponOf(int hero)=>config.WeaponById[config.Heroes[hero].Weapon].Index;
    ShaderMaterial air;
    CpuParticles2D gateSparks,footfall,trainingSparks;
    float steps,awakening,passage;
    readonly (V p,double until)[] ripples=new (V,double)[4];
    int footIndex;
    void Water(V offset){
        foreach(var ring in ripples){
            float remaining=(float)(ring.until-clock);
            if(remaining<=0)continue;
            DrawSetTransform(ring.p-offset,0,new V(1,.34f));
            DrawArc(V.Zero,4+(.6f-remaining)*21,.2f,5.6f,24,new C(Jade,remaining*.88f),1);
            DrawSetTransform(V.Zero);
        }
    }
    readonly Rect2 portal=new(604,90,104,150);
    bool GatePoint(V world)=>portal.HasPoint(world);
    // All four frames share a baseline. The blink lasts only the last tenth of a second.
    void Stand(int id,V p,float z,C tint)
    {
        float cycle=((float)clock+id*.86f)%3.2f;
        int frame=cycle switch { <.68f=>0, <1.23f=>1, <1.95f=>2, <2.52f=>1, <3.08f=>0, _=>3 };
        Frame(Sheet(id),20+frame,p,z,false,tint);
    }
    void InitCamp(){
        campMap=GetNode<Node2D>("Refuge");
        groundBorder=campMap.GetNode<Polygon2D>("Ground").Polygon;
        PlaceStands();
        var floor=campMap.GetNode<Sprite2D>("Plaza");
        air=(ShaderMaterial)floor.Material;
        gateSparks=campMap.GetNode<CpuParticles2D>("Awaken");
        trainingSparks=campMap.GetNode<CpuParticles2D>("Sparks");
        footfall=campMap.GetNode<CpuParticles2D>("Footfall");
        floor.Scale=new V(800,450)/floor.Texture.GetSize();
        people=InkSheet(GD.Load<Texture2D>("res://Chapter/people.png"));
        dialogue=System.Text.Json.JsonSerializer.Deserialize<string[][]>(Customization.JsonConfigLoader.ReadAllText("res://Data/Crossing/dialogue.json"));
        bed=new AudioStreamPlayer{Stream=GD.Load<AudioStream>("res://Chapter/refuge.wav"),VolumeDb=-18};
        AddChild(bed);
        bed.Finished+=()=>bed.Play();
        brushFont=UI.GameTypography.Brush();
    }
    // The first twelve Residents markers are camp roles in a fixed order; later markers are optional hero stands named after the hero Id.
    // Heroes without a marker get a stand east of the dummy; every hero is also reachable through the roster arrows in the dialogue.
    void PlaceStands(){
        var residents=campMap.GetNode("Residents");
        var stands=new Dictionary<string,V>();var roles=new V[CampRoles];
        for(int i=0;i<residents.GetChildCount();i++){
            var marker=residents.GetChild<Marker2D>(i);
            if(i<CampRoles)roles[i]=marker.Position;else stands[marker.Name.ToString().ToLowerInvariant()]=marker.Position;
        }
        spots=roles.Concat(config.Heroes.Select((h,i)=>stands.TryGetValue(h.Id,out var at)?at:new V(440+52*((i-2)%4),260+40*((i-2)/4%2)))).ToArray();
    }
    void ThroughGate(){
        gateSparks.Restart();Sound(5);passage=.68f;
        talk=-1; closest=-1;travel=false;stride=0;
        buttons.Clear();
    }
    void Depart(){
        talk=approach=-1;travel=false;fade=.5f;
        title=false;Begin(profile.active!=null);
    }
    void OpenCamp(int i){
        stride=0;travel=false;approach=-1;
        if(i==11)gateSparks.Restart();else TouchResident(i);
        if(i==10){
            trainingSparks.Restart();Sound(1);look=walker.DirectionTo(spots[i]);EnterTraining();return;
        }
        lineIndex=conversations[i]++;talk=i;cursor=0;buttons.Clear();Sound(6);
    }
    void CampClick(V mouse){
        if(title||talk>=0)return;
        goal=(mouse+view).Clamp(new V(113,224),new(682,410));travel=true;approach=-1;
        for(int i=0;i<spots.Length;i++){
            if(i==CampRoles+SelectedSlot||(mouse+view-spots[i]).Length()>26)continue;
            approach=i;goal=spots[i];break;
        }
        if(GatePoint(mouse+view)){ approach=11;goal=spots[11];gateSparks.Restart(); }
        Plan(goal);
    }
    void Walk(float dt){
        if(!testing){
            mix=Mathf.MoveToward(mix,screen=="camp"?1:0,dt*.8f);
            float volume=-10+Mathf.LinearToDb(Math.Max(.0001f,opt.music/100f));
            duck=Mathf.MoveToward(duck,clock<duckUntil?6:0,dt*12); volume-=duck;
            music.VolumeDb=volume+Mathf.LinearToDb(Math.Max(.0001f,1-mix));
            bed.VolumeDb=Mathf.MoveToward(bed.VolumeDb,volume+Mathf.LinearToDb(Math.Max(.0001f,mix))-(talk>=0?8:2),dt*48);
            bed.StreamPaused=muted;
        }
        fade=Math.Max(0,fade-dt);hit=Math.Max(0,hit-dt);
        if(screen!="camp")return;
        if(passage>0){
            passage=Math.Max(0,passage-dt);
            view=view.Lerp(new V(160,4),dt*6);
            air.SetShaderParameter("wake",1.0f);
            if(passage<=0)Depart();
            return;
        }
        bool nearGate=!title && (approach==11||talk==11||walker.DistanceTo(spots[11])<85||GatePoint(GetLocalMousePosition()+view));
        awakening=Mathf.MoveToward(awakening,nearGate?1:0,dt*2.5f);
        air.SetShaderParameter("wake",awakening);
        air.SetShaderParameter("pulse",talk==0?1f:0f);
        if(title||talk>=0||settings||quitAsk)return;
        StepCamp(dt);
        if(stride>0 && (steps-=dt)<=0){
            steps=.205f;
            footfall.Position=walker+new V(Mathf.Sin(stride)>0?4:-4,16);
            ripples[footIndex++%4]=(footfall.Position,clock+.6);
            footfall.Restart();
        }
        view=walker.Lerp(view+new V(320,240),Mathf.Exp(-dt*9))-new V(320,240);
        view=view.Clamp(V.Zero,new(160,90));
        int previous=closest;closest=-1;float best=49;
        for(int i=0;i<spots.Length;i++)if(i!=CampRoles+SelectedSlot&&walker.DistanceTo(spots[i])<best){closest=i;best=walker.DistanceTo(spots[i]);}
        if(closest>=0&&previous!=closest)TouchResident(closest);
    }
    void Resident(int i,V pos,float z){
        if(i>=CampRoles){Stand(config.Heroes[i-CampRoles].Index,pos,z*1.15f,Colors.White);return;}
        V unit=people.GetSize()/new V(4,3);
        Rect2 src=new(new V(i%4,i/4)*unit,unit);
        if(i<10)Breathe(people,src,pos,z,i);
        else DrawTextureRectRegion(people,new(pos-V.One*z/2,V.One*z),src);
    }
    void ScriptText(string str,float x,float y,int size,C c){
        V p=new(x-brushFont.GetStringSize(str,HorizontalAlignment.Left,-1,size).X/2,y);
        DrawString(brushFont,p+V.Down*2,str,HorizontalAlignment.Left,-1,size,Ink);
        DrawString(brushFont,p,str,HorizontalAlignment.Left,-1,size,c);
    }
    void Camp(){
        float t=(float)clock;
        V offset=title?V.Zero:view.Round();
        campMap.Scale=V.One*(title?.8f:1); campMap.Position=-offset;
        if(title){TitlePage();return;}
        Water(offset);
        Crowd(offset,t);
        if(passage>0){
            Rect(0,0,640,360,new C(Ink,Mathf.Clamp(1-passage*1.75f,0,1)));
            return;
        }
        Wash(9,3,168,44);
        ScriptText(Word("归 墟 营 地","Refuge"),93,23,18,Paper);
        T(Who(CampRoles+SelectedSlot)+"    ·    "+Word("灯芯 ","Wicks ")+profile.lamps,93,38,10,Gold,true);
        if(talk<0){
        Wash(124,320,392,40);
        T(closest<0?Word("青签交谈 · 灰锁待解","Jade: talk   Lock: unavailable"):KeyName(8)+" / "+L("左键")+"   "+Who(closest),261,344,11,Paper,true);
        Btn(ButtonKind.Secondary,Word("前往山门","To gate"),406,327,94,()=>CampClick(spots[11]-view));
        return;}
        buttons.Clear();
        int n=talk;
        Rect(0,0,640,360,new("080f18a5"));Box(108,77,424,208,Gold);
        if(n==11) {
            DrawTextureRectRegion(hills,new(125,112,112,134),new(hills.GetSize()*new V(.712f,.12f),hills.GetSize()*new V(.21f,.385f)));
            T(Word("壹 · 荒村","I · Crossing"),181,267,12,Gold,true);
        } else Resident(n,new(185,174),110);
        Copy(Who(n),248,111,262,TextRole.Heading);
        string[] zh={profile.deaths>0?"灯还亮着。歇一会再走吧。":"醒了？往东走，看见青光，就到山门了。","炉火一起，废铁也能有第二条命。","每个回来的人，都在这里留下一页。","兵器趁手，路才走得远。","那不是月亮。它也在看你。","进练功房，在行装里配好双术，再找木桩试招。","守住碑，便守住了名字。","我的纸人记得来时的路。","伤药救不了所有人。","有些裂隙，长在人心里。","","荒村 · 过闸   /   接通两路电源。"};
        string[] en={"Follow the lights east.","Feed the forge.","Every return leaves a page.","Pick your weapon.","It sees you.","Use the dummy to train and try skills.","Guard the names.","Paper remembers.","Herbs cannot save everyone.","A rift within.","","Crossing · Power two sites."};
        string line=n>=CampRoles?L(config.Heroes[n-CampRoles].Description):Word(zh[n],en[n]);
        if(n<6){
            var lines=dialogue[n];
            int slot=lineIndex%(lines.Length/2+1);
            if(slot>0)line=lines[(slot-1)*2+(opt.locale=="en"?1:0)];
            if(n==0&&profile.wins>0&&slot==0)line=Word("听，闸外的车声停了。你做到了。","The road is quiet. You did it.");
        }
        if(n==11){GateChoices();return;}
        if(lineIndex%4==0&&n<6)line=n switch{
            0=>Word("山门外的灯快灭了。带些灯芯回来，我替你续上前人的传承。","Bring back wicks from beyond the gate. I can rekindle a legacy for you."),
            1=>profile.forge?Word("三枚灯芯锻一枚重抽符，升级时用。","Three wicks forge a redraw token."):Word("五枚灯芯开炉，解锁巡游机和弹簧足具。","Five wicks unlock drone and boots."),
            2=>profile.library?Word("冰纹已经收录，升级时留意它。","Frost is now in the upgrade pool."):Word("六枚灯芯修复藏架，解锁冰纹。","Six wicks unlock Frost."),
            3=>profile.wins==0?Word("打赢百骸，再来挑出发兵器。","Defeat the boss to choose a weapon."):Word("点下方兵器，轮换出发装备。","Cycle your starting weapon below."),
            4=>Word("镜中有三道目光。力量越深，代价越重。","Three gazes. Each rank raises the cost."),
            _=>Word("练功房能试六种搭配，也能从头挑战百骸。","Try six builds or duel the boss in practice.")
        };
        Speech(line,248,136,266);
        

        bool locked=n>=7&&n<=9||n==13&&profile.wins==0;
        string note=locked?(n==13?L("过闸解锁猎人"):Word("后续章节开放","Future chapter")):n<6?Word("归墟居民  ·  ","Resident  ·  ")+Word(new[]{"传承","工坊","藏架","选兵","注视","训练"}[n],new[]{"Legacy","Forge","Archive","Arms","Gaze","Practice"}[n]):Word("最高击杀 ","Best ")+profile.best;
        Copy(note,248,190,260,locked?TextRole.Warning:TextRole.Label);
        void Choice(string text,Action go)=>Btn(ButtonKind.Primary,text,248,200,248,go);
        if(!locked){
            if(n==6)Choice(Word("查阅功业录","View feats"),()=>OpenBook(LedgerBook.Honors));
            else if(n==0)Choice(Word("选择归墟传承","Select legacy"),OpenLegacy);
            else if(n==4)Choice(Word("查看与切换注视","Manage gaze"),()=>OpenBook(LedgerBook.Gaze));
            else if(n==5)Choice(Word("进入练功房","Practice"),()=>OpenCamp(10));
            else if(n==1 && profile.forge){
                bool can=profile.active==null&&!profile.redraw&&profile.lamps>=3;
                string label=profile.redraw?Word("已备重抽符","Redraw ready"):profile.active!=null?L("远征结束后开放"):Word("升级重抽符 · 3 灯芯","Redraw token · 3 wicks")+$"  ({profile.lamps})";
                Choice(label,()=>{if(can)BuyRedraw();else Cue(3,.7f,-6);});
            }
            else if(n==2&&profile.library)Choice(Word("阅读术法手册","Skill guide"),()=>{OpenGuide();guidePage=2;});
            else if(n==1||n==2)Choice(n==1?profile.forge?L("工坊已开"):L("工坊 · 5 灯芯"):profile.library?L("藏架已开"):L("藏架 · 6 灯芯"),()=>{Unlock(n==1);talk=-1;});
            else if(n>=CampRoles&&profile.active==null)Choice(L("切换角色"),()=>{hero=config.Heroes[n-CampRoles].Index;weapon=WeaponOf(n-CampRoles);talk=-1;fade=.36f;});
            else if(n==3&&profile.wins>0&&profile.active==null)Choice(L(config.Weapons[(weapon+1)%config.Weapons.Length].Name),()=>{weapon=(weapon+1)%config.Weapons.Length;talk=-1;});
        }
        if(n>=CampRoles&&config.Heroes.Length>1){
            int Browse(int step)=>CampRoles+(n-CampRoles+step+config.Heroes.Length)%config.Heroes.Length;
            Btn(ButtonKind.Quiet,"‹",141,234,40,()=>talk=Browse(-1));
            Btn(ButtonKind.Quiet,"›",187,234,38,()=>talk=Browse(1));
        }
        if(n<6)Btn(ButtonKind.Quiet,Word("再聊聊","Talk"),141,234,84,()=>lineIndex=conversations[n]++);
        Btn(ButtonKind.Return,L("离开"),248,235,248,()=>talk=-1);
    }
}

