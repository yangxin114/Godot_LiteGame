using Godot;
using System;
using Logs;

/// <summary>
/// 游戏设置服务:负责 user:// 配置文件的读写与默认值回退。
/// 静态类,不依赖场景树;Load/Save 支持注入路径以便测试。
/// </summary>
public static class GameSettings
{
    /// <summary>默认配置文件路径(user:// 为可写目录)</summary>
    public const string DefaultConfigPath = "user://settings.cfg";

    /// <summary>当前使用的配置路径;测试可注入临时路径以隔离真实设置</summary>
    private static string _currentPath = DefaultConfigPath;

    public static string CurrentPath
    {
        get => _currentPath;
        set => _currentPath = string.IsNullOrEmpty(value) ? DefaultConfigPath : value;
    }

    /// <summary>可选窗口分辨率(全屏时仅记录选择不生效)</summary>
    public static readonly (int Width, int Height)[] Resolutions =
    {
        (1920, 1080),
        (1600, 900),
        (1280, 720),
    };

    /// <summary>主音量,线性 0..1(1=原音量)</summary>
    public static float MasterVolume { get; set; } = 1.0f;

    /// <summary>是否全屏</summary>
    public static bool Fullscreen { get; set; } = true;

    /// <summary>分辨率索引,对应 Resolutions 表</summary>
    public static int ResolutionIndex { get; set; } = 0;

    /// <summary>恢复全部默认值</summary>
    public static void ApplyDefaults()
    {
        MasterVolume = 1.0f;
        Fullscreen = true;
        ResolutionIndex = 0;
    }

    /// <summary>从当前配置路径加载设置</summary>
    public static void Load()
    {
        Load(CurrentPath);
    }

    /// <summary>
    /// 从配置文件加载设置。
    /// 文件缺失/无法解析时整体回退默认;单键类型不符时仅该键回退默认,不中断其余键。
    /// </summary>
    /// <param name="path">配置文件路径</param>
    public static void Load(string path)
    {
        ApplyDefaults();

        ConfigFile cfg;
        try
        {
            cfg = new ConfigFile();
            var err = cfg.Load(path);
            if (err != Error.Ok)
            {
                Logger2.Warn($"GameSettings: failed to load {path} ({err}), using defaults");
                return;
            }
        }
        catch (Exception ex)
        {
            Logger2.Warn($"GameSettings: load exception for {path} - {ex.Message}, using defaults");
            return;
        }

        ReadFloat(cfg, "audio", "master_volume", v => MasterVolume = v);
        ReadBool(cfg, "display", "fullscreen", v => Fullscreen = v);
        ReadInt(cfg, "display", "resolution_index", v =>
        {
            if (v >= 0 && v < Resolutions.Length)
                ResolutionIndex = v;
            else
                Logger2.Warn($"GameSettings: resolution_index {v} out of range, keeping default");
        });
    }

    /// <summary>将当前设置写入当前配置路径</summary>
    public static void Save()
    {
        Save(CurrentPath);
    }

    /// <summary>将当前设置写入配置文件</summary>
    /// <param name="path">配置文件路径</param>
    public static void Save(string path)
    {
        try
        {
            var cfg = new ConfigFile();
            cfg.SetValue("audio", "master_volume", MasterVolume);
            cfg.SetValue("display", "fullscreen", Fullscreen);
            cfg.SetValue("display", "resolution_index", ResolutionIndex);
            var err = cfg.Save(path);
            if (err != Error.Ok)
                Logger2.Warn($"GameSettings: failed to save {path} ({err})");
        }
        catch (Exception ex)
        {
            Logger2.Warn($"GameSettings: save exception for {path} - {ex.Message}");
        }
    }

    /// <summary>读取 float 键:类型不符时回退默认并告警;值收敛到 0..1</summary>
    private static void ReadFloat(ConfigFile cfg, string section, string key, Action<float> apply)
    {
        var v = cfg.GetValue(section, key);
        if (v.VariantType != Variant.Type.Float)
        {
            Logger2.Warn($"GameSettings: {section}/{key} missing or wrong type, keeping default");
            return;
        }
        apply(Mathf.Clamp((float)v, 0f, 1f));
    }

    /// <summary>读取 bool 键:类型不符时回退默认并告警</summary>
    private static void ReadBool(ConfigFile cfg, string section, string key, Action<bool> apply)
    {
        var v = cfg.GetValue(section, key);
        if (v.VariantType != Variant.Type.Bool)
        {
            Logger2.Warn($"GameSettings: {section}/{key} missing or wrong type, keeping default");
            return;
        }
        apply((bool)v);
    }

    /// <summary>读取 int 键:类型不符时回退默认并告警</summary>
    private static void ReadInt(ConfigFile cfg, string section, string key, Action<int> apply)
    {
        var v = cfg.GetValue(section, key);
        if (v.VariantType != Variant.Type.Int)
        {
            Logger2.Warn($"GameSettings: {section}/{key} missing or wrong type, keeping default");
            return;
        }
        apply((int)v);
    }
}
