using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Godot;
using Logs;
using Core;
using Skills;
using Entities;
using Numerical;
using Combat;

namespace Test
{
    /// <summary>
    /// FoundationTest:地基服务 headless 自检。
    /// 同进程完整跑两轮,每轮 14 个小节:启动/时间/暂停集成/随机/事件/实体/生命周期/冷却/Modifier/数值缓存/局边界/物理时钟/伤害/状态。
    /// 手动推进时间的小节关闭 GameRoot 自动 Process,finally 恢复;结束前恢复 Paused/TimeScale,确认清理完成后才打印 PASS。
    /// 运行方式:godot --headless res://Scenes/FoundationTest.tscn --quit-after 240。
    /// </summary>
    public partial class FoundationTest : Node2D
    {
        private int _failedCount;
        private EnemyEntity _keeper;

        public override async void _Ready()
        {
            try
            {
                await RunRound(1);
                await RunRound(2);
            }
            catch (Exception ex)
            {
                _failedCount++;
                Logger2.Error($"FoundationTest: unexpected exception - {ex}");
            }
            finally
            {
                _keeper?.QueueFree();
                _keeper = null;
                for (int i = 0; i < 5; i++)
                    await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                if (EntityService.Instance.Count != 0)
                {
                    _failedCount++;
                    Logger2.Error($"FoundationTest: entities remain after cleanup, count={EntityService.Instance.Count}");
                }
                GetTree().Paused = false;
                Godot.Engine.TimeScale = 1.0;
                TimeService.Instance.Reset();
                SetAutoProcess(true);
                Logger2.Info(_failedCount == 0 ? "FoundationTest: PASS" : $"FoundationTest: FAIL ({_failedCount})");
                GetTree().Quit(_failedCount == 0 ? 0 : 1);
            }
        }

        private async Task RunRound(int round)
        {
            Logger2.Info($"FoundationTest: ===== round {round} =====");
            await Section("启动", S1_Startup);
            await Section("时间", S2_Time);
            await Section("暂停集成", S3_PauseIntegration);
            await Section("随机", S4_Random);
            await Section("事件", S5_Events);
            await Section("实体", S6_Entities);
            await Section("生命周期", S7_Lifecycle);
            await Section("冷却", S8_Cooldown);
            await Section("Modifier", S9_Modifier);
            await Section("数值缓存", S10_StatCache);
            await Section("局边界", S11_RoundBoundary);
            await Section("物理时钟", S12_PhysicsClock);
            await Section("伤害", S13_Damage);
            await Section("状态", S14_Status);
        }

        private async Task Section(string name, Func<Task> body)
        {
            Logger2.Info($"FoundationTest: -- section {name} --");
            try
            {
                await body();
            }
            catch (Exception ex)
            {
                _failedCount++;
                Logger2.Error($"FoundationTest: section {name} failed - {ex}");
            }
        }

        private void Check(string label, bool condition)
        {
            Logger2.Info($"FoundationTest: [{(condition ? "PASS" : "FAIL")}] {label}");
            if (!condition) _failedCount++;
        }

        /// <summary>手动推进时间的小节用:关/开 GameRoot 自动泵</summary>
        private static void SetAutoProcess(bool enabled)
        {
            var root = GameRoot.I;
            if (root != null && GodotObject.IsInstanceValid(root))
            {
                root.SetProcess(enabled);
                root.SetPhysicsProcess(enabled);
            }
        }

        private async Task Frames(int count)
        {
            for (int i = 0; i < count; i++)
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        }

        private void ExpectThrows(string label, Action action)
        {
            try
            {
                action();
                Check($"{label}(未抛出)", false);
            }
            catch (ArgumentOutOfRangeException)
            {
                Check(label, true);
            }
            catch (Exception ex)
            {
                Check($"{label}(错误异常 {ex.GetType().Name})", false);
            }
        }

        private static StatDef NewStatDef(string id, float defaultValue = 0f)
        {
            return new StatDef
            {
                Id = id,
                DisplayName = id,
                DefaultValue = defaultValue,
                ClampEnabled = false
            };
        }

        private static ModifierDef NewDef(StatDef target, float value,
            ModifierOp op = ModifierOp.Flat,
            ModifierStackMode stack = ModifierStackMode.Stackable,
            float duration = 0f,
            int priority = 0,
            ModifierPhase phase = ModifierPhase.Base,
            bool useContext = false,
            ContextTag tag = ContextTag.Fire)
        {
            return new ModifierDef
            {
                Target = target,
                Operation = op,
                Value = value,
                StackMode = stack,
                Duration = duration,
                Priority = priority,
                Phase = phase,
                UseContext = useContext,
                RequiredTag = tag
            };
        }

        /// <summary>以共享 ModifierDef 创建实例;叠加/唯一性规则按 Def 实例身份判定,复用规则必须传同一 def</summary>
        private static ModifierInstance NewMod(ModifierDef def) => new ModifierInstance { Def = def };

        /// <summary>构造状态效果定义(tick&lt;=0 表示非周期效果)</summary>
        private static StatusEffectData NewStatusDef(string id, StatusEffectType type, float power = 0f,
            float duration = 0f, float tick = 0f, int maxStacks = 1, string statId = "", bool usePercent = false)
        {
            return new StatusEffectData
            {
                EffectId = id,
                EffectType = type,
                Power = power,
                Duration = duration,
                TickInterval = tick,
                MaxStacks = maxStacks,
                StatId = statId,
                UsePercent = usePercent
            };
        }

        /// <summary>测量 body 在预热后 10000 次执行的托管分配字节数</summary>
        private static long MeasureAlloc(Action body)
        {
            for (int i = 0; i < 1000; i++) body();
            long before = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < 10000; i++) body();
            return GC.GetAllocatedBytesForCurrentThread() - before;
        }

        #region 测试小节

        private Task S1_Startup()
        {
            var root = GameRoot.I;
            Check("GameRoot 存在", root != null && GodotObject.IsInstanceValid(root));
            if (root == null) return Task.CompletedTask;

            Check("Time 引用一致", ReferenceEquals(root.Time, TimeService.Instance));
            Check("Random 引用一致", ReferenceEquals(root.Random, RandomService.Instance));
            Check("Entities 引用一致", ReferenceEquals(root.Entities, EntityService.Instance));
            Check("Cooldowns 引用一致", ReferenceEquals(root.Cooldowns, CooldownService.Instance));
            Check("实体索引初始为空", EntityService.Instance.Count == 0);

            root.Initialize();
            Check("重复 Initialize 无副作用", ReferenceEquals(GameRoot.I, root) && root.IsProcessing());

            var dup = new GameRoot { Name = "DupRoot" };
            AddChild(dup);
            Check("重复根自我禁用", !dup.IsProcessing());
            Check("主根未被替换", ReferenceEquals(GameRoot.I, root));
            dup.QueueFree();
            return Task.CompletedTask;
        }

        private Task S2_Time()
        {
            var time = TimeService.Instance;
            SetAutoProcess(false);
            try
            {
                time.Reset();
                Check("Reset 清零", time.Now == 0d && time.UnscaledNow == 0d && time.Delta == 0d
                    && time.HitstopRemaining == 0d && time.TimeScale == 1f);

                time.Tick(0.3);
                Check("Tick 0.3 推进 Now", Math.Abs(time.Now - 0.3) < 1e-9
                    && Math.Abs(time.UnscaledNow - 0.3) < 1e-9 && Math.Abs(time.Delta - 0.3) < 1e-9);

                time.Tick(0.2, paused: true);
                Check("暂停 Tick 冻结 Now", Math.Abs(time.Now - 0.3) < 1e-9 && time.Delta == 0d
                    && Math.Abs(time.UnscaledNow - 0.5) < 1e-9);

                time.TimeScale = 2f;
                time.Tick(0.5);
                Check("TimeScale=2 缩放 Delta", Math.Abs(time.Delta - 1.0) < 1e-9
                    && Math.Abs(time.Now - 1.3) < 1e-9);

                time.TimeScale = 0f;
                time.Tick(0.5);
                Check("TimeScale=0 冻结 Now", Math.Abs(time.Now - 1.3) < 1e-9 && time.Delta == 0d
                    && Math.Abs(time.UnscaledNow - 1.5) < 1e-9);
                time.TimeScale = 1f;

                time.Reset();
                time.RequestHitstop(0.3);
                time.Tick(0.2);
                Check("顿帧消耗未缩放时间", Math.Abs(time.HitstopRemaining - 0.1) < 1e-9
                    && time.Now == 0d && Math.Abs(time.UnscaledNow - 0.2) < 1e-9);
                time.Tick(0.2);
                Check("越过顿帧结束点推进剩余", Math.Abs(time.HitstopRemaining) < 1e-9
                    && Math.Abs(time.Now - 0.1) < 1e-9 && Math.Abs(time.UnscaledNow - 0.4) < 1e-9);

                time.Reset();
                time.RequestHitstop(0.2);
                time.RequestHitstop(0.3);
                Check("重叠顿帧取 Max", Math.Abs(time.HitstopRemaining - 0.3) < 1e-9);
                time.Tick(0.3);
                Check("顿帧到期前不推进 Now", Math.Abs(time.HitstopRemaining) < 1e-9 && time.Now == 0d
                    && Math.Abs(time.UnscaledNow - 0.3) < 1e-9);
                time.Tick(0.2);
                Check("顿帧结束后恢复推进", Math.Abs(time.Now - 0.2) < 1e-9);

                time.Reset();
                time.Tick(0.1);
                time.Tick(0.2);
                var splitNow = time.Now;
                var splitUnscaled = time.UnscaledNow;
                time.Reset();
                time.Tick(0.3);
                Check("分割 Tick 等价合并 Tick", Math.Abs(splitNow - time.Now) < 1e-9
                    && Math.Abs(splitUnscaled - time.UnscaledNow) < 1e-9);

                ExpectThrows("Tick 负值拒绝", () => time.Tick(-0.1));
                ExpectThrows("Tick NaN 拒绝", () => time.Tick(double.NaN));
                ExpectThrows("Tick Infinity 拒绝", () => time.Tick(double.PositiveInfinity));
                ExpectThrows("Hitstop 负值拒绝", () => time.RequestHitstop(-1));
                ExpectThrows("Hitstop NaN 拒绝", () => time.RequestHitstop(double.NaN));
                ExpectThrows("TimeScale 负值拒绝", () => time.TimeScale = -1f);
                ExpectThrows("TimeScale NaN 拒绝", () => time.TimeScale = float.NaN);
                ExpectThrows("TimeScale Infinity 拒绝", () => time.TimeScale = float.PositiveInfinity);
                Check("非法入参不产生部分状态更新", Math.Abs(time.Now - 0.3) < 1e-9 && time.TimeScale == 1f);
            }
            finally
            {
                time.Reset();
                SetAutoProcess(true);
            }
            return Task.CompletedTask;
        }

        private async Task S3_PauseIntegration()
        {
            var time = TimeService.Instance;
            var tree = GetTree();
            try
            {
                time.Reset();
                double before = time.Now;
                double unscaledBefore = time.UnscaledNow;

                tree.Paused = true;
                await Frames(5);
                Check("树暂停时 Now 不变", Math.Abs(time.Now - before) < 1e-9);
                Check("树暂停时 UnscaledNow 继续", time.UnscaledNow > unscaledBefore);

                tree.Paused = false;
                await Frames(3);
                Check("恢复后推进且不追赶", time.Now > before && time.Now < time.UnscaledNow);

                var root = GameRoot.I;
                Check("初始无引擎缩放故障", root != null && !root.TimeScaleFault);
                double nowFault = time.Now;
                Godot.Engine.TimeScale = 2.0;
                await Frames(5);
                Check("非1引擎缩放触发诊断", root != null && root.TimeScaleFault);
                Check("故障期间自动泵暂停", Math.Abs(time.Now - nowFault) < 1e-9);
            }
            finally
            {
                Godot.Engine.TimeScale = 1.0;
                tree.Paused = false;
                await Frames(2);
                Check("恢复引擎缩放后诊断解除", GameRoot.I != null && !GameRoot.I.TimeScaleFault);
                time.Reset();
            }
        }

        private Task S4_Random()
        {
            var rnd = RandomService.Instance;

            rnd.Seed(42);
            var seq1 = new[] { rnd.NextDouble(), rnd.NextDouble(), rnd.NextDouble() };
            rnd.Seed(42);
            var seq2 = new[] { rnd.NextDouble(), rnd.NextDouble(), rnd.NextDouble() };
            Check("同种子同序列", seq1[0] == seq2[0] && seq1[1] == seq2[1] && seq1[2] == seq2[2]);

            rnd.Seed(7);
            var a = new double[] { rnd.NextDouble(), rnd.RangeInt(0, 100), rnd.Range(0f, 10f) };
            rnd.Reset();
            var b = new double[] { rnd.NextDouble(), rnd.RangeInt(0, 100), rnd.Range(0f, 10f) };
            Check("Reset 重放最近种子", a[0] == b[0] && a[1] == b[1] && a[2] == b[2]);

            rnd.Seed(42);
            float eq = rnd.Range(5f, 5f);
            int eqi = rnd.RangeInt(3, 3);
            double first = rnd.NextDouble();
            rnd.Seed(42);
            double expected = rnd.NextDouble();
            Check("相等边界不消耗序列", eq == 5f && eqi == 3 && first == expected);

            rnd.Seed(1);
            bool boundsOk = true;
            for (int i = 0; i < 100 && boundsOk; i++)
            {
                float v = rnd.Range(-2f, 2f);
                int vi = rnd.RangeInt(-5, 5);
                if (v < -2f || v >= 2f || vi < -5 || vi >= 5) boundsOk = false;
            }
            Check("Range/RangeInt 端点正确", boundsOk);

            rnd.Seed(42);
            bool r0 = rnd.Roll(0f);
            bool r1 = rnd.Roll(1f);
            double after = rnd.NextDouble();
            rnd.Seed(42);
            double expectedRoll = rnd.NextDouble();
            Check("概率0/1不消耗序列", !r0 && r1 && after == expectedRoll);
            ExpectThrows("Roll NaN 拒绝", () => rnd.Roll(float.NaN));
            ExpectThrows("Range min>max 拒绝", () => rnd.Range(2f, 1f));
            ExpectThrows("Range NaN 拒绝", () => rnd.Range(float.NaN, 1f));
            ExpectThrows("RangeInt min>max 拒绝", () => rnd.RangeInt(2, 1));

            rnd.Seed(9);
            var mixed1 = new double[] { rnd.NextDouble(), rnd.RangeInt(0, 100), rnd.Roll(0.5f) ? 1 : 0, rnd.Range(0f, 1f) };
            rnd.Reset();
            var mixed2 = new double[] { rnd.NextDouble(), rnd.RangeInt(0, 100), rnd.Roll(0.5f) ? 1 : 0, rnd.Range(0f, 1f) };
            Check("组合消费者重放一致", mixed1[0] == mixed2[0] && mixed1[1] == mixed2[1]
                && mixed1[2] == mixed2[2] && mixed1[3] == mixed2[3]);
            return Task.CompletedTask;
        }

        private Task S5_Events()
        {
            var bus = new EventBus<TestEvent>();
            try
            {
                bus.Publish(new TestEvent(1));
                Check("无订阅分发安全", true);
            }
            catch
            {
                Check("无订阅分发安全", false);
            }

            int count = 0;
            Action<TestEvent> h = e => count++;
            bus.Subscribe(h);
            bus.Subscribe(h);
            bus.Publish(new TestEvent(0));
            Check("重复订阅只触发一次", count == 1);

            bus.Unsubscribe(h);
            bus.Publish(new TestEvent(0));
            Check("解绑后不再触发", count == 1);

            var bus2 = new EventBus<TestEvent2>();
            int count2 = 0;
            bus2.Subscribe(e => count2++);
            bus.Publish(new TestEvent(0));
            bus2.Publish(new TestEvent2(0));
            Check("跨类型通道隔离", count == 1 && count2 == 1);

            var bus3 = new EventBus<TestEvent>();
            int aCalls = 0, bCalls = 0;
            Action<TestEvent> handlerB = null;
            Action<TestEvent> handlerA = null;
            handlerA = e =>
            {
                aCalls++;
                bus3.Unsubscribe(handlerA);
                bus3.Subscribe(handlerB);
            };
            handlerB = e => bCalls++;
            bus3.Subscribe(handlerA);
            bus3.Publish(new TestEvent(0));
            Check("分发中增删只影响后续分发", aCalls == 1 && bCalls == 0);
            bus3.Publish(new TestEvent(0));
            Check("后续分发应用新订阅集合", aCalls == 1 && bCalls == 1);

            var bus4 = new EventBus<TestEvent>();
            int afterCalls = 0;
            bus4.Subscribe(e => throw new InvalidOperationException("boom"));
            bus4.Subscribe(e => afterCalls++);
            bool threw = false;
            try { bus4.Publish(new TestEvent(0)); }
            catch (InvalidOperationException) { threw = true; }
            Check("异常向上传播", threw);
            Check("异常中止剩余分发", afterCalls == 0);

            var bus5 = new EventBus<TestEvent>();
            int c5 = 0;
            bus5.Subscribe(e => c5++);
            bus5.Clear();
            bus5.Publish(new TestEvent(0));
            Check("Clear 清空订阅", c5 == 0);

            bus5.Subscribe(e => c5++);
            EventBus.ResetAll();
            bus5.Publish(new TestEvent(0));
            Check("ResetAll 清空已登记通道", c5 == 0);
            return Task.CompletedTask;
        }

        private async Task S6_Entities()
        {
            var svc = EntityService.Instance;
            var e1 = new EnemyEntity { Name = "E1", Faction = FactionType.Enemy };
            var e2 = new EnemyEntity { Name = "E2", Faction = FactionType.Enemy };
            var e3 = new EnemyEntity { Name = "E3", Faction = FactionType.Neutral };
            AddChild(e1);
            AddChild(e2);
            AddChild(e3);
            e1.Position = new Vector2(20, 0);
            e2.Position = new Vector2(500, 0);
            e3.Position = new Vector2(10, 10);

            Check("三个实体已注册", svc.Count == 3);
            svc.Register(e1);
            svc.Register(null);
            Check("重复注册/空注册幂等", svc.Count == 3);

            var inRange = svc.AllInRange(FactionType.Enemy, Vector2.Zero, 100f);
            Check("范围查询过滤阵营与距离", inRange.Count == 1 && inRange.Contains(e1));

            var nearest = svc.Nearest(FactionType.Enemy, Vector2.Zero, 1);
            Check("最近N返回最近实体", nearest.Count == 1 && nearest[0] == e1);
            Check("最近N count<=0 返回空", svc.Nearest(FactionType.Enemy, Vector2.Zero, 0).Count == 0);
            Check("范围负半径返回空", svc.AllInRange(FactionType.Enemy, Vector2.Zero, -1f).Count == 0);
            Check("最近N负半径返回空", svc.Nearest(FactionType.Enemy, Vector2.Zero, 5, -1f).Count == 0);

            svc.UpdateFaction(e3, FactionType.Enemy);
            Check("阵营更新后进入新桶", e3.Faction == FactionType.Enemy
                && svc.AllInRange(FactionType.Enemy, Vector2.Zero, 100f).Contains(e3));
            svc.UpdateFaction(e3, FactionType.Neutral);
            Check("阵营更新回旧桶", e3.Faction == FactionType.Neutral
                && !svc.AllInRange(FactionType.Enemy, Vector2.Zero, 100f).Contains(e3));

            // 主人注销清除召唤物归属;keeper 保留到局边界小节销毁
            var owner = e1;
            _keeper = new EnemyEntity { Name = "Keeper", Faction = FactionType.Player };
            AddChild(_keeper);
            svc.SetOwner(_keeper, owner);
            Check("归属设置生效", ReferenceEquals(svc.GetOwner(_keeper), owner));
            svc.Unregister(owner);
            Check("主人注销清除召唤物归属", svc.GetOwner(_keeper) == null);

            e1.Destroy();
            e2.Destroy();
            e3.Destroy();
            owner.Destroy();
            await Frames(2);
            Check("本小节实体已注销", svc.Count == 1);
        }

        private async Task S7_Lifecycle()
        {
            var svc = EntityService.Instance;

            var d1 = new EnemyEntity { Name = "D1", Faction = FactionType.Enemy };
            AddChild(d1);
            d1.Position = new Vector2(5, 5);
            int countAfterAdd = svc.Count;
            d1.Destroy();
            d1.Destroy();
            Check("销毁后不可查询", !svc.AllInRange(FactionType.Enemy, Vector2.Zero, 100f).Contains(d1));
            await Frames(2);
            Check("Destroy 只注销一次", svc.Count == countAfterAdd - 1);

            var q1 = new EnemyEntity { Name = "Q1", Faction = FactionType.Enemy };
            AddChild(q1);
            int count2 = svc.Count;
            q1.QueueFree();
            await Frames(2);
            Check("QueueFree 只注销一次", svc.Count == count2 - 1);

            var cd = new EnemyEntity { Name = "CD", Faction = FactionType.Player };
            AddChild(cd);
            CooldownService.Instance.Start(cd, "test_cd", 30f);
            Check("冷却已记录", !CooldownService.Instance.IsReady(cd, "test_cd"));
            cd.QueueFree();
            await Frames(2);
            Check("owner 退出删除冷却", CooldownService.Instance.IsReady(cd, "test_cd"));
        }

        private Task S8_Cooldown()
        {
            var time = TimeService.Instance;
            var cd = CooldownService.Instance;
            var o1 = new TestSkillOwner();
            var o2 = new TestSkillOwner();
            SetAutoProcess(false);
            try
            {
                time.Reset();
                cd.Reset();

                cd.Start(o1, "a", 10f);
                Check("Start 后剩余=时长", Math.Abs(cd.Remaining(o1, "a") - 10f) < 0.001f);
                time.Tick(5d);
                Check("Tick5 剩5", Math.Abs(cd.Remaining(o1, "a") - 5f) < 0.001f);
                time.Tick(1d, paused: true);
                Check("暂停不变", Math.Abs(cd.Remaining(o1, "a") - 5f) < 0.001f);
                time.Tick(5d);
                Check("再Tick5到期", cd.IsReady(o1, "a") && cd.Remaining(o1, "a") == 0f);

                cd.Start(o1, "a", 10f);
                time.Tick(2d);
                cd.Start(o1, "a", 5f);
                Check("重复 Start 替换不累计", Math.Abs(cd.Remaining(o1, "a") - 5f) < 0.001f);
                cd.Start(o1, "a", 0f);
                Check("非正时长 Start 无操作", Math.Abs(cd.Remaining(o1, "a") - 5f) < 0.001f);
                cd.Start(null, "a", 5f);
                Check("null owner Start 无操作", Math.Abs(cd.Remaining(o1, "a") - 5f) < 0.001f);
                ExpectThrows("Start NaN 时长拒绝", () => cd.Start(o1, "a", float.NaN));

                cd.Start(o2, "a", 10f);
                cd.Clear(o1);
                Check("Clear 只清目标 owner", cd.IsReady(o1, "a") && !cd.IsReady(o2, "a"));

                cd.Reset();
                Check("Reset 清空全部冷却", cd.IsReady(o2, "a"));
            }
            finally
            {
                time.Reset();
                cd.Reset();
                SetAutoProcess(true);
            }
            return Task.CompletedTask;
        }

        private Task S9_Modifier()
        {
            var time = TimeService.Instance;
            var container = new StatContainer();
            var def = NewStatDef("m_def", 100f);
            SetAutoProcess(false);
            try
            {
                time.Reset();

                // double 时间到期边界:1.5 + 0.5 二进制精确,恰好在 Duration 上到期
                int removedCount = 0;
                container.ModifierRemoved += m => removedCount++;
                container.AddModifier(NewMod(NewDef(def, 10f, duration: 2f)));
                time.Tick(1.5);
                Check("未到边界未过期", Math.Abs(container.Get(def) - 110f) < 0.001f);
                time.Tick(0.5);
                Check("恰好到期边界过期", Math.Abs(container.Get(def) - 100f) < 0.001f);
                Check("过期通知一次", removedCount == 1);

                var perm = NewMod(NewDef(def, 5f, duration: 0f));
                container.AddModifier(perm);
                time.Tick(1000d);
                Check("永久项不过期", Math.Abs(container.Get(def) - 105f) < 0.001f);
                container.RemoveModifier(perm);
                Check("主动移除生效", Math.Abs(container.Get(def) - 100f) < 0.001f);

                // RefreshDuration:同 Def+Source 刷新 ApplyTime,不新增实例、不再发 Added
                time.Reset();
                var defR = NewStatDef("m_refresh");
                var contR = new StatContainer();
                var src = new TestStatOwner();
                int addedCount = 0;
                contR.ModifierAdded += m => addedCount++;
                var ruleR = NewDef(defR, 10f, stack: ModifierStackMode.RefreshDuration, duration: 10f);
                var m1 = NewMod(ruleR);
                m1.Source = src;
                contR.AddModifier(m1);
                time.Tick(5d);
                var m2 = NewMod(ruleR);
                m2.Source = src;
                contR.AddModifier(m2);
                Check("刷新不新增实例", addedCount == 1);
                Check("刷新后仍只有一个实例", contR.EnsureStat(defR).Modifiers.Count == 1);
                time.Tick(4d);
                Check("刷新后按新时间计时", Math.Abs(contR.Get(defR) - 10f) < 0.001f);
                time.Tick(6d);
                Check("刷新项到期后失效", Math.Abs(contR.Get(defR) - 0f) < 0.001f);

                // UniquePerSource:同 Def+Source 去重,不同 Source 叠加
                var defU = NewStatDef("m_uniq");
                var contU = new StatContainer();
                var s1 = new TestStatOwner();
                var s2 = new TestStatOwner();
                var ruleU = NewDef(defU, 10f, stack: ModifierStackMode.UniquePerSource);
                var u1 = NewMod(ruleU);
                u1.Source = s1;
                var u2 = NewMod(ruleU);
                u2.Source = s1;
                var u3 = NewMod(ruleU);
                u3.Source = s2;
                contU.AddModifier(u1);
                contU.AddModifier(u2);
                contU.AddModifier(u3);
                Check("UniquePerSource 同源去重不同源叠加", Math.Abs(contU.Get(defU) - 20f) < 0.001f);

                var defG = NewStatDef("m_glob");
                var contG = new StatContainer();
                var ruleG = NewDef(defG, 10f, stack: ModifierStackMode.UniqueGlobal);
                contG.AddModifier(NewMod(ruleG));
                contG.AddModifier(NewMod(ruleG));
                Check("UniqueGlobal 去重", Math.Abs(contG.Get(defG) - 10f) < 0.001f);
            }
            finally
            {
                time.Reset();
                SetAutoProcess(true);
            }
            return Task.CompletedTask;
        }

        private Task S10_StatCache()
        {
            var time = TimeService.Instance;
            SetAutoProcess(false);
            try
            {
                time.Reset();
                var def = NewStatDef("cache_def", 100f);

                var container = new StatContainer();
                var changes = new List<(float Old, float New)>();
                container.ValueChanged += (d, o, n) => changes.Add((o, n));
                container.SetBase(def, 150f);
                Check("SetBase 后查询触发 ValueChanged", Math.Abs(container.Get(def) - 150f) < 0.001f && changes.Count == 1);
                container.Get(def);
                Check("缓存命中不重复通知", changes.Count == 1);

                var fireCtx = new StatContext();
                fireCtx.Tags.Add(ContextTag.Fire);
                var coldCtx = new StatContext();
                coldCtx.Tags.Add(ContextTag.Cold);
                container.AddModifier(NewMod(NewDef(def, 10f, useContext: true, tag: ContextTag.Fire)));
                container.AddModifier(NewMod(NewDef(def, 20f, useContext: true, tag: ContextTag.Cold)));

                Check("无条件查询不含条件项", Math.Abs(container.Get(def) - 150f) < 0.001f);
                Check("Fire 上下文生效", Math.Abs(container.Get(def, fireCtx) - 160f) < 0.001f);
                Check("Cold 上下文生效", Math.Abs(container.Get(def, coldCtx) - 170f) < 0.001f);
                Check("上下文查询不触发 ValueChanged", changes.Count == 1);
                Check("null 查询不受上下文污染", Math.Abs(container.Get(def) - 150f) < 0.001f);

                fireCtx.Tags.Remove(ContextTag.Fire);
                Check("移除标签即时生效", Math.Abs(container.Get(def, fireCtx) - 150f) < 0.001f);
                fireCtx.Tags.Add(ContextTag.Fire);
                Check("恢复标签即时生效", Math.Abs(container.Get(def, fireCtx) - 160f) < 0.001f);

                // 排序失效:Override 优先级重排(高优先级先覆写,后处理者最终生效)
                var defSort = NewStatDef("sort_def");
                var contSort = new StatContainer();
                var modA = NewMod(NewDef(defSort, 50f, ModifierOp.Override, priority: 10, phase: ModifierPhase.Override));
                var modB = NewMod(NewDef(defSort, 90f, ModifierOp.Override, priority: 0, phase: ModifierPhase.Override));
                contSort.AddModifier(modA);
                contSort.AddModifier(modB);
                Check("优先级高者先覆写", Math.Abs(contSort.Get(defSort) - 90f) < 0.001f);
                modA.Def.Priority = -5;
                contSort.InvalidateModifiers(defSort);
                Check("失效重排后结果更新", Math.Abs(contSort.Get(defSort) - 50f) < 0.001f);

                // 同优先级:后添加者获胜
                var defOrder = NewStatDef("order_def");
                var contOrder = new StatContainer();
                contOrder.AddModifier(NewMod(NewDef(defOrder, 10f, ModifierOp.Override, phase: ModifierPhase.Override)));
                contOrder.AddModifier(NewMod(NewDef(defOrder, 20f, ModifierOp.Override, phase: ModifierPhase.Override)));
                Check("同优先级后添加者覆写", Math.Abs(contOrder.Get(defOrder) - 20f) < 0.001f);

                // 公式特征:100 → +10 → ×1.5 → ×2 = 330
                var defPipe = NewStatDef("pipe_def", 100f);
                var contPipe = new StatContainer();
                contPipe.AddModifier(NewMod(NewDef(defPipe, 10f, ModifierOp.Flat, phase: ModifierPhase.Base)));
                contPipe.AddModifier(NewMod(NewDef(defPipe, 0.5f, ModifierOp.Increased, phase: ModifierPhase.Increase)));
                contPipe.AddModifier(NewMod(NewDef(defPipe, 2f, ModifierOp.More, phase: ModifierPhase.More)));
                Check("公式管线 100+10→×1.5→×2=330", Math.Abs(contPipe.Get(defPipe) - 330f) < 0.001f);

                // Increased 加算池:0.2 + 0.3 → ×1.5(与优先级/插入顺序无关)
                var defInc = NewStatDef("inc_pool", 100f);
                var contInc = new StatContainer();
                contInc.AddModifier(NewMod(NewDef(defInc, 0.2f, ModifierOp.Increased, phase: ModifierPhase.Increase)));
                contInc.AddModifier(NewMod(NewDef(defInc, 0.3f, ModifierOp.Increased, phase: ModifierPhase.Increase)));
                Check("Increased 加算池 0.2+0.3→×1.5", Math.Abs(contInc.Get(defInc) - 150f) < 0.001f);

                // 无 Increased 时空池 ×1,More 逐乘不受影响
                var defNoInc = NewStatDef("no_inc", 100f);
                var contNoInc = new StatContainer();
                contNoInc.AddModifier(NewMod(NewDef(defNoInc, 1.5f, ModifierOp.More, phase: ModifierPhase.More)));
                contNoInc.AddModifier(NewMod(NewDef(defNoInc, 2f, ModifierOp.More, phase: ModifierPhase.More)));
                Check("空 Increased 池 ×1,More 逐乘", Math.Abs(contNoInc.Get(defNoInc) - 300f) < 0.001f);

                // Override 无视前置阶段
                var defOv = NewStatDef("override_pipe", 100f);
                var contOv = new StatContainer();
                contOv.AddModifier(NewMod(NewDef(defOv, 50f, ModifierOp.Flat, phase: ModifierPhase.Base)));
                contOv.AddModifier(NewMod(NewDef(defOv, 1f, ModifierOp.Increased, phase: ModifierPhase.Increase)));
                contOv.AddModifier(NewMod(NewDef(defOv, 3f, ModifierOp.More, phase: ModifierPhase.More)));
                contOv.AddModifier(NewMod(NewDef(defOv, 50f, ModifierOp.Override, phase: ModifierPhase.Override)));
                Check("Override 无视前置阶段", Math.Abs(contOv.Get(defOv) - 50f) < 0.001f);

                // Modifier Clamp:钳到 0 与 Value 之间(正值钳上限,负值钳下限)
                var defClampHi = NewStatDef("clamp_hi", 100f);
                var contClampHi = new StatContainer();
                contClampHi.AddModifier(NewMod(NewDef(defClampHi, 30f, ModifierOp.Clamp, phase: ModifierPhase.Clamp)));
                Check("Clamp 正值钳上限", Math.Abs(contClampHi.Get(defClampHi) - 30f) < 0.001f);

                var defClampLo = NewStatDef("clamp_lo", -100f);
                var contClampLo = new StatContainer();
                contClampLo.AddModifier(NewMod(NewDef(defClampLo, -30f, ModifierOp.Clamp, phase: ModifierPhase.Clamp)));
                Check("Clamp 负值钳下限", Math.Abs(contClampLo.Get(defClampLo) - (-30f)) < 0.001f);

                // 修饰 Clamp 先于最终 Clamp:最终 Clamp 可进一步收窄
                var defFinal = NewStatDef("final_clamp", 100f);
                defFinal.ClampEnabled = true;
                defFinal.MinValue = 0f;
                defFinal.MaxValue = 20f;
                var contFinal = new StatContainer();
                contFinal.AddModifier(NewMod(NewDef(defFinal, 50f, ModifierOp.Clamp, phase: ModifierPhase.Clamp)));
                Check("修饰 Clamp 先于最终 Clamp", Math.Abs(contFinal.Get(defFinal) - 20f) < 0.001f);

                // 测量分配:稳定查询路径应为 0 字节
                var defAlloc = NewStatDef("alloc_def", 50f);
                var contAlloc = new StatContainer();
                contAlloc.AddModifier(NewMod(NewDef(defAlloc, 10f, useContext: true, tag: ContextTag.Fire)));
                var ctxAlloc = new StatContext();
                ctxAlloc.Tags.Add(ContextTag.Fire);
                float sink = 0f;
                long allocGet = MeasureAlloc(() => { sink += contAlloc.Get(defAlloc); });
                long allocCtx = MeasureAlloc(() => { sink += contAlloc.Get(defAlloc, ctxAlloc); });
                long allocSet = MeasureAlloc(() => { contAlloc.SetBase(defAlloc, 50f); sink += contAlloc.Get(defAlloc); });
                Check($"稳定 Get 零分配({allocGet}B)", allocGet == 0);
                Check($"上下文 Get 零分配({allocCtx}B)", allocCtx == 0);
                Check($"SetBase+Get 零分配({allocSet}B)", allocSet == 0);
                _ = sink;
            }
            finally
            {
                time.Reset();
                SetAutoProcess(true);
            }
            return Task.CompletedTask;
        }

        private async Task S11_RoundBoundary()
        {
            var root = GameRoot.I;
            var time = TimeService.Instance;
            var cd = CooldownService.Instance;
            var svc = EntityService.Instance;

            SetAutoProcess(false);
            try
            {
                Check("边界前 keeper 仍在", _keeper != null && svc.Count >= 1);

                // 旧实体存在时 Reset 失败且不部分清空
                var bus = new EventBus<TestEvent>();
                int calls = 0;
                bus.Subscribe(e => calls++);
                bus.Publish(new TestEvent(0));
                var o = new TestSkillOwner();
                cd.Start(o, "reset_cd", 10f);
                double nowBefore = time.Now;

                bool threw = false;
                try { root.Reset(); }
                catch (InvalidOperationException) { threw = true; }
                Check("实体未清空时 Reset 抛异常", threw);
                Check("失败 Reset 不清时间", Math.Abs(time.Now - nowBefore) < 1e-9);
                Check("失败 Reset 不清冷却", !cd.IsReady(o, "reset_cd"));
                bus.Publish(new TestEvent(0));
                Check("失败 Reset 不清订阅", calls == 2);
                Check("失败 Reset 不清实体索引", svc.Count >= 1);

                var keeper = _keeper;
                _keeper = null;
                keeper.Destroy();
                await Frames(2);
                Check("keeper 注销", svc.Count == 0);

                root.Reset();
                Check("Reset 后实体索引空", svc.Count == 0);
                Check("Reset 后时间清零", time.Now == 0d && time.TimeScale == 1f && time.HitstopRemaining == 0d);
                Check("Reset 后冷却清空", cd.IsReady(o, "reset_cd"));
                bus.Publish(new TestEvent(0));
                Check("Reset 后订阅清空", calls == 2);

                Check("Reset 后服务引用身份不变",
                    ReferenceEquals(GameRoot.I, root)
                    && ReferenceEquals(root.Time, TimeService.Instance)
                    && ReferenceEquals(root.Random, RandomService.Instance)
                    && ReferenceEquals(root.Entities, EntityService.Instance)
                    && ReferenceEquals(root.Cooldowns, CooldownService.Instance));

                RandomService.Instance.Seed(3);
                double r1 = RandomService.Instance.NextDouble();
                root.Reset();
                double r2 = RandomService.Instance.NextDouble();
                Check("Reset 后随机重放种子", r1 == r2);
            }
            finally
            {
                time.Reset();
                SetAutoProcess(true);
            }
        }

        private Task S12_PhysicsClock()
        {
            var time = TimeService.Instance;
            const double Step = 1.0 / 60.0;
            SetAutoProcess(false);
            try
            {
                time.Reset();
                Check("Reset 清零 PhysicsDelta", time.PhysicsDelta == 0d);

                time.Tick(0.5);
                time.TickPhysics(Step);
                Check("物理步进 = 步长*TimeScale", Math.Abs(time.PhysicsDelta - Step) < 1e-12);
                Check("TickPhysics 不推进 Now", Math.Abs(time.Now - 0.5) < 1e-9);

                time.TimeScale = 0.5f;
                time.TickPhysics(Step);
                Check("TimeScale 缩放物理步进", Math.Abs(time.PhysicsDelta - Step * 0.5) < 1e-12);
                time.TimeScale = 1f;

                time.RequestHitstop(0.2);
                time.TickPhysics(Step);
                Check("顿帧中物理步进为 0", time.PhysicsDelta == 0d);

                time.Tick(0.1);
                time.TickPhysics(Step);
                Check("顿帧未结束物理步进仍为 0", time.HitstopRemaining > 0d && time.PhysicsDelta == 0d);

                time.Tick(0.2);
                time.TickPhysics(Step);
                Check("顿帧结束物理步进恢复", Math.Abs(time.PhysicsDelta - Step) < 1e-12);

                time.TickPhysics(Step, paused: true);
                Check("暂停时物理步进为 0", time.PhysicsDelta == 0d);

                ExpectThrows("TickPhysics 负值拒绝", () => time.TickPhysics(-0.1));
                ExpectThrows("TickPhysics NaN 拒绝", () => time.TickPhysics(double.NaN));
                ExpectThrows("TickPhysics Infinity 拒绝", () => time.TickPhysics(double.PositiveInfinity));

                time.TickPhysics(Step);
                Check("非法入参不改写 PhysicsDelta", Math.Abs(time.PhysicsDelta - Step) < 1e-12);
            }
            finally
            {
                time.Reset();
                SetAutoProcess(true);
            }
            return Task.CompletedTask;
        }

        private Task S13_Damage()
        {
            var svc = DamageService.Instance;
            var healthDef = StatDefDataLoader.Instance.GetStatDefById(StatDefDataLoader.CurrentHealth);
            var maxDef = StatDefDataLoader.Instance.GetStatDefById(StatDefDataLoader.MaxHealth);
            Check("数值定义就绪", healthDef != null && maxDef != null);

            svc.Reset();
            int damageEvents = 0;
            int deathEvents = 0;
            Action<DamageEvent> onDamage = _ => damageEvents++;
            Action<DeathEvent> onDeath = _ => deathEvents++;
            DamageService.DamageEvents.Subscribe(onDamage);
            DamageService.DeathEvents.Subscribe(onDeath);
            try
            {
                var target = new TestDamageable("dmg_target");
                target.Container.SetBase(healthDef, 100f);
                target.Container.SetBase(maxDef, 100f);

                var result = svc.ApplyDamage(target, new DamageInfo(30f, "Physical"));
                Check("扣血成功", result == DamageResult.Applied);
                Check("扣血后血量正确", Math.Abs(target.Container.Get(healthDef) - 70f) < 0.001f);
                Check("DamageEvent 发布一次", damageEvents == 1);

                svc.ApplyDamage(target, new DamageInfo(70f, "Physical"));
                Check("致死血量钳到 0", Math.Abs(target.Container.Get(healthDef) - 0f) < 0.001f);
                Check("DeathEvent 恰好一次", deathEvents == 1);
                Check("OnDeath 恰好一次", target.DeathCount == 1);

                result = svc.ApplyDamage(target, new DamageInfo(10f, "Physical"));
                Check("死亡后伤害 no-op", result == DamageResult.AlreadyDead && damageEvents == 2);

                svc.Heal(target, 50f, null);
                Check("死亡后治疗 no-op", Math.Abs(target.Container.Get(healthDef) - 0f) < 0.001f);

                var target2 = new TestDamageable("heal_target");
                target2.Container.SetBase(healthDef, 60f);
                target2.Container.SetBase(maxDef, 100f);
                svc.Heal(target2, 30f, null);
                Check("治疗累加", Math.Abs(target2.Container.Get(healthDef) - 90f) < 0.001f);
                svc.Heal(target2, 50f, null);
                Check("治疗钳到 max_health", Math.Abs(target2.Container.Get(healthDef) - 100f) < 0.001f);
                Check("IsDead 反映状态", !svc.IsDead(target2) && svc.IsDead(target));

                // Reset 无残留:死亡集合清空,同目标可再次死亡
                svc.Reset();
                Check("Reset 清空死亡集合", !svc.IsDead(target) && !svc.IsDead(target2));
                svc.ApplyDamage(target, new DamageInfo(5f, "Physical"));
                Check("Reset 后同目标可再次结算", target.DeathCount == 2 && svc.IsDead(target));
            }
            finally
            {
                DamageService.DamageEvents.Unsubscribe(onDamage);
                DamageService.DeathEvents.Unsubscribe(onDeath);
                svc.Reset();
            }
            return Task.CompletedTask;
        }

        private Task S14_Status()
        {
            var time = TimeService.Instance;
            var status = StatusService.Instance;
            var dmg = DamageService.Instance;
            var healthDef = StatDefDataLoader.Instance.GetStatDefById(StatDefDataLoader.CurrentHealth);
            var maxDef = StatDefDataLoader.Instance.GetStatDefById(StatDefDataLoader.MaxHealth);
            var speedDef = StatDefDataLoader.Instance.GetStatDefById(StatDefDataLoader.MoveSpeed);
            Check("状态数值定义就绪", healthDef != null && maxDef != null && speedDef != null);

            SetAutoProcess(false);
            try
            {
                time.Reset();
                status.Reset();
                dmg.Reset();
                // 模拟 GameRoot:先推进服务时钟,再泵状态层
                void Advance(double dt)
                {
                    time.Tick(dt);
                    status.Update(time.Now);
                }

                // 限时 Buff:+10 move_speed 2s → 到期主动移除还原
                var src = new TestStatusSource();
                var buffTarget = new TestDamageable("buff_target");
                buffTarget.Container.SetBase(speedDef, 100f);
                var buffDef = NewStatusDef("buff_speed", StatusEffectType.StatModifier,
                    power: 10f, duration: 2f, statId: StatDefDataLoader.MoveSpeed);
                status.Apply(buffTarget, buffDef, src);
                Check("Buff 应用后生效", Math.Abs(buffTarget.Container.Get(speedDef) - 110f) < 0.001f);
                Advance(1.0);
                Check("Buff 未到期保持", Math.Abs(buffTarget.Container.Get(speedDef) - 110f) < 0.001f);
                Advance(1.0);
                Check("Buff 恰好到期边界还原", Math.Abs(buffTarget.Container.Get(speedDef) - 100f) < 0.001f);

                // 永久 Buff:Duration=0 不过期
                var permDef = NewStatusDef("buff_perm", StatusEffectType.StatModifier,
                    power: 5f, duration: 0f, statId: StatDefDataLoader.MoveSpeed);
                status.Apply(buffTarget, permDef, src);
                Advance(1000.0);
                Check("永久 Buff 不过期", Math.Abs(buffTarget.Container.Get(speedDef) - 105f) < 0.001f);
                status.ClearAll(buffTarget);
                Check("ClearAll 移除永久 Buff", Math.Abs(buffTarget.Container.Get(speedDef) - 100f) < 0.001f);

                // 重复应用:同 Id+Target+Source 刷新时长/叠层
                var refreshTarget = new TestDamageable("refresh_target");
                refreshTarget.Container.SetBase(speedDef, 100f);
                var refreshDef = NewStatusDef("buff_refresh", StatusEffectType.StatModifier,
                    power: 10f, duration: 2f, maxStacks: 3, statId: StatDefDataLoader.MoveSpeed);
                var r1 = status.Apply(refreshTarget, refreshDef, src);
                Advance(0.5);
                var r2 = status.Apply(refreshTarget, refreshDef, src);
                Check("重复应用返回同实例", ReferenceEquals(r1, r2));
                Check("重复应用叠层+1", r1.Stacks == 2);
                Advance(1.4); // now=1.9,刷新后到期 2.5 → 仍生效
                Check("重复应用刷新时长", Math.Abs(refreshTarget.Container.Get(speedDef) - 110f) < 0.001f);
                Advance(0.7); // now=2.6 → 到期
                Check("刷新后到期还原", Math.Abs(refreshTarget.Container.Get(speedDef) - 100f) < 0.001f);
                var r3 = status.Apply(refreshTarget, refreshDef, src);
                Check("到期后重应用为新实例", !ReferenceEquals(r1, r3) && r3.Stacks == 1);

                // MaxStacks 上限
                var capDef = NewStatusDef("buff_cap", StatusEffectType.StatModifier,
                    power: 1f, duration: 10f, maxStacks: 2, statId: StatDefDataLoader.MoveSpeed);
                var c1 = status.Apply(refreshTarget, capDef, src);
                var c2 = status.Apply(refreshTarget, capDef, src);
                var c3 = status.Apply(refreshTarget, capDef, src);
                Check("叠层上限 MaxStacks",
                    ReferenceEquals(c1, c2) && ReferenceEquals(c2, c3) && c1.Stacks == 2);

                // DoT:Power 5 / Tick 1s / 3s → 恰好 3 tick 共 15(含到期边界 tick)
                var dotTarget = new TestDamageable("dot_target");
                dotTarget.Container.SetBase(healthDef, 100f);
                dotTarget.Container.SetBase(maxDef, 100f);
                var dotDef = NewStatusDef("dot_burn", StatusEffectType.DamageOverTime,
                    power: 5f, duration: 3f, tick: 1f);
                status.Apply(dotTarget, dotDef, src, "Fire");
                Advance(1.0);
                Advance(1.0);
                Advance(1.0);
                Check("DoT 恰好 3 tick 共 15", Math.Abs(dotTarget.Container.Get(healthDef) - 85f) < 0.001f);
                Advance(1.0);
                Check("DoT 到期后不再 tick", Math.Abs(dotTarget.Container.Get(healthDef) - 85f) < 0.001f);
                Check("DoT 未致死目标存活", !dmg.IsDead(dotTarget));

                // HoT:Power 5 / Tick 1s / 2s → 恰好 2 tick 治疗 10
                var hotTarget = new TestDamageable("hot_target");
                hotTarget.Container.SetBase(healthDef, 50f);
                hotTarget.Container.SetBase(maxDef, 100f);
                var hotDef = NewStatusDef("hot_regen", StatusEffectType.HealOverTime,
                    power: 5f, duration: 2f, tick: 1f);
                status.Apply(hotTarget, hotDef, src);
                Advance(1.0);
                Advance(1.0);
                Check("HoT 恰好 2 tick 治疗 10", Math.Abs(hotTarget.Container.Get(healthDef) - 60f) < 0.001f);
                Advance(1.0);
                Check("HoT 到期后不再 tick", Math.Abs(hotTarget.Container.Get(healthDef) - 60f) < 0.001f);

                // 不同来源同效果叠加;Reset 清空全部并移除已挂修饰器
                var multiTarget = new TestDamageable("multi_target");
                multiTarget.Container.SetBase(speedDef, 100f);
                var multiDef = NewStatusDef("buff_multi", StatusEffectType.StatModifier,
                    power: 10f, duration: 10f, statId: StatDefDataLoader.MoveSpeed);
                status.Apply(multiTarget, multiDef, src);
                status.Apply(multiTarget, multiDef, new TestStatusSource());
                Check("不同来源同效果叠加", Math.Abs(multiTarget.Container.Get(speedDef) - 120f) < 0.001f);
                status.Reset();
                Check("Reset 后已挂修饰器移除", Math.Abs(multiTarget.Container.Get(speedDef) - 100f) < 0.001f);
                var after = status.Apply(multiTarget, multiDef, src);
                Check("Reset 后重应用为新实例", after.Stacks == 1);
                status.ClearAll(multiTarget);
            }
            finally
            {
                time.Reset();
                status.Reset();
                dmg.Reset();
                SetAutoProcess(true);
            }
            return Task.CompletedTask;
        }

        #endregion

        private readonly struct TestEvent
        {
            public readonly int Value;
            public TestEvent(int value) => Value = value;
        }        private readonly struct TestEvent2
        {
            public readonly int Value;
            public TestEvent2(int value) => Value = value;
        }

        private sealed class TestSkillOwner : ISkillOwner
        {
            public Node2D GetNode2D() => null;
            public StatContainer GetStatContainer() => null;
        }

        private sealed class TestStatOwner : IStatOwner
        {
            public StatContainer GetStatContainer() => null;
        }

        private sealed class TestStatusSource : ISkillOwner, IStatOwner
        {
            public Node2D GetNode2D() => null;
            public StatContainer GetStatContainer() => null;
        }

        private sealed class TestDamageable : IDamageable
        {
            public string EntityId { get; }
            public StatContainer Container { get; }
            public int DeathCount;
            public DamageInfo LastDeathInfo;

            public TestDamageable(string id)
            {
                EntityId = id;
                Container = new StatContainer();
            }

            public StatContainer GetStatContainer() => Container;

            public void OnDeath(DamageInfo info)
            {
                DeathCount++;
                LastDeathInfo = info;
            }
        }
    }
}
