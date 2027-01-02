using Godot;
using System;
using System.Collections.Generic;
using V = Godot.Vector2;

public partial class Crossing
{
    const float UpgradeQuiet = .3f;
    bool upgradeGate, heldLeft, heldRight;
    double gateSince;
    readonly HashSet<Key> heldKeys = new();

    bool ConfirmHeld => heldKeys.Contains(opt.keys[8]);
    bool GateHeld => heldLeft || heldRight || ConfirmHeld;
    bool GateOpen => !upgradeGate || !GateHeld && clock - gateSince >= UpgradeQuiet;
    float GateProgress => upgradeGate ? (float)Math.Clamp((clock - gateSince) / UpgradeQuiet, 0, 1) : 1;

    // Offer() calls this so the quiet window starts the moment the panel appears.
    void UpgradeOffered() { upgradeGate = true; gateSince = clock; }

    // Without the Offer() hook the first event after the panel opens arms the gate instead.
    void SyncUpgradeGate()
    {
        if (!testing)
        {
            // A release can be lost on focus change; never leave the gate stuck on a phantom hold.
            if (!Input.IsMouseButtonPressed(MouseButton.Left)) heldLeft = false;
            if (!Input.IsMouseButtonPressed(MouseButton.Right)) heldRight = false;
            if (!Input.IsKeyPressed(opt.keys[8])) heldKeys.Remove(opt.keys[8]);
        }
        bool open = a.pending == "upgrade";
        if (open == upgradeGate) return;
        if (open) UpgradeOffered();
        else
        {
            upgradeGate = false;
            // Only a fresh press may resume held attack once the panel closes.
            if (heldLeft) consumedLeft = true;
        }
    }

    // True when the press must be dropped; each dropped press restarts the quiet window.
    // ready is the gate state sampled before this press was tracked.
    bool BlockUpgradePress(bool ready)
    {
        if (!upgradeGate || ready) return false;
        gateSince = clock;
        return true;
    }

    void TrackHeld(InputEvent ev)
    {
        if(upgradeGate && (ev is InputEventMouseButton {Pressed:false,ButtonIndex:MouseButton.Left or MouseButton.Right}
            || ev is InputEventKey {Pressed:false} release && release.Keycode==opt.keys[8])) gateSince=clock;
        switch (ev)
        {
            case InputEventMouseButton { ButtonIndex: MouseButton.Left } l: heldLeft = l.Pressed; break;
            case InputEventMouseButton { ButtonIndex: MouseButton.Right } r: heldRight = r.Pressed; break;
            case InputEventKey k:
                if (k.Pressed) heldKeys.Add(k.Keycode); else heldKeys.Remove(k.Keycode);
                break;
        }
    }

    // Modal() calls this after drawing the upgrade cards.
    void DrawUpgradeGate()
    {
        SyncUpgradeGate();
        if (!upgradeGate || GateOpen) return;
        T(GateHeld ? Word("松开按键后即可选择", "Release to choose") : Word("稍候即可选择", "Ready in a moment"), 320, 282, 10, Grey, true);
        Bar(268, 290, 104, GateProgress, Jade);
    }

    string SlotKey(int slot)
    {
        if (slot == 0) return L("左键");
        if (slot == 1) return L("右键");
        if(slot==3&&Secondary!=null&&CanAuto(Secondary)&&a.autoMode!=2)return KeyName(5)+Word("自","*");
        string name = KeyName(slot + 2);
        return opt.locale == "en" ? name : name switch
        {
            "Space" => "空格", "Up" => "↑", "Down" => "↓", "Left" => "←", "Right" => "→",
            "Enter" => "回车", "Escape" => "Esc", _ => name,
        };
    }
}
