using Godot;
using System;
using System.Linq;
using Logs;
using Numerical;
using Entities;
using Components;
using Customization;
using Projectiles;
using Skills;
using Growth;

namespace Characters
{
	/// <summary>
	/// Player：玩家角色的主要实现类
	/// 整合了完整的玩家系统，针对俯视角2D游戏进行了完整优化
	/// 现在使用新的组件系统实现动画和移动能力
	/// </summary>
	public partial class Player : CharacterEntity, IStatOwner, Skills.ISkillOwner
	{
		#region 字段和属性

		// 新的组件系统引用
		private PlayerStatsManager _statsManager;
		private PlayerStateManager _stateManager;
		private SkillSystem _skillSystem;
		
		// 组件引用（通过组件系统管理）
		private AnimationComponent2D _animationComponent;
		private MovementComponent2D _movementComponent;
		private InputHandlerComponent _inputComponent;

		// 攻击请求(输入按下置位,AttackState 消费)
		private bool _attackRequested = false;
		private Vector2 _attackDirection = Vector2.Right;
		private Vector2 _attackTargetPosition = Vector2.Zero;
		
		// 玩家数据
		[Export] public PlayerData PlayerData { get; set; }

		// 公共属性访问器
		public PlayerStatsManager StatsManager => _statsManager;
		public PlayerStateManager StateManager => _stateManager;
		public SkillSystem SkillSystem => _skillSystem;
		
		// 组件访问器
		public AnimationComponent2D AnimationComponent => _animationComponent;
		public MovementComponent2D MovementComponent => _movementComponent;
		public InputHandlerComponent InputComponent => _inputComponent;
		
		// 兼容性方法（保持原有接口）
		public Vector2 GetVelocity() => _movementComponent?.Velocity ?? Vector2.Zero;
		public bool IsMoving() => _inputComponent?.IsMoving ?? false;
		public bool IsDashing() => _inputComponent?.IsDashing ?? false;
		public Vector2 MoveDirection => _inputComponent?.MoveDirection ?? Vector2.Zero;

		#endregion

		#region 生命周期方法

		/// <summary>
		/// 子类重写此方法来添加组件和配置实体
		/// 在_Ready中调用，在组件初始化之前
		/// </summary>
		protected override void OnSetup()
		{
			base.OnSetup();

			// 玩家阵营固定(基类默认 Neutral;投射物阵营过滤/命中掩码与敌对查询依赖此值)
			Faction = FactionType.Player;
			
			// 添加动画组件
			_animationComponent = AddComponent<AnimationComponent2D>();
			_animationComponent.SystemType = AnimationSystemType.AnimatedSprite;
			_animationComponent.AnimatedSpritePath = "AnimatedSprite2D";
			
			// 添加移动组件
			_movementComponent = AddComponent<MovementComponent2D>();
			_movementComponent.Speed = PlayerData?.MoveSpeed ?? 200f;
			_movementComponent.UseAcceleration = true;
			_movementComponent.Acceleration = 1000f;
			_movementComponent.Friction = 800f;
			_movementComponent.DirectionMode = DirectionConstraint.EightDirection;
			_movementComponent.NormalizeDiagonalMovement = true;
			
			// 添加输入组件
			_inputComponent = AddComponent<InputHandlerComponent>();
			
			// 订阅移动组件事件
			_movementComponent.OnBoundsTouched += OnBoundsTouched;
			
			// 订阅输入组件事件
			_inputComponent.OnMoveDirectionChanged += OnMoveDirectionChanged;
			_inputComponent.OnAttackPressed += OnAttackPressed;
			_inputComponent.OnDashPressed += OnDashPressed;
			_inputComponent.SkillSlotPressed += OnSkillSlotPressed;

			// 添加投射物发射组件(技能投射物投放用;注册内容由 InitializeSkillSystem 后的
			// RegisterSkillProjectiles 按已学技能动态填充)
			AddComponent<ProjectileSpawnerComponent>();
		}

		/// <summary>
		/// 节点进入场景树时被调用
		/// </summary>
		public override void _Ready()
		{
			base._Ready();

			SetupConnections();
		}

		/// <summary>
		/// 属性装配:在组件 Initialize/Start 之前建立 Stats/State 子系统
		/// </summary>
		protected override void OnInitializeStats()
		{
			InitializeSubsystems();
			InitializeSkillSystem();
		}

		/// <summary>
		/// 初始化技能系统:从成长档案装配起始技能,并按当前等级补齐已解锁技能/属性成长
		/// </summary>
		private void InitializeSkillSystem()
		{
			_skillSystem = new SkillSystem();
			_skillSystem.Name = "SkillSystem";
			AddChild(_skillSystem);
			_skillSystem.Initialize(this);

			var profile = GrowthService.Instance.Profile;
			if (profile == null)
			{
				Logger2.Warn("Player.InitializeSkillSystem: 成长档案缺失,无起始技能");
				return;
			}
			foreach (var id in profile.StartingSkills)
			{
				var def = SkillRegistry.Get(id);
				if (def == null)
				{
					Logger2.Warn("Player.InitializeSkillSystem: 未知起始技能 {0}", id);
					continue;
				}
				_skillSystem.LearnSkill(def);
			}
			LearnUnlockedSkills();
			ApplyGrowth(1, GrowthService.Instance.Level);
			RegisterSkillProjectiles();
			GrowthService.Instance.LevelUp += OnGrowthLevelUp;
		}

		/// <summary>升级回调:补一档成长并尝试解锁新技能</summary>
		private void OnGrowthLevelUp(int newLevel)
		{
			ApplyGrowth(newLevel - 1, newLevel);
			LearnUnlockedSkills();
			RegisterSkillProjectiles();
		}

		/// <summary>学习档案解锁候选中已达等级门槛且未学的技能(不改变现有装备)</summary>
		private void LearnUnlockedSkills()
		{
			var profile = GrowthService.Instance.Profile;
			if (profile == null) return;
			foreach (var id in profile.UnlockableSkills)
			{
				if (_skillSystem.HasSkill(id)) continue;
				var def = SkillRegistry.Get(id);
				if (def == null)
				{
					Logger2.Warn("Player.LearnUnlockedSkills: 未知解锁技能 {0}", id);
					continue;
				}
				if (def.RequiredLevel > GrowthService.Instance.Level) continue;
				_skillSystem.LearnSkill(def);
			}
		}

		/// <summary>
		/// 应用属性成长:fromLevel→toLevel 的等级差 × FlatPerLevel 加到基础值。
		/// 初始化(1→当前等级)覆盖关卡重载补齐;升级事件(逐级)覆盖增量。
		/// max_health 成长同步补 current_health(升级回血感)。
		/// </summary>
		private void ApplyGrowth(int fromLevel, int toLevel)
		{
			var profile = GrowthService.Instance.Profile;
			if (profile == null || toLevel <= fromLevel) return;
			var container = GetStatContainer();
			if (container == null) return;
			float levels = toLevel - fromLevel;
			foreach (var entry in profile.StatGrowth)
			{
				var def = StatDefDataLoader.Instance.GetStatDefById(entry.StatId);
				if (def == null)
				{
					Logger2.Warn("Player.ApplyGrowth: 未知成长属性 {0}", entry.StatId);
					continue;
				}
				float delta = entry.FlatPerLevel * levels;
				container.SetBase(def, container.EnsureStat(def).BaseValue + delta);
				if (entry.StatId == StatDefDataLoader.MaxHealth)
				{
					var curDef = StatDefDataLoader.Instance.GetStatDefById(
						StatDefDataLoader.CurrentHealth);
					container.SetBase(curDef, container.EnsureStat(curDef).BaseValue + delta);
				}
			}
		}

		/// <summary>按已学技能注册投射物数据(火球为普通一员,无专属硬编码)</summary>
		private void RegisterSkillProjectiles()
		{
			var spawner = GetComponent<ProjectileSpawnerComponent>();
			if (spawner == null) return;
			foreach (var inst in _skillSystem.GetAllSkills())
			{
				var def = inst.Def;
				if (def.DeliveryType != "Projectile" || string.IsNullOrEmpty(def.ProjectileId)) continue;
				if (spawner.ProjectileDatas.Any(p => p.ProjectileId == def.ProjectileId)) continue;
				var data = ProjectileRegistry.Get(def.ProjectileId);
				if (data == null)
				{
					Logger2.Warn("Player.RegisterSkillProjectiles: 投射物不在注册表 {0}", def.ProjectileId);
					continue;
				}
				spawner.ProjectileDatas.Add(data);
				spawner.EnsurePool(data);
			}
		}

		/// <summary>
		/// 每帧更新
		/// </summary>
		public override void _Process(double delta)
		{
			// 调用基类更新（重要：确保组件更新逻辑执行）
			base._Process(delta);
			
			// 输入处理由InputHandlerComponent自动处理
			
			// 处理移动输入（通过事件驱动）
			// 移动已经在OnMoveDirectionChanged中处理
			
			// 表现时间域:状态机在 _PhysicsProcess 用物理步进时间驱动,这里只更新动画
			UpdateAnimation();
		}

		/// <summary>
		/// 物理更新
		/// </summary>
		public override void _PhysicsProcess(double delta)
		{
			base._PhysicsProcess(delta);
			// 玩法时间域:状态机统一消费 PhysicsDelta(暂停/顿帧为 0,不推进)
			double step = Core.TimeService.Instance.PhysicsDelta;
			if (step > 0d)
			{
				_stateManager?.Update(step);
			}
		}

		/// <summary>
		/// 清理资源
		/// </summary>
		public override void _ExitTree()
		{
			Logger2.Info("Player: 开始清理资源");

			// 退订成长回调:局内等级事件不应指向已释放实体
			GrowthService.Instance.LevelUp -= OnGrowthLevelUp;

			// 退订技能槽快捷键:组件随实体清理,但显式退订保证对称
			_inputComponent.SkillSlotPressed -= OnSkillSlotPressed;

			// 调用基类以确保实体从 EntityService 注销并清理组件(幂等;重写此方法不能跳过基类逻辑)
			base._ExitTree();

			// 组件系统会自动清理

			Logger2.Info("Player: 资源清理完成");
		}

		#endregion

		#region 初始化和设置

		/// <summary>
		/// 初始化所有子系统
		/// </summary>
		private void InitializeSubsystems()
		{
			try
			{
				// 初始化属性管理器
				_statsManager = new PlayerStatsManager();
				AddChild(_statsManager);
				_statsManager.Initialize(this);
				
				// 初始化战斗系统
				// _combatSystem = new PlayerCombatSystem();
				// AddChild(_combatSystem);
				// _combatSystem.Initialize(this);
				
				// 初始化状态管理器
				_stateManager = new PlayerStateManager();
				AddChild(_stateManager);
				_stateManager.Initialize(this);
				
				// 初始化属性系统
				_statsManager.InitStats();
				
				Logger2.Info("Player: 所有子系统初始化完成");
			}
			catch (Exception ex)
			{
				Logger2.Error("Player.InitializeSubsystems: 初始化失败 - {0}", ex.Message);
				ErrorReporter.Report(ex, "Player子系统初始化");
			}
		}
		
		/// <summary>
		/// 设置系统间连接
		/// </summary>
		private void SetupConnections()
		{
			// 连接状态管理器到动画组件
			if (_stateManager != null && _animationComponent != null)
			{
				_stateManager.EnableAutoAnimation = true;
			}
			
			Logger2.Info("Player: 系统连接设置完成");
		}

		#endregion

		#region 状态管理

		/// <summary>
		/// 强制切换状态
		/// </summary>
		public void SetState(string stateName)
		{
			_stateManager?.ForceStateChange(stateName);
			// 同时播放对应的动画
			PlayAnimationForState(stateName);
		}
		
		/// <summary>
		/// 获取当前状态
		/// </summary>
		public string GetCurrentState()
		{
			return _stateManager?.GetCurrentState();
		}

		/// <summary>
		/// 根据状态播放动画
		/// </summary>
		private void PlayAnimationForState(string stateName)
		{
			if (_animationComponent == null) return;
			
			string animationName = stateName.ToLower() switch
			{
				"idle" => "idle",
				"move" => "walk",
				"attack" => "attack",
				"hurt" => "hurt",
				"dead" => "death",
				_ => "idle"
			};
			
			_animationComponent.Play(animationName);
		}

		#endregion

		#region 属性系统接口

		public override StatContainer GetStatContainer()
		{
			return _statsManager.statContainer;
		}

		// ISkillOwner:技能持有者适配
		public Godot.Node2D GetNode2D() => this;

		#endregion

		#region 死亡处理

		/// <summary>
		/// 玩家死亡不销毁实体,切到 Dead 状态(表现层后续处理)
		/// </summary>
		public override void OnDeath(Combat.DamageInfo info)
		{
			SetState("Dead");
		}

		#endregion

		#region 输入事件处理

		/// <summary>
		/// 移动方向改变事件处理
		/// </summary>
		private void OnMoveDirectionChanged(Vector2 direction)
		{
			if (_movementComponent == null) return;
			
			// 设置移动组件的方向
			Logger2.Info("Player: move dir event {0}", direction);
			_movementComponent.SetInputDirection(direction);
		}
		
		/// <summary>程序化攻击请求(输入组件与测试/未来同伴 AI 共用同一路径)</summary>
		public void RequestAttack(Vector2 direction, Vector2 targetPosition)
		{
			_attackDirection = direction;
			_attackTargetPosition = targetPosition;
			_attackRequested = true;
		}

		/// <summary>
		/// 攻击输入事件处理:置位攻击请求(朝向鼠标;headless 无鼠标时用输入朝向兜底)
		/// </summary>
		private void OnAttackPressed()
		{
			Vector2 direction;
			Vector2 targetPosition;
			if (DisplayServer.GetName() != "headless")
			{
				targetPosition = GetGlobalMousePosition();
				direction = (targetPosition - GlobalPosition).Normalized();
			}
			else
			{
				targetPosition = Vector2.Zero;
				direction = _inputComponent?.LastMoveDirection ?? Vector2.Right;
			}
			Logger2.Info("Player: attack request set target={0} dir={1}", targetPosition, direction);
			RequestAttack(direction, targetPosition);
		}

		/// <summary>技能槽快捷键:按已学技能顺序切换装备(越界静默忽略)</summary>
		private void OnSkillSlotPressed(int slot)
		{
			var skills = _skillSystem?.GetAllSkills();
			if (skills == null || slot < 1 || slot > skills.Length) return;
			var def = skills[slot - 1].Def;
			if (def == null) return;
			if (_skillSystem.SetEquipped(def.SkillId))
				Logger2.Info("Player: skill slot {0} equipped {1}", slot, def.SkillId);
		}

		/// <summary>
		/// 是否存在待消费的攻击请求(状态机轮询用)
		/// </summary>
		public bool HasAttackRequest() => _attackRequested;

		/// <summary>
		/// 消费攻击请求,返回本次施放朝向与目标点
		/// </summary>
		public bool ConsumeAttackRequest(out Vector2 direction, out Vector2 targetPosition)
		{
			direction = _attackDirection;
			targetPosition = _attackTargetPosition;
			bool had = _attackRequested;
			_attackRequested = false;
			return had;
		}
		
		/// <summary>
		/// 冲刺输入事件处理
		/// </summary>
		private void OnDashPressed(Vector2 direction)
		{
			if (_movementComponent == null) return;
			
			// 使用移动组件的击退功能来实现冲刺效果
			_movementComponent.Knockback(direction, _movementComponent.Speed * 3f);
		}

		#endregion

		#region 动画系统

		/// <summary>
		/// 更新动画系统
		/// </summary>
		private void UpdateAnimation()
		{
			if (_inputComponent == null || _animationComponent == null) return;
			
			string currentState = GetCurrentState();
			Vector2 moveDirection = _inputComponent.MoveDirection;
			
			// 根据当前状态和移动方向更新动画
			UpdateAnimationBasedOnState(currentState, moveDirection);
		}
		
		/// <summary>
		/// 根据状态和移动方向更新动画
		/// </summary>
		private void UpdateAnimationBasedOnState(string state, Vector2 moveDirection)
		{
			if (_animationComponent == null) return;
			
			string animationName = "idle";
			
			switch (state?.ToLower())
			{
				case "move":
					animationName = "walk";
					break;
				case "attack":
					animationName = "attack";
					break;
				case "hurt":
					animationName = "hurt";
					break;
				case "dead":
					animationName = "death";
					break;
				case "idle":
				default:
					animationName = "idle";
					break;
			}
			
			// 如果正在移动，确保播放行走动画
			if (moveDirection != Vector2.Zero && state?.ToLower() != "attack")
			{
				animationName = "walk";
			}
			
			// 播放动画
			_animationComponent.Play(animationName);
		}

		#endregion

		#region 物理和边界处理

		/// <summary>
		/// 边界触碰回调
		/// </summary>
		private void OnBoundsTouched(BoundsEdge edge)
		{
			Logger2.Debug("Player: 触碰到边界 {0}", edge);
			// 可以在这里添加边界碰撞的特殊处理
		}

		#endregion
	}
}