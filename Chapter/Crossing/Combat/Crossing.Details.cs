using Godot;
using System;
using System.Linq;
using V = Godot.Vector2;
using C = Godot.Color;

public partial class Crossing
{
    string[] RelayNames;
    int Relay => near >= 0 && config.IsRelay(near) && a.done[near] ? near : -1;

    void OfferRetry(int site){
        site=config.RelayRank(site);
        if(a.proven||training||a.boss||(a.retried&(1<<site))!=0)return;
        a.retried|=1<<site;a.retryPending|=1<<site;
        a.relayCd[site]=Math.Min(a.relayCd[site],Rules.RelayRetry);
        string tip=KindOf(RelaySite(site))=="bridge"?Word("敌人蓄势或冲锋时放电","Discharge during windup or rush"):
            Word("落闸压中三敌或蓄势尸将","Trap three or a winding-up guard");
        Say(Word($"再试 · {Rules.RelayRetry}s · ",$"Retry in {Rules.RelayRetry}s · ")+tip);
    }
    // Relays are addressed by rank in cooldowns and retry flags; this maps a rank back to its site.
    int RelaySite(int rank)=>Enumerable.Range(0,config.Sites.Length).First(i=>config.IsRelay(i)&&config.RelayRank(i)==rank);
    void RetryWave(int rank){
        a.retryPending&=~(1<<rank);
        int site=RelaySite(rank);bool bridge=KindOf(site)=="bridge";
        if(training||a.boss||a.proven||a.p.DistanceTo(a.loc[site])>225)return;
        int count=bridge?1:Rules.BonusKills;
        for(int i=0;i<count;i++){
            V offset=bridge?new V(126,0):new V((i-(count-1)*.5f)*22,84);
            V spot=map.NearestFree(a.loc[site]+offset,10);
            if(spot.DistanceTo(a.p)<58)spot=map.NearestFree(a.loc[site]-offset,10);
            if(spot.DistanceTo(a.p)<48)continue;
            Spawn(bridge?kindRunner:kindHusk,spot);
            var echo=a.mobs[^1];echo.rehearsal=true;echo.expires=a.time+10;
            echo.cd=.65f;Pop(3,spot,38);
        }
        Say(bridge?Word("残影 · 冲锋亮线时放电","Echo · discharge during windup"):Word("残影 · 引入闸道再落闸","Echo · lure into the gate"));
    }
    void Discharge(int i)
    {
        int rank=config.RelayRank(i);
        if(a.relayCd[rank]>0) return;
        a.relayCd[rank]=24;
        V p=a.loc[i];
        if(KindOf(i)=="bridge") {
            Pop(3,p,225,0,.48f);
            foreach(var m in a.mobs) if(m.p.DistanceTo(p)<150 && m.hp>0) {
                if((m.k==kindRunner||Elite(m))&&(m.rush>0||m.wind>0)){m.rush=m.wind=0;m.stagger=Math.Max(m.stagger,Rules.StaggerSeconds);WinChallenge(p);}
                Flash(p,0,Jade,"",m.p); telemetry.Via("env",()=>Hit(m,38));
            }
            OfferRetry(rank);
        } else if(KindOf(i)=="lane") {
            // The barrier is dangerous to both sides.
            Gate(p,false);a.zones[^1].relayGate=true;
            Say(L("警报 · 离开红线，引敌入闸"));
        } else {
            Heal(22); a.mp=Math.Min(100,a.mp+30); Pop(3,p,145);
            Say(L("香火未熄 · 恢复生命与灵力"));
        }
        Sound(KindOf(i)=="shrine"?6:7);
        Flash(p,45,Jade,RelayNames[rank]);
    }
    void Hunt(float old)
    {
        if(old <= (a.waves==0?31:41) || a.wave>(a.waves==0?31:41)) return;
        V pos=a.p+new V(a.p.X<768?137:-137,a.p.Y<576?52:-52);

        Spawn(a.waves==0?3:4,map.NearestFree(pos,8));
        var m=a.mobs[^1];
        m.hp=m.max=(a.waves==0?95:135)*Threat.Health;
        a.lantern=m.id;a.huntUntil=a.time+Rules.HuntWindow;
        Say(Word($"猎灯 · {Rules.HuntWindow} 秒内解锁专精 · 灭灯缩潮 8 秒",$"Hunt in {Rules.HuntWindow}s for mastery · −8s tide"));
        Sound(5);
    }
    void OnSlain(Slain m)
    {
        a.bestChain=Math.Max(a.bestChain,++a.chain);
        if(a.chain%10==0) {
            Cue(3,1.58f,-3);
            a.coin+=3; Charge(5); Sound(6);
            Flash(a.p+V.Up*21,0,Gold,L("{0} 连斩 · 旧币 +3", a.chain));
        }
        a.chainTime=3;
        if(a.lantern==0 || m.Id!=a.lantern) return;
        a.lantern=0;if(a.huntUntil>0&&a.time<=a.huntUntil)WinChallenge(m.Position);
        if(LegacyReady("scout")){
            ArmDrop(m.Position,unchecked(a.seed+7919*m.Id));SpendLegacy();
            Flash(m.Position+V.Up*21,0,Gold,Word("传承 · 兵器","Legacy weapon"));
        }
        a.wave=Math.Max(.01f,a.wave-8);
        Charge(15); a.coin+=8; Pop(3,m.Position,105);
        Sound(6); Say(L("灯灭 · 隙潮缩短八秒   旧币 +8"));
    }
    void Riposte()
    {
        a.counter=0;
        Pop(0,a.p,156,a.aim.Angle(),.32f);
        Pop(3,a.p,140);
        float counter=Linked(config.Links[2])&&!Ranged?WeaponPower*EquippedWeapon.Damage:0;
        if(counter>0&&a.mobs.Any(m=>m.hp>0&&m.p.DistanceTo(a.p)<80+(Boss(m)?25:6))){
            float before=a.barrierHp;
            a.barrierHp=Math.Min(Stat("barrier"),before+Rules.CounterWard);
            if(a.barrierHp>before)Flash(a.p+V.Up*15,19,Jade,Word("返刃回盾 ","Riposte ward ")+$"+{a.barrierHp-before:0.#}");
        }
        Area(a.p,80,28+counter,true);
        Shoot(a.p,a.aim,3,26,375);
        Sound(5);
        Flash(a.p,0,Jade,L("返刃"));
    }
    void Details(float dt)
    {
        if((a.chainTime-=dt)<=0) a.chain=0;
        a.counter-=dt;
        if((a.cadence-=dt)<=0) a.beat=0;
        for(int i=0;i<a.relayCd.Length;i++){
            a.relayCd[i]=Math.Max(0,a.relayCd[i]-dt);
            if((a.retryPending&(1<<i))!=0&&a.relayCd[i]<=0)RetryWave(i);
        }
    }
    void Atmosphere()
    {
        for(int i=0;i<40;i++) {
            float t=motion+i*23;
            V p=new V((t*19+cam.X*.3f)%700-30,(i*47+t*8+cam.Y*.2f)%400-20);
            p.X+=Mathf.Sin(t)*9;
            DrawLine(p,p+new V(2+Mathf.Cos(t),1),a.boss?new C("ffc27895"):new C("ffebc655"));
        }
        if(a.hurt<.32f) {
            for(int j=0;j<9;j++) DrawRect(new Rect2(j*3,j*3,640-j*6,360-j*6),
                new C(Red,.33f*(1-a.hurt/.32f)*(1-j/9f)),false,3);
        }
        if(a.counter>0) {
            V p=a.p-cam;
            Orbit(p,25,Jade,a.counter/1.6f);
            T(L("攻击 · 返刃"),p.X,p.Y+39,11,Jade,true);
        }
        if(a.lantern!=0 && a.mobs.FirstOrDefault(m=>m.id==a.lantern && m.hp>0) is Mob target) {
            V pos=target.p-cam;
            Orbit(pos,22,Gold,0);
            V label=(pos+V.Up*34).Clamp(new V(45,76),new V(590,275));
            Wash(label.X-32,label.Y-14,64,20);
            T(L("持灯者"),label.X,label.Y,11,Gold,true);
            if(pos.DistanceTo(label)>50) DrawLine(label,label+label.DirectionTo(pos)*16,Gold,2);
        }
        if(a.hunter!=0 && a.mobs.FirstOrDefault(m=>m.id==a.hunter&&m.hp>0) is Mob keeper){
            V pos=keeper.p-cam;
            V at=pos.Clamp(new V(68,117),new V(572,262));
            if(pos.DistanceTo(at)>40){
                var dir=at.DirectionTo(pos);
                Wash(at.X-55,at.Y-14,110,21);
                T(Word("守印者 ","Keeper ")+(int)(keeper.p.DistanceTo(a.p)/16)+Word("格"," tiles"),at.X,at.Y,10,Gold,true);
                var tip=at+dir*58;
                DrawPolyline(new[]{tip-dir.Rotated(.5f)*8,tip,tip-dir.Rotated(-.5f)*8},Gold,2);
            }
        }
        if(a.chain>=3) {
            Wash(530,75,102,32);
            T(L("{0} 连斩", a.chain),580,95,14,Gold,true);
            Rect(550,100,60*a.chainTime/3,2,Jade);
        }
    }
    void DetailTests()
    {
        Begin(); ClearEnemies(); a.aim=V.Right; a.dashTime=.17f;
        Hurt(20); Hurt(20);
        if(a.counter<=0 || a.hp!=100 || a.charge!=8) throw new Exception("dodge");
        Spawn(kindHusk,a.p+V.Right*35); Attack(false);
        if(a.counter>0 || a.kills!=1) throw new Exception("counter");
        ClearEnemies(); a.wave=31; Hunt(31.1f);
        Hit(a.mobs[^1],500);
        if(a.wave!=23 || a.lantern!=0) throw new Exception("hunt");
        a.hp=40; a.done[2]=true; near=2; a.p=a.loc[2]; Interact(); Interact();
        if(a.hp!=62 || a.relayCd[2]<=0) throw new Exception("relay cooldown");
        Save();
        var copy=System.Text.Json.JsonSerializer.Deserialize<Profile>(FileAccess.GetFileAsString(PathSlot),json);
        if(copy.active.relayCd[2]!=24) throw new Exception("relay save");
        a.done[1]=true; near=1; Interact();
        if(!a.zones.Any(z=>z.kind==2)) throw new Exception("gate");
        ClearEnemies(); a.done[0]=true; near=0; Spawn(kindHusk,a.loc[0]); Interact();
        if(a.mobs[0].hp>0) throw new Exception("power");
        ClearEnemies(); Spawn(kindHusk,a.p); a.mobs[0].hp=17; a.hero=0; a.dashTime=.1f; EmitDashClose(); a.dashTime=0;
        int before=a.kills; Hit(a.mobs[0],14,true);
        if(a.kills!=before+1) throw new Exception("double reward");
        EnterBoss(); var boss=a.mobs[0];
        a.aim=V.Up; boss.wind=1; a.special=0; Attack(true);
        for(int i=0;i<40;i++) Projectiles(.02f);
        if(boss.wind>0 || boss.stagger<=0) throw new Exception("break");
        float hp=boss.hp; Hit(boss,20);
        if(Math.Abs(hp-boss.hp-27)>.01f) throw new Exception("vulnerable");
        if(ItemEffect(0)==ItemEffect(1)) throw new Exception("item stats");
        void InventoryKey(Key key)=>HandleInput(new InputEventKey{Keycode=key,Pressed=true});
        InventoryKey(Key.I);
        if(screen!="gear") throw new Exception("inventory");
        InventoryKey(Key.Escape);
        if(screen!="play") throw new Exception("inventory resume");
        for(int i=1;i<=3;i++){
            opt.weather=i;SetWeather();
            if(campMap.GetNode<CpuParticles2D>("MistRain").Visible!=(i==2) ||
               campMap.GetNode<CpuParticles2D>("SnowFar").Visible!=(i==3) ||
               campMap.GetNode<CpuParticles2D>("SnowNear").Visible!=(i==3)) throw new Exception("weather");
        }
        opt.weather=0;SetWeather();
        GD.Print("GEAR WEATHER PASS");
        GD.Print("COUNTER HUNT RELAYS BREAK PASS");
    }
}
