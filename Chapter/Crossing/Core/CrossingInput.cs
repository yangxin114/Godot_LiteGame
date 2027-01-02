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
    public override void _Input(InputEvent ev)
    {
        if (testing) return;
        HandleInput(ev);
    }
    void HandleInput(InputEvent ev)
    {
        SyncUpgradeGate(); bool ready = GateOpen; TrackHeld(ev);
        if(ev is InputEventMouseButton {ButtonIndex:MouseButton.Left} left)
        {
            // A press that opened/closed a panel must never fall through to held attack.
            consumedLeft=left.Pressed;
            if(!left.Pressed) return;
        }
        if (after > 0 || passage > 0) return;
        if (rebind >= 0)
        {
            if (ev is InputEventKey key && key.Pressed && !key.Echo)
            {
                if (key.Keycode != Key.Escape && key.Keycode != Key.None && key.Keycode is not (Key.Left or Key.Right or Key.Up or Key.Down))
                {
                    int clash = Array.IndexOf(opt.keys, key.Keycode);
                    if (clash >= 0) opt.keys[clash] = opt.keys[rebind];
                    opt.keys[rebind] = key.Keycode; ApplyOptions();
                }
                rebind = -1;
            }
            return;
        }
        if (ev is InputEventMouseButton mb && mb.Pressed && mb.ButtonIndex is MouseButton.Left or MouseButton.Right)
        {
            if (BlockUpgradePress(ready)) return;
            V mouse=GetGlobalTransformWithCanvas().AffineInverse()*mb.Position;
            if (mapOpen)
            {
                var drop=a.drops.Where(d=>d.gear!=null)
                    .MinBy(d=>mouse.DistanceSquaredTo(new V(19,42)+d.p*400/1536));
                if(drop!=null && mouse.DistanceTo(new V(19,42)+drop.p*400/1536)<8){
                    MarkLoot(drop);return;
                }
                for (int j = 0; j < a.loc.Length; j++) if ((mouse - new V(19, 42) - a.loc[j] * 400 / 1536).Length() < 16 || new Rect2(441, 65 + j * 19, 179, 18).HasPoint(mouse))
                    {
                        lootPin=null;routePin=-2;hover = j; pin = pin == j || !config.IsRelay(j) && a.done[j] ? -1 : j; return;
                    }
                return;
            }
            if(screen=="gear"&&ItemPress(mouse,mb))return;
            foreach (var b in buttons) if (b.rect.HasPoint(mouse))
            {
                buttons.Clear(); b.go(); SyncUpgradeGate(); return;
            }
            if(screen=="camp"&&!settings&&!quitAsk&&mb.ButtonIndex==MouseButton.Left) CampClick(mouse);
            if(training && !a.boss && !settings && !quitAsk && ExitDoor.HasPoint(mouse)){LeaveTraining();return;}
            if(settings || quitAsk || (screen!="play" && !training) || a.pending!="" || SkillBounds.HasPoint(mouse)) return;
            if(mb.ButtonIndex==MouseButton.Left)
            {
                if(CollectGear(mouse))return;
                if(!training && !a.boss && near>=0 && Components.CrossingInputComponent.TargetsSite(mouse,a.loc[near]-cam))
                {
                    Interact();
                    return;
                }
                consumedLeft=false;
                if(a.dashTime<=0)
                {
                    V aim=mouse+cam-a.p;
                    if(aim.Length()>1) a.aim=aim.Normalized();
                    Attack(false);
                }
            }
            else RequestAction(Intent.Heavy);
            return;
        }
        if (ev is InputEventMouseMotion mm && mm.Relative.LengthSquared() > 0 && !mapOpen)
            for (int i = 0; i < buttons.Count; i++) if (buttons[i].rect.HasPoint(GetLocalMousePosition())) cursor = i;
        if (ev is not InputEventKey k || !k.Pressed || k.Echo) return;
        if(screen=="gear"&&quickDetails!=null){
            if(k.Keycode==Key.Escape){CloseQuick();return;}
            if(k.Keycode==opt.keys[11]||k.Keycode==opt.keys[12])return;
        }
        if(openLedger!=LedgerBook.None&&k.Keycode==Key.Escape){OpenBook(LedgerBook.None);return;}
        if(legacyOpen&&k.Keycode==Key.Escape){CloseLegacy();return;}
        if(guideBook&&k.Keycode==Key.Escape){CloseGuide();return;}
        if(screen=="gear" && craftItem!=null){
            if(k.Keycode==Key.Escape&&catalogOpen){ShowRecipes(false);return;}
            if(k.Keycode==Key.Escape||k.Keycode==opt.keys[11]){CloseCraft();return;}
            if(k.Keycode==opt.keys[12]){Page(0);return;}
        }
        if(screen=="gear"&&material!=null&&k.Keycode==Key.Escape){LeaveFusion();return;}
        if(screen=="gear" && forging&&k.Keycode==Key.Escape){PageBackForge();return;}
        if(screen=="gear" && sheet!=0){
            if(k.Keycode==Key.Escape||k.Keycode==opt.keys[12]){Page(0);return;}
            if(k.Keycode==opt.keys[11]){Page(0);bagOpen=true;return;}
        }
        if(screen=="gear"&&bagOpen&&craftItem==null&&bagCompare&&k.Keycode==Key.Escape){
            CloseComparison();return;
        }
        if(screen=="gear"&&bagOpen&&quickDetails==null&&!bagCompare&&craftItem==null){
            if(k.Keycode==Key.Escape){ReturnBag();return;}
            bool up=k.Keycode==Key.Up||k.Keycode==opt.keys[0];
            bool down=k.Keycode==Key.Down||k.Keycode==opt.keys[1];
            if(up||down){
                int stride=BagRows().Length<=BagColumns?1:BagColumns;
                if(MoveBag(up?-stride:stride))return;
            }
        }
        int bound = Array.IndexOf(opt.keys, k.Keycode);
        var keycode = bound >= 0 ? defaults[bound] : Array.IndexOf(defaults, k.Keycode) >= 0 ? Key.None : k.Keycode;
        if (keycode == Key.Escape && (settings || quitAsk)) { settings = quitAsk = false; return; }
        if (!settings && !quitAsk && !mapOpen && keycode==Key.I && (training || screen=="pause" || screen=="play" && a.pending=="")) {OpenGear();return;}
        if(keycode==Key.B && !mapOpen && !settings && !quitAsk){
            if(screen=="gear"){
                if(!bagOpen){bagOpen=true;cursor=0;}else screen=gearReturn;
                buttons.Clear();return;
            }
            if(training || screen=="pause" || screen=="play" && a.pending is "" or "3"){OpenGear();bagOpen=true;return;}
        }
        if(screen=="gear" && keycode is Key.I or Key.Escape){
            if(bagOpen && keycode==Key.I){Page(0);}else screen=gearReturn;
            buttons.Clear();return;
        }
        if(training && keycode==Key.Escape){LeaveTraining();return;}
        if(training && keycode==Key.F){
            if(a.boss)return;
            if(AtExit) LeaveTraining();
            else NextPracticeSkill();
            return;
        }
        if(screen=="camp"&&!settings&&!quitAsk){
            if(keycode==Key.Escape){if(talk>=0)talk=-1;else if(!title)title=true;else quitAsk=true;return;}
            if(!title&&talk<0&&keycode!=Key.M){
                if(keycode==Key.F&&closest>=0)OpenCamp(closest);
                else if(keycode==Key.Enter)OpenCamp(11);
                return;
            }
        }
        int step = keycode switch { Key.Up or Key.W or Key.Left or Key.A => -1, Key.Down or Key.S or Key.Right or Key.D => 1, _ => 0 };
        if (screen == "play" && a.pending == "" && !a.boss && keycode == Key.Tab)
        {
            queued=Intent.None;routePin=-2; mapOpen = !mapOpen; hover = pin >= 0 ? pin : 0; return;
        }
        if (mapOpen)
        {
            hover = (hover + step + 10) % 10;
            if(keycode==Key.B)CycleLoot();
            if (keycode == Key.F) {lootPin=null;routePin=-2; pin = pin == hover || !config.IsRelay(hover) && a.done[hover] ? -1 : hover;}
            if (keycode == Key.Escape) mapOpen = false;
            return;
        }
        if (keycode == Key.M) { Silence(); return; }
        if (keycode == Key.Escape)
        {
            if (screen == "pause") screen = "play";
            else if (screen == "confirm") screen = "pause";
            else if (screen == "play")
            {
                if (a.pending == "") {queued=Intent.None;screen = "pause";}
                else if (a.pending != "upgrade") a.pending = "";
            }
            return;
        }
        if(training&&a.boss&&duelFinished)return;
        if (settings || quitAsk || (screen != "play" && !training) || a.pending != "")
        {
            if (buttons.Count == 0) return;
            if(screen=="gear"&&bagOpen&&quickDetails==null&&!bagCompare&&craftItem==null&&step!=0){
                var rows=BagRows();
                int cell=cursor+step-FirstBagRow;
                int pageStart=Math.Max(0,Array.IndexOf(rows,bagIndex))/PageSize*PageSize;
                if(cell>=0&&cell<PageSize&&pageStart+cell<rows.Length)bagIndex=rows[pageStart+cell];
            }
            cursor = (cursor + step + buttons.Count) % buttons.Count;
            if (keycode == Key.F || screen=="gear" && (keycode is Key.Enter or Key.KpEnter))
            {
                if (BlockUpgradePress(ready)) return;
                var go = buttons[cursor].go; buttons.Clear(); go(); SyncUpgradeGate();
            }
            return;
        }
        switch (keycode)
        {
            case Key.Space: RequestAction(Intent.Dodge);break;
            case Key.E: RequestAction(Intent.Secondary);break;
            case Key.Q: RequestAction(Intent.Primary);break;
            case Key.F: if(!CollectGear())Interact(); break;
            case Key.R: if (a.charge >= 100) { Pop(3, a.p, 190, 0, .45f); a.burst = 8; a.charge = 0; Cue(0,.69f);Cue(3,.82f); Flash(a.p, 85, Gold); } else Denied(Word("源质不足","Need essence")); break;
        }
    }
}
