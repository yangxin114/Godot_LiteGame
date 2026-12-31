using System;
using Godot;
using Logs;
using Scenes;

namespace UI
{
    /// <summary>
    /// 结算界面(死亡/胜利双模式):显示到达关卡/击杀/用时,按钮转发意图给 LevelManager。
    /// 不持有流程逻辑;经 SceneManager.LoadAdditive 挂到根,由 LevelManager 负责卸载。
    /// </summary>
    public partial class SettlementScreen : CanvasLayer
    {
        private Label _titleLabel;
        private Label _statsLabel;
        private Button _primaryButton;
        private Button _menuButton;
        private bool _victory;

        public override void _Ready()
        {
            Layer = 64;
            BuildUi();
        }

        private void BuildUi()
        {
            var overlay = new Control();
            overlay.SetAnchorsPreset(Control.LayoutPreset.FullRect);

            var dim = new ColorRect
            {
                Color = new Color(0, 0, 0, 0.65f)
            };
            dim.SetAnchorsPreset(Control.LayoutPreset.FullRect);

            var center = new CenterContainer();
            center.SetAnchorsPreset(Control.LayoutPreset.FullRect);

            var box = new VBoxContainer();
            // Godot 4 无 ThemeOverrideConstantsSeperation 属性,等价走主题常量覆盖
            box.AddThemeConstantOverride("separation", 24);

            _titleLabel = new Label
            {
                Text = "阵亡",
                HorizontalAlignment = HorizontalAlignment.Center
            };
            var heading=GameTypography.Face(true);
            GameTypography.Apply(_titleLabel,heading,46,GameTypography.Gold);

            _statsLabel = new Label
            {
                Text = "",
                HorizontalAlignment = HorizontalAlignment.Center
            };
            GameTypography.Apply(_statsLabel,GameTypography.Face(),22,GameTypography.Paper);

            var buttons = new HBoxContainer
            {
                Alignment = BoxContainer.AlignmentMode.Center
            };
            buttons.AddThemeConstantOverride("separation", 16);
            _primaryButton = new Button { Text = "重试本关", CustomMinimumSize = new Vector2(160, 48) };
            _menuButton = new Button { Text = "返回主菜单", CustomMinimumSize = new Vector2(160, 48) };
            GameTypography.Apply(_primaryButton,heading,20,GameTypography.Jade);
            GameTypography.Apply(_menuButton,heading,20,GameTypography.Paper);
            _primaryButton.Pressed += OnPrimaryPressed;
            _menuButton.Pressed += OnMenuPressed;

            buttons.AddChild(_primaryButton);
            buttons.AddChild(_menuButton);
            box.AddChild(_titleLabel);
            box.AddChild(_statsLabel);
            box.AddChild(buttons);
            center.AddChild(box);
            overlay.AddChild(dim);
            overlay.AddChild(center);
            AddChild(overlay);
        }

        /// <summary>设置结算模式并刷新统计(数据全部读 LevelManager)</summary>
        public void SetMode(bool victory)
        {
            _victory = victory;
            _titleLabel.AddThemeColorOverride("font_color",victory?GameTypography.Gold:GameTypography.Risk);
            _titleLabel.Text = victory ? "通关" : "阵亡";
            _primaryButton.Text = victory ? "再来一轮" : "重试本关";

            var lm = LevelManager.Instance;
            int levelReached = lm != null ? lm.CurrentLevelIndex + 1 : 0;
            int kills = lm?.KillCount ?? 0;
            var elapsed = System.TimeSpan.FromSeconds(lm?.RunElapsed ?? 0);
            _statsLabel.Text = $"到达关卡 {levelReached}    击杀 {kills}    用时 {elapsed.Minutes:00}:{elapsed.Seconds:00}";
        }

        private void OnPrimaryPressed()
        {
            // 丢弃返回值的异步推进:兜底捕获防止异常静默丢失(状态机由 LevelManager 自行复位)
            try
            {
                var lm = LevelManager.Instance;
                if (lm == null)
                {
                    Logger2.Error("SettlementScreen: LevelManager missing, primary button ignored");
                    return;
                }
                if (_victory)
                    _ = lm.StartRun();
                else
                    _ = lm.RestartLevel();
            }
            catch (Exception ex)
            {
                Logger2.Error("SettlementScreen: primary action failed - {0}", ex.Message);
            }
        }

        private void OnMenuPressed()
        {
            try
            {
                var lm = LevelManager.Instance;
                if (lm == null) return;
                _ = lm.BackToMenu();
            }
            catch (Exception ex)
            {
                Logger2.Error("SettlementScreen: back to menu failed - {0}", ex.Message);
            }
        }
    }
}
