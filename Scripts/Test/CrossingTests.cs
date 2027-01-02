using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;
using V = Godot.Vector2;
using C = Godot.Color;

public partial class Crossing
{
    bool previewTip, previewWorld, previewTerrain;
    void CheckTides(){
        profile=new Profile{wins=1};
        if(HighestTide!=1)throw new Exception("legacy unlock");
        profile=new Profile();
        chosenTide=4;Begin();
        if(Depth!=0)throw new Exception("locked tide");
        End(false);
        if(HighestTide!=0 || profile.lamps!=0)throw new Exception("loss unlocked tier");
        int total=0;
        for(int i=0;i<Tides.Length;i++){
            chosenTide=i;Begin();
            profile=JsonSerializer.Deserialize<Profile>(FileAccess.GetFileAsString(PathSlot),json);
            chosenTide=0;Begin(true);
            if(Depth!=i)throw new Exception("resume depth");
            a.earned=2;End(true);End(true);
            total+=Tides[i].Lamps+2;
            if(profile.lamps!=total || HighestTide!=Math.Min(i+1,Tides.Length-1))
                throw new Exception("unlock or payout");
        }
        chosenTide=0;Begin();a.shield=true;a.gear[0]=1;a.hurt=9;Hurt(20);
        if(a.hp!=89)throw new Exception("stacked mitigation");
        GD.Print("TIDES LOCK RESUME PAYOUT DEFENSE PASS");
    }
    void CheckTypography(){
        if(!DamageNumber("123!")||!DamageNumber("-30")||!DamageNumber("9")||DamageNumber("+8 XP")||DamageNumber("破势"))
            throw new System.Exception("Combat text classification");
        foreach(string label in new[]{"火焰伤害","Frost damage","护盾 +12%","Ctrl + Shift"}){
            var line=Fit(label,14,114);
            if(line.Size<10||line.Width!=114||TextWidth(label,line.Size)>114)throw new System.Exception("Text metrics "+label);
        }
        GD.Print("TYPOGRAPHY LABELS AND CRITS PASS");
    }
    // Exercise the real CanvasItem draw path and font metrics without GPU readback.
    async void LedgerAudit(){
        try{
            Begin();ClearEnemies();OpenGear();a.coin=87;
            Equip(0,Fixed(0,"rare",("stat_ward",.1f),("vital",12),("keen",.08f)));
            a.bag.Clear();a.bag.Add(Fixed(1,"fine",("vital",15),("keen",.07f)));
            a.arsenal.Add(NewArm(1,1,1));
            foreach(string locale in new[]{"zh","en"}){
                SetLanguage(locale);
                for(int i=0;i<20;i++){
                    selectedSlot=i==17?0:-1;armDetail=0;
                    Page(i switch{1 or 8 or 9 or 12 or 13 or 16=>1,14=>3,2=>2,3=>3,5=>5,_=>0});
                    bagOpen=i is 4 or 7 or 10 or 18;
                    if(i==18){
                        for(int n=a.bag.Count;n<20;n++)a.bag.Add(Fixed(n%config.Items.Length,"fine",("vital",12)));
                        bagIndex=16;
                    }
                    if(i==19){bagIndex=0;selectedSlot=4;}
                    if(i==7)bagCompare=true;
                    if(i==8)armIndex=1;
                    if(i is 12 or 13){
                        armIndex=1;armDetail=i-11;
                        var arm=CurrentArm;arm.Quality="legendary";FillTraits(arm,true);arm.Signature=SignatureId(arm,0);
                    }
                    if(i==14)statPage=Rules.StatGroups.Length-1;
                    if(i==15)showBuild=true;
                    if(i==16){
                        a.arsenal.Add(NewArm(config.WeaponById["bow"].Index,1,1));
                        a.arm.Forge=3;armIndex=a.arsenal.Count;
                    }
                    if(i==9)OpenForge();
                    if(i==10)OpenCraft(a.bag[0]);
                    previewPointer=i==6?new V(218,154):i==11?new V(220,96):V.Zero;
                    buttons.Clear();QueueRedraw();
                    await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
                    await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
                    if(locale=="zh"&&OS.GetCmdlineUserArgs().Contains("ledger-shots")){
                        await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
                        using var shot=GetViewport().GetTexture().GetImage();
                        shot.Resize(1280,720);
                        shot.SavePng($"res://.gpt-test/ledger-{i}.png");
                    }
                    if(buttons.Count==0||i==6&&hoverGear!=EquippedRoll(0)||i==11&&hoverGear!=a.arm)
                        throw new Exception($"Ledger draw failed {locale} {i}");
                    for(int j=0;j<buttons.Count;j++)
                        for(int k=0;k<j;k++)
                            if(buttons[j].rect.Intersection(buttons[k].rect).Area>0)
                                throw new Exception($"Overlapping actions {i}: {buttons[j].rect} {buttons[k].rect}");
                    foreach(var b in buttons)
                        if(!new Rect2(0,0,640,360).Encloses(b.rect))throw new Exception($"Outside ledger {i} {b.rect}");
                    if(i==18){
                        var target=a.bag[16];
                        var point=new V(115,133);
                        using var right=new InputEventMouseButton{ButtonIndex=MouseButton.Right,Pressed=true};
                        if(!ItemPress(point,right)||quickDetails==null||bagIndex!=16||!a.bag.Contains(target))
                            throw new Exception("Grid context selected wrong item");
                        CloseQuick();
                        QueueRedraw();
                        await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
                        await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
                        using var left=new InputEventMouseButton{ButtonIndex=MouseButton.Left,Pressed=true};
                        ItemPress(point,left);
                        if(!a.bag.Contains(target)||bagCompare)throw new Exception("Single click should only preview");
                        QueueRedraw();
                        await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
                        await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
                        left.DoubleClick=true;ItemPress(point,left);
                        if(EquippedRoll(config.Items[target.Item].Slot)!=target)throw new Exception("Double click did not equip grid item");
                        SwapBag(16,config.Items[target.Item].Slot);
                    }
                }
            }
            if(OS.GetCmdlineUserArgs().Contains("ledger-shots")){
                SetLanguage("zh");Begin();ClearEnemies();Camera();notice=fade=0;
                previewWorld=true;a.q=2.5f;previewPointer=null;
                QueueRedraw();
                await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
                using var hud=GetViewport().GetTexture().GetImage();
                hud.Resize(1280,720);
                hud.SavePng("res://.gpt-test/ledger-hud.png");
            }
            if(longLines.Count>0)throw new Exception($"Ledger font compression: {longLines.Count} lines");
            GD.Print("LEDGER AUDIT PASS");GetTree().Quit();
        }catch(Exception ex){GD.PrintErr(ex);GetTree().Quit(1);}
    }
    async void Preview()
    {
        if(OS.GetCmdlineUserArgs().Contains("ledger-audit")){LedgerAudit();return;}
        for (int i = 0; i < 111; i++)
        {
            if(i==34){Begin();profile.redraw=true;a.xp=100;Offer();clock+=1;}
            if(i==46){SetLanguage("zh");Page(3);Allocate("edge");Allocate("sight");Allocate("iron");Allocate("vow");}
            if(i==47)statPage=2;
            if(i==49){
                SetLanguage("zh");Page(0);a.coin=140;a.level=6;
                Equip(0,Fixed(0,"fine",("keen",.07f),("vital",10)));
                a.bag.Add(Fixed(0,"rare",("vital",18),("attuned",.12f),("keen",.1f)));
            }
            if(i==50)bagOpen=true;
            if(i==51)OpenCraft(a.bag[0]);
            if(i==52){Page(1);armIndex=1;OpenForge();}
            if(i==53){Page(2);a.ranks[Primary.Id]=4;a.branches[Primary.Id]=1;}
            if(i==54){SetLanguage("en");}
            if(i==56){SetLanguage("zh");Page(1);armIndex=1;OpenForge();CurrentArm.Forge=2;CurrentArm.Temper="gale";}
            if(i==59){screen="pause";cursor=0;}
            if(i==60){screen="confirm";}
            if(i==61){OpenGear();bagOpen=true;a.bag.Add(Fixed(0,"fine",("vital",14),("keen",.08f)));OpenCraft(a.bag[0]);Melt();}
            if(i==63){Page(1);OpenForge();}
            if(i==65){Page(0);Equip(0,Fixed(0,"rare",("vital",18),("attuned",.12f),("keen",.1f)));previewPointer=new V(218,154);}
            if(i==66){bagOpen=true;previewPointer=new V(130,125);}
            if(i==67){previewPointer=null;OpenCraft(EquippedRoll(0));modIndex=1;a.coin=90;}
            if(i==68){ShowRecipes(true);recipe=2;}
            if(i==69){SetLanguage("en");}
            if(i==70){SetLanguage("zh");Page(1);for(int n=1;n<6;n++)a.arsenal.Add(NewArm(n,n%3+1,n));armIndex=2;BeginFusion();}
            if(i==71){SetLanguage("en");SwapMaterials();}
            if(i==73){Page(0);bagOpen=true;previewPointer=null;SetLanguage("zh");}
            if(i==75){SetLanguage("zh");OpenGuide();guidePage=0;}
            if(i==76)guidePage=1;
            if(i==77){SetLanguage("en");guidePage=2;}
            if(i==78){CloseGuide();SetLanguage("zh");previewPointer=null;Begin();ClearEnemies();Camera();fade=0;notice=0;hintId="attack";previewWorld=true;a.perks[10]=1;}
            if(i==79){hintId="";settings=true;settingsPage=2;}
            if(i==80){settings=false;screen="camp";talk=-1;title=false;hintId="camp";}
            if(i==81){hintId="";screen="pause";}
            if(i==82){SetLanguage("en");OpenGuide();guidePage=1;}
            if(i==84){screen="camp";title=false;profile.active=null;profile.lamps=8;profile.studies.Add("scribe");profile.legacy="scribe";OpenLegacy();}
            if(i==85){CloseLegacy();settings=true;settingsPage=1;}
            if(i==86)settingsPage=3;
            if(i==87){settings=false;Begin();EnterBoss();fade=0;notice=0;var b=a.mobs[0];a.guardPhase=2;b.hp=b.max*.22f;StartCross(b);a.zones[^1].t=.85f;previewWorld=true;}
            if(i==88){OpenGear();Page(3);statPage=2;previewPointer=new V(361,119);}
            if(i==89){statPage=3;previewPointer=new V(87,219);}
            if(i==90){Page(0);bagOpen=true;a.bag.Add(Fixed(0,"fine",("stat_ward",.1f),("vital",12)));previewPointer=new V(337,157);}
            if(i==91){previewPointer=null;settings=true;settingsPage=2;SetLanguage("en");}
            if(i==92)settingsPage=0;
            if(i==93){settings=false;screen="camp";OpenLegacy();}
            if(i==94){CloseLegacy();SetLanguage("zh");}
            if(i==95){profile=new Profile();Begin();ClearEnemies();a.coin=66;a.hp=46;a.pending="7";fade=0;notice=0;previewPointer=null;}
            if(i==96){a.pending="8";}
            if(i==97){BindGaze(1);a.bestChain=36;CheckMilestones();screen="camp";OpenBook(LedgerBook.Honors);}
            if(i==98){OpenBook(LedgerBook.Gaze);}
            if(i==99){OpenBook(LedgerBook.None);screen="play";OpenGear();Page(3);statPage=4;previewPointer=new V(303,118);}
            if(i==100){previewPointer=null;Page(1);a.arsenal.Add(NewArm(1,1,1));a.arsenal.Add(NewArm(2,1,2));BeginFusion();}
            if(i==101){LeaveFusion();screen="play";EnterBoss();var b=a.mobs[0];b.fan=V.Down;a.guardPhase=1;VolleyTick(b,.1f);fade=0;notice=0;Camera();}
            if(i==103){OpenGuide();guidePage=4;}
            if(i==104){CloseGuide();OpenCamp(0);}
            if(i==105){talk=-1;settings=true;settingsPage=3;}
            if(i==106){settings=false;closest=0;TouchResident(0);touchTime=clock-.32;}
            if(i==107){Begin();OpenGear();Page(3);statPage=6;previewPointer=new V(315,212);}
            if(i==108){Page(2);previewPointer=new V(300,127);}
            if(i==109){SetLanguage("en");Page(3);statPage=6;previewPointer=new V(315,177);}
            if(i==110){screen="camp";title=true;previewPointer=null;}
            if(i==102){screen="camp";title=false;talk=-1;profile.active=null;view=new V(80,62);notice=0;honorQueue.Clear();honorUntil=0;}
            if(i==83){CloseGuide();SetLanguage("zh");}
            if(i==74){SetLanguage("en");previewPointer=new V(130,125);}
            if(i==72){SetLanguage("zh");LeaveFusion();Page(1);previewPointer=new V(109,152);}
            if(i==64){Page(3);Allocate("iron");}
            if(i==62){Page(3);cursor=7;}
            if(i==58){Begin();a.level=3;a.spent=2;a.ranks[Primary.Id]=2;ClearEnemies();Camera();notice=fade=0;xpTime=rankTime=-10;previewWorld=true;}
            if(i==57){Page(2);skillIndex=7;}
            if(i==55){Page(1);armIndex=1;OpenForge();}
            if(i==48){SetLanguage("en");statPage=1;}
            if(i==44){SetLanguage("en");}
            if(i==45){Page(1);armIndex=1;BeginFusion();ChooseMaterial(a.arsenal[1]);feedback="";}
            if(i==41){LeaveTraining();Begin();a.coin=120;a.level=5;fade=0;a.perks[10]=1;a.ranks["FireBallSkill"]=2;a.spent=1;for(int n=2;n<=5;n++)a.arsenal.Add(NewArm(n,n%3+1,n%3+1)); OpenGear();}
            if(i==42){Page(1);armIndex=1;BeginFusion();ChooseMaterial(a.arsenal[1]);feedback="";}
            if(i==43){Page(2);skillIndex=7;}
            if(i==40){a.pending="";EnterTraining();CyclePreset();CyclePreset();CyclePreset();strikeIn=.46f;fade=0;notice=0;}
            if(i==38){Begin();var marked=Fixed(0,"rare",("vital",18),("attuned",.12f),("keen",.1f));marked.Seal=2;a.bag.Add(marked);OpenGear();bagOpen=true;}
            if(i==39){Begin();a.perks[0]=1;a.level=2;a.xp=100;Offer();clock+=1;}
            if(i==35){a.pending="";near=5;Interact();}
            if(i==36){AcceptHunt();a.p=a.loc[5];Camera();a.wave=32;notice=0;}
            if(i==37){EnterBoss();var boss=a.mobs[0];a.guardPhase=1;StartVolley(boss);boss.volley=.51f;}
            if(i==33){Begin();ClearEnemies();ScatterGear(a.p+new V(240,-210),91);ScatterGear(a.p+new V(-240,-124),49);CycleLoot();mapOpen=true;hover=0;notice=0;}
            if(i==30){screen="play";a.pending="3";ScatterGear(a.p,3);notice=0;}
            if(i==31){a.pending="";a.hitsTaken=5;a.dodges=6;a.bestChain=37;a.kills=181;a.time=121;a.level=7;a.earned=2;a.hp=12;a.hurt=3;Hurt(20,Danger.Rupture);End(false);after=0;}
            if(i==32){Begin();a.kills=230;a.bestChain=50;a.hitsTaken=4;a.dodges=9;a.level=8;a.time=126;a.earned=2;profile.wins=0;profile.unlockedTide=0;End(true);after=0;}
            if(i==28){
                map.Scale=V.One;Begin();ClearEnemies();Camera();notice=0;
                ScatterGear(a.p,3,Fixed(0,"rare",("vital",18),("attuned",.12f),("keen",.1f)));
                a.drops[0].age=1;previewWorld=true;
            }
            if(i==29){
                CollectGear();Equip(0,Fixed(1,"fine",("flowing",.08f),("vital",10)));
                a.bag.Add(Fixed(3,"common",("keen",.05f)));
                foreach(int item in new[]{2,4,5})a.bag.Add(Fixed(item,"common",("keen",.05f)));
                OpenGear();bagOpen=true;
            }
            previewTerrain=i==27;
            if(i==25 || i==26){
                if(i==25){SetLanguage("zh");Begin();ClearEnemies();notice=0;}
                cam=i==25?new V(472,139):new V(0,748);
                a.p=cam+Center;
            }
            if(i==20 || i==24){
                screen="camp";talk=-1;opt.weather=i==20?3:2;SetWeather();QueueRedraw();
                await ToSignal(GetTree().CreateTimer(.45),SceneTreeTimer.SignalName.Timeout);
            }
            if(i==21){EnterTraining();fade=0;notice=0;}
            if(i==22){
                Equip(0,Fixed(0,"rare",("vital",18),("attuned",.13f),("expansive",.12f)));
                Equip(1,Fixed(3,"fine",("flowing",.09f),("frugal",.1f)));
                Equip(2,Fixed(4,"common",("keen",.06f)));OpenGear();
            }
            if(i==23){SetLanguage("en");}
            if(i==16){settings=false;title=false;view=new(80,62);SetLanguage("zh");} if(i==17)OpenCamp(13); if(i==18)OpenCamp(0); if(i==19){profile.active=null;OpenCamp(11);}
            if(i==12) { SetLanguage("en"); Begin(); Camera(); }
            if(i==13) {a.xp=100;Offer();}
            if(i==14) { a.pending=""; profile.active=null; screen="camp"; notice=0; }
            if(i==15) settings=true;
            if(i==11) { EnterBoss(); a.mobs[0].wind=.75f; a.mobs[0].dir=V.Down; }
            if(i==9) { previewTip=false; previewWorld=true; Begin(); a.wave=31; Hunt(31.1f);  a.chain=8; a.chainTime=2; a.counter=1.3f; Camera(); }
            if(i==10) { a.p=a.loc[2]; ClearEnemies(); a.lantern=0; a.chain=0; a.counter=0; a.done[2]=true; near=2; Camera(); notice=0; }
            if(i==8) { settings=false; previewTip=true; }
            if (i == 5) { Motion(.65f); }
            if (i == 6) { a.xp=100; Offer(); }
            if (i == 7) { a.pending = ""; settings = true; }
            if (i == 3) { Begin(); mapOpen = true; hover = 1; pin = 1; }
            if (i == 4) { mapOpen = false; a.q = 3; Drop(a.p + V.Left * 55); a.mobs[0].wind = .3f; Attack(false); Motion(.12f); a.xp=46; KillReward(a.p+V.Right*60,8); xpTime=clock-.15; Fall(2, a.p + new V(65, 15), V.Right); }
            if (i == 1) { Begin(); Camera(); }
            if (i == 2) { EnterBoss(); Gate(new V(105, 180), false); }
            QueueRedraw();
            await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            using var preview = GetViewport().GetTexture().GetImage(); if(previewTerrain){
                using var full=preview.GetRegion(new Rect2I(preview.GetWidth()/8,0,preview.GetWidth()*3/4,preview.GetHeight()));
                full.SavePng("res://.gpt-test/snap27.png");continue;
            }
            preview.Resize(800,450); preview.SavePng("res://.gpt-test/snap" + i + ".png");
            if(OS.GetCmdlineUserArgs().Contains("type-audit")){
                string lang=opt.locale;double until=notice;
                SetLanguage(lang=="en"?"zh":"en");notice=until;QueueRedraw();
                await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
                using var other=GetViewport().GetTexture().GetImage();
                other.Resize(800,450);other.SavePng($"res://.gpt-test/alt{i}.png");
                SetLanguage(lang);notice=until;
            }
        }
        GetTree().Quit();
    }
    void ClickTests()
    {
        Begin(); buttons.Clear(); a.p=a.loc[6]; Camera(); near=6;
        void Click(V pos,bool pressed=true) => HandleInput(new InputEventMouseButton {
            ButtonIndex=MouseButton.Left, Position=GetGlobalTransformWithCanvas()*pos, Pressed=pressed });
        Click(a.p-cam);
        if(!consumedLeft || a.pending!="6" || a.attack>0) throw new Exception("site click");
        buttons.Add((new Rect2(100,100,100,40),"choice",()=>a.pending=""));
        Click(new(120,110));
        if(!consumedLeft || a.pending!="") throw new Exception("choice click");
        Click(V.Zero,false);
        if(consumedLeft) throw new Exception("left release");
        Click(new(320,275));
        if(a.pending!="6") throw new Exception("prompt click");
        a.pending=""; mapOpen=true; Click(new(465,72)); mapOpen=false;
        if(pin!=0) throw new Exception("map click");
        Click(new(500,180));
        if(consumedLeft || a.attack<=0) throw new Exception("left attack");
        if(Core.GameRoot.I.Entities.Count!=a.mobs.Count+1 || !a.Node.IsStarted)
            throw new Exception("entity lifecycle");
        Skill(false); float remaining=a.q;
        Save(); profile=JsonSerializer.Deserialize<Profile>(FileAccess.GetFileAsString(PathSlot),json);
        Begin(true);
        if(remaining<=0 || timers.Remaining("Q")!=remaining || a.p!=a.loc[6]) throw new Exception("restore");
        DetachActors();
        if(Core.GameRoot.I.Entities.Count!=0) throw new Exception("entity cleanup");
        Begin(); ClearEnemies(); a.mp=100; a.hp=40; a.perks[11]=1;
        Skill(true);
        if(a.hp!=70 || a.mp!=80 || a.e!=Secondary.Data.Cooldown) throw new Exception("registry heal");
        a.gear[1]=2;
        if(EquippedValue("move_bonus")!=.1f) throw new Exception("item");
        if(LootFor(new Prize{icon=13}).Id!="health") throw new Exception("legacy loot");
        DetachActors();
        SetLanguage("en");
        if(L("断桥")!="Bridge" || L("隙潮 {0}   /   {1} 秒",1,5)!="Surge 1   /   5s") throw new Exception("English");
        SetLanguage("zh");
        if(L("断桥")!="断桥") throw new Exception("Chinese");
        GD.Print("LEFT INPUT ENTITIES COOLDOWNS LANGUAGE PASS");
    }
    void SelfTest()
    {
        try
        {
            map.SetActive(true);
            int checkedTiles=0;
            foreach(var name in new[]{"Walls","Props","Clutter"}){
                var obstacles=map.GetNode<TileMapLayer>(name);
                foreach(var cell in obstacles.GetUsedCells()){
                    if(obstacles.GetCellTileData(cell).GetCollisionPolygonsCount(0)==0) continue;
                    if(!map.Blocked(obstacles.MapToLocal(cell),2)) throw new Exception($"missing collision {name} {cell}");
                    checkedTiles++;
                }
            }
            foreach(var cue in cues)if(cue.Stream==null || cue.Stream.GetLength()<.1)throw new Exception("missing cue");
            GD.Print("AUDIO STREAMS PASS");
            GD.Print($"TILE COLLIDERS {checkedTiles} PASS");
            Begin(); a.barrier = true; Power(0); Power(1);
            // Include first-kill XP independently of random passive upgrades.
            Hit(a.mobs[0],100);
            for (int i = 0; i < 6500; i++)
            {
                a.hp = 100; Tick(1f / 60);
                if (a.pending == "upgrade") Take(a.cards[0]);
            }
            if (a.waves != 2 || a.level != 8) throw new Exception($"waves {a.waves}, lv {a.level}");
            Save(); profile = JsonSerializer.Deserialize<Profile>(FileAccess.GetFileAsString(PathSlot), json);
            Begin(true); EnterBoss();
            for (int i = 0; i < 5000 && screen == "play"; i++)
            {
                a.hp = 100; a.aim = a.p.DirectionTo(a.mobs[0].p); a.weapon = 1; Attack(false); Tick(1f / 60);
            }
            if (screen != "win" || profile.lamps != 5) throw new Exception("boss");
            Begin(); a.hp = 0; Tick(.016f);
            if (screen != "dead" || profile.active != null) throw new Exception("death");
            Begin(); a.hp = 60; a.mp = 0; a.rolls = 0; Hurt(8);
            if (a.hp != 52) throw new Exception("damage");
            a.seed = -123; near = 4; Interact(); if (a.stock < 0) throw new Exception("gear"); a.pending = ""; ClearEnemies(); Spawn(2, a.p + V.Right * 26); a.aim = V.Right; Attack(false);
            if (a.mp != 2 || a.mobs[0].hp >= 20) throw new Exception("zero mana");
            a.immune = 0; a.dashTime = .17f; Hurt(50);
            if (a.hp != 52 || !a.perfect) throw new Exception("dash");
            a.dashTime = 0; a.hp = 2; Hurt(6); Tick(.016f);
            if (screen != "dead") throw new Exception("fatal hit");
            // Unassisted damage model: short sword, no health overrides, scripted route.
            int victories = 0;
            for (int trial = 0; trial < 10; trial++)
            {
                profile.unlockedTide=4;
                // Repeat the first three starts without dodge for a paired comparison.
                bool noDodge=trial>=7;
                int startSeed=7420+(noDodge?trial-7:trial);
                RandomSource.Seed(startSeed);
                chosenTide=trial<3 || noDodge?0:trial-2;
                Begin(); int waypoint = 0; float low=a.hp;
                int hits=0;
                for (int frame = 0; frame < 60 * 320 && screen == "play"; frame++)
                {
                    if (a.pending == "upgrade")
                    {
                        int[] priority = { 0, 4, 5, 2, 3, 6, 9, 13 };
                        Take(priority.FirstOrDefault(i => a.cards.Contains(i), a.cards[0]));
                    }
                    if (a.mobs.Count > 0)
                    {
                        Mob target = a.mobs.MinBy(m => m.p.DistanceTo(a.p));
                        a.aim = a.p.DirectionTo(target.p);
                        Attack(false); Attack(true); Skill(false);
                    }
                    if (a.charge >= 100) { a.burst = 8; a.charge = 0; }
                    V goal = a.boss ? a.mobs[0].p : a.loc[waypoint];
                    V step = a.p.DirectionTo(goal);
                    if (a.boss)
                    {
                        foreach (var z in a.zones) if(z.kind==6)step=Math.Abs(a.p.Y-z.p.Y)<z.r-5?V.Zero:a.p.Y<z.p.Y?V.Down:V.Up;
                            else if (z.kind > 1 && Math.Abs(a.p.X - z.p.X) < z.r + 10)
                                step = a.p.X < 213 ? V.Right : a.p.X > 426 ? V.Left : a.p.X > 320 ? V.Left : V.Right;
                    }
                    else if (a.p.DistanceTo(goal) < 32)
                    {
                        if (waypoint == 0 || waypoint == 1) { near = waypoint; Interact(); if (a.done[waypoint]) waypoint = waypoint == 0 ? 1 : 3; }
                        else if (waypoint == 3 && a.waves == 2 && a.xp < 100) { near = 3; Interact(); EnterBoss(); }
                        else step = V.Zero;
                    }
                    if (waypoint == 3 && !a.boss && a.waves < 2)
                        step = a.p.DirectionTo(new V(775, 585) + V.Right.Rotated(a.time * .56f) * 200);
                    bool danger = a.mobs.Any(m => m.wind > 0 && m.wind < .09f && a.p.DistanceTo(m.p) < 90)
                        || a.shots.Any(s => s.kind == 2 && s.p.DistanceTo(a.p) < 22)
                        || a.zones.Any(z => z.kind > 1 && z.t < .09f && (z.kind==6?Math.Abs(z.p.Y-a.p.Y)>z.r:Math.Abs(z.p.X - a.p.X) < z.r));
                    if (!noDodge && danger && a.rolls > 0 && a.dashTime <= 0)
                    {
                        if (a.rolls == 2) a.roll = 3;
                        a.rolls--; a.dashTime = .18f; a.perfect = false; a.dash = step == V.Zero ? a.aim : step;
                    }
                    if (a.dashTime <= 0) a.p += step * 1.7f;
                    float hp=a.hp;
                    Tick(1f / 60);
                    if(a.hp<hp)hits++;
                    low=Math.Min(low,a.hp);
                }
                GD.Print($"Trial {trial} depth={Depth} seed={startSeed} dodge={!noDodge} hits={hits} low={low} {screen} hp={a.hp} time={a.time} kills={a.kills} boss={a.boss}");
                if (trial<3 && screen == "win") victories++;
            }
            chosenTide=0;
            void KeyPress(Key code) => HandleInput(new InputEventKey { Pressed = true, Keycode = code });
            Begin();
            a.p = a.loc[0]; near = 0; KeyPress(Key.F);
            if (!a.barrier || !a.done[0]) throw new Exception("F gate");
            KeyPress(Key.Tab); KeyPress(Key.Down); KeyPress(Key.F);
            if (pin != 1 || !mapOpen) throw new Exception("map pin");
            KeyPress(Key.Tab); near = 6; KeyPress(Key.F);
            if (a.pending != "6") throw new Exception("F event");
            buttons.Clear(); buttons.Add((default, "test", () => a.done[6] = true)); cursor = 0;
            KeyPress(Key.F); if (!a.done[6]) throw new Exception("F confirm");
            Fall(5, a.p, V.Right); Motion(6); if (bodies.Count == 0) throw new Exception("corpse missing");
            Motion(2); if (bodies.Count != 0) throw new Exception("corpse cleanup");
            GD.Print("F / map / corpses PASS");
            Begin(); ClearEnemies(); Spawn(3, a.p + V.Right * 60); var runner = a.mobs[0]; runner.dir = V.Left; runner.wind = .01f;
            Enemies(.02f); Enemies(.02f);
            if (runner.rush <= 0 || runner.p.DistanceTo(a.p) < 50) throw new Exception("instant dash");
            for (int step = 0; step < 20; step++) Enemies(.02f);
            if (runner.rush > 0 || runner.p.X >= a.p.X || a.hp != 100-config.Actors[3].Stats["damage"]) throw new Exception("dash impact");
            BreakAt(scenery[0].p, 5); Drop(a.p); Save();
            var restored = JsonSerializer.Deserialize<Profile>(FileAccess.GetFileAsString(PathSlot), json);
            if (restored.active.broken.Count == 0 || restored.active.drops.Count == 0) throw new Exception("loot save");
            Pickup(.4f); if (a.coin == 0) Pickup(1);
            rebind = 8; KeyPress(Key.G); near = 6; KeyPress(Key.G);
            if (a.pending != "6") throw new Exception("binding");
            var copy = JsonSerializer.Deserialize<Options>(JsonSerializer.Serialize(opt, json), json);
            if (copy.keys[8] != Key.G) throw new Exception("options persistence");
            buttons.Clear(); bool chosen = false;
            buttons.Add((new Rect2(GetLocalMousePosition() - V.One * 20, V.One * 40), "purchase", () => chosen = true));
            HandleInput(new InputEventMouseButton { Pressed = true, ButtonIndex = MouseButton.Right, Position=GetViewport().GetMousePosition() });
            if (!chosen) throw new Exception("right click");
            GD.Print("RUSH LOOT REBIND RIGHTCLICK PASS"); DetailTests();
            GateTests();
            ClickTests();
            screen="camp"; title=false; talk=-1; settings=quitAsk=false;
            CampClick(spots[13]-view);
            for(int j=0;j<130;j++)Walk(.016f);
            if(talk!=13) throw new Exception("camp walk");
            talk=-1; var expedition=a; int lamps=profile.lamps, level=a.level;
            OpenCamp(10);
            if(!training || !ReferenceEquals(savedRun,expedition) || a.mobs.Count!=3) throw new Exception("training entry");
            a.p=new(240,208); a.aim=V.Left; Attack(false);
            if(dummies[0].m.hp>=DummyDurability || dummies[0].m.Combat.Dealt<=0 || dummies[1].m.hp!=DummyDurability) throw new Exception("training hit");
            for(int j=0;j<20;j++)TrainingTick(.02f);
            Hit(dummies[0].m,500,true);
            if(dummies[0].m.hp>0 || dummies[0].m.p!=dummies[0].home) throw new Exception("dummy break");
            TrainingTick(.02f);
            if(breaks!=1 || dummies[0].rebuild<=0) throw new Exception("dummy rebuild");
            for(int j=0;j<60;j++)TrainingTick(.02f);
            if(dummies[0].m.hp!=DummyDurability || dummies[0].m.p.DistanceTo(dummies[0].home)>1) throw new Exception("dummy restored");
            if(profile.lamps!=lamps || a.level!=level || profile.active!=null && !ReferenceEquals(profile.active,expedition)) throw new Exception("training rewards");
            LeaveTraining();
            if(training || screen!="camp" || !ReferenceEquals(a,expedition) || Core.GameRoot.I.Entities.Count!=0) throw new Exception("training exit");
            OpenCamp(10);
            var beforeTrial=System.Text.Json.JsonSerializer.Serialize(profile,json);
            KeyPress(Key.Q);
            if(a.q<=0)throw new Exception("practice Q");
            for(int i=0;i<4;i++){
                KeyPress(Key.F);
                a.mp=100; a.attack=0; Attack(false);
                if(a.e>0)throw new Exception("unexpected practice auto");
                KeyPress(Key.E);if(a.e<=0)throw new Exception("practice manual E "+Secondary?.Id);
                for(int frame=0;frame<500 && a.e>0;frame++) TrainingTick(.04f);
            }
            KeyPress(Key.I); if(screen!="gear")throw new Exception("training gear");
            KeyPress(Key.Escape); if(!training)throw new Exception("training gear return");
            KeyPress(Key.Escape);
            if(screen!="camp" || beforeTrial!=System.Text.Json.JsonSerializer.Serialize(profile,json))throw new Exception("practice leaked");
            GD.Print("TRAINING ROOM PASS");
            for(int i=0;i<spots.Length;i++){
                if(i==CampRoles+SelectedSlot)continue;
                talk=-1; CampClick(spots[i]-view);
                for(int j=0;j<500 && travel;j++)Walk(.016f);
                if(walker.DistanceTo(spots[i])>37 || i!=10 && talk!=i)throw new Exception($"unreachable {i}");
                if(i==10){ if(!training)throw new Exception("training walk"); LeaveTraining(); }
            }
            talk=-1;CampClick(new V(655,157)-view);
            for(int j=0;j<500 && travel;j++)Walk(.016f);
            if(talk!=11)throw new Exception("gate doorway");
            if(stride!=0)throw new Exception("idle after travel");
            ThroughGate();
            for(int j=0;j<50;j++)Walk(.016f);
            if(screen!="play"||passage>0)throw new Exception("gate transfer");
            GD.Print("CAMP WALK TRAINING GATE PASS");
            CheckTides();CheckReview();CheckBuilds();CheckArmory();CheckRewards();CheckStats();CheckFoundry();CheckGuide();CheckStrategy();CheckRefugeGrowth();CheckTrialDuel();CheckRuleEngine();CheckRuleEngineRules();CheckSkillBlocks();CheckTalents();CheckContent();CheckRuleRuntime();CheckSaveMigration();CheckRosterScale();CheckEffects();CheckSites();
            if (victories == 0) throw new Exception("no route completed"); GD.Print("CROSSING PASS"); GetTree().Quit();
        }
        catch (Exception e) { GD.PrintErr(e); GetTree().Quit(1); }
    }
}
