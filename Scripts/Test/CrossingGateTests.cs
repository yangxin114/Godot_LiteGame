using Godot;
using System;
using System.Linq;
using V = Godot.Vector2;

public partial class Crossing
{
    void GateTests()
    {
        heldLeft=heldRight=upgradeGate=false; heldKeys.Clear();
        Key confirm = opt.keys[8];
        void Cards()
        {
            a.pending = "upgrade"; a.cards = new[] { 0, 1, 2 }; cursor = 0; buttons.Clear();
            for (int i = 0; i < 3; i++) { int id = a.cards[i]; buttons.Add((new Rect2(124, 136 + i * 45, 392, 41), "", () => Take(id))); }
        }
        V Card(int i) => new(320, 156 + i * 45);
        void Mouse(V pos, bool pressed, MouseButton button = MouseButton.Left) => HandleInput(new InputEventMouseButton {
            ButtonIndex = button, Position = GetGlobalTransformWithCanvas() * pos, Pressed = pressed });
        void Tap(Key code, bool pressed) => HandleInput(new InputEventKey { Pressed = pressed, Keycode = code });
        void StillOpen(string step) { if (a.pending != "upgrade" || a.perks.Sum() != 0) throw new Exception("upgrade gate " + step); }

        // No Offer() hook: the release of the attack that was held opens the gate, then a click storm must not select.
        Begin(); ClearEnemies(); HandleInput(new InputEventMouseMotion()); Cards(); clock = 10; Mouse(Card(0), false);
        for (int i = 0; i < 8; i++)
        {
            Mouse(Card(i % 3), true); StillOpen("rapid click " + i);
            if (!consumedLeft) throw new Exception("blocked click fell through " + i);
            clock += .02f; Mouse(Card(i % 3), false); clock += .02f;
        }
        Tap(confirm, true); Tap(confirm, false); StillOpen("key mash");
        clock += UpgradeQuiet - .01f; Mouse(Card(1), true); StillOpen("quiet window"); Mouse(Card(1), false);
        clock = gateSince + UpgradeQuiet + .01f; Mouse(Card(1), true);
        if (a.pending != "" || a.perks[1] != 1) throw new Exception("fresh click after quiet");
        // The confirming click is still held: held attack must wait for a new press.
        if (!consumedLeft) throw new Exception("held attack after choice");
        Mouse(Card(1), false);
        if (consumedLeft) throw new Exception("release after choice");

        // Offer() hook while attack is held: mouse, right click and confirm key all wait for release.
        Begin(); ClearEnemies(); near = -1; clock = 20; Mouse(new V(500, 180), true);
        if (a.attack <= 0) throw new Exception("attack setup");
        Cards(); UpgradeOffered(); clock += 2;
        Tap(confirm, true); Tap(confirm, false); StillOpen("confirm while held");
        Mouse(Card(0), true, MouseButton.Right); StillOpen("right click while held");
        if (a.special > 0) throw new Exception("right click attacked"); Mouse(Card(0), false, MouseButton.Right);
        Mouse(new V(500, 180), false);
        if (GateOpen) throw new Exception("release needs quiet window");
        clock+=UpgradeQuiet+.01;
        if (!GateOpen) throw new Exception("release after long hold");
        Cards(); UpgradeOffered(); clock += .1f;
        for (int i = 0; i < 5; i++) { Tap(confirm, true); clock += .02f; Tap(confirm, false); clock += .02f; }
        StillOpen("key storm");
        clock = gateSince + UpgradeQuiet - .01f; Tap(confirm, true); StillOpen("key quiet window"); Tap(confirm, false);
        clock = gateSince + UpgradeQuiet + .01f; Tap(confirm, true);
        if (a.pending != "" || a.perks[0] != 1 || consumedLeft) throw new Exception("fresh confirm after quiet");
        Tap(confirm, false);
        Cards(); UpgradeOffered(); clock += 1; Mouse(Card(2), true);
        if (a.perks[2] != 1 || !consumedLeft) throw new Exception("held click through close");
        Mouse(Card(2), false); buttons.Clear(); a.pending = "";

        SetLanguage("zh");
        if (SlotKey(0) != "左键" || SlotKey(1) != "右键" || SlotKey(2) != "Q" || SlotKey(4) != "空格" || SlotKey(5) != "R") throw new Exception("slot keys zh");
        SetLanguage("en");
        if (SlotKey(0) != "LMB" || SlotKey(1) != "RMB" || SlotKey(4) != "Space" || SlotKey(5) != "R") throw new Exception("slot keys en");
        Key bound = opt.keys[4]; opt.keys[4] = Key.G;
        if (SlotKey(2) != "G") throw new Exception("slot key rebind");
        opt.keys[4] = bound; SetLanguage("zh");
        GD.Print("UPGRADE GATE SLOT KEYS PASS");
    }
}
