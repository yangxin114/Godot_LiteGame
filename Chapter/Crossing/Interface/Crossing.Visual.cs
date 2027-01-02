using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using V = Godot.Vector2;
using C = Godot.Color;

public partial class Crossing
{
    Texture2D particles;
    // Enemy sheets load at start; hero sheets load the first time a hero is drawn, so a large roster costs nothing until used.
    readonly Dictionary<int,Texture2D> sheetCache=new();
    Texture2D Sheet(int k){
        if(sheetCache.TryGetValue(k,out var sheet))return sheet;
        var actor=config.Actors[k];var raw=GD.Load<Texture2D>(actor.Sheet);
        if(raw==null || raw.GetWidth()!=256 || raw.GetHeight()!=(actor.Kind=="hero"?384:320))
            throw new InvalidOperationException($"Unexpected sheet dimensions: {actor.Id}");
        return sheetCache[k]=InkSheet(raw);
   }
    Texture2D[] actorSheets;
    record Body(int K, V P, V Dir, float At);
    record Burst(int Row, V P, float Angle, float Radius, float At, float Duration);
    readonly List<Body> bodies = new();
    readonly List<Burst> blasts = new();
    V facing = V.Right, swing = V.Right;
    float motion, hitStop, shake, after, actionTime, feedbackCd, sparkCd;
    bool mapOpen, walking;
    int cursor, pin = -1, hover = -1;
    string menuId = "";
    void LoadSheets()
    {
        Texture2D Get(string name) => GD.Load<Texture2D>("res://Chapter/" + name + ".png");
        paper=Get("paper"); book=Get("night_book"); brush=Get("brush"); hills=Get("refuge_night");
        tab=Get("night_tab"); focusTab=Get("night_focus");
        foreach(var actor in config.Actors)if(actor.Kind!="hero")Sheet(actor.Index);
        particles = Get("vfx");
    }
    void ClearStage()
    {
        nextQuake=0;receipt=null;queued=Intent.None;bodies.Clear(); blasts.Clear(); typeHits.Clear(); mapOpen = false; lootPin=null; pin = -1; weaponTime=0; after = shake = actionTime = hitStop = 0;
        facing = V.Right;
    }
    void Pop(int row, V pos, float radius, float angle = 0, float length = .29f)
    {
        if (blasts.Count >= 72) blasts.RemoveAt(0);
        blasts.Add(new(row, pos, angle, radius, motion, length));
    }
    double nextQuake;
    V QuakeOffset(){
        if(!opt.shake||shake<=0||mapOpen||screen!="play"||a.pending!="")return V.Zero;
        return (new V(Mathf.Cos(shake*5),Mathf.Sin(shake*7))*shake).Round();
    }
    void Impact(V pos, bool strong, bool direct, bool shakeHit=true, Element element=Element.Plain)
    {
        int row = ImpactRow(element);
        if (row < 0) TypeImpact(pos, element, strong, (pos - a.p).Angle());
        else Pop(row, pos, strong ? 52 : 29, (pos - a.p).Angle(), strong ? .23f : .16f);
        if (testing) return;
        if (sparkCd <= 0)
        {
            sparkCd = .082f;
            Cue(5,strong?.72f:1.06f+.04f*(a.kills%4),strong?-3:-6);
        }
        if(feedbackCd>0||!direct)return;
        feedbackCd = strong ? .135f : .085f;
        hitStop = strong ? .033f : .015f; Core.GameRoot.I.Time.RequestHitstop(hitStop); if(strong&&shakeHit&&opt.shake&&clock>=nextQuake){shake=opt.strongShake?3:1.65f;nextQuake=clock+.24;}
    }
    void Fall(int k, V pos, V dir)
    {
        bodies.Add(new(k, pos, dir, motion));
        if (bodies.Count > 90) bodies.RemoveAt(0);
        Pop(k == kindBloater || ActorRole(k)=="boss" ? 2 : 1, pos, ActorRole(k)=="boss" ? 136 : 48, 0, .38f);
    }
    void Frame(Texture2D sheet, int cell, V p, float size, bool flip, C tint, float angle = 0)
    {
        int cols = sheet.GetWidth() / 64;
        DrawSetTransform(p.Round(), angle, new V(flip ? -1 : 1, 1));
        DrawTextureRectRegion(sheet, new(-V.One * size / 2, V.One * size), new(cell % cols * 64, cell / cols * 64, 64, 64), tint);
        DrawSetTransform(V.Zero);
    }
    void Actor(int k, V pos, float size, V look, bool moving, float action, C tint)
    {
        int beat = (int)(motion * 8) % 2;
        bool vertical = Math.Abs(look.Y) > Math.Abs(look.X) * 1.5f;
        bool flip = look.X < 0;
        int cell = vertical ? (look.Y < 0 ? 2 : 3) : moving ? beat : 0;
        if(vertical)flip=false;
        bool attack = action > 0;
        if (attack) cell = Math.Clamp((int)((1 - action) * 4), 0, 3);
        if (attack && vertical) cell = (look.Y < 0 ? 0 : 2) + (action < .56f ? 1 : 0);
        V offset = action > 0 ? look * (action > .59f ? -3 : 4) : moving && ActorRole(k)=="hero" ? V.Up * beat : V.Zero;
        Frame(Sheet(k), (attack ? vertical ? 8 : 4 : 0) + cell, pos + offset, size * 1.12f, flip, tint);
    }
    void Remains()
    {
        foreach (var b in bodies)
        {
            float age = motion - b.At;
            float size = b.K == 7 ? 104 : b.K == 6 ? 59 : b.K < 2 ? 46 : 37;
            int frame = Math.Min(3, (int)(age / (b.K == 7 ? .2f : b.K == 5 ? .082f : .126f)));
            float value = frame == 3 ? .68f : 1;
            Frame(Sheet(b.K), 12 + frame, b.P - cam, size, b.Dir.X < 0, new C(value, value, value, Math.Clamp((7 - age) / 1.5f, 0, 1)));
        }
    }
    void Sparks()
    {
        foreach (var b in blasts)
        {
            float t = (motion - b.At) / b.Duration;
            if (t < 0 || t >= 1) continue;
            Frame(particles, b.Row * 4 + (int)(4 * t), b.P - cam, b.Radius, false, new C(1, 1, 1, 1 - .3f * t), b.Angle);
            if (b.Row != 1) continue;
            for (int j = -2; j <= 2; j++)
            {
                V v = V.Right.Rotated(b.Angle + j * .62f);
                V at = b.P - cam + v * (t * b.Radius * .78f) + V.Down * t * t * 9;
                DrawLine(at, at - v * (1 - t) * 8, j % 2 == 0 ? Gold : Paper, 1.6f);
            }
        DrawTypeHits();
        }
    }
    void Motion(float dt)
    {
        motion += dt;weaponTime-=dt; shake = Math.Max(0, shake - dt * 24); actionTime -= dt; feedbackCd -= dt; sparkCd -= dt;
        bodies.RemoveAll(b => motion - b.At >= 7);
        blasts.RemoveAll(b => motion - b.At >= b.Duration);
        if (after > 0) after = Math.Max(0, after - dt);
    }
    void DrawHero(V player)
    {

        WeaponTrail(player);
        V look = actionTime > 0 ? swing : a.dashTime > 0 ? a.dash : facing;
        if(actionTime>0 && a.dashTime<=0) {
            float progress=Math.Clamp(1-actionTime/.24f,0,1);
            float reach=Ranged ? -4*Mathf.Pow(1-progress,4) :
                (a.beat==0?7:4)*Mathf.Sin(progress*Mathf.Pi)*(1-progress);
            player+=(swing*reach).Round();
        }
        if (a.burst > 0 || a.dashTime > 0)
        {
            for (int i = 3; i >= 1; i--) Actor(a.hero, player - look * i * 7, 40, look, true, 0, new C(.4f, 1, .9f, .18f));
            DrawArc(player, 23, 0, Mathf.Tau, 32, Gold, 1.7f);
        }
        bool idle = !walking && actionTime <= 0 && a.dashTime <= 0;
        if (idle)
        {
            Stand(a.hero,player,46,a.immune>0?Red:Colors.White);
        }
        else Actor(a.hero, player, 40, look, walking, Math.Clamp(actionTime / .24f, 0, 1), a.immune > 0 ? new C(2, 1, 1) : Colors.White);
        if(Primary.Form=="rain"||Secondary?.Form=="rain"){
            var rain=Primary.Form=="rain"?Primary:Secondary;
            if((rain==Primary?a.q:a.e)<=0&&a.mp>=SkillCost(rain)&&!OnSkills)
                DrawArc(SkillPoint(rain,null).Value-cam,SkillArea(rain),0,Mathf.Tau,40,new Color(Jade,.6f),1);
        }
        if(a.emberUntil>a.time)DrawArc(player,26,0,Mathf.Tau*(a.emberUntil-a.time)/4,32,Gold,2);
        DrawArc(player, 20, a.aim.Angle() - .3f, a.aim.Angle() + .3f, 10, Jade, 2);
        if (Has(4)) for (int i = 0; i < 2; i++)
            {
                V blade = V.Right.Rotated(motion * 4 + i * Mathf.Pi);
                Frame(particles, 1, player + blade * 44, 29, false, Colors.White, blade.Angle());
            }
    }
    void VillageRadar(){
        var origin=new V(546,53);
        const float scale=80f/1536;
        Rect(543,50,86,66,new C("08171bd9"));
        DrawRect(new Rect2(origin,new V(80,60)),new C(Grey,.6f),false);
        V player=origin+a.p*scale;
        for(int i=0;i<a.loc.Length;i++){
            if(a.done[i]&&!config.IsRelay(i))continue;
            V point=origin+a.loc[i]*scale;
            DrawCircle(point,1.6f,config.IsRelay(i)?Jade:Gold);
        }
        if(HasRoute){
            V target=origin+RouteTarget*scale;
            DrawLine(player,target,new C(Gold,.8f));
            DrawCircle(target,3,Gold,false,1);
        }
        DrawCircle(player,3,Ink);
        DrawCircle(player,2,Colors.White);
        Rect(544,111,85,13,new C(Ink,.93f));
        T(KeyName(9)+L(" 区域图"),586,121,Column(10,80),Paper,true);
    }
    void DrawPanel()
    {
        Wash(-9,-1,210,64); Orbit(new(30,32),19,Gold,a.charge/100);
        Sprite(a.hero, new(30, 32), 42);
        T($"Lv.{a.level}  {L(config.Actors[a.hero].Name)}", 54, 21, Column(11,85), Paper);
        T($"{Math.Max(0, (int)Math.Ceiling(a.hp))}/{a.max:0.#}", 141, 21, Column(11,51), Gold);
        Bar(54, 26, 121, a.hp / a.max, a.hp<a.max*.25f?Red.Lightened(.2f+.19f*MathF.Sin((float)clock*6)):Red);
        Bar(54, 34, 121, a.mp / 100, Jade);
        Bar(54, 42, 121, a.burst > 0 ? a.burst / 8 : a.charge / 100, Gold);
        Experience();
        if(Stat("barrier")>0){
            Bar(54,49,121,a.barrierHp/Stat("barrier"),new C("80c9ff"));
            T($"{a.barrierHp:0.#}",178,54,9,new C("80c9ff"));
        }
        if(!training&&(Points>0||TrainingPoints>0||PendingArts)&&clock-xpTime>.72&&clock-rankTime>1.25){
            string growth="["+KeyName(12)+"] "+Word("术法 ","SP ")+Points+Word("  修行 ","  Paths ")+TrainingPoints+
                (PendingArts?Word("  ◆ 可选分支","  ◆ Branch"):"");
            T(growth,16,83,Fit(growth,10,184),Gold);
        }
        if(muted||opt.sfx==0) T(muted?Word("静音","Muted")+" ["+KeyName(10)+"]":Word("音效已关","SFX off"),16,96,11,Gold);
        for (int i = 1; i < 5; i++) Rect(54 + i * 24, 26, 1, 21, new("10191d88"));
        Wash(455,2,191,50);
        T((training?Word("演练  ","Drill  "):Word("荒村  ","Village  "))+TideName(Depth)+$"    {(int)a.time/60:00}:{(int)a.time%60:00}",470,23,Column(12,164),Paper);
        if(a.boss&&a.vow>=0){string task=VowTask(a.vow)+(a.vowDone?" ◆":"");T(task,470,38,Fit(task,10,162),a.vowDone?Gold:Jade);}
        else T(L("斩 {0}    旧币 {1}    灯芯 +{2}", a.kills, a.coin, a.earned), 470, 39, Column(11,163), Gold);
        Wash(190,5,271,40);
        if (a.boss)
        {
            var boss=a.mobs[0];
            T(a.zones.Any(z=>z.kind==7)?Word("骨鸣 · 撤离后反击","Echo · move then counter"):a.zones.Any(z=>z.kind==6)?Word("截江 · 进入青色横道","Crosscut · reach jade lane"):boss.volley>0?Word("骨雨 · 远离扇心","Bone rain · back away"):boss.stagger>0?Word("破势 · 伤害 +","Stagger · DMG +")+Percent(Rules.StaggerBonus) : boss.wind>0 ? a.special<=0?L("右键打断冲锋"):L("冲锋 · 闪避") :
                (boss.fracture>a.time?Word("裂骨 · ","Fracture · "):Word("骨甲 −","Armor −")+Percent(Rules.BoneGuard*(1-Stat("breach")))+" · ") + (a.guardPhase == 0 ? L("壹") : a.guardPhase==1?L("贰"):Word("叁 · 绝潮","III · Last tide")), 325, 23, Column(13,238), boss.wind>0?Gold:Paper, true);
            Bar(206, 29, 238, Math.Max(0, a.mobs[0].hp / a.mobs[0].max), Red);
        }
        else
        {
            T(a.wave > 0 ? L("隙潮 {0}   /   {1} 秒", a.waves + 1, Math.Ceiling(a.wave)) : a.waves == 2 ? L("总闸已开  ·  前往机房") : L("恢复供电  {0} / 2     怪潮  {1} / 2", Math.Min(2, a.cleared), a.waves), 325, 29, Column(13,246), Gold, true);
            if (near >= 0 && !OnSkills && NearbyGear()==null)
            {
                Box(207, 262, 226, 28, Jade);
                T(Relay>=0 ? (a.relayCd[config.RelayRank(near)]>0 ? L("{0}秒", Math.Ceiling(a.relayCd[config.RelayRank(near)])) : KeyName(8)+L(" / 左键"))+"  "+RelayNames[near] :
                    near == 2 && a.mobs.Any(m => m.guard) ? L("先击败铁甲尸将") : KeyName(8) + L(" / 左键   ") + (near == 0 && !a.barrier ? L("拆栅合闸") : Sites[near]), 320, 280, Column(12,202), Jade, true);
            }
            if (HasRoute)
            {
                V d=RouteTarget-a.p;
                V point = a.p - cam + d.Normalized() * 61;
                if(d.Length()>52){
                    point=point.Clamp(new V(73,88),new V(567,261));
                    T(L("{0}  {1}格", lootPin!=null?GearTitle(lootPin.gear):Sites[pin], (int)(d.Length() / 16)), point.X, point.Y, Column(11,140), lootPin!=null?Gold:Jade, true);
                }
            }
        }
        if(!a.boss&&!training)VillageRadar();
        if(!training){
            int y=109;
            void Status(string name,float remaining,C tone){
                if(remaining<=0)return;
                Rect(12,y-11,86,15,new C(Ink,.74f));
                T(name,16,y,Column(10,48),tone);
                T($"{remaining:0.0}s",65,y,Column(10,32),Paper);
                y+=16;
            }
            Status(Word("疾行","Haste"),a.haste,Jade);
            Status(Word("爆发","Burst"),a.burst,Gold);
            Status(Word("反击","Counter"),a.counter,Gold);
        }
        if(!training){
            for(int i=0;i<pickupFeed.Count;i++){
                var entry=pickupFeed[i];
                if(entry.until<=clock)break;
                int y=291-i*18;
                float opacity=(float)Math.Min(1,(entry.until-clock)*2);
                Rect(456,y-13,172,17,new C(Ink,opacity*.78f));
                T(entry.label,461,y,Column(10,162),new C(Jade,opacity));
            }
            Wash(0,307,162,42);
            Glyph(a.weapon,new(23,328),30);
            T(ArmName(a.arm)+" +"+a.arm.Forge,43,326,Column(11,110),QualityColor(a.arm));
            var combo=ComboFor(EquippedWeapon.Id);
            bool primed=a.comboUntil>a.time&&ComboSlot(a.comboArt);
            string label=Word(combo.Name,combo.English)+(primed?" "+(a.comboUntil-a.time).ToString("0.0")+"s":"");
            T(label,43,340,Column(10,112),primed?Jade:Grey);
        }
        Hotbar();
    }
    // Rebuild the sketch only when opening Tab or changing the pin. Gameplay is paused here.
    Prize lootPin;
    bool HasRoute=>lootPin!=null || pin>=0 && (config.IsRelay(pin) || !a.done[pin]);
    V RouteTarget=>lootPin!=null?lootPin.p:a.loc[pin];
    void MarkLoot(Prize target){
        lootPin=lootPin==target?null:target;
        pin=-1;routePin=-2;
    }
    void CycleLoot(){
        var items=a.drops.Where(d=>d.gear!=null).OrderBy(d=>d.p.DistanceSquaredTo(a.p)).ToList();
        if(items.Count==0)return;
        int next=items.IndexOf(lootPin)+1;
        MarkLoot(next==items.Count?null:items[next]);
    }
    int routePin = -2;
    readonly List<(Rect2 rect,C color)> mapCells = new();
    V[] mapRoute = Array.Empty<V>();
    void DrawRouteMap(V origin)
    {
        const float scale=400f/1536;
        Rect(origin.X,origin.Y,400,300,new("28383a"));
        if(routePin!=pin){
            routePin=pin;
            mapCells.Clear();
            mapRoute=Array.Empty<V>();
            var layer=map.GetNode<TileMapLayer>("Road");
            if(layer==null){routePin=-2;return;}
            V tile=layer.TileSet.TileSize;
            using var grid=new AStarGrid2D { Region=new Rect2I(Vector2I.Zero,(Vector2I)(SizeMap/tile)),
                CellSize=tile, Offset=tile/2, DiagonalMode=AStarGrid2D.DiagonalModeEnum.OnlyIfNoObstacles };
            grid.Update();
            foreach(var child in layer.GetParent().GetChildren()){
                if(child is not TileMapLayer cells || cells.Name=="Ground") continue;
                C color=cells.Name.ToString() switch{
                    "Road"=>new("66706a"),"Clutter"=>new("b79864"),"Props"=>new("172224"),_=>new("10191d")};
                foreach(var id in cells.GetUsedCells()){
                    V center=cells.MapToLocal(id);
                    mapCells.Add((new Rect2(origin+(center-tile/2)*scale,tile*scale+V.One*.25f),color));
                    if(cells.GetCellTileData(id)?.GetCollisionPolygonsCount(0)>0)
                        grid.SetPointSolid(id);
                }
            }
            if(HasRoute){
                var from=layer.LocalToMap(a.p);var to=layer.LocalToMap(RouteTarget);
                if(grid.IsInBoundsv(from)&&grid.IsInBoundsv(to)){
                    grid.SetPointSolid(from,false);
                    mapRoute=grid.GetPointPath(from,to).Select(p=>origin+p*scale).ToArray();
                }
            }
        }
        foreach(var cell in mapCells) DrawRect(cell.rect,cell.color);
        if(mapRoute.Length>1) DrawPolyline(mapRoute,lootPin==null?Jade:Gold,2);
    }

    void DrawMap()
    {
        Rect(0, 0, 640, 360, new("071015ef"));
        Box(12, 14, 414, 332, Gold);
        T(L("壹   /   荒村 · 过闸      区域图"), 24, 35, Column(16,338), Gold);
        T(L("北  ↑"), 377, 35, Column(11,42), Grey);
        V origin = new(19, 42);
        V Map(V p) => origin + p * (400f / 1536);
        DrawRouteMap(origin);
        Rect(19, 42, 400, 300, new("02151b54"));
        for (int i = 1; i < 8; i++) Rect(19 + i * 50, 42, 1, 300, new("f1d69426"));
        for (int i = 1; i < 6; i++) Rect(19, 42 + i * 50, 400, 1, new("f1d69426"));
        V me = Map(a.p);
        DrawRect(new(Map(cam), new V(640, 360) * (400f / 1536)), new("8cffe692"), false);

        foreach (var m in a.mobs) {
            DrawCircle(Map(m.p), Elite(m) ? 4 : 2, Red);
            if(a.hunter!=0 && a.hunter==m.id){Orbit(Map(m.p),9,Gold);T(Word("守印者","Keeper"),Map(m.p).X,Map(m.p).Y-11,10,Gold,true);}
            if(a.lantern!=0 && m.id==a.lantern) Orbit(Map(m.p),6,Gold,0);
        }
        for (int i = 0; i < 10; i++)
        {
            V at = Map(a.loc[i]); C c = a.done[i] ? Grey : i == hover ? Jade : i <= 3 ? Gold : Paper;
            DrawCircle(at, 12, Ink); DrawArc(at, 12, 0, Mathf.Tau, 24, c, 1);
            if(i<4) T(Sites[i][0].ToString(),at.X,at.Y+4,12,c,true);
            else Sprite(Icons[i], at, 21, c);
            string pointName=(a.done[i]?L("已"):pin==i?"◆":"")+Sites[i];
            float labelWidth=Math.Min(80,TextWidth(pointName,11)+8);
            float labelX=Math.Clamp(at.X,20+labelWidth/2,418-labelWidth/2);
            float labelY=at.Y>312?at.Y-16:at.Y+24;
            Rect(labelX-labelWidth/2,labelY-12,labelWidth,16,new C(Ink,.96f));
            T(pointName,labelX,labelY,Column(11,labelWidth-6),c,true);
        }
        int lootCount=0;
        foreach(var drop in a.drops){
            if(drop.gear==null)continue;
            lootCount++;
            V mark=Map(drop.p);
            DrawCircle(mark,5,Ink);
            T("◆",mark.X,mark.Y+3,9,Gold,true);
            if(drop==lootPin)Orbit(mark,8,Gold);
        }
        DrawCircle(me, 6, Jade); DrawCircle(me, 3, Ink); DrawLine(me, me + a.aim * 11, Jade, 2);
        Box(434, 14, 194, 332, Gold);
        T(L("远 征 路 线"), 450, 38, 17, Gold);
        T(L("供电 {0}/2   怪潮 {1}/2   {2}", Math.Min(2, a.cleared), a.waves, Safety), 450, 56, Column(11,164), Paper);
        for (int i = 0; i < 10; i++)
        {
            float y = 77 + i * 19;
            if (i == hover) Rect(441, y - 12, 179, 18, new("27524b"));
            T((i == pin ? "◆ " : "   ") + (config.IsRelay(i) && a.done[i]?RelayNames[config.RelayRank(i)]:Sites[i]), 448, y, Column(12,108), i == hover ? Jade : a.done[i] ? Grey : i < 4 ? Gold : Paper);
            T(a.done[i] ? config.IsRelay(i) ? a.relayCd[config.RelayRank(i)]>0 ? L("{0}秒", Math.Ceiling(a.relayCd[config.RelayRank(i)])) : L("可用") : L("完成") : i == 3 && a.waves < 2 ? L("封锁") : L("{0:0} 格", a.p.DistanceTo(a.loc[i]) / 16), 563, y, Column(11,54), Paper);
        }
        T(lootCount==0?L("青点 自己   红点 敌人"):Word("◆ 装备 ","◆ Loot ")+lootCount+"    "+KeyName(11)+Word(" 切换追踪"," cycle"),448,271,Column(11,168),lootCount==0?Jade:Gold);
        T(L("左键或交互键标记 / 取消"), 448, 291, Column(11,168), Gold);
        T(KeyName(9) + L(" / Esc 返回战斗"), 448, 311, Column(11,168), Paper);
        T(lootPin!=null?GearTitle(lootPin.gear):hover switch {
            7=>Word("随机四件 · 限购两件","4 wares · buy 2"),
            8=>Word("永久刻印 · 百骸追踪","Gaze · tracking gates"),
            0=>L("断桥通电后，可释放范围雷击"),
            1=>L("车道通电后，可诱敌入闸，注意躲避"),
            2=>L("古庙通电后，可恢复生命与灵力"),
            _=>a.lantern!=0?L("金圈为持灯者 · 击破缩短隙潮"):L("战斗已暂停")
        }, 448, 332, Column(11,168), Grey);
    }
}

