using Godot;
using System;
using Logs;
using Numerical;

namespace UI
{
    /// <summary>
    /// 战斗 HUD 层(CanvasLayer,全代码构建)。LevelManager.StartRun 创建、跨关卡持久、
    /// BackToMenu 释放。数据绑定事件优先,冷却用 _Process 轮询。
    /// </summary>
    public partial class HudLayer : CanvasLayer
    {
        private Characters.Player _player;
        private StatContainer _stats;

        private ProgressBar _healthBar;
        private Label _healthText;
        private ProgressBar _manaBar;
        private Label _manaText;
        private ProgressBar _xpBar;
        private Label _levelLabel;

        private readonly Action<StatDef, float, float> _onStatChanged;
        private readonly Action<int, int> _onXpChanged;
        private readonly Action<int> _onLevelUp;

        private Font _font;

        public HudLayer()
        {
            Layer = 32;
            _onStatChanged = OnStatValueChanged;
            _onXpChanged = OnXpChanged;
            _onLevelUp = OnLevelUp;
        }

        public override void _Ready()
        {
            _font = ResourceLoader.Exists("res://Fonts/DotGothic16-Regular.ttf")
                ? GD.Load<Font>("res://Fonts/DotGothic16-Regular.ttf") : null;
            BuildUi();
            Logger2.Info("HudLayer: ready");
        }

        public override void _ExitTree()
        {
            UnbindPlayerStatEvents();
            base._ExitTree();
        }

        /// <summary>
        /// 血/蓝轮询兜底:伤害/治疗/耗蓝路径都是“先 Get 后 SetBase”,
        /// ValueChanged 要等下一次 Get 才触发,纯事件绑定会滞留旧值,故每物理帧重读。
        /// 用 _PhysicsProcess 而非 _Process:测试/玩法常在 physics_frame 信号回调里改数值,
        /// 同一迭代多个物理步时中间不会有空闲帧。
        /// </summary>
        public override void _PhysicsProcess(double delta)
        {
            if (_stats == null) return;
            RefreshHealth();
            RefreshMana();
        }

        /// <summary>绑定玩家(换关重载后重绑;旧订阅先退订)</summary>
        public void BindPlayer(Characters.Player player)
        {
            UnbindPlayerStatEvents();
            _player = player;
            if (player == null) return;
            _stats = player.GetStatContainer();
            if (_stats == null) return;
            _stats.ValueChanged += _onStatChanged;
            Growth.GrowthService.Instance.XpChanged += _onXpChanged;
            Growth.GrowthService.Instance.LevelUp += _onLevelUp;
            RefreshHealth();
            RefreshMana();
            RefreshXp();
        }

        private void UnbindPlayerStatEvents()
        {
            if (_stats != null) _stats.ValueChanged -= _onStatChanged;
            _stats = null;
            Growth.GrowthService.Instance.XpChanged -= _onXpChanged;
            Growth.GrowthService.Instance.LevelUp -= _onLevelUp;
        }

        private void OnStatValueChanged(StatDef def, float oldValue, float newValue)
        {
            if (def.Id == StatDefDataLoader.CurrentHealth || def.Id == StatDefDataLoader.MaxHealth)
                RefreshHealth();
            else if (def.Id == StatDefDataLoader.CurrentMana || def.Id == StatDefDataLoader.MaxMana)
                RefreshMana();
        }

        private void OnXpChanged(int newXp, int threshold) => RefreshXp();

        private void OnLevelUp(int newLevel) => RefreshXp();

        private void RefreshHealth()
        {
            if (_stats == null) return;
            var curDef = StatDefDataLoader.Instance.GetStatDefById(StatDefDataLoader.CurrentHealth);
            var maxDef = StatDefDataLoader.Instance.GetStatDefById(StatDefDataLoader.MaxHealth);
            float hp = _stats.Get(curDef);
            float max = _stats.Get(maxDef);
            SetBar(_healthBar, _healthText, hp, max);
        }

        private void RefreshMana()
        {
            if (_stats == null) return;
            var curDef = StatDefDataLoader.Instance.GetStatDefById(StatDefDataLoader.CurrentMana);
            var maxDef = StatDefDataLoader.Instance.GetStatDefById(StatDefDataLoader.MaxMana);
            float mp = _stats.Get(curDef);
            float max = _stats.Get(maxDef);
            SetBar(_manaBar, _manaText, mp, max);
        }

        private void RefreshXp()
        {
            var growth = Growth.GrowthService.Instance;
            _levelLabel.Text = $"Lv {growth.Level}";
            float threshold = growth.Profile != null
                ? Math.Max(1f, growth.Profile.ThresholdFor(growth.Level + 1)) : 1f;
            _xpBar.MaxValue = threshold;
            _xpBar.Value = Math.Min(growth.Xp, threshold);
        }

        private static void SetBar(ProgressBar bar, Label text, float cur, float max)
        {
            float safeMax = Math.Max(1f, max);
            bar.MaxValue = safeMax;
            bar.Value = Math.Clamp(cur, 0f, safeMax);
            text.Text = $"{(int)Math.Round(cur)}/{(int)Math.Round(max)}";
        }

        #region UI 构建

        private void BuildUi()
        {
            var root = new Control { Name = "HudRoot" };
            root.SetAnchorsPreset(Control.LayoutPreset.FullRect);
            AddChild(root);
            BuildStatusPanel(root);
        }

        private void BuildStatusPanel(Control root)
        {
            var panel = new VBoxContainer { Name = "StatusPanel", Position = new Vector2(24, 24) };
            root.AddChild(panel);

            _levelLabel = MakeLabel(24, new Color(1f, 0.9f, 0.4f));
            panel.AddChild(_levelLabel);

            var hpRow = new HBoxContainer();
            panel.AddChild(hpRow);
            _healthBar = MakeBar(new Color(0.85f, 0.2f, 0.2f), new Vector2(260, 18));
            hpRow.AddChild(_healthBar);
            _healthText = MakeLabel(14, Colors.White);
            hpRow.AddChild(_healthText);

            var mpRow = new HBoxContainer();
            panel.AddChild(mpRow);
            _manaBar = MakeBar(new Color(0.25f, 0.45f, 0.95f), new Vector2(200, 12));
            mpRow.AddChild(_manaBar);
            _manaText = MakeLabel(12, Colors.White);
            mpRow.AddChild(_manaText);

            _xpBar = MakeBar(new Color(0.95f, 0.8f, 0.2f), new Vector2(260, 8));
            panel.AddChild(_xpBar);
        }

        private Label MakeLabel(int fontSize, Color color)
        {
            var label = new Label();
            if (_font != null) label.AddThemeFontOverride("font", _font);
            label.AddThemeFontSizeOverride("font_size", fontSize);
            label.AddThemeColorOverride("font_color", color);
            label.AddThemeColorOverride("font_outline_color", new Color(0, 0, 0, 0.8f));
            label.AddThemeConstantOverride("outline_size", 2);
            return label;
        }

        private ProgressBar MakeBar(Color fill, Vector2 size)
        {
            var bar = new ProgressBar
            {
                MinValue = 0,
                MaxValue = 1,
                Value = 0,
                CustomMinimumSize = size,
                ShowPercentage = false
            };
            var bg = new StyleBoxFlat { BgColor = new Color(0.1f, 0.1f, 0.12f, 0.8f), CornerRadiusTopLeft = 3, CornerRadiusTopRight = 3, CornerRadiusBottomLeft = 3, CornerRadiusBottomRight = 3 };
            var fg = new StyleBoxFlat { BgColor = fill, CornerRadiusTopLeft = 3, CornerRadiusTopRight = 3, CornerRadiusBottomLeft = 3, CornerRadiusBottomRight = 3 };
            bar.AddThemeStyleboxOverride("background", bg);
            bar.AddThemeStyleboxOverride("fill", fg);
            return bar;
        }

        #endregion

        #region 测试只读访问器

        public float HealthFraction => BarFraction(_healthBar);
        public string HealthText => _healthText?.Text ?? "";
        public float ManaFraction => BarFraction(_manaBar);
        public string ManaText => _manaText?.Text ?? "";
        public float XpFraction => BarFraction(_xpBar);
        public string LevelText => _levelLabel?.Text ?? "";

        private static float BarFraction(ProgressBar bar)
        {
            if (bar == null || bar.MaxValue <= 0) return 0f;
            return (float)(bar.Value / bar.MaxValue);
        }

        #endregion
    }
}
