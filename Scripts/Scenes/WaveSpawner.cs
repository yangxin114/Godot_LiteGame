using System;
using System.Collections.Generic;
using Godot;
using Logs;
using Core;
using Customization;
using Combat;

namespace Scenes
{
    /// <summary>
    /// WaveSpawner:按 WaveData 逐波放出敌人(经 WorkshopLoader/EnemyFactory)。
    /// 计时走 TimeService 服务时钟;存活表自持(订阅 DeathEvent 移除,不依赖 EntityService 计数)。
    /// 事件:WaveStarted(波序号)/WaveCleared(波序号)/AllWavesCleared。
    /// </summary>
    public partial class WaveSpawner : Node2D
    {
        [Export] public WaveData Data { get; set; }

        /// <summary>入树即开波(关卡用;测试默认 false 手动 Start)</summary>
        [Export] public bool AutoStart { get; set; } = false;

        public event Action<int> WaveStarted;
        public event Action<int> WaveCleared;
        public event Action AllWavesCleared;

        private readonly List<Entities.EnemyEntity> _alive = new();
        private readonly List<Marker2D> _spawnPoints = new();
        private readonly Action<DeathEvent> _onDeath;
        private bool _running;
        private bool _waitingNextWave;
        private int _waveIndex = -1;
        private int _nextWaveIndex;
        private int _spawnedInWave;
        private int _spawnCount;
        private double _nextSpawnAt;
        private double _waveDelayUntil;
        private string _lastUnknownEnemyId;

        public int AliveCount => _alive.Count;
        public bool IsFinished { get; private set; }

        public WaveSpawner()
        {
            _onDeath = HandleDeath;
        }

        public override void _Ready()
        {
            foreach (var child in GetChildren())
                if (child is Marker2D marker) _spawnPoints.Add(marker);
            if (_spawnPoints.Count == 0)
                Logger2.Warn("WaveSpawner: no Marker2D spawn points found, enemies spawn at spawner origin");
            DamageService.DeathEvents.Subscribe(_onDeath);
            if (AutoStart && Data != null && Data.Waves.Count > 0)
                CallDeferred(nameof(Start));
        }

        public override void _ExitTree()
        {
            DamageService.DeathEvents.Unsubscribe(_onDeath);
            base._ExitTree();
        }

        /// <summary>开始逐波生成(重复调用忽略)</summary>
        public void Start()
        {
            if (_running || Data == null || Data.Waves.Count == 0) return;
            _running = true;
            _waitingNextWave = true;
            _nextWaveIndex = 0;
            _waveDelayUntil = TimeService.Instance.Now; // 立即开第一波
            Logger2.Info("WaveSpawner: started with {0} waves", Data.Waves.Count);
        }

        /// <summary>停止后续生成(已生成敌人不受影响;死亡结算时调用防继续刷怪)</summary>
        public void Stop()
        {
            _running = false;
        }

        /// <summary>
        /// 清空内部状态(存活敌人不销毁,由场景卸载/GameRoot.Reset 契约处理:
        /// GameRoot.Reset 会清空 EventBus 订阅——存活的 spawner 必须先移出场景树或重新订阅后才能复用;
        /// 场景卸载即走 _ExitTree 反订阅路径)。
        /// </summary>
        public void Reset()
        {
            _running = false;
            _waitingNextWave = false;
            IsFinished = false;
            _waveIndex = -1;
            _spawnedInWave = 0;
            _alive.Clear();
            _spawnCount = 0;
            _lastUnknownEnemyId = null;
            _nextSpawnAt = 0;
        }

        public override void _Process(double delta)
        {
            if (!_running || IsFinished) return;
            var now = TimeService.Instance.Now;

            if (_waitingNextWave)
            {
                if (now >= _waveDelayUntil) StartWave(_nextWaveIndex);
                return;
            }

            var entry = Data.Waves[_waveIndex];

            while (_spawnedInWave < entry.Count && now >= _nextSpawnAt)
            {
                SpawnOne(entry);
                _spawnedInWave++;
                // 最小生成间隔,防止同帧连发
                _nextSpawnAt += Math.Max(0.05, entry.SpawnInterval);
            }

            // 清场判定前清扫已失效条目(外部 QueueFree 无 DeathEvent 的兜底)
            for (int i = _alive.Count - 1; i >= 0; i--)
            {
                var e = _alive[i];
                if (e == null || !GodotObject.IsInstanceValid(e) || e.IsQueuedForDeletion())
                    _alive.RemoveAt(i);
            }

            if (_spawnedInWave >= entry.Count && _alive.Count == 0)
            {
                WaveCleared?.Invoke(_waveIndex);
                int next = _waveIndex + 1;
                if (next >= Data.Waves.Count)
                {
                    IsFinished = true;
                    _running = false;
                    AllWavesCleared?.Invoke();
                }
                else
                {
                    _waitingNextWave = true;
                    _nextWaveIndex = next;
                    _waveDelayUntil = now + Math.Max(0f, Data.Waves[next].WaveDelay);
                }
            }
        }

        private void StartWave(int index)
        {
            _waitingNextWave = false;
            _waveIndex = index;
            _spawnedInWave = 0;
            _lastUnknownEnemyId = null; // 每波重置,同 id 错误可在下一波再次上报一次
            _nextSpawnAt = TimeService.Instance.Now;
            WaveStarted?.Invoke(index);
            Logger2.Info("WaveSpawner: wave {0} started ({1} x {2})",
                index, Data.Waves[index].Count, Data.Waves[index].EnemyId);
        }

        private void SpawnOne(WaveEntry entry)
        {
            var cfg = WorkshopLoader.GetEnemy(entry.EnemyId);
            if (cfg == null)
            {
                // 同波同 id 只报一次错,避免刷屏;跳过但仍计数,防止无限生成循环
                if (_lastUnknownEnemyId != entry.EnemyId)
                {
                    _lastUnknownEnemyId = entry.EnemyId;
                    Logger2.Error("WaveSpawner: unknown enemy id {0}, entry skipped", entry.EnemyId);
                }
                return;
            }
            var enemy = EnemyFactory.CreateEnemy(cfg);
            if (enemy == null) return;
            // 先入树再设全局坐标,避免本地/全局坐标混用导致双重偏移
            AddChild(enemy);
            enemy.GlobalPosition = NextSpawnPosition();
            _alive.Add(enemy);
        }

        private Vector2 NextSpawnPosition()
        {
            if (_spawnPoints.Count == 0) return GlobalPosition;
            var marker = _spawnPoints[_spawnCount % _spawnPoints.Count];
            _spawnCount++;
            return marker.GlobalPosition + new Vector2(
                RandomService.Instance.Range(-30f, 30f),
                RandomService.Instance.Range(-30f, 30f));
        }

        private void HandleDeath(DeathEvent e)
        {
            for (int i = _alive.Count - 1; i >= 0; i--)
            {
                var enemy = _alive[i];
                if (enemy == null || !GodotObject.IsInstanceValid(enemy) || enemy.EntityId == e.VictimEntityId)
                    _alive.RemoveAt(i);
            }
        }
    }
}
