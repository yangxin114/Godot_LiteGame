using Godot;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Logs;

/// <summary>
/// StartMenuTest:主菜单与设置服务的 headless 自检。
/// 小节:设置往返/损坏回退、主场景结构、面板交互与 ESC、音量应用与持久化。
/// 使用注入的临时配置路径,不污染真实 user://settings.cfg;结束恢复总线音量与默认设置。
/// </summary>
public partial class StartMenuTest : Node2D
{
    private int _passCount = 0;
    private int _failCount = 0;

    private StartMenu _menu;
    private readonly List<string> _tempFiles = new();
    private int _masterBusIdx = -1;
    private float _originalMasterDb = 0f;

    public override async void _Ready()
    {
        try
        {
            await Run();
        }
        catch (Exception ex)
        {
            Logger2.Error($"StartMenuTest: unhandled exception - {ex.Message}");
            _failCount++;
        }
        finally
        {
            Cleanup();
            Logger2.Info($"StartMenuTest: {_passCount} passed, {_failCount} failed");
            Logger2.Info(_failCount == 0 ? "StartMenuTest: PASS" : "StartMenuTest: FAIL");
            GetTree().Quit(_failCount == 0 ? 0 : 1);
        }
    }

    /// <summary>断言并计数(PASS/FAIL 标签经 Logger2 输出)</summary>
    private void Check(string label, bool cond)
    {
        if (cond)
        {
            _passCount++;
            Logger2.Info($"StartMenuTest: [PASS] {label}");
        }
        else
        {
            _failCount++;
            Logger2.Info($"StartMenuTest: [FAIL] {label}");
        }
    }

    /// <summary>在 user://tests/start-menu 下生成本测试专用的临时配置文件路径</summary>
    private string NewTempCfgPath()
    {
        try
        {
            var dir = DirAccess.Open("user://");
            dir?.MakeDirRecursive("tests/start-menu");
        }
        catch (Exception ex)
        {
            Logger2.Warn($"StartMenuTest: failed to create temp dir - {ex.Message}");
        }

        var path = $"user://tests/start-menu/{Guid.NewGuid():N}.cfg";
        _tempFiles.Add(path);
        return path;
    }

    private async Task Run()
    {
        // ---- S1: GameSettings 往返与回退 ----
        var cfgPath = NewTempCfgPath();

        GameSettings.ApplyDefaults();
        GameSettings.MasterVolume = 0.35f;
        GameSettings.Fullscreen = false;
        GameSettings.ResolutionIndex = 2;
        GameSettings.Save(cfgPath);
        GameSettings.ApplyDefaults();
        GameSettings.Load(cfgPath);
        Check("设置往返: 音量", Mathf.IsEqualApprox(GameSettings.MasterVolume, 0.35f));
        Check("设置往返: 全屏", GameSettings.Fullscreen == false);
        Check("设置往返: 分辨率", GameSettings.ResolutionIndex == 2);

        // 损坏文件:整体回退默认,不抛异常
        using (var f = FileAccess.Open(cfgPath, FileAccess.ModeFlags.Write))
        {
            f.StoreString("this is not a valid config file");
        }
        GameSettings.MasterVolume = 0.2f; // 先弄脏,验证 Load 会覆盖
        GameSettings.Load(cfgPath);
        Check("损坏文件回退默认",
            GameSettings.MasterVolume == 1.0f && GameSettings.Fullscreen && GameSettings.ResolutionIndex == 0);

        // 缺失文件:回退默认
        var missingPath = $"{cfgPath}.missing";
        GameSettings.MasterVolume = 0.2f;
        GameSettings.Load(missingPath);
        Check("缺失文件回退默认",
            GameSettings.MasterVolume == 1.0f && GameSettings.Fullscreen && GameSettings.ResolutionIndex == 0);

        // ---- S2: 主场景结构 ----
        _masterBusIdx = AudioServer.GetBusIndex("Master");
        if (_masterBusIdx >= 0)
            _originalMasterDb = AudioServer.GetBusVolumeDb(_masterBusIdx);

        // 菜单实例使用独立临时配置,读写不落真实设置文件
        var menuCfgPath = NewTempCfgPath();
        GameSettings.CurrentPath = menuCfgPath;
        GameSettings.ApplyDefaults();

        var packed = GD.Load<PackedScene>("res://Scenes/StartMenu.tscn");
        if (packed == null)
        {
            Check("主场景可加载", false);
            return;
        }
        _menu = packed.Instantiate<StartMenu>();
        if (_menu == null)
        {
            Check("主场景实例化", false);
            return;
        }
        AddChild(_menu);
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);

        var startBtn = _menu.GetNodeOrNull<Button>("MenuButtons/StartBtn");
        var settingsBtn = _menu.GetNodeOrNull<Button>("MenuButtons/SettingsBtn");
        var exitBtn = _menu.GetNodeOrNull<Button>("MenuButtons/ExitBtn");
        var panel = _menu.GetNodeOrNull<PanelContainer>("SettingsPanel");
        var backBtn = _menu.GetNodeOrNull<Button>("SettingsPanel/Margin/VBox/BackBtn");
        var slider = _menu.GetNodeOrNull<HSlider>("SettingsPanel/Margin/VBox/VolumeRow/VolumeSlider");
        var valueLabel = _menu.GetNodeOrNull<Label>("SettingsPanel/Margin/VBox/VolumeRow/VolumeValue");

        Check("主场景可加载", true);
        Check("三按钮存在", startBtn != null && settingsBtn != null && exitBtn != null);
        Check("设置面板存在", panel != null && backBtn != null);
        Check("面板初始隐藏", panel != null && !panel.Visible);
        Check("开始按钮初始焦点", startBtn != null && startBtn.HasFocus());

        // ---- S3: 面板交互 ----
        settingsBtn?.EmitSignal(BaseButton.SignalName.Pressed);
        Check("打开面板: 可见", panel != null && panel.Visible);
        Check("打开面板: 菜单按钮禁用",
            startBtn != null && startBtn.Disabled && settingsBtn.Disabled && exitBtn != null && exitBtn.Disabled);
        Check("打开面板: 焦点在返回", backBtn != null && backBtn.HasFocus());

        // ESC 关闭路径
        var cancelEvt = new InputEventAction { Action = "ui_cancel", Pressed = true };
        _menu._UnhandledInput(cancelEvt);
        Check("ESC 关闭面板", panel != null && !panel.Visible);
        Check("ESC 后菜单按钮恢复",
            startBtn != null && !startBtn.Disabled && !settingsBtn.Disabled && exitBtn != null && !exitBtn.Disabled);
        Check("ESC 后焦点回设置按钮", settingsBtn != null && settingsBtn.HasFocus());

        // 返回按钮路径
        settingsBtn?.EmitSignal(BaseButton.SignalName.Pressed);
        Check("再次打开面板", panel != null && panel.Visible);
        backBtn?.EmitSignal(BaseButton.SignalName.Pressed);
        Check("返回按钮关闭面板", panel != null && !panel.Visible);

        // ---- S4: 音量应用与持久化 ----
        if (slider != null)
            slider.Value = 0.5f; // 触发 ValueChanged → 应用 + 保存
        Check("音量值已更新", Mathf.IsEqualApprox(GameSettings.MasterVolume, 0.5f));
        Check("音量标签更新", valueLabel != null && valueLabel.Text == "50%");
        if (_masterBusIdx >= 0)
            Check("Master 总线分贝已应用",
                Mathf.IsEqualApprox(AudioServer.GetBusVolumeDb(_masterBusIdx), Mathf.LinearToDb(0.5f), 0.1f));
        else
            Check("Master 总线存在", false);

        GameSettings.ApplyDefaults();
        GameSettings.Load(menuCfgPath);
        Check("音量已持久化到隔离配置", Mathf.IsEqualApprox(GameSettings.MasterVolume, 0.5f));
    }

    /// <summary>恢复总线音量、默认设置与配置路径,删除本测试创建的临时文件</summary>
    private void Cleanup()
    {
        try
        {
            if (_menu != null && IsInstanceValid(_menu))
                _menu.QueueFree();

            if (_masterBusIdx >= 0)
                AudioServer.SetBusVolumeDb(_masterBusIdx, _originalMasterDb);

            GameSettings.CurrentPath = GameSettings.DefaultConfigPath;
            GameSettings.ApplyDefaults();

            // 只删除本测试注册的临时文件,不碰目录中的其他内容
            foreach (var file in _tempFiles)
            {
                if (!FileAccess.FileExists(file))
                    continue;
                var abs = ProjectSettings.GlobalizePath(file);
                var err = DirAccess.RemoveAbsolute(abs);
                if (err != Error.Ok)
                    Logger2.Warn($"StartMenuTest: failed to delete {file} ({err})");
            }
            _tempFiles.Clear();
        }
        catch (Exception ex)
        {
            Logger2.Warn($"StartMenuTest: cleanup failed - {ex.Message}");
        }
    }
}
