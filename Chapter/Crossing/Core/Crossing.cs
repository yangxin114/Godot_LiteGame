using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;
using V = Godot.Vector2;
using C = Godot.Color;

public partial class Crossing : Node2D
{
    const string Slot = "user://crossing1";
    const float W = 640, H = 360;
    static readonly V Center = new(320, 180), SizeMap = new(1536, 1152);
    static readonly C Ink=UI.GameTypography.Ink,Gold=UI.GameTypography.Gold,Paper=UI.GameTypography.Paper,Jade=UI.GameTypography.Jade,Red=new("ff6656"),Grey=UI.GameTypography.Grey;
    string[] Sites, Gear, Perks, Desc;
    int[] Icons;
    readonly JsonSerializerOptions json = new() { IncludeFields = true, Converters = { new VectorConverter() } };
    Profile profile = new();
    Run a = new();
    string screen = "camp", message = "";
    int hero, weapon, near = -1;
    double clock, notice;
    bool muted, testing;
    V cam;
    readonly List<Fx> fx = new();
    readonly CrossingTelemetry telemetry = new();

    readonly List<(V p, int k, float size)> scenery = new();
    readonly List<(Rect2 rect, string label, Action go)> buttons = new();
    Texture2D atlas, village, stroke;
    public override void _ExitTree()
    {
        kills.Unsubscribe(OnSlain);
        bed?.Stop();music?.Stop(); foreach (var voice in voices) voice?.Stop();
    }
    Font font;
    AudioStreamPlayer music;
    AudioStreamPlayer[] voices = new AudioStreamPlayer[8];
    string PathSlot => !testing?Slot:
        OS.GetEnvironment("TIANXI_TEST_DIR") is {Length:>0} dir ? System.IO.Path.Combine(dir,"crossing_test"):
        OS.GetCmdlineUserArgs().Contains("crossing-preview")?"user://crossing_preview":"user://crossing_test";
    public override void _Ready()
    {
        LoadCatalog(); InitCamp(); kills.Subscribe(OnSlain);
        LoadSheets(); Scale = V.One * 3; TextureFilter = TextureFilterEnum.Nearest;
        village = GD.Load<Texture2D>("res://Chapter/ink_village.png"); atlas = InkSheet(GD.Load<Texture2D>("res://Asserts/Crossing/props.png"));
        using var mask=brush.GetImage();
        mask.Convert(Image.Format.Rgba8);
        var bytes=mask.GetData();
        for(int i=0;i<bytes.Length;i+=4) bytes[i]=bytes[i+1]=bytes[i+2]=255;
        mask.SetData(mask.GetWidth(),mask.GetHeight(),false,Image.Format.Rgba8,bytes);
        stroke=ImageTexture.CreateFromImage(mask);
        font=UI.GameTypography.Face();displayFace=UI.GameTypography.Face(true);
        textPreview=OS.GetCmdlineUserArgs().Contains("crossing-preview");
        InitMap();
        music = new AudioStreamPlayer { Stream = GD.Load<AudioStream>("res://Chapter/music.wav"), VolumeDb = -15 };
        kitIcons=GD.Load<Texture2D>("res://Chapter/GearMarks.png");
        InitCues(); AddChild(music); music.Finished += () => music.Play();
        for (int i = 0; i < 8; i++) { voices[i] = new AudioStreamPlayer { Stream = GD.Load<AudioStream>($"res://Chapter/fx{i}.wav"), VolumeDb = -15 }; AddChild(voices[i]); }
        if(OS.GetCmdlineUserArgs().Contains("crossing-sound-test")){ CheckMix(); return; }
        if(OS.GetCmdlineUserArgs().Contains("crossing-l10n")){ L10n(OS.GetCmdlineUserArgs().Contains("--write")); return; }
        if(OS.GetCmdlineUserArgs().Contains("crossing-content")){ testing=true;LoadOptions();ContentReport(); return; }
        if(OS.GetCmdlineUserArgs().Contains("crossing-sim")){ LoadOptions();SimReport(); return; }
        testing = OS.GetCmdlineUserArgs().Contains("crossing-test");
        if (OS.GetCmdlineUserArgs().Contains("crossing-preview")) { testing = true; LoadOptions(); Preview(); return; }
        LoadOptions(); if (testing) { RandomSource.Seed(12345); try { CheckTypography(); MapTests(); SelfTest(); } catch(Exception e){GD.PrintErr(e);GetTree().Quit(1);} return; }

        if (DisplayServer.GetName() != "headless") { music.VolumeDb=-90; music.Play(); bed.Play(); }
        RestoreProfile();
        GetTree().AutoAcceptQuit = false;
    }
    public override void _Notification(int what)
    {
        if (what == NotificationWMCloseRequest && IsNodeReady()) { if(!Save())return; music.Stop(); foreach (var voice in voices) voice.Stop(); GetTree().CreateTimer(.15).Timeout += () => GetTree().Quit(); }
        if (what == NotificationWMWindowFocusOut && screen == "play" && a.pending == "") { queued=Intent.None;mapOpen=false; buttons.Clear(); screen = "pause"; }
    }
    void Sound(int i)
    {
        if (muted || testing || opt.sfx==0 || clock < nextSoundAt[i]) return;
        voices[i].PitchScale = i switch { 2 => 1.4f, 5 => .65f, 6 => 1.5f, 7 => .54f, _ => 1f }; voices[i].Play(); nextSoundAt[i]=clock+.07;
    }
    void Say(string s) { message = s; notice = clock + 3; }
    void Begin(bool resume = false)
    {
        pickupFeed.Clear();latestPickup=null;
        saveSealDrop=false;retired=false;unlockedTide=false;xpTime=rankTime=lastKill=-10;xpFrom=xpGain=0;
        map.SetActive(true); routePin=-2; pursuit.Reset();
        DetachActors();
        if (resume) a = profile.active;
        else
        {
            a = new() { depth=Math.Clamp(chosenTide,0,HighestTide), seed = (int)RandomSource.RangeInt(0,int.MaxValue), hero = hero, weapon = weapon, starter=weapon };
            a.hp=a.max=config.Actors[hero].Stats["hp"];
            RestoreWorkshop();
            a.loc=config.Sites.Select(x=>new V(x.X,x.Y)).ToArray();
            var rng = new Core.RandomService(); rng.Seed(a.seed);
            foreach (int i in config.LooseSites) a.loc[i] += new V(rng.RangeInt(-34, 35), rng.RangeInt(-34, 35));
            for (int i = 0; i < 3; i++) Spawn(kindHusk, a.p + new V(80 + i * 37, -65));
            Spawn(kindGuard, a.loc[Site("shrine")], true);
            a.stagedPaths=true;StartLegacy();SetRunGaze(profile.selectedGaze);profile.active = a;
        }
        // Every entry, fresh or resumed, starts the talent counters and marks over: returning to camp and quitting behave the same.
        ResetTalent();
        telemetry.Reset(a.time);
        scenery.Clear(); fx.Clear(); ClearStage(); near = -1; map.Reset();
        foreach(var pos in a.broken) map.BreakNear(pos,0,_=>{});
        if(!a.boss){
            a.p=map.NearestFree(a.p,9);
            foreach(var m in a.mobs)m.p=map.NearestFree(m.p,8);
            for(int i=0;i<a.loc.Length;i++) a.loc[i]=map.NearestFree(a.loc[i],12);
        }
        if(a.starter<0)a.starter=a.weapon;
        EnsureArm();
        InitializeArmTraits(resume);
        if(a.perks.Length<config.Perks.Length) Array.Resize(ref a.perks,config.Perks.Length);
        if(resume)RestoreGrowth();
        AttachActors();
        var random = new Core.RandomService(); random.Seed(a.seed);
        for (int i = 0; i < 67; i++)
        {
            V p = new(random.RangeInt(0,1536), random.RangeInt(0,1152));
            if (!map.IsRoad(p) && scenery.Count<27 && a.loc.All(x => x.DistanceTo(p) > 80) && p.DistanceTo(new V(760, 930)) > 36 && !map.Blocked(p, 24))
                scenery.Add((p, random.RangeInt(9, 12), random.RangeInt(19, 38)));
        }
        screen = "play"; PhaseCue(.93f); Say(resume ? L("远征继续") : L("左键攻击   {0} / 点击目标交互   {1} 地图", KeyName(8), KeyName(9)));
        Camera(); Save();
    }
    void End(bool win,bool abandon=false)
    {
        if (profile.active == null) return;
        SettleVow();RecordHonors(win);
        StoreWorkshop(win);
        if (testing) GD.Print(telemetry.Text);
        retired=abandon; after = abandon ? 0 : win ? 1.65f : 1.25f; profile.active = null;
        if (win) Victory(); else if(!abandon)profile.deaths++;
        profile.lamps += a.earned; profile.best = Math.Max(profile.best, a.kills);
        screen = win ? "win" : "dead"; PhaseCue(win?1.14f:.64f,win); Save();
    }
    void Camera() => cam = a.boss ? V.Zero : (a.p - Center).Clamp(V.Zero, SizeMap - Center * 2).Round();
    bool Has(int i) => a.perks[i] > 0;
    float Dmg => 1 + Rules.LevelDamage * (a.level - 1);
    int Active
    {
        get
        {
            foreach(var perk in config.Perks)
                if(Has(perk.Index) && !string.IsNullOrEmpty(perk.Skill)) return perk.Index;
            return -1;
        }
    }

    void Offer()
    {
        a.xp -= 100; a.level++; rankTime=clock; xpFrom=0; xpTime=-10;
        a.cards=RollChoices(false);
        queued=Intent.None; a.pending = "upgrade"; UpgradeOffered(); Cue(3,1.48f);
    }
    void Take(int id)
    {
        var link=config.Links.FirstOrDefault(r=>Completes(r,id));
        a.perks[id]++;
        if (id == 2) { a.max += PowerOf(2); Heal(30); }
        if (Has(0) && Has(6) && a.done[Site("shrine")]) a.wind = true;
        rankTime=clock; a.pending = ""; Save(); Say((a.level==3&&Secondary==null?KeyName(5)+Word(" 槽已开放 · 选术法 "," unlocked · Equip "):"")+(link==null?Perks[id]:LinkName(link))+"   "+Word($"研习余 {Points}  修行余 {TrainingPoints}",$"SP {Points}  Paths {TrainingPoints}")+"  ["+KeyName(12)+"]");
    }
    void Heal(float n){
        if(a.hp<=0||n<=0||!float.IsFinite(n))return;
        float hp=a.hp;a.hp=Math.Min(a.max,hp+n);a.restored+=a.hp-hp;
    }
    void Flash(V p, float r, C color, string text = "", V end = default) => fx.Add(new(p, end, r, color, clock + .23, text));
    void Tick(float dt)
    {
        map.SetActive(!a.boss); Details(dt); PlayerTick(dt); Pickup(dt);
        if (!a.boss) Populate(dt);
        foreach(var m in a.mobs)m.beforeMove=m.p;
        Enemies(dt); Projectiles(dt);
        MapCollide();
        foreach(var m in a.mobs){
            V travel=m.p-m.beforeMove;
            m.moving=travel.LengthSquared()>.04f;
            if(m.moving)m.facing=travel.Normalized();
        }
        foreach (var fallen in a.mobs) if (fallen.hp <= 0) Fall(fallen.k, fallen.p, fallen.p.DirectionTo(a.p));
        if (a.hp <= 0) { Fall(a.hero, a.p, facing); End(false); return; }
        if (a.boss && a.mobs[0].hp <= 0) { End(true); return; }
        a.mobs.RemoveAll(m => {
            if(m.hp>0 && (m.guard || m.id==a.hunter || m.id==a.lantern || m.p.DistanceTo(a.p)<=650)) return false;
            m.Release(); return true;
        });
        near = -1;
        if (!a.boss) for (int i = 0; i < a.loc.Length; i++) if ((config.IsRelay(i) || !a.done[i]) && a.p.DistanceTo(a.loc[i]) < 49) near = i;
        if (a.xp >= 100 && a.level < 8) Offer();
        CheckMilestones();
        if(saveSealDrop||honorDirty){saveSealDrop=honorDirty=false;Save();}
        Camera();
    }
    public override void _PhysicsProcess(double delta)
    {
        if(testing || settings || quitAsk || mapOpen || a.pending!="" || !(screen=="play"||training)) return;
        float dt=(float)Core.GameRoot.I.Time.PhysicsDelta;
        if(dt>0) { if(training) TrainingTick(dt); else Tick(dt); }
    }
    public override void _Process(double delta)
    {
        if (testing) return;
        clock += delta; UpdateHint((float)Math.Min(delta,.1)); Walk((float)Math.Min(delta,.04));
        if (!settings && !quitAsk && !mapOpen && ((screen == "play" && a.pending == "") || training || after > 0))
        {
            fx.RemoveAll(x => x.until < clock);
            float dt = (float)Math.Min(.04, delta);
            Motion(dt);
            hitStop = (float)Core.GameRoot.I.Time.HitstopRemaining;
        }
        QueueRedraw();
    }
    public override void _Draw()
    {
        hoveredStats=null;DrawGame();DrawStatHelp();
        DrawHonorToast();
        if(saveWarning!=""){
            Rect(100,0,440,20,Ink);
            T(saveWarning,320,15,11,Red,true);
        }
    }
    void DrawGame()
    {
        campMap.Visible=screen=="camp" && !settings && !quitAsk;
        map.SetActive(InVillage); map.Present(cam-QuakeOffset(), WorldShown && screen is not ("win" or "dead"), a.p);
        buttons.Clear();
        string id = title.ToString()+talk+screen + a.pending + a.level + settings + quitAsk + bagOpen;
        if (menuId != id) { menuId = id; cursor=screen=="play" && a.pending=="3" && (a.hunter>0||a.drops.Any(d=>d.gear!=null))?1:screen=="gear" && bagOpen && a.bag.Count>0?FirstBagRow:0; }
        if (after > 0) { World(); return; }
        if (settings || quitAsk) { Floor(); DrawOptions(); return; }
        if (previewTerrain) { map.Scale=V.One*.3125f; map.Position=new V(80,0); return; }
        if (mapOpen) { DrawMap(); return; }
        if (screen == "camp") Camp();
        else if (training) TrainingRoom();
        else if(screen=="gear" && gearReturn=="train"){TrainingRoom();DrawGear();}
        else
        {
            if (screen is "win" or "dead") Floor(); else World();
            if (screen != "play" || a.pending != "") Modal();
        }
        if (screen=="camp" && talk<0 && passage<=0 || screen=="pause")
        {
            Utilities();
        }
        DrawHint();
        if(fade>0) Rect(0,0,640,360,new C(Ink,fade));
        if (!OnSkills && clock < notice && (screen == "camp" || screen == "play" && a.pending == "")) T(message, 320, screen == "camp" ? 344 : 301, Column(12,490), Jade, true);
    }
}


