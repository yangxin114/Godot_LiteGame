using Godot;
using System;
using System.Linq;
using System.Collections.Generic;
using V = Godot.Vector2;
using C = Godot.Color;
public partial class Crossing
{
    Texture2D icons, paper, book, brush, hills;
    bool settings, quitAsk;
    int settingsPage;
    int rebind = -1;
    readonly Key[] defaults = { Key.W, Key.S, Key.A, Key.D, Key.Q, Key.E, Key.Space, Key.R, Key.F, Key.Tab, Key.M, Key.B, Key.I };
    string[] controls;
    readonly Vector2I[] sizes = { new(1280, 720), new(1600, 900), new(1920, 1080), new(2560, 1440) };
    class Options
    {
        public bool tips=true;
        public HashSet<string> seen=new();
        public bool strongShake; public int weather; public Key[] keys; public int music = 60, sfx = 80, res = 2; public string locale="zh"; public bool fullscreen = true, bars = true, shake = true, numbers = true, vsync = true;
    }
    Options opt = new();
    const string SettingsPath = "user://crossing_settings.json";
    void LoadOptions()
    {
        icons = GD.Load<Texture2D>("res://Chapter/marks.png");
        if (!testing && FileAccess.FileExists(SettingsPath))
        {
            try { opt = System.Text.Json.JsonSerializer.Deserialize<Options>(FileAccess.GetFileAsString(SettingsPath), json) ?? new(); }
            catch (Exception) { opt = new(); }
        }
        opt.seen??=new();
        opt.keys=NormalizeKeys(opt.keys);
        opt.res = Math.Clamp(opt.res, 0, 3);
        opt.weather=Math.Clamp(opt.weather,0,3);
        SetWeather();
        SetLanguage(opt.locale);
        ApplyOptions(true, false);
    }
    Key[] NormalizeKeys(Key[] saved){
        if(saved==null || saved.Length is not (11 or 13) || saved.Distinct().Count()!=saved.Length)
            return (Key[])defaults.Clone();
        // Preserve saved binding indices. Slot 5 formerly held the secondary spell.
        var keys=saved.ToList();
        if(keys[5]==Key.None)keys[5]=keys.Contains(Key.E)?defaults.First(k=>!keys.Contains(k)):Key.E;
        while(keys.Count<defaults.Length){
            var preferred=defaults[keys.Count];
            keys.Add(keys.Contains(preferred)?defaults.First(k=>!keys.Contains(k) && k is not (Key.B or Key.I)):preferred);
        }
        return keys.ToArray();
    }
    string KeyName(int i) => OS.GetKeycodeString(opt.keys[i]);
    V Movement() => controlsInput.Read(opt.keys);
    void ApplyOptions(bool video = false, bool save = true)
    {
        music.VolumeDb = -10 + Mathf.LinearToDb(Math.Max(.0001f, opt.music / 100f));
        foreach (var v in voices) v.VolumeDb = -7 + Mathf.LinearToDb(Math.Max(.0001f, opt.sfx / 100f));
        if (video && !testing && DisplayServer.GetName() != "headless")
        {
            DisplayServer.WindowSetMode(opt.fullscreen ? DisplayServer.WindowMode.Fullscreen : DisplayServer.WindowMode.Windowed);
            if (!opt.fullscreen)
            {
                var rect = DisplayServer.ScreenGetUsableRect();
                var size = sizes[opt.res];
                float factor = Math.Min(1, Math.Min((rect.Size.X - 16f) / size.X, (rect.Size.Y - 48f) / size.Y));
                size = (Vector2I)((V)size * factor);
                DisplayServer.WindowSetSize(size); DisplayServer.WindowSetPosition(rect.Position + (rect.Size - size) / 2);
            }
            DisplayServer.WindowSetVsyncMode(opt.vsync ? DisplayServer.VSyncMode.Enabled : DisplayServer.VSyncMode.Disabled);
        }
        if(save)StoreOptions();
    }
    void StoreOptions(){
        if(testing)return;
        using var file=FileAccess.Open(SettingsPath,FileAccess.ModeFlags.Write);
        file?.StoreString(System.Text.Json.JsonSerializer.Serialize(opt,json));
    }
    void DrawOptions()
    {
        Rect(0, 0, 640, 360, new("071015ee"));
        if(openLedger!=LedgerBook.None){DrawRecords();return;}
        if(legacyOpen){DrawLegacy();return;}
        if(guideBook){DrawGuide();return;}
        if (quitAsk)
        {
            Box(130, 101, 380, 155, Gold);
            T(L("离 开 天 隙"), 320, 138, 18, Gold, true); T(L("保留当前远征和营地进度。"), 320, 166, 12, Paper, true);
            Btn(ButtonKind.Return,L("取消"), 164, 194, 144, () => quitAsk = false);
            Btn(ButtonKind.ConfirmRisk,L("保存并退出"), 332, 194, 144, () => { if(!Save())return; music.Stop(); foreach (var v in voices) v.Stop(); GetTree().CreateTimer(.16).Timeout += () => GetTree().Quit(); }); return;
        }
        Box(32, 13, 576, 334, Gold); T(L("设 定   /   归 墟"), 55, 42, 18, Gold);
        T(L("左键或交互键切换    Esc 返回"), 392, 40, Column(11,198), Grey);
        int row=0;
        void Item(string label,Action f,bool video=false){
            Btn(ButtonKind.Option,label,54,109+row++*40,249,()=>{f();ApplyOptions(video);});
        }
        string On(bool enabled)=>enabled?L("开启"):L("关闭");
        string[] tabs={Word("画面","Display"),Word("声音","Audio"),Word("操作","Controls"),Word("游戏","Gameplay")};
        for(int j=0;j<tabs.Length;j++){
            int i=j,x=53+135*j;
            var r=new Rect2(x,57,130,30);
            if(settingsPage==i||cursor==buttons.Count)Rect(x,57,130,30,new Color(Gold,i==settingsPage?.18f:.08f));
            if(settingsPage==i)Rect(x+5,86,120,2,Gold);
            T(tabs[i],x+65,77,Column(13,123),settingsPage==i?Gold:Paper,true);
            buttons.Add((r,tabs[i],()=>{settingsPage=i;cursor=i;buttons.Clear();}));
        }
        void Note(string heading,params string[] lines){
            PanelStrip(323,109,256,151,Jade);
            T(heading,340,135,Column(15,226),Gold);
            for(int i=0;i<lines.Length;i++)T(lines[i],340,166+27*i,Fit(lines[i],12,226),Paper);
        }
        switch(settingsPage){
            case 0:
                Item(L("全屏    ")+On(opt.fullscreen),()=>opt.fullscreen=!opt.fullscreen,true);
                Item(L("窗口分辨率    {0} × {1}",sizes[opt.res].X,sizes[opt.res].Y),()=>{opt.res=(opt.res+1)%sizes.Length;opt.fullscreen=false;},true);
                Item(L("垂直同步    ")+On(opt.vsync),()=>opt.vsync=!opt.vsync,true);
                Item(Word("营地天气    ","Weather    ")+WeatherName(),()=>{opt.weather=(opt.weather+1)%4;SetWeather();});
                Note(Word("显示模式","Display mode"),opt.fullscreen?L("全屏    "):$"{sizes[opt.res].X} × {sizes[opt.res].Y}",
                    Word("切换分辨率会进入窗口模式","Resolution switches to windowed mode"),
                    Word("天气只影响归墟营地","Weather only affects the camp"));
                break;
            case 1:
                VolumeRow(false,112);VolumeRow(true,161);
                Btn(ButtonKind.Option,Word("静音    ","Mute    ")+On(muted),53,213,246,Silence);
                Note(Word("试听与静音","Audio preview"),Word("调节音效时播放拾取声","Adjust effects to preview pickup audio"),
                    Word("静音快捷键  ","Mute key   ")+KeyName(10),Word("音乐与音效可独立调节","Independent music and effect levels"));
                break;
            case 2:
                for(int j=0;j<defaults.Length;j++){
                    int i=j;
                    Btn(ButtonKind.Binding,controls[i],54+j%2*270,94+j/2*28,255,()=>rebind=i,keycap:rebind==i?L("按新键"):KeyName(i));
                }
                Btn(ButtonKind.Quiet,L("恢复默认按键"),52,297,149,()=>{opt.keys=(Key[])defaults.Clone();ApplyOptions();});
                break;
            case 3:
                Item(L("头顶血条    ")+On(opt.bars),()=>opt.bars=!opt.bars);
                Item(L("伤害数字    ")+On(opt.numbers),()=>opt.numbers=!opt.numbers);
                Item(Word("全屏震动    ","Screen shake    ")+(!opt.shake?L("关闭"):opt.strongShake?Word("强","Strong"):Word("轻","Light")),()=>{
                    if(!opt.shake){opt.shake=true;opt.strongShake=false;}
                    else if(opt.strongShake){opt.shake=false;opt.strongShake=false;}else opt.strongShake=true;
                });
                Btn(ButtonKind.Option,Word("引导提示    ","Hints    ")+On(opt.tips),54,229,249,ToggleTips);
                Btn(ButtonKind.Option,L("语言"),54,269,249,()=>{NextLanguage();ApplyOptions();});
                Note(Word("战斗可读性","Combat visibility"),Word("仅重击与受创触发","Heavy hits and damage only"),
                    Word("界面固定 · 可关闭震动","HUD stays fixed · optional shake"),
                    Word("行路手册可重看引导","Replay tips from the field guide"));
                break;
        }
        Btn(ButtonKind.Primary,L("返回游戏"),435,297,145,()=>settings=false);
    }
    void Icon(int n, V p, float z)
    {
        float unit = icons.GetWidth() / 8f;
        DrawTextureRectRegion(icons, new((p - V.One * z / 2).Round(), V.One * z), new(n % 8 * unit, n / 8 * unit, unit, unit));
    }
    static readonly Rect2 SkillBounds=new(203,302,234,53);
    bool OnSkills => previewTip || !previewWorld && (screen == "play" || training) && a.pending == "" && SkillBounds.HasPoint(GetLocalMousePosition());
    void Hotbar()
    {
        V mouse = previewWorld ? V.Zero : previewTip ? new V(301,322) : GetLocalMousePosition();
        Wash(192,302,256,55);
        void Slot(int i, int id, float cooldown, float total, string key, string label, string desc)
        {
            V p = new(225 + i * 38, 322);
            var r = new Rect2(p - V.One * 16, V.One * 32);
            if(i==0&&a.weapon>=2)Glyph(a.weapon,p,31);else Icon(id, p, 32);
            float duration=i==0?AttackInterval():i==2?SkillCooldown(Primary):i==3 && Secondary!=null?SkillCooldown(Secondary):total;
            float f = Math.Clamp(cooldown / Math.Max(.001f,duration), 0, 1);
            if (i == 4) { for (int j = 0; j < 2; j++) Rect(p.X - 13 + j * 14, p.Y + 15, 12, 2, j < a.rolls ? Jade : Grey); }
            if (f > 0)
            {
                int steps = (int)Math.Ceiling(f*48);
                V[] fan = new V[steps+2]; fan[0]=p;
                for(int j=0;j<=steps;j++) fan[j+1]=p+V.Up.Rotated(Mathf.Tau*f*j/steps)*15;
                if(f>=.999f) DrawCircle(p,15,new C("040911ca"));
                else if(f>.002f) DrawColoredPolygon(fan,new C("040911ca"));
            }
            if(i>=1&&i<=4&&cooldown>.05f&&(i!=4||a.rolls==0)&&(i!=3||Secondary!=null)){
                string seconds=cooldown<1?cooldown.ToString("0.0"):Math.Ceiling(cooldown).ToString();
                DrawCircle(p,10,new C("041014e8"));
                T(seconds,p.X,p.Y+4,12,Paper,true);
            }
            bool hover=r.HasPoint(mouse) && (screen=="play" || training) && a.pending=="";
            Orbit(p,16,hover?Jade:i==5?Gold:Paper.Darkened(.25f),1-f);
            if(i==5) {
                for(int tick=0;tick<12;tick++) {
                    V dir=V.Up.Rotated(tick*Mathf.Tau/12);
                    DrawLine(p+dir*18,p+dir*(tick%3==0?22:20),tick<12*(1-f)?Gold:Grey.Darkened(.45f));
                }
            }
            if(i<2&&a.comboUntil>a.time&&ComboSlot(a.comboArt)){
                var c=ComboFor(EquippedWeapon.Id);
                if(WeaponPattern(c.Weapon)=="bow"||i==(WeaponPattern(c.Weapon) is "rifle" or "hammer"?1:0)){
                    DrawCircle(p,17,Jade,false,1);
                    Rect(p.X-16,p.Y-19,32*Math.Clamp((a.comboUntil-a.time)/c.Window,0,1),2,Jade);
                }
            }
            var spell=i==2?Primary:i==3?Secondary:null;
            bool low=spell!=null&&a.mp<SkillCost(spell);
            if(low)DrawLine(p+new V(-11,15),p+new V(11,15),new C("ec936e"),2);
            var size = Fit(key,10,34); T(key, p.X, 350, size, low?new C("ec936e"):Grey, true);
            if (!hover) return;
            SkillNote(i,p.X,label,key,cooldown,total,desc);
        }
        bool gun = Ranged;
        Slot(0, EquippedWeapon.Icon, a.attack, EquippedWeapon.Interval, SlotKey(0), ArmName(a.arm), gun ? L("连射回灵 · 完美闪避后攻击返刃") : L("第三剑重扫 · 完美闪避后攻击返刃"));
        Slot(1, EquippedWeapon.SpecialIcon, a.special, EquippedWeapon.SpecialCooldown, SlotKey(1), a.weapon>=2?Word("武器技","Special"):gun ? L("贯穿") : L("剑气"), L("穿透敌群 · 打断冲锋蓄力，增伤 35%"));
        Slot(2,Primary.Icon,a.q,Primary.Data.Cooldown,SlotKey(2),L(Primary.Data.SkillName)+" Lv."+Rank(Primary),
            L("{0} 灵力 · {1}", SkillCost(Primary).ToString("0.#"), L(Primary.Data.Description)));
        var secondary=Secondary;
        Slot(3,secondary?.Icon??11,a.e,secondary?.Data.Cooldown??1,secondary==null?(a.level<3&&!Demo?"Lv3":KeyName(5)):SlotKey(3),
            secondary==null?L("未习得"):L(secondary.Data.SkillName)+" Lv."+Rank(secondary),secondary==null?Word("三级开放副术","Free trial at Lv3"):L("{0} 灵力 · {1}", SkillCost(secondary).ToString("0.#"),AutoHint(secondary)));
        Slot(4, 7, a.rolls == 2 ? 0 : a.roll * (a.rolls == 1 ? .5f : 1), DodgeTime, SlotKey(4), L("闪避"), L("短暂无敌 · 可用 ") + a.rolls + " / 2");
        Slot(5, 8, a.burst > 0 ? 0 : 100 - a.charge, 100, SlotKey(5), L("源质爆发"), L("持续 8 秒 · 提升攻速、移速和施法效率"));

    }
    void Drop(V p, bool prop = false)
    {
        if (a.drops.Count >= 60){int oldest=a.drops.FindIndex(d=>d.gear==null);if(oldest<0)return;a.drops.RemoveAt(oldest);}
        var pick=config.RollLoot(prop,RandomSource);
        a.drops.Add(new() { p=p, id=pick.Id, icon=pick.Icon });
    }
    Customization.CrossingCatalog.Loot LootFor(Prize p)
    {
        if(p.id!=null && config.LootById.TryGetValue(p.id,out var item)) return item;
        string legacy=p.icon switch { 13=>"health",14=>"spirit",15=>"chest",_=>"coin" };
        return config.LootById.GetValueOrDefault(legacy,config.LootById["coin"]);
    }
    void BreakAt(V point, float radius)
    {
        if (!InVillage) return;
        MapBreakNear(point,radius);
        foreach (var (p, k, z) in scenery)
        {
            if (p.DistanceTo(point) > radius + z * .3f || !a.broken.Add(p)) continue;
            Pop(1, p, z * 1.6f); Flash(p, z * .65f, Gold); Sound(7);
            if (RandomSource.NextDouble() < .6) Drop(p, true);
        }
    }
    Fx receipt;
    float receiptHp,receiptMp,receiptCharge,receiptCoin;
    void Pickup(float dt)
    {
        bool picked=false;
        float hp=a.hp,mp=a.mp,charge=a.charge;int coin=a.coin;
        for (int i = a.drops.Count - 1; i >= 0; i--)
        {
            var d = a.drops[i]; d.age+=dt;if(d.gear!=null)continue;d.t -= dt;
            if (d.t <= 0) { a.drops.RemoveAt(i); continue; }
            if (d.p.DistanceTo(a.p) < 95 && d.t < 15.7f && (a.boss || map.Line(d.p,a.p,1))) d.p = d.p.MoveToward(a.p, (190+Math.Max(0,95-d.p.DistanceTo(a.p))*3)*dt);
            if (d.p.DistanceTo(a.p) > 15 || d.t >= 15.7f) continue;
            a.drops.RemoveAt(i);
            var item=LootFor(d);
            if(item.Coins+item.Charge==0 && (item.Heal==0 || a.hp>=a.max) && (item.Mana==0 || a.mp>=100))
                item=config.LootById["coin"];
            Heal(item.Heal);a.mp=Math.Min(100,a.mp+item.Mana);
            a.coin+=item.Coins;Charge(item.Charge);
            picked=true;
        }
        if(!picked)return;
        // Keep one receipt for a cluster of pickups, showing effective gains only.
        bool merge=receipt!=null&&receipt.until-clock>.46;
        if(merge)fx.Remove(receipt);
        else receiptHp=receiptMp=receiptCharge=receiptCoin=0;
        receiptHp+=a.hp-hp;receiptMp+=a.mp-mp;receiptCoin+=a.coin-coin;receiptCharge+=a.charge-charge;
        var notes=new List<string>();
        void Gain(string label,float n){if(n>0)notes.Add(L(label,n.ToString("0.##")));}
        Gain("生命 +{0}",receiptHp);Gain("灵力 +{0}",receiptMp);
        Gain("旧币 +{0}",receiptCoin);Gain("源质 +{0}",receiptCharge);
        if(notes.Count==0)return;
        if(!merge){Cue(2,receiptCoin>0?1.42f:1.05f,-5);Pop(3,a.p,24);}
        receipt=new(a.p+V.Up*15,V.Zero,0,Jade,clock+.72,string.Join("  ",notes),.72f);
        fx.Add(receipt);
    }
    void Warning(Mob m, V p)
    {
        float rate = 1 - Math.Clamp(m.wind / config.Actors[m.k].Wind, 0, 1);
        C edge = rate > .8f ? Paper : Red;
        if (m.k == kindHusk || m.k == kindBloater)
        {
            float radius = m.k == kindBloater ? 52 : 34;
            if(m.k==kindBloater){
                for(int j=0;j<9;j++)DrawCircle(p+V.Right.Rotated(j*2.4f)*(12+22*rate),3+rate*3,new C(TypeInk(Element.Poison),.45f));
            }
            DrawCircle(p, radius, m.k==kindBloater?new C("aaba452e"):new C("e735282e")); DrawCircle(p, radius, edge, false, 2);
            DrawArc(p, radius - 4, -1.57f, -1.57f + 6.28f * rate, 40, Gold, 3);
        }
        else
        {
            float width = m.k == kindArcher ? 6 : Boss(m) ? 29 : 16;
            V end = p + m.dir * (m.k == kindRunner ? 82 : m.k == kindArcher ? 264 : 165), side = m.dir.Orthogonal() * width;
            DrawLine(p, end, new("f044354b"), width * 2);
            DrawLine(p + side, end + side, edge, 1); DrawLine(p - side, end - side, edge, 1);
            V tip = p.Lerp(end, rate);
            DrawPolyline(new[] { tip + side - m.dir * 8, tip, tip - side - m.dir * 8 }, Gold, 2);
        }
        if (rate > .65f) T("!", p.X, p.Y - 32, 16, edge, true);
    }
}
