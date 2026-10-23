using Godot;
using System;
using Numerical;
using Logs;

namespace Characters
{
    /// <summary>
    /// Player属性管理器
    /// 专门负责Player的数值系统初始化、管理和业务逻辑处理
    /// </summary>
    public partial class PlayerStatsManager : Node
    {
        #region 字段和属性

        private Player _player;
        private bool _isInitialized = false;

        public StatContainer statContainer = new ();

        #endregion

        #region 生命周期方法

        /// <summary>
        /// 清理资源
        /// </summary>
        public override void _ExitTree()
        {
            // 移除事件监听器
            if (_player?.GetStatContainer() != null)
            {
                _player.GetStatContainer().ValueChanged -= OnStatValueChanged;
                _player.GetStatContainer().ModifierAdded -= OnModifierAdded;
                _player.GetStatContainer().ModifierRemoved -= OnModifierRemoved;
            }
            
            Logger2.Info("PlayerStatsManager: 资源清理完成");
        }

        #endregion

        #region 初始化和设置

        /// <summary>
        /// 初始化属性管理器
        /// </summary>
        public void Initialize(Player player)
        {
            if (_isInitialized)
            {
                Logger2.Warn("PlayerStatsManager: 已经初始化过了");
                return;
            }

            _player = player ?? throw new ArgumentNullException(nameof(player));
            _isInitialized = true;
            
            Logger2.Info("PlayerStatsManager: 初始化完成");
        }

        /// <summary>
        /// 初始化玩家属性系统
        /// </summary>
        public void InitStats()
        {
            if (!_isInitialized)
            {
                Logger2.Error("PlayerStatsManager: 请先调用Initialize方法");
                return;
            }

            Logger2.Info("PlayerStatsManager.InitStats: 开始初始化玩家属性系统");
            
            try
            {
                // 确保Stats容器已正确关联
                statContainer.Owner = _player;
                
                // 从PlayerData加载基础属性
                LoadBaseStatsFromPlayerData();
                
                // 写入扩展属性(来自 JSON Stats 的非核心属性)
                if (_player.PlayerData?.ExtraStats is { Count: > 0 })
                {
                    foreach (var kv in _player.PlayerData.ExtraStats)
                    {
                        // ExtraStats 只应包含非核心属性,若混入核心属性则跳过,避免覆盖刚由 LoadBaseStatsFromPlayerData 写入的核心值
                        if (kv.Key == StatDefDataLoader.CurrentHealth ||
                            kv.Key == StatDefDataLoader.MaxHealth ||
                            kv.Key == StatDefDataLoader.MoveSpeed)
                        {
                            Logger2.Warn($"PlayerStatsManager.InitStats: core stat {kv.Key} in ExtraStats, skipped");
                            continue;
                        }
                        var def = StatDefDataLoader.Instance.GetStatDefById(kv.Key);
                        if (def == null)
                        {
                            Logger2.Warn($"PlayerStatsManager.InitStats: unknown stat {kv.Key}, skipped");
                            continue;
                        }
                        _player.GetStatContainer().EnsureStat(def);
                        _player.GetStatContainer().SetBase(def, kv.Value);
                        Logger2.Debug($"PlayerStatsManager.InitStats: ExtraStat {kv.Key} = {kv.Value}");
                    }
                }
                
                // mana 显式兜底:默认路径由 StatDef DefaultValue=100 隐式播种,此块只处理显式配置了非正值的情况(如 ExtraStats 写 0),
                // 并保证生成时即存在属性(HUD 可先于首次施法绑定)
                var maxManaDef = StatDefDataLoader.Instance.GetStatDefById(StatDefDataLoader.MaxMana);
                var curManaDef = StatDefDataLoader.Instance.GetStatDefById(StatDefDataLoader.CurrentMana);
                if (maxManaDef != null && curManaDef != null)
                {
                    _player.GetStatContainer().EnsureStat(maxManaDef);
                    _player.GetStatContainer().EnsureStat(curManaDef);
                    const float DEFAULT_MANA = 100f;
                    // 显式 max<=0 → 回到默认 100
                    if (_player.GetStatContainer().Get(maxManaDef) <= 0f)
                    {
                        _player.GetStatContainer().SetBase(maxManaDef, DEFAULT_MANA);
                        Logger2.Debug("PlayerStatsManager.InitStats: max mana defaulted to {0}", DEFAULT_MANA);
                    }
                    // 显式 current<=0 → 补到当前 max
                    if (_player.GetStatContainer().Get(curManaDef) <= 0f)
                    {
                        _player.GetStatContainer().SetBase(curManaDef, _player.GetStatContainer().Get(maxManaDef));
                        Logger2.Debug("PlayerStatsManager.InitStats: current mana filled to max");
                    }
                }

                // 设置属性变化监听器
                SetupStatListeners();
                
                Logger2.Info("PlayerStatsManager.InitStats: 玩家属性系统初始化完成");
            }
            catch (Exception ex)
            {
                Logger2.Error("PlayerStatsManager.InitStats: 初始化过程中发生错误 - {0}", ex.Message);
                ErrorReporter.Report(ex, "Player属性初始化");
            }
        }
        
        /// <summary>
        /// 从PlayerData加载基础属性值
        /// </summary>
        private void LoadBaseStatsFromPlayerData()
        {
            // 获取必要的属性定义
            var currentHealthDef = StatDefDataLoader.Instance.GetStatDefById(StatDefDataLoader.CurrentHealth);
            var maxHealthDef = StatDefDataLoader.Instance.GetStatDefById(StatDefDataLoader.MaxHealth);
            var moveSpeedDef = StatDefDataLoader.Instance.GetStatDefById(StatDefDataLoader.MoveSpeed);
            
            // 验证属性定义是否存在
            if (currentHealthDef == null || maxHealthDef == null || moveSpeedDef == null)
            {
                Logger2.Error("PlayerStatsManager.LoadBaseStatsFromPlayerData: 无法找到必要的属性定义");
                return;
            }
            
            // 确保属性实例存在
            _player.GetStatContainer().EnsureStat(currentHealthDef);
            _player.GetStatContainer().EnsureStat(maxHealthDef);
            _player.GetStatContainer().EnsureStat(moveSpeedDef);
            
            // 从PlayerData设置初始值（如果有配置的话）
            if (_player.PlayerData != null)
            {
                // 设置生命值
                if (_player.PlayerData.MaxHP > 0)
                {
                    _player.GetStatContainer().SetBase(maxHealthDef, _player.PlayerData.MaxHP);
                    _player.GetStatContainer().SetBase(currentHealthDef, 
                        _player.PlayerData.CurrentHP > 0 ? _player.PlayerData.CurrentHP : _player.PlayerData.MaxHP);
                }
                
                // 设置移动速度
                if (_player.PlayerData.MoveSpeed > 0)
                {
                    _player.GetStatContainer().SetBase(moveSpeedDef, _player.PlayerData.MoveSpeed);
                }
                
                Logger2.Info("PlayerStatsManager.LoadBaseStatsFromPlayerData: 从PlayerData加载配置 - Health:{0}/{1}, Speed:{2}", 
                    _player.PlayerData.CurrentHP, _player.PlayerData.MaxHP, _player.PlayerData.MoveSpeed);
            }
            else
            {
                // 使用合理的默认值而不是StatDef的默认值
                const float DEFAULT_MAX_HEALTH = 100f;
                const float DEFAULT_MOVE_SPEED = 100f;
                
                _player.GetStatContainer().SetBase(maxHealthDef, DEFAULT_MAX_HEALTH);
                _player.GetStatContainer().SetBase(currentHealthDef, DEFAULT_MAX_HEALTH); // 当前生命等于最大生命
                _player.GetStatContainer().SetBase(moveSpeedDef, DEFAULT_MOVE_SPEED);
                
                Logger2.Info("PlayerStatsManager.LoadBaseStatsFromPlayerData: 使用默认属性值初始化 - Health:100/100, Speed:200");
            }
        }
        
        /// <summary>
        /// 设置属性变化监听器
        /// </summary>
        private void SetupStatListeners()
        {
            // 监听生命值变化
            _player.GetStatContainer().ValueChanged += OnStatValueChanged;
            
            // 监听修饰器变化
            _player.GetStatContainer().ModifierAdded += OnModifierAdded;
            _player.GetStatContainer().ModifierRemoved += OnModifierRemoved;
            
            Logger2.Debug("PlayerStatsManager.SetupStatListeners: 属性监听器设置完成");
        }

        #endregion

        #region 属性事件处理

        /// <summary>
        /// 属性值变化回调
        /// </summary>
        private void OnStatValueChanged(StatDef def, float oldValue, float newValue)
        {
            Logger2.Debug("PlayerStatsManager.OnStatValueChanged: {0} 从 {1} 变为 {2}", def.Id, oldValue, newValue);
            
            // 特定属性的业务逻辑处理
            if (def.Id == StatDefDataLoader.CurrentHealth)
            {
                HandleHealthChange(oldValue, newValue);
            }
            else if (def.Id == StatDefDataLoader.MaxHealth)
            {
                HandleMaxHealthChange(oldValue, newValue);
            }
        }
        
        /// <summary>
        /// 处理生命值变化
        /// </summary>
        private void HandleHealthChange(float oldValue, float newValue)
        {
            // 检查死亡条件
            if (newValue <= 0)
            {
                Logger2.Info("PlayerStatsManager.HandleHealthChange: 玩家死亡");
                _player.SetState("Dead");
            }
            // TODO: 更新UI血条等
        }
        
        /// <summary>
        /// 处理最大生命值变化
        /// </summary>
        private void HandleMaxHealthChange(float oldValue, float newValue)
        {
            // 确保当前生命值不超过最大生命值
            var currentHealthDef = StatDefDataLoader.Instance.GetStatDefById(StatDefDataLoader.CurrentHealth);
            var currentHealth = _player.GetStatContainer().Get(currentHealthDef);
            
            if (currentHealth > newValue)
            {
                _player.GetStatContainer().SetBase(currentHealthDef, newValue);
            }
            
            // TODO: 更新UI最大血条显示
        }
        
        /// <summary>
        /// 修饰器添加回调
        /// </summary>
        private void OnModifierAdded(ModifierInstance modifier)
        {
            Logger2.Info("PlayerStatsManager.OnModifierAdded: 添加修饰器 {0}", modifier.Def?.Target?.Id ?? "Unknown");
            // TODO: 处理Buff/Debuff添加的视觉反馈
        }
        
        /// <summary>
        /// 修饰器移除回调
        /// </summary>
        private void OnModifierRemoved(ModifierInstance modifier)
        {
            Logger2.Info("PlayerStatsManager.OnModifierRemoved: 移除修饰器 {0}", modifier.Def?.Target?.Id ?? "Unknown");
            // TODO: 处理Buff/Debuff移除的视觉反馈
        }

        #endregion
    }
}