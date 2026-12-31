using System;
using System.Threading.Tasks;
using Godot;
using Logs;
using Core;
using Combat;
using Entities;

namespace Scenes
{
    /// <summary>
    /// 关卡推进状态机:StartRun → 逐关(清波→出口解锁→进门)→ 末关胜利 / 玩家死亡 → 结算 → 重开循环。
    /// 常驻根节点(随场景切换存活);关卡内容只经事件钩子挂接,不持有关卡内部逻辑。
    /// 生产侧禁用 GameRoot.Reset(仅测试用);场景切换依赖实体 _ExitTree 自注销。
    /// </summary>
    public partial class LevelManager : Node
    {
        /// <summary>开始菜单场景路径(流程基础设施,非关卡内容)</summary>
        private const string StartMenuPath = "res://Scenes/StartMenu.tscn";

        public static LevelManager Instance { get; private set; }

        [Export] public string ProgressionPath { get; set; } = "res://Data/Levels/Progression.tres";

        /// <summary>切场景淡出时长(测试置 0 加速)</summary>
        [Export] public float TransitionDuration { get; set; } = 0.3f;

        public enum LevelFlowState { Idle, Running, LevelCleared, Victory, Defeat }

        /// <summary>关卡开始(0-based 下标)</summary>
        public event Action<int> LevelStarted;

        /// <summary>本关波次清空(出口解锁)</summary>
        public event Action<int> LevelCleared;

        /// <summary>末关通关(全流程胜利)</summary>
        public event Action RunVictory;

        /// <summary>玩家阵亡</summary>
        public event Action PlayerDefeated;

        public LevelFlowState State { get; private set; } = LevelFlowState.Idle;
        public int CurrentLevelIndex { get; private set; } = -1;
        /// <summary>杀敌数(唯一来源 GrowthService)</summary>
        public int KillCount => Growth.GrowthService.Instance.KillCount;
        public double RunStartTime { get; private set; }
        public double RunEndTime { get; private set; }
        public double RunElapsed => RunEndTime - RunStartTime;

        /// <summary>结算界面当前是否显示(测试观测点)</summary>
        public bool SettlementActive =>
            _settlementScreen != null && GodotObject.IsInstanceValid(_settlementScreen);

        private LevelProgressionData _progression;
        private WaveSpawner _activeSpawner;
        private ExitDoor _activeDoor;
        private Node _settlementScreen;
        private UI.HudLayer _hud;
        private int _attachRetries;
        private readonly Action<DeathEvent> _onDeath;

        public LevelManager()
        {
            _onDeath = HandleDeath;
        }

        public override void _Ready()
        {
            if (Instance != null && GodotObject.IsInstanceValid(Instance) && Instance != this)
            {
                QueueFree();
                return;
            }
            Instance = this;
            DamageService.DeathEvents.Subscribe(_onDeath);
            if (SceneManager.Instance == null)
                Logger2.Error("LevelManager: SceneManager missing at startup, scene changes disabled");
        }

        public override void _ExitTree()
        {
            DamageService.DeathEvents.Unsubscribe(_onDeath);
            DetachLevelHooks();
            if (Instance == this) Instance = null;
            base._ExitTree();
        }

        /// <summary>开始新一轮(从 Progression.StartLevelIndex 起)</summary>
        public async Task StartRun()
        {
            // 防过渡期间重复触发造成的重复切场景
            if (State == LevelFlowState.Running) return;
            HideSettlement();
            LoadProgression();
            if (_progression == null) return;
            CurrentLevelIndex = Mathf.Clamp(_progression.StartLevelIndex, 0, _progression.LevelPaths.Count - 1);
            Growth.GrowthService.Instance.Reset(); // 新局:等级/经验/杀敌全部清零
            RunStartTime = TimeService.Instance.Now;
            RunEndTime = RunStartTime;
            EnsureHud();
            State = LevelFlowState.Running;
            await LoadCurrentLevel();
        }

        /// <summary>重试当前关(死亡重开/结算重试共用)</summary>
        public async Task RestartLevel()
        {
            // 防过渡期间重复触发造成的重复切场景
            if (State == LevelFlowState.Running) return;
            HideSettlement();
            if (CurrentLevelIndex < 0) return;
            EnsureHud();
            State = LevelFlowState.Running;
            await LoadCurrentLevel();
        }

        /// <summary>切场景(对 Error.Busy 有界重试:并发的推进/结算切换可能占用过渡通道)</summary>
        private async Task<Error> ChangeSceneWithRetry(string path)
        {
            for (int attempt = 0; attempt < 60; attempt++)
            {
                var err = await SceneManager.Instance.ChangeSceneAsync(path, TransitionDuration);
                if (err != Error.Busy) return err;
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            }
            return Error.Busy;
        }

        private void ShowSettlement(bool victory)
        {
            if (SettlementActive) return;
            var sm = SceneManager.Instance;
            if (sm == null) return;
            _settlementScreen = sm.LoadAdditive("res://Scenes/SettlementScreen.tscn");
            if (_settlementScreen is UI.SettlementScreen screen)
                screen.SetMode(victory);
            else
            {
                Logger2.Error("LevelManager: settlement scene failed to load");
                _settlementScreen = null;
            }
        }

        private void HideSettlement()
        {
            if (_settlementScreen == null) return;
            if (GodotObject.IsInstanceValid(_settlementScreen))
                SceneManager.Instance?.UnloadAdditive(_settlementScreen);
            _settlementScreen = null;
        }

        /// <summary>返回主菜单并复位流程</summary>
        public async Task BackToMenu()
        {
            HideSettlement();
            FreeHud();
            DetachLevelHooks();
            State = LevelFlowState.Idle;
            CurrentLevelIndex = -1;
            if (SceneManager.Instance != null)
                await ChangeSceneWithRetry(StartMenuPath);
        }

        private void LoadProgression()
        {
            if (_progression != null && GodotObject.IsInstanceValid(_progression)) return;
            var res = ResourceLoader.Exists(ProgressionPath)
                ? GD.Load<LevelProgressionData>(ProgressionPath) : null;
            if (res == null || res.LevelPaths.Count == 0)
            {
                Logger2.Error("LevelManager: progression missing or empty - {0}", ProgressionPath);
                return;
            }
            _progression = res;
        }

        private async Task LoadCurrentLevel()
        {
            // fire-and-forget 调用方(进门推进/结算按钮)不观察异常:兜底捕获防止状态机卡死在 Running
            try
            {
                DetachLevelHooks();
                _attachRetries = 0;
                if (_progression == null || CurrentLevelIndex < 0
                    || CurrentLevelIndex >= _progression.LevelPaths.Count) return;
                var path = _progression.LevelPaths[CurrentLevelIndex];
                if (!SceneManager.Instance.SceneExists(path))
                {
                    Logger2.Error("LevelManager: level scene missing - {0}", path);
                    State = LevelFlowState.Idle;
                    return;
                }
                var err = await ChangeSceneWithRetry(path);
                if (err != Error.Ok)
                {
                    Logger2.Warn("LevelManager: scene change failed - {0} ({1})", path, err);
                    State = LevelFlowState.Idle;
                    return;
                }
                // 切换完成后再挂接钩子:本引擎 SceneChanged 事件触发时新场景尚未入树
                AttachLevelHooks();
            }
            catch (Exception ex)
            {
                Logger2.Error("LevelManager: load level failed - {0}", ex.Message);
                State = LevelFlowState.Idle;
            }
        }

        private void AttachLevelHooks()
        {
            if (State != LevelFlowState.Running) return;
            var root = GetTree().CurrentScene;
            if (root == null)
            {
                // 兜底:current_scene 个别帧尚未就绪时逐帧重试
                if (++_attachRetries < 120)
                {
                    CallDeferred(nameof(AttachLevelHooks));
                    return;
                }
                _attachRetries = 0;
                Logger2.Warn("LevelManager: current scene not ready for level {0}", CurrentLevelIndex);
                return;
            }
            // 重挂前先解绑:迟到的重试链可能绕过 DetachLevelHooks 造成重复订阅/重复 LevelStarted
            DetachLevelHooks();
            _attachRetries = 0;
            _activeSpawner = FindNodeRecursive<WaveSpawner>(root);
            _activeDoor = FindNodeRecursive<ExitDoor>(root);
            if (_activeSpawner != null)
            {
                _activeSpawner.AllWavesCleared += HandleWavesCleared;
                // 空波次数据永远不会触发 AllWavesCleared(出口静默锁死):显式告警而非无声卡关
                if (_activeSpawner.Data == null || _activeSpawner.Data.Waves.Count == 0)
                    Logger2.Error("LevelManager: level {0} has empty wave data, exit will never unlock", CurrentLevelIndex);
            }
            else
                Logger2.Warn("LevelManager: level {0} has no WaveSpawner", CurrentLevelIndex);
            if (_activeDoor != null)
                _activeDoor.PlayerEntered += HandlePlayerEnteredExit;
            else
                Logger2.Warn("LevelManager: level {0} has no ExitDoor", CurrentLevelIndex);
            var player = FindNodeRecursive<Characters.Player>(root);
            _hud?.BindPlayer(player);
            if (player == null)
                Logger2.Warn("LevelManager: level {0} has no Player for HUD binding", CurrentLevelIndex);
            LevelStarted?.Invoke(CurrentLevelIndex);
        }

        private void DetachLevelHooks()
        {
            if (_activeSpawner != null && GodotObject.IsInstanceValid(_activeSpawner))
                _activeSpawner.AllWavesCleared -= HandleWavesCleared;
            _activeSpawner = null;
            if (_activeDoor != null && GodotObject.IsInstanceValid(_activeDoor))
                _activeDoor.PlayerEntered -= HandlePlayerEnteredExit;
            _activeDoor = null;
        }

        /// <summary>确保战斗 HUD 存在(跨关卡持久;BackToMenu 释放)</summary>
        private void EnsureHud()
        {
            if (_hud != null && GodotObject.IsInstanceValid(_hud)) return;
            _hud = new UI.HudLayer();
            AddChild(_hud);
        }

        private void FreeHud()
        {
            if (_hud == null) return;
            if (GodotObject.IsInstanceValid(_hud)) _hud.QueueFree();
            _hud = null;
        }

        private static T FindNodeRecursive<T>(Node root) where T : Node
        {
            if (root is T match) return match;
            foreach (Node child in root.GetChildren())
            {
                var found = FindNodeRecursive<T>(child);
                if (found != null) return found;
            }
            return null;
        }

        private void HandleWavesCleared()
        {
            if (State != LevelFlowState.Running) return;
            State = LevelFlowState.LevelCleared;
            if (_activeDoor != null && GodotObject.IsInstanceValid(_activeDoor))
                _activeDoor.Unlock();
            LevelCleared?.Invoke(CurrentLevelIndex);
        }

        private void HandlePlayerEnteredExit()
        {
            if (State != LevelFlowState.LevelCleared) return;
            if (_progression == null || CurrentLevelIndex + 1 >= _progression.LevelPaths.Count)
            {
                RunEndTime = TimeService.Instance.Now;
                State = LevelFlowState.Victory;
                RunVictory?.Invoke();
                ShowSettlement(true);
            }
            else
            {
                CurrentLevelIndex++;
                State = LevelFlowState.Running;
                _ = LoadCurrentLevel();
            }
        }

        private void HandleDeath(DeathEvent e)
        {
            if (State != LevelFlowState.Running && State != LevelFlowState.LevelCleared) return;
            var victim = EntityService.Instance.FindById(e.VictimEntityId);
            if (victim == null) return;
            if (victim.Faction == FactionType.Player)
            {
                RunEndTime = TimeService.Instance.Now;
                State = LevelFlowState.Defeat;
                if (_activeSpawner != null && GodotObject.IsInstanceValid(_activeSpawner))
                    _activeSpawner.Stop();
                PlayerDefeated?.Invoke();
                ShowSettlement(false);
            }
        }
    }
}
