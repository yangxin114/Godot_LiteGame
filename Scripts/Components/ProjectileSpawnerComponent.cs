using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using Projectiles;
using Logs;
using Entities; // 使用正确的Entities命名空间
using Core;

namespace Components
{
    /// <summary>
    /// 投射物发射组件
    /// 通用的投射物发射系统，支持多种发射模式和轨迹类型
    /// </summary>
    public partial class ProjectileSpawnerComponent : LogicComponent
    {
        #region 字段和属性

        /// <summary>
        /// 发射点偏移（相对于实体中心）
        /// </summary>
        public Vector2 SpawnOffset { get; set; } = Vector2.Zero;

        /// <summary>
        /// 默认发射方向
        /// </summary>
        public Vector2 DefaultDirection { get; set; } = Vector2.Right;

        /// <summary>
        /// 是否使用实体的面向方向
        /// </summary>
        public bool UseEntityFacing { get; set; } = true;

        /// <summary>
        /// 对象池大小
        /// </summary>
        public int PoolSize { get; set; } = 50;

        /// <summary>
        /// 投射物数据列表
        /// </summary>
        public List<ProjectileData> ProjectileDatas { get; set; } = new();

        /// <summary>
        /// 当前使用的投射物数据
        /// </summary>
        public ProjectileData CurrentProjectileData { get; private set; }

        /// <summary>
        /// 是否正在发射中(存在未到发射时刻的排队项)
        /// </summary>
        public bool IsSpawning => _pendingSpawns.Count > 0;

        /// <summary>
        /// 当前激活中的投射物数量(供测试验证回收)
        /// </summary>
        public int ActiveProjectileCount => _activeProjectiles.Count;

        #endregion

        #region 私有字段

        private Node2D _spawnPoint;
        private Dictionary<string, Queue<Node2D>> _projectilePools = new();
        private List<Node2D> _activeProjectiles = new();

        /// <summary>按服务时钟排队的待发射项(Spread/Volley/Rain 的间隔发射)</summary>
        private Queue<PendingSpawn> _pendingSpawns = new();

        /// <summary>发射序列进行中标记(队列清空时触发一次 OnSpawnComplete)</summary>
        private bool _sequenceActive = false;

        #endregion

        #region 事件

        /// <summary>
        /// 投射物发射事件
        /// </summary>
        public event Action<ProjectileSpawnEventArgs> OnProjectileSpawned;

        /// <summary>
        /// 投射物命中事件
        /// </summary>
        public event Action<ProjectileImpactEventArgs> OnProjectileImpacted;

        /// <summary>
        /// 发射完成事件
        /// </summary>
        public event Action OnSpawnComplete;

        #endregion

        #region 生命周期

        public override void Initialize(CharacterEntity entity)
        {
            base.Initialize(entity);
            
            SetupSpawnPoint();
            InitializePools();
            
            Logger2.Info("ProjectileSpawnerComponent: 初始化完成");
        }

        public override void Update(float delta)
        {
            if (!IsEnabled) return;
            
            DrainDueSpawns();
            UpdateActiveProjectiles(delta);
        }

        public override void Cleanup()
        {
            base.Cleanup();
            
            ClearAllProjectiles();
            _projectilePools.Clear();
            _activeProjectiles.Clear();
            _pendingSpawns.Clear();
            _sequenceActive = false;
            
            Logger2.Info("ProjectileSpawnerComponent: 清理完成");
        }

        #endregion

        #region 初始化

        /// <summary>
        /// 设置发射点
        /// </summary>
        private void SetupSpawnPoint()
        {
            _spawnPoint = new Node2D();
            _spawnPoint.Name = "ProjectileSpawnPoint";
            Entity.AddChild(_spawnPoint);
            
            Logger2.Debug("ProjectileSpawnerComponent: 发射点设置完成");
        }

        /// <summary>
        /// 初始化对象池
        /// </summary>
        private void InitializePools()
        {
            foreach (var projectileData in ProjectileDatas)
            {
                if (projectileData.IsValid() && !_projectilePools.ContainsKey(projectileData.ProjectileId))
                {
                    InitializePoolForProjectile(projectileData);
                }
            }
        }

        /// <summary>
        /// 为特定投射物初始化对象池
        /// </summary>
        private void InitializePoolForProjectile(ProjectileData data)
        {
            var pool = new Queue<Node2D>();
            
            for (int i = 0; i < PoolSize; i++)
            {
                var projectile = CreateProjectileInstance(data);
                if (projectile != null)
                {
                    projectile.Visible = false;
                    Entity.AddChild(projectile);
                    pool.Enqueue(projectile);
                }
            }
            
            _projectilePools[data.ProjectileId] = pool;
            Logger2.Debug($"ProjectileSpawnerComponent: 初始化对象池 {data.Name} (数量: {pool.Count})");
        }

        /// <summary>
        /// 确保指定投射物已建池(初始化后新增的投射物数据调用;已建池或组件未初始化则跳过)。
        /// 未初始化时跳过:此时 Entity 尚未注入,建池交给随后的 InitializePools(其按 id 幂等跳过)。
        /// </summary>
        public void EnsurePool(ProjectileData data)
        {
            if (!IsInitialized || Entity == null)
            {
                return;
            }
            if (data == null || !data.IsValid() || _projectilePools.ContainsKey(data.ProjectileId))
            {
                return;
            }
            InitializePoolForProjectile(data);
        }

        /// <summary>
        /// 创建投射物实例
        /// </summary>
        private Node2D CreateProjectileInstance(ProjectileData data)
        {
            try
            {
                var prefab = GD.Load<PackedScene>(data.PrefabPath);
                if (prefab != null)
                {
                    var instance = prefab.Instantiate<Node2D>();
                    instance.Name = $"{data.ProjectileId}_Projectile";
                    
                    // 添加投射物组件（如果还没有的话）
                    if (!instance.HasMeta("ProjectileComponent"))
                    {
                        var projectileComponent = new ProjectileComponent();
                        instance.AddChild(projectileComponent);
                        instance.SetMeta("ProjectileComponent", projectileComponent);
                    }
                    
                    return instance;
                }
                else
                {
                    Logger2.Warn($"ProjectileSpawnerComponent: 无法加载投射物预制体 {data.PrefabPath}");
                }
            }
            catch (Exception ex)
            {
                Logger2.Error($"ProjectileSpawnerComponent: 创建投射物实例失败 - {ex.Message}");
            }
            
            return null;
        }

        #endregion

        #region 公共接口

        /// <summary>
        /// 设置当前投射物类型
        /// </summary>
        public bool SetCurrentProjectile(string projectileId)
        {
            var data = ProjectileDatas.FirstOrDefault(p => p.ProjectileId == projectileId);
            if (data != null && data.IsValid())
            {
                CurrentProjectileData = data;
                Logger2.Info($"ProjectileSpawnerComponent: 设置当前投射物为 {data.Name}");
                return true;
            }
            
            Logger2.Warn($"ProjectileSpawnerComponent: 未找到投射物数据 {projectileId}");
            return false;
        }

        /// <summary>
        /// 发射当前投射物
        /// </summary>
        public bool SpawnProjectile(Vector2? targetPosition = null, Vector2? direction = null)
        {
            if (CurrentProjectileData == null)
            {
                Logger2.Warn("ProjectileSpawnerComponent: 未设置当前投射物数据");
                return false;
            }

            if (IsSpawning)
            {
                Logger2.Warn("ProjectileSpawnerComponent: 正在发射中，请等待完成");
                return false;
            }

            return SpawnProjectileData(CurrentProjectileData, targetPosition, direction, null);
        }

        /// <summary>
        /// 发射指定类型的投射物
        /// </summary>
        public bool SpawnProjectile(string projectileId, Vector2? targetPosition = null, Vector2? direction = null, ProjectilePayload payload = null)
        {
            var data = ProjectileDatas.FirstOrDefault(p => p.ProjectileId == projectileId);
            if (data == null || !data.IsValid())
            {
                Logger2.Warn($"ProjectileSpawnerComponent: 无效的投射物数据 {projectileId}");
                return false;
            }

            return SpawnProjectileData(data, targetPosition, direction, payload);
        }

        /// <summary>
        /// 发射指定数据的投射物(技能投放用;数据可来自 ProjectileRegistry 或克隆)
        /// </summary>
        public bool SpawnProjectile(ProjectileData data, Vector2? targetPosition = null, Vector2? direction = null, ProjectilePayload payload = null)
        {
            return SpawnProjectileData(data, targetPosition, direction, payload);
        }

        /// <summary>
        /// 按模式同步发起发射(核心方法;间隔发射走 _pendingSpawns 队列)
        /// </summary>
        private bool SpawnProjectileData(ProjectileData data, Vector2? targetPosition = null, Vector2? direction = null, ProjectilePayload payload = null)
        {
            if (!data.IsValid())
            {
                Logger2.Error("ProjectileSpawnerComponent: 投射物数据无效");
                return false;
            }

            // 计算发射参数
            var spawnParams = CalculateSpawnParameters(data, targetPosition, direction);
            
            switch (data.Pattern)
            {
                case SpawnPattern.Single:
                    return SpawnSingleProjectile(data, spawnParams, payload);
                    
                case SpawnPattern.Spread:
                    return SpawnSpreadProjectiles(data, spawnParams, payload);
                    
                case SpawnPattern.Circle:
                    return SpawnCircleProjectiles(data, spawnParams, payload);
                    
                case SpawnPattern.Cone:
                    return SpawnConeProjectiles(data, spawnParams, payload);
                    
                case SpawnPattern.Volley:
                    return SpawnVolleyProjectiles(data, spawnParams, payload);
                    
                case SpawnPattern.Rain:
                    return SpawnRainProjectiles(data, spawnParams, payload);
                    
                default:
                    return SpawnSingleProjectile(data, spawnParams, payload);
            }
        }

        #endregion

        #region 发射模式实现

        /// <summary>
        /// 单发射击
        /// </summary>
        private bool SpawnSingleProjectile(ProjectileData data, SpawnParameters parameters, ProjectilePayload payload = null)
        {
            var projectile = GetProjectileFromPool(data);
            if (projectile == null) return false;

            ConfigureProjectile(projectile, data, parameters.Direction, parameters.StartPosition, payload);
            ActivateProjectile(projectile, data);
            
            OnProjectileSpawned?.Invoke(new ProjectileSpawnEventArgs
            {
                Projectile = projectile,
                Data = data,
                Position = parameters.StartPosition,
                Direction = parameters.Direction
            });
            
            return true;
        }

        /// <summary>
        /// 散射模式
        /// </summary>
        private bool SpawnSpreadProjectiles(ProjectileData data, SpawnParameters parameters, ProjectilePayload payload)
        {
            _sequenceActive = true;
            double now = TimeService.Instance.Now;
            
            for (int i = 0; i < data.SpawnCount; i++)
            {
                var spreadAngle = data.GetRandomSpread();
                var spreadDirection = parameters.Direction.Rotated(spreadAngle);
                
                EnqueuePendingSpawn(data, new SpawnParameters
                {
                    StartPosition = parameters.StartPosition,
                    Direction = spreadDirection
                }, now + data.SpawnInterval * i, payload);
            }
            
            DrainDueSpawns();
            return true;
        }

        /// <summary>
        /// 圆形发射
        /// </summary>
        private bool SpawnCircleProjectiles(ProjectileData data, SpawnParameters parameters, ProjectilePayload payload)
        {
            float angleStep = 2 * Mathf.Pi / data.SpawnCount;
            
            for (int i = 0; i < data.SpawnCount; i++)
            {
                float angle = angleStep * i;
                var circleDirection = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                
                SpawnSingleProjectile(data, new SpawnParameters
                {
                    StartPosition = parameters.StartPosition + circleDirection * data.CircleRadius,
                    Direction = circleDirection
                }, payload);
            }
            
            OnSpawnComplete?.Invoke();
            return true;
        }

        /// <summary>
        /// 锥形发射
        /// </summary>
        private bool SpawnConeProjectiles(ProjectileData data, SpawnParameters parameters, ProjectilePayload payload)
        {
            float coneAngle = Mathf.DegToRad(data.SpreadAngle);
            float angleStep = coneAngle / Mathf.Max(1, data.SpawnCount - 1);
            float startAngle = -coneAngle / 2;
            
            for (int i = 0; i < data.SpawnCount; i++)
            {
                float currentAngle = startAngle + angleStep * i;
                var coneDirection = parameters.Direction.Rotated(currentAngle);
                
                SpawnSingleProjectile(data, new SpawnParameters
                {
                    StartPosition = parameters.StartPosition,
                    Direction = coneDirection
                }, payload);
            }
            
            OnSpawnComplete?.Invoke();
            return true;
        }

        /// <summary>
        /// 齐射模式(与散射相同,按 SpawnInterval 排队)
        /// </summary>
        private bool SpawnVolleyProjectiles(ProjectileData data, SpawnParameters parameters, ProjectilePayload payload)
        {
            _sequenceActive = true;
            double now = TimeService.Instance.Now;
            
            for (int i = 0; i < data.SpawnCount; i++)
            {
                var spreadAngle = data.GetRandomSpread();
                var spreadDirection = parameters.Direction.Rotated(spreadAngle);
                
                EnqueuePendingSpawn(data, new SpawnParameters
                {
                    StartPosition = parameters.StartPosition,
                    Direction = spreadDirection
                }, now + data.SpawnInterval * i, payload);
            }
            
            DrainDueSpawns();
            return true;
        }

        /// <summary>
        /// 雨点式发射
        /// </summary>
        private bool SpawnRainProjectiles(ProjectileData data, SpawnParameters parameters, ProjectilePayload payload)
        {
            // 从上方随机位置发射
            _sequenceActive = true;
            double now = TimeService.Instance.Now;
            
            var spawnArea = new Rect2(-200, -300, 400, 100); // 随机生成区域
            
            for (int i = 0; i < data.SpawnCount; i++)
            {
                var randomX = Core.RandomService.Instance.Range(spawnArea.Position.X, spawnArea.Position.X + spawnArea.Size.X);
                var startPosition = new Vector2(randomX, spawnArea.Position.Y);
                var rainDirection = Vector2.Down;
                
                EnqueuePendingSpawn(data, new SpawnParameters
                {
                    StartPosition = startPosition,
                    Direction = rainDirection
                }, now + data.SpawnInterval * i, payload);
            }
            
            DrainDueSpawns();
            return true;
        }

        /// <summary>
        /// 排队一次发射(服务时钟时刻触发)
        /// </summary>
        private void EnqueuePendingSpawn(ProjectileData data, SpawnParameters parameters, double fireTime, ProjectilePayload payload)
        {
            _pendingSpawns.Enqueue(new PendingSpawn
            {
                FireTime = fireTime,
                Data = data,
                Params = parameters,
                Payload = payload
            });
        }

        /// <summary>
        /// 发射所有已到时刻的排队项;队列清空且序列激活时触发一次 OnSpawnComplete
        /// </summary>
        private void DrainDueSpawns()
        {
            double now = TimeService.Instance.Now;
            while (_pendingSpawns.Count > 0 && _pendingSpawns.Peek().FireTime <= now)
            {
                var pending = _pendingSpawns.Dequeue();
                SpawnSingleProjectile(pending.Data, pending.Params, pending.Payload);
            }

            if (_sequenceActive && _pendingSpawns.Count == 0)
            {
                _sequenceActive = false;
                OnSpawnComplete?.Invoke();
            }
        }

        #endregion

        #region 投射物管理

        /// <summary>
        /// 从对象池获取投射物
        /// </summary>
        private Node2D GetProjectileFromPool(ProjectileData data)
        {
            if (!_projectilePools.TryGetValue(data.ProjectileId, out var pool))
            {
                Logger2.Warn($"ProjectileSpawnerComponent: 未找到投射物池 {data.ProjectileId}");
                return null;
            }

            if (pool.Count > 0)
            {
                return pool.Dequeue();
            }
            else
            {
                // 池为空时创建新实例
                Logger2.Debug($"ProjectileSpawnerComponent: 对象池耗尽，创建新实例 {data.ProjectileId}");
                return CreateProjectileInstance(data);
            }
        }

        /// <summary>
        /// 回收投射物到对象池
        /// </summary>
        public void ReturnProjectileToPool(Node2D projectile, string projectileId)
        {
            if (projectile == null) return;
            
            // 重置投射物状态
            projectile.Visible = false;
            projectile.Position = Vector2.Zero;
            projectile.Rotation = 0;
            
            if (_projectilePools.TryGetValue(projectileId, out var pool))
            {
                pool.Enqueue(projectile);
                _activeProjectiles.Remove(projectile);
                
                Logger2.Debug($"ProjectileSpawnerComponent: 回收投射物 {projectileId}");
            }
            else
            {
                // 如果找不到对应的池，直接销毁
                projectile.QueueFree();
                _activeProjectiles.Remove(projectile);
                Logger2.Warn($"ProjectileSpawnerComponent: 无法回收投射物 {projectileId}，直接销毁");
            }
        }

        /// <summary>
        /// 配置投射物
        /// </summary>
        private void ConfigureProjectile(Node2D projectile, ProjectileData data, Vector2 direction, Vector2 startPosition, ProjectilePayload payload = null)
        {
            if (projectile.HasMeta("ProjectileComponent"))
            {
                var componentVariant = projectile.GetMeta("ProjectileComponent");
                if (componentVariant.As<ProjectileComponent>() is ProjectileComponent component)
                {
                    component.Configure(data, Entity, direction, startPosition, payload);
                }
            }
            
            projectile.Position = startPosition;
            projectile.Visible = true;
        }

        /// <summary>
        /// 激活投射物
        /// </summary>
        private void ActivateProjectile(Node2D projectile, ProjectileData data)
        {
            if (projectile.HasMeta("ProjectileComponent"))
            {
                var componentVariant = projectile.GetMeta("ProjectileComponent");
                if (componentVariant.As<ProjectileComponent>() is ProjectileComponent component)
                {
                    component.Activate();
                }
            }
            
            _activeProjectiles.Add(projectile);
        }

        /// <summary>
        /// 更新激活的投射物
        /// </summary>
        private void UpdateActiveProjectiles(float delta)
        {
            for (int i = _activeProjectiles.Count - 1; i >= 0; i--)
            {
                var projectile = _activeProjectiles[i];
                if (projectile == null || !GodotObject.IsInstanceValid(projectile))
                {
                    _activeProjectiles.RemoveAt(i);
                    continue;
                }
                
                // 检查投射物组件状态
                if (projectile.HasMeta("ProjectileComponent"))
                {
                    var componentVariant = projectile.GetMeta("ProjectileComponent");
                    if (componentVariant.As<ProjectileComponent>() is ProjectileComponent component && component.IsExpired)
                    {
                        ReturnProjectileToPool(projectile, component.Data?.ProjectileId ?? "");
                    }
                }
            }
        }

        /// <summary>
        /// 清理所有投射物
        /// </summary>
        private void ClearAllProjectiles()
        {
            foreach (var projectile in _activeProjectiles)
            {
                if (GodotObject.IsInstanceValid(projectile))
                {
                    projectile.QueueFree();
                }
            }
            _activeProjectiles.Clear();
        }

        #endregion

        #region 辅助方法

        /// <summary>
        /// 计算发射参数
        /// </summary>
        private SpawnParameters CalculateSpawnParameters(ProjectileData data, Vector2? targetPosition, Vector2? direction)
        {
            var parameters = new SpawnParameters();
            
            // 计算发射位置
            parameters.StartPosition = Entity.GlobalPosition + SpawnOffset;
            
            // 计算发射方向
            if (direction.HasValue)
            {
                parameters.Direction = direction.Value.Normalized();
            }
            else if (targetPosition.HasValue)
            {
                parameters.Direction = (targetPosition.Value - parameters.StartPosition).Normalized();
            }
            else if (UseEntityFacing && Entity is Node2D node2D)
            {
                parameters.Direction = new Vector2(Mathf.Cos(node2D.Rotation), Mathf.Sin(node2D.Rotation));
            }
            else
            {
                parameters.Direction = DefaultDirection.Normalized();
            }
            
            // 应用瞄准误差
            if (data.AimErrorAngle > 0)
            {
                var errorAngle = Core.RandomService.Instance.Range(-data.AimErrorAngle / 2, data.AimErrorAngle / 2);
                errorAngle = Mathf.DegToRad(errorAngle);
                parameters.Direction = parameters.Direction.Rotated(errorAngle);
            }
            
            return parameters;
        }

        #endregion
    }

    #region 数据结构

    /// <summary>
    /// 待发射队列项(服务时钟 FireTime 到期时发射)
    /// </summary>
    internal struct PendingSpawn
    {
        public double FireTime;
        public ProjectileData Data;
        public SpawnParameters Params;
        public ProjectilePayload Payload;
    }

    /// <summary>
    /// 发射参数结构
    /// </summary>
    public struct SpawnParameters
    {
        public Vector2 StartPosition;
        public Vector2 Direction;
    }

    /// <summary>
    /// 投射物发射事件参数
    /// </summary>
    public class ProjectileSpawnEventArgs
    {
        public Node2D Projectile { get; set; }
        public ProjectileData Data { get; set; }
        public Vector2 Position { get; set; }
        public Vector2 Direction { get; set; }
    }

    /// <summary>
    /// 投射物命中事件参数
    /// </summary>
    public class ProjectileImpactEventArgs
    {
        public Node2D Projectile { get; set; }
        public ProjectileData Data { get; set; }
        public Node2D Target { get; set; }
        public Vector2 ImpactPosition { get; set; }
        public bool IsDestroyed { get; set; }
    }

    #endregion
}