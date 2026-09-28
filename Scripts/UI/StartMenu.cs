using Godot;
using System;
using Logs;
using Scenes;

/// <summary>
/// 开始菜单(主场景):
/// 开始游戏 / 设置 / 退出游戏 三项菜单 + 可持久化设置面板(主音量、全屏、分辨率)。
/// 视觉为「暗夜玻璃 · 月青荧光」,样式内嵌于 StartMenu.tscn。
/// </summary>
public partial class StartMenu : Control
{
    private const string LEVEL1_SCENE = "res://Scenes/Lvl1.tscn";

    /// <summary>线性音量低于此值视为静音(避免分贝趋近负无穷)</summary>
    private const float MUTE_THRESHOLD = 0.001f;

    /// <summary>静音对应的分贝值</summary>
    private const float MUTE_DB = -60f;

    private Button _startButton;
    private Button _settingsButton;
    private Button _exitButton;
    private PanelContainer _settingsPanel;
    private HSlider _volumeSlider;
    private Label _volumeValueLabel;
    private CheckButton _fullscreenCheck;
    private OptionButton _resolutionOption;
    private Button _backButton;

    public override void _Ready()
    {
        try
        {
            // 节点缺失时降级处理:记录错误并放弃初始化,避免半接线状态
            _startButton = GetNodeOrNull<Button>("MenuButtons/StartBtn");
            _settingsButton = GetNodeOrNull<Button>("MenuButtons/SettingsBtn");
            _exitButton = GetNodeOrNull<Button>("MenuButtons/ExitBtn");
            _settingsPanel = GetNodeOrNull<PanelContainer>("SettingsPanel");
            _volumeSlider = GetNodeOrNull<HSlider>("SettingsPanel/Margin/VBox/VolumeRow/VolumeSlider");
            _volumeValueLabel = GetNodeOrNull<Label>("SettingsPanel/Margin/VBox/VolumeRow/VolumeValue");
            _fullscreenCheck = GetNodeOrNull<CheckButton>("SettingsPanel/Margin/VBox/FullscreenCheck");
            _resolutionOption = GetNodeOrNull<OptionButton>("SettingsPanel/Margin/VBox/ResolutionRow/ResolutionOption");
            _backButton = GetNodeOrNull<Button>("SettingsPanel/Margin/VBox/BackBtn");

            if (_startButton == null || _settingsButton == null || _exitButton == null ||
                _settingsPanel == null || _volumeSlider == null || _volumeValueLabel == null ||
                _fullscreenCheck == null || _resolutionOption == null || _backButton == null)
            {
                Logger2.Error("StartMenu: required nodes missing, initialization aborted");
                return;
            }

            // 先加载设置并回填控件(接线前赋值,避免触发变更事件造成重复保存)
            GameSettings.Load();
            _volumeSlider.SetValueNoSignal(GameSettings.MasterVolume);
            UpdateVolumeLabel(GameSettings.MasterVolume);
            _fullscreenCheck.SetPressedNoSignal(GameSettings.Fullscreen);
            _resolutionOption.Select(GameSettings.ResolutionIndex);

            // 应用设置(音量总线与窗口模式;headless 下窗口调用自动跳过)
            ApplyVolume(GameSettings.MasterVolume);
            ApplyWindowSettings();

            // 接线交互
            _startButton.Pressed += OnStartButtonPressed;
            _settingsButton.Pressed += OnSettingsPressed;
            _exitButton.Pressed += OnExitButtonPressed;
            _volumeSlider.ValueChanged += OnVolumeChanged;
            _fullscreenCheck.Toggled += OnFullscreenToggled;
            _resolutionOption.ItemSelected += OnResolutionSelected;
            _backButton.Pressed += OnBackPressed;

            // 设置面板默认隐藏,初始焦点在开始按钮(键盘导航起点)
            _settingsPanel.Visible = false;
            _startButton.GrabFocus();
        }
        catch (Exception ex)
        {
            Logger2.Error($"StartMenu: initialization failed - {ex.Message}");
        }
    }

    /// <summary>处理未消费输入:ESC 在设置面板打开时关闭面板(菜单页不响应 ESC,防误退)</summary>
    public override void _UnhandledInput(InputEvent @event)
    {
        if (@event.IsActionPressed("ui_cancel") && _settingsPanel != null && _settingsPanel.Visible)
        {
            CloseSettingsPanel();
            GetViewport().SetInputAsHandled();
        }
    }

    /// <summary>打开设置面板:菜单按钮禁用(模态),焦点移至返回按钮</summary>
    private void OpenSettingsPanel()
    {
        _settingsPanel.Visible = true;
        _startButton.Disabled = true;
        _settingsButton.Disabled = true;
        _exitButton.Disabled = true;
        _backButton.GrabFocus();
        Logger2.Debug("StartMenu: settings panel opened");
    }

    /// <summary>关闭设置面板:恢复菜单按钮,焦点回到设置按钮</summary>
    private void CloseSettingsPanel()
    {
        _settingsPanel.Visible = false;
        _startButton.Disabled = false;
        _settingsButton.Disabled = false;
        _exitButton.Disabled = false;
        _settingsButton.GrabFocus();
        Logger2.Debug("StartMenu: settings panel closed");
    }

    /// <summary>开始按钮:切换到游戏场景(沿用 SceneManager 过渡)</summary>
    private async void OnStartButtonPressed()
    {
        try
        {
            Logger2.Debug("StartMenu: start button pressed, switching to game scene");

            if (!SceneManager.Instance.SceneExists(LEVEL1_SCENE))
            {
                Logger2.Error($"StartMenu: game scene file does not exist - {LEVEL1_SCENE}");
                return;
            }

            var result = await SceneManager.Instance.PushSceneAsync(LEVEL1_SCENE, 0.5f);
            if (result == Error.Ok)
                Logger2.Debug("StartMenu: scene switch succeeded");
            else
                Logger2.Error($"StartMenu: scene switch failed - {result}");
        }
        catch (Exception ex)
        {
            Logger2.Error($"StartMenu: scene switch exception - {ex.Message}");
        }
    }

    /// <summary>退出按钮:退出游戏</summary>
    private void OnExitButtonPressed()
    {
        try
        {
            Logger2.Info("StartMenu: exit button pressed, quitting game");
            GetTree().Quit();
        }
        catch (Exception ex)
        {
            Logger2.Error($"StartMenu: quit failed - {ex.Message}");
        }
    }

    /// <summary>设置按钮:打开设置面板</summary>
    private void OnSettingsPressed()
    {
        OpenSettingsPanel();
    }

    /// <summary>返回按钮:关闭设置面板</summary>
    private void OnBackPressed()
    {
        CloseSettingsPanel();
    }

    /// <summary>音量滑块变更:应用 Master 总线并立即持久化</summary>
    private void OnVolumeChanged(double value)
    {
        var linear = (float)value;
        GameSettings.MasterVolume = linear;
        ApplyVolume(linear);
        UpdateVolumeLabel(linear);
        GameSettings.Save();
        Logger2.Debug($"StartMenu: master volume set to {linear:F2}");
    }

    /// <summary>全屏开关变更:切换窗口模式并持久化</summary>
    private void OnFullscreenToggled(bool on)
    {
        GameSettings.Fullscreen = on;
        ApplyWindowSettings();
        GameSettings.Save();
        Logger2.Debug($"StartMenu: fullscreen set to {on}");
    }

    /// <summary>分辨率选项变更:窗口模式下立即生效并持久化</summary>
    private void OnResolutionSelected(long index)
    {
        GameSettings.ResolutionIndex = (int)index;
        if (!GameSettings.Fullscreen)
            ApplyWindowSettings();
        GameSettings.Save();
        Logger2.Debug($"StartMenu: resolution index set to {index}");
    }

    /// <summary>线性音量转分贝并写入 Master 总线(总线不存在时跳过)</summary>
    private static void ApplyVolume(float linear)
    {
        float db;
        if (linear <= MUTE_THRESHOLD)
            db = MUTE_DB;
        else
            db = Mathf.Clamp(Mathf.LinearToDb(linear), MUTE_DB, 0f);

        var idx = AudioServer.GetBusIndex("Master");
        if (idx >= 0)
            AudioServer.SetBusVolumeDb(idx, db);
        else
            Logger2.Warn("StartMenu: Master audio bus not found, volume not applied");
    }

    /// <summary>按设置切换全屏/窗口模式;窗口模式应用所选分辨率;headless 下跳过</summary>
    private static void ApplyWindowSettings()
    {
        if (DisplayServer.GetName() == "headless")
            return;

        DisplayServer.WindowSetMode(
            GameSettings.Fullscreen ? DisplayServer.WindowMode.Fullscreen : DisplayServer.WindowMode.Windowed);

        if (!GameSettings.Fullscreen &&
            GameSettings.ResolutionIndex >= 0 && GameSettings.ResolutionIndex < GameSettings.Resolutions.Length)
        {
            var (width, height) = GameSettings.Resolutions[GameSettings.ResolutionIndex];
            DisplayServer.WindowSetSize(new Vector2I(width, height));
        }
    }

    /// <summary>刷新音量数值标签(百分比显示)</summary>
    private void UpdateVolumeLabel(float linear)
    {
        _volumeValueLabel.Text = $"{Mathf.RoundToInt(linear * 100)}%";
    }

    public override void _ExitTree()
    {
        try
        {
            // 清理事件订阅,防止节点销毁后悬挂引用
            if (_startButton != null)
                _startButton.Pressed -= OnStartButtonPressed;
            if (_settingsButton != null)
                _settingsButton.Pressed -= OnSettingsPressed;
            if (_exitButton != null)
                _exitButton.Pressed -= OnExitButtonPressed;
            if (_volumeSlider != null)
                _volumeSlider.ValueChanged -= OnVolumeChanged;
            if (_fullscreenCheck != null)
                _fullscreenCheck.Toggled -= OnFullscreenToggled;
            if (_resolutionOption != null)
                _resolutionOption.ItemSelected -= OnResolutionSelected;
            if (_backButton != null)
                _backButton.Pressed -= OnBackPressed;

            Logger2.Debug("StartMenu: resources cleaned up");
        }
        catch (Exception ex)
        {
            Logger2.Error($"StartMenu: cleanup failed - {ex.Message}");
        }
    }
}
