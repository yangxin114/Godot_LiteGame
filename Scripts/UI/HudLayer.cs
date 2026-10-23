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

        private readonly Action<Combat.DamageEvent> _onDamage;
        private readonly Action<Combat.HealEvent> _onHeal;

        private ProgressBar _bossBar;
        private Label _bossName;
        private Label _bossText;
        private string _trackedEnemyId;
        private StatContainer _trackedStats;
        private readonly Action<Combat.DeathEvent> _onDeath;
        private readonly Action<StatDef, float, float> _onBossStatChanged;

        private Font _font;

        // 技能栏:槽位面板/冷却遮罩/技能 id 平行列表(重建时同步清空)
        private VBoxContainer _skillBarRoot;
        private readonly System.Collections.Generic.List<Panel> _slotPanels = new();
        private readonly System.Collections.Generic.List<ColorRect> _slotMasks = new();
        private readonly System.Collections.Generic.List<string> _slotSkillIds = new();
        // 记录每槽上次应用的是否装备态:避免每帧重复 AddThemeStyleboxOverride 覆写主题缓存
        private readonly System.Collections.Generic.List<bool> _slotEquippedApplied = new();
        private StyleBoxFlat _slotStyleNormal;
        private StyleBoxFlat _slotStyleEquipped;

        // 浮动数字子层与同屏上限(上限防极端刷屏:AOE 连发时旧数字被挤掉)
        private Control _floatingLayer;
        private const int FloatingTextMaxCount = 32;

        /// <summary>
        /// 玩家节点是否仍然存活:跨关卡的玩家节点会被释放,?. 不防已释放实例,
        /// HUD 跨关卡持久,必须在每次解引用 _player 前用 IsInstanceValid 兜底。
        /// </summary>
        private bool PlayerAlive => _player != null && GodotObject.IsInstanceValid(_player);

        public HudLayer()
        {
            Layer = 32;
            _onStatChanged = OnStatValueChanged;
            _onXpChanged = OnXpChanged;
            _onLevelUp = OnLevelUp;
            _onDamage = OnDamageEvent;
            _onHeal = OnHealEvent;
            _onDeath = OnDeathEvent;
            _onBossStatChanged = OnBossStatValueChanged;
        }

        public override void _Ready()
        {
            _font = ResourceLoader.Exists("res://Fonts/DotGothic16-Regular.ttf")
                ? GD.Load<Font>("res://Fonts/DotGothic16-Regular.ttf") : null;
            BuildUi();
            // 浮动数字独立于玩家绑定:伤害/治疗事件在实体侧结算,无需 BindPlayer 也能显示
            Combat.DamageService.DamageEvents.Subscribe(_onDamage);
            Combat.DamageService.HealEvents.Subscribe(_onHeal);
            Combat.DamageService.DeathEvents.Subscribe(_onDeath);
            Logger2.Info("HudLayer: ready");
        }

        public override void _ExitTree()
        {
            // HUD 跨关卡持久但 BackToMenu 会释放:退出时退订,避免向已释放层发布
            Combat.DamageService.DamageEvents.Unsubscribe(_onDamage);
            Combat.DamageService.HealEvents.Unsubscribe(_onHeal);
            Combat.DamageService.DeathEvents.Unsubscribe(_onDeath);
            UntrackEnemy();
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
            // 玩家可能已随关卡释放:_stats 亦随解绑清空,统一前置判活避免访问已释放实例
            // Boss 条独立于玩家绑定刷新:同血/蓝,伤害路径先 Get 后 SetBase,
            // ValueChanged 滞后到下次 Get,需轮询兜底
            if (_trackedStats != null) RefreshBossBar();
            if (!PlayerAlive) return;
            if (_stats == null) return;
            RefreshHealth();
            RefreshMana();
        }

        public override void _Process(double delta)
        {
            // 玩家可能已随关卡释放:轮询入口先判活,防止 ObjectDisposedException
            if (!PlayerAlive) return;
            RefreshSkillBarFrame();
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
            RebuildSkillBar();
        }

        private void UnbindPlayerStatEvents()
        {
            if (_stats != null) _stats.ValueChanged -= _onStatChanged;
            _stats = null;
            Growth.GrowthService.Instance.XpChanged -= _onXpChanged;
            Growth.GrowthService.Instance.LevelUp -= _onLevelUp;
            // 退订后清空引用:玩家节点释放后 ?. 不防已释放实例,轮询路径需凭 null 判活
            _player = null;
        }

        private void OnStatValueChanged(StatDef def, float oldValue, float newValue)
        {
            if (def.Id == StatDefDataLoader.CurrentHealth || def.Id == StatDefDataLoader.MaxHealth)
                RefreshHealth();
            else if (def.Id == StatDefDataLoader.CurrentMana || def.Id == StatDefDataLoader.MaxMana)
                RefreshMana();
        }

        private void OnXpChanged(int newXp, int threshold) => RefreshXp();

        private void OnLevelUp(int newLevel)
        {
            RefreshXp();
            RebuildSkillBar(); // 升级可能解锁新技能,槽位随已学列表重建
        }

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
            BuildSkillBar(root);
            BuildFloatingLayer(root);
            BuildBossBar(root);
        }

        /// <summary>浮动数字层:全屏透明容器,不拦截鼠标</summary>
        private void BuildFloatingLayer(Control root)
        {
            _floatingLayer = new Control { Name = "FloatingTextLayer", MouseFilter = Control.MouseFilterEnum.Ignore };
            _floatingLayer.SetAnchorsPreset(Control.LayoutPreset.FullRect);
            root.AddChild(_floatingLayer);
        }

        private void BuildBossBar(Control root)
        {
            var box = new VBoxContainer { Name = "BossBar" };
            box.SetAnchorsPreset(Control.LayoutPreset.CenterTop);
            box.GrowHorizontal = Control.GrowDirection.Both;
            box.Position = new Vector2(-300, 28);
            root.AddChild(box);

            _bossName = MakeLabel(20, new Color(1f, 0.5f, 0.4f));
            _bossName.HorizontalAlignment = HorizontalAlignment.Center;
            box.AddChild(_bossName);

            _bossBar = MakeBar(new Color(0.8f, 0.15f, 0.3f), new Vector2(600, 16));
            box.AddChild(_bossBar);

            _bossText = MakeLabel(13, Colors.White);
            _bossText.HorizontalAlignment = HorizontalAlignment.Center;
            box.AddChild(_bossText);

            SetBossBarVisible(false);
        }

        private void SetBossBarVisible(bool visible)
        {
            (_bossName.GetParent() as Control).Visible = visible;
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

        /// <summary>技能栏容器:屏幕左下角(与右上状态面板对角布局)</summary>
        private void BuildSkillBar(Control root)
        {
            _slotStyleNormal = new StyleBoxFlat
            {
                BgColor = new Color(0.12f, 0.13f, 0.16f, 0.85f),
                BorderColor = new Color(0.4f, 0.4f, 0.45f),
                BorderWidthBottom = 1, BorderWidthTop = 1, BorderWidthLeft = 1, BorderWidthRight = 1,
                CornerRadiusTopLeft = 4, CornerRadiusTopRight = 4, CornerRadiusBottomLeft = 4, CornerRadiusBottomRight = 4,
                ContentMarginLeft = 8, ContentMarginRight = 8, ContentMarginTop = 4, ContentMarginBottom = 4
            };
            _slotStyleEquipped = new StyleBoxFlat
            {
                BgColor = new Color(0.2f, 0.16f, 0.1f, 0.9f),
                BorderColor = new Color(0.95f, 0.8f, 0.2f),
                BorderWidthBottom = 2, BorderWidthTop = 2, BorderWidthLeft = 2, BorderWidthRight = 2,
                CornerRadiusTopLeft = 4, CornerRadiusTopRight = 4, CornerRadiusBottomLeft = 4, CornerRadiusBottomRight = 4,
                ContentMarginLeft = 8, ContentMarginRight = 8, ContentMarginTop = 4, ContentMarginBottom = 4
            };
            _skillBarRoot = new VBoxContainer { Name = "SkillBar" };
            // BottomLeft + Minsize + 边距 24:最小尺寸矩形贴左下,随内容向上生长
            _skillBarRoot.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.BottomLeft,
                Control.LayoutPresetMode.Minsize, 24);
            root.AddChild(_skillBarRoot);
        }

        /// <summary>按当前已学技能重建槽位(绑定/升级时调用;不逐帧重建)</summary>
        private void RebuildSkillBar()
        {
            // 升级事件可能在玩家已释放后到达:先判活再取 SkillSystem
            if (!PlayerAlive || _player.SkillSystem == null) return;
            foreach (var panel in _slotPanels) panel.QueueFree();
            _slotPanels.Clear();
            _slotMasks.Clear();
            _slotSkillIds.Clear();
            _slotEquippedApplied.Clear();

            var skills = _player.SkillSystem.GetAllSkills();
            int count = Math.Min(skills.Length, Components.InputHandlerComponent.SkillSlotCount);
            if (skills.Length > Components.InputHandlerComponent.SkillSlotCount)
                Logger2.Warn("HudLayer.RebuildSkillBar: learned skills {0} exceed slots {1}, truncated", skills.Length, Components.InputHandlerComponent.SkillSlotCount);
            for (int i = 0; i < count; i++)
            {
                var def = skills[i].Def;
                if (def == null) continue;
                var panel = new Panel { CustomMinimumSize = new Vector2(150, 30) };
                panel.AddThemeStyleboxOverride("panel", _slotStyleNormal);
                _skillBarRoot.AddChild(panel);

                var label = MakeLabel(14, Colors.White);
                label.Text = $"{i + 1}  {def.SkillName}";
                label.SetAnchorsPreset(Control.LayoutPreset.FullRect);
                label.HorizontalAlignment = HorizontalAlignment.Left;
                label.VerticalAlignment = VerticalAlignment.Center;
                panel.AddChild(label);

                var mask = new ColorRect
                {
                    Color = new Color(0, 0, 0, 0.55f),
                    MouseFilter = Control.MouseFilterEnum.Ignore
                };
                mask.SetAnchorsPreset(Control.LayoutPreset.BottomWide);
                mask.OffsetLeft = 0; mask.OffsetRight = 0; mask.OffsetTop = 0; mask.OffsetBottom = 0;
                panel.AddChild(mask);

                _slotPanels.Add(panel);
                _slotMasks.Add(mask);
                _slotSkillIds.Add(def.SkillId);
                _slotEquippedApplied.Add(false); // 初始按未装备(normal)样式,首帧若已装备再覆写
            }
        }

        /// <summary>统一冷却比例计算:供逐帧刷新与测试访问器共用(无实例/无冷却记 0)</summary>
        private float ComputeCooldownFraction(string skillId)
        {
            var inst = _player.SkillSystem.GetSkill(skillId);
            float total = inst?.ActualCooldown ?? 0f;
            if (total <= 0f) return 0f;
            float remaining = Skills.CooldownService.Instance.Remaining(_player, skillId);
            return Math.Clamp(remaining / total, 0f, 1f);
        }

        /// <summary>逐帧刷新冷却遮罩与装备高亮(CooldownService 无变更事件,轮询)</summary>
        private void RefreshSkillBarFrame()
        {
            if (!PlayerAlive || _player.SkillSystem == null) return;
            string equipped = _player.SkillSystem.EquippedSkillId;
            for (int i = 0; i < _slotSkillIds.Count; i++)
            {
                float fraction = ComputeCooldownFraction(_slotSkillIds[i]);
                // 遮罩自下而上:高度=槽高×剩余比例
                float maskHeight = _slotPanels[i].Size.Y * fraction;
                _slotMasks[i].Size = new Vector2(_slotPanels[i].Size.X, maskHeight);
                // 仅装备态变化时覆写主题,避免每帧 AddThemeStyleboxOverride 破坏主题缓存
                bool isEquipped = _slotSkillIds[i] == equipped;
                if (isEquipped != _slotEquippedApplied[i])
                {
                    _slotPanels[i].AddThemeStyleboxOverride("panel",
                        isEquipped ? _slotStyleEquipped : _slotStyleNormal);
                    _slotEquippedApplied[i] = isEquipped;
                }
            }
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

        #region 浮动伤害/治疗数字
        private void OnDamageEvent(Combat.DamageEvent e)
        {
            var entity = Entities.EntityService.Instance.FindById(e.TargetEntityId);
            var world = entity is Godot.Node2D node ? node.GlobalPosition : Vector2.Zero;
            SpawnFloating(world, ((int)Math.Round(e.Amount)).ToString(), ColorOfDamageType(e.DamageTypeId));
        }

        private void OnHealEvent(Combat.HealEvent e)
        {
            var entity = Entities.EntityService.Instance.FindById(e.TargetEntityId);
            var world = entity is Godot.Node2D node ? node.GlobalPosition : Vector2.Zero;
            SpawnFloating(world, "+" + (int)Math.Round(e.Amount), new Color(0.3f, 0.9f, 0.4f));
        }

        private static Color ColorOfDamageType(string damageTypeId) => damageTypeId switch
        {
            "Fire" => new Color(1f, 0.6f, 0.2f),
            "True" => new Color(1f, 0.25f, 0.25f),
            _ => Colors.White
        };

        /// <summary>世界坐标转本层坐标(CanvasLayer 恒等变换下即画布坐标)并生成数字</summary>
        private void SpawnFloating(Vector2 worldPos, string text, Color color)
        {
            // 上限淘汰:QueueFree 到帧末才真正移除,GetChildCount 不随之下降,
            // 必须按"未排队删除"的节点计数,否则同帧连发数字会死循环
            int alive = 0;
            Node oldest = null;
            foreach (Node child in _floatingLayer.GetChildren())
            {
                if (child.IsQueuedForDeletion()) continue;
                alive++;
                oldest ??= child;
            }
            if (alive >= FloatingTextMaxCount && oldest != null)
                oldest.QueueFree();
            var label = new FloatingDamageLabel
            {
                Text = text,
                Modulate = color,
                Position = GetViewport().GetCanvasTransform() * worldPos
            };
            _floatingLayer.AddChild(label);
            label.Launch(_font);
        }

        #endregion

        #region Boss 血条

        /// <summary>追踪敌方实体血条(P5 Boss 登场调用;死亡自动解除)</summary>
        public void TrackEnemy(string entityId, string displayName)
        {
            UntrackEnemy();
            var entity = Entities.EntityService.Instance.FindById(entityId);
            if (entity is not Entities.CharacterEntity ce || ce.GetStatContainer() == null)
            {
                Logger2.Warn("HudLayer.TrackEnemy: entity not found or no stats - {0}", entityId);
                return;
            }
            _trackedEnemyId = entityId;
            _trackedStats = ce.GetStatContainer();
            _trackedStats.ValueChanged += _onBossStatChanged;
            _bossName.Text = displayName;
            RefreshBossBar();
            SetBossBarVisible(true);
        }

        public void UntrackEnemy()
        {
            if (_trackedStats != null) _trackedStats.ValueChanged -= _onBossStatChanged;
            _trackedStats = null;
            _trackedEnemyId = null;
            SetBossBarVisible(false);
        }

        private void OnBossStatValueChanged(StatDef def, float oldValue, float newValue)
        {
            if (def.Id == StatDefDataLoader.CurrentHealth || def.Id == StatDefDataLoader.MaxHealth)
                RefreshBossBar();
        }

        private void RefreshBossBar()
        {
            if (_trackedStats == null) return;
            var curDef = StatDefDataLoader.Instance.GetStatDefById(StatDefDataLoader.CurrentHealth);
            var maxDef = StatDefDataLoader.Instance.GetStatDefById(StatDefDataLoader.MaxHealth);
            SetBar(_bossBar, _bossText, _trackedStats.Get(curDef), _trackedStats.Get(maxDef));
        }

        private void OnDeathEvent(Combat.DeathEvent e)
        {
            if (_trackedEnemyId != null && e.VictimEntityId == _trackedEnemyId)
                UntrackEnemy();
        }

        #endregion

        #region 测试只读访问器

        public float HealthFraction => BarFraction(_healthBar);
        public string HealthText => _healthText?.Text ?? "";
        public float ManaFraction => BarFraction(_manaBar);
        public string ManaText => _manaText?.Text ?? "";
        public float XpFraction => BarFraction(_xpBar);
        public string LevelText => _levelLabel?.Text ?? "";

        public int SkillSlotCount => _slotSkillIds.Count;

        /// <summary>当前存活的浮动数字数(QueueFree 排队中的仍计入,直到帧末真正移除)</summary>
        public int FloatingTextCount => _floatingLayer?.GetChildCount() ?? 0;

        public FloatingDamageLabel GetFloatingText(int index)
        {
            if (_floatingLayer == null || index < 0 || index >= _floatingLayer.GetChildCount()) return null;
            return _floatingLayer.GetChild(index) as FloatingDamageLabel;
        }
        public string GetSlotSkillName(int index) =>
            index >= 0 && index < _slotSkillIds.Count ? _slotSkillIds[index] : null;

        public bool BossBarVisible => _bossName != null && _bossName.GetParent() is Control box
            && box.Visible;
        public string BossName => _bossName?.Text ?? "";
        public float BossFraction => BarFraction(_bossBar);

        public bool IsSlotEquipped(int index)
        {
            // 玩家可能已释放:先判活,否则 ?. 链上仍会解引用已释放实例
            if (!PlayerAlive) return false;
            if (index < 0 || index >= _slotSkillIds.Count) return false;
            return _slotSkillIds[index] == _player?.SkillSystem?.EquippedSkillId;
        }

        public float GetSlotCooldownFraction(int index)
        {
            // 玩家可能已释放:先判活,再走统一冷却计算
            if (!PlayerAlive || _player.SkillSystem == null) return 0f;
            if (index < 0 || index >= _slotSkillIds.Count) return 0f;
            return ComputeCooldownFraction(_slotSkillIds[index]);
        }

        private static float BarFraction(ProgressBar bar)
        {
            if (bar == null || bar.MaxValue <= 0) return 0f;
            return (float)(bar.Value / bar.MaxValue);
        }

        #endregion
    }
}
