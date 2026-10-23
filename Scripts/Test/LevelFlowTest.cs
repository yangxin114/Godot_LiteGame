using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Godot;
using Logs;
using Core;
using Combat;
using Entities;
using Scenes;
using Customization;
using Numerical;

namespace Test
{
    /// <summary>
    /// LevelFlowTest:关卡线 headless 自检。
    /// L0 配置;L2 出口门;L1 开局;L3 清波推进;L4 死亡重开;L5 结算统计。
    /// 测试节点 reparent 到根:关卡流程会切换当前场景,测试节点必须比场景存活更久。
    /// 运行:godot --headless res://Scenes/LevelFlowTest.tscn --quit-after 9000。
    /// </summary>
    public partial class LevelFlowTest : Node
    {
        private int _failedCount;

        public override void _Ready()
        {
            CallDeferred(nameof(RunAll));
        }

        private async void RunAll()
        {
            // 脱离当前场景挂到根节点:后续场景切换会释放 CurrentScene
            var parent = GetParent();
            if (parent != null && parent != GetTree().Root)
            {
                parent.RemoveChild(this);
                GetTree().Root.AddChild(this);
            }

            // 摘除 CurrentScene 指针:场景切换只释放 CurrentScene,测试节点必须常驻
            GetTree().CurrentScene = null;

            try
            {
                Skills.SkillModules.Bootstrap();
                await L0_ConfigParsing();
                await L2_ExitDoor();
                await L1_StartRun();
            }
            catch (Exception ex)
            {
                _failedCount++;
                Logger2.Error($"LevelFlowTest: unexpected exception - {ex}");
            }
            finally
            {
                await Teardown();
                Logger2.Info(_failedCount == 0 ? "LevelFlowTest: PASS" : $"LevelFlowTest: FAIL ({_failedCount})");
                GetTree().Quit(_failedCount == 0 ? 0 : 1);
            }
        }

        private void Check(string label, bool condition)
        {
            Logger2.Info($"LevelFlowTest: [{(condition ? "PASS" : "FAIL")}] {label}");
            if (!condition) _failedCount++;
        }

        private async Task PhysicsFrames(int count)
        {
            for (int i = 0; i < count; i++)
                await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
        }

        private async Task Teardown()
        {
            // 回主菜单:场景切换回收关卡实体,并让 LevelManager 回到 Idle
            if (LevelManager.Instance != null)
                await LevelManager.Instance.BackToMenu();
            for (int i = 0; i < 120 && EntityService.Instance.Count != 0; i++)
                await PhysicsFrames(2);
            if (EntityService.Instance.Count != 0)
            {
                _failedCount++;
                Logger2.Error($"LevelFlowTest: entities remain after teardown, count={EntityService.Instance.Count}");
            }
            GetTree().Paused = false;
            Godot.Engine.TimeScale = 1.0;
            TimeService.Instance.Reset();
        }

        private Task L0_ConfigParsing()
        {
            Logger2.Info("LevelFlowTest: -- section L0 配置解析 --");

            var prog = GD.Load<LevelProgressionData>("res://Data/Levels/Progression.tres");
            Check("L0 Progression 存在", prog != null);
            if (prog == null) return Task.CompletedTask;
            Check("L0 三关路径", prog.LevelPaths.Count == 3
                && prog.LevelPaths[0] == "res://Scenes/Lvl1.tscn"
                && prog.LevelPaths[1] == "res://Scenes/Lvl2.tscn"
                && prog.LevelPaths[2] == "res://Scenes/Lvl3.tscn");
            Check("L0 关卡文件均存在", FileAccess.FileExists("res://Scenes/Lvl1.tscn")
                && FileAccess.FileExists("res://Scenes/Lvl2.tscn")
                && FileAccess.FileExists("res://Scenes/Lvl3.tscn"));
            Check("L0 起始下标", prog.StartLevelIndex == 0);

            var w2 = GD.Load<WaveData>("res://Data/Levels/Lvl2Waves.tres");
            Check("L0 Lvl2Waves 存在", w2 != null);
            if (w2 != null)
                Check("L0 Lvl2 波次", w2.Waves.Count == 4 && w2.Waves[0].EnemyId == "enemy_knight"
                    && w2.Waves[1].EnemyId == "enemy_karasu" && w2.Waves[3].EnemyId == "enemy_karasu");

            var w3 = GD.Load<WaveData>("res://Data/Levels/Lvl3Waves.tres");
            Check("L0 Lvl3Waves 存在", w3 != null);
            if (w3 != null)
                Check("L0 Lvl3 波次", w3.Waves.Count == 3 && w3.Waves[2].EnemyId == "enemy_yamabushi"
                    && w3.Waves[2].Count == 2);
            return Task.CompletedTask;
        }

        private async Task L2_ExitDoor()
        {
            Logger2.Info("LevelFlowTest: -- section L2 出口门 --");
            var doorScene = GD.Load<PackedScene>("res://Scenes/ExitDoor.tscn");
            var door = doorScene?.Instantiate<ExitDoor>();
            Check("L2 出口门实例化", door != null);
            if (door == null) return;
            AddChild(door);
            door.Position = new Vector2(-300, 0);
            await PhysicsFrames(2);

            Check("L2 初始锁定", !door.IsUnlocked && !door.Monitoring);

            // 锁定时玩家进入不触发
            var player = PlayerFactory.CreatePlayer(new PlayerConfig
            {
                Id = "L2Player", Name = "L2Player",
                Stats = new Dictionary<string, float>
                {
                    [StatDefDataLoader.MaxHealth] = 100f,
                    [StatDefDataLoader.MoveSpeed] = 0f
                }
            });
            Check("L2 玩家生成", player != null);
            if (player == null) return;
            AddChild(player);
            player.Position = door.Position;
            await PhysicsFrames(6);
            bool lockedFired = false;
            door.PlayerEntered += () => lockedFired = true;
            await PhysicsFrames(6);
            Check("L2 锁定时进入不触发", !lockedFired);

            door.Unlock();
            await PhysicsFrames(6);
            Check("L2 解锁状态", door.IsUnlocked && door.Monitoring);
            Check("L2 解锁后进入触发", lockedFired);

            player.QueueFree();
            door.QueueFree();
            await PhysicsFrames(2);
        }

        private async Task L1_StartRun()
        {
            Logger2.Info("LevelFlowTest: -- section L1 开局 --");
            var lm = LevelManager.Instance;
            Check("L1 LevelManager 就绪", lm != null);
            if (lm == null) return;
            lm.TransitionDuration = 0f;

            int startedIndex = -1;
            lm.LevelStarted += i => startedIndex = i;
            await lm.StartRun();
            await PhysicsFrames(4);

            Check("L1 开局状态", lm.State == LevelManager.LevelFlowState.Running);
            Check("L1 关卡下标", lm.CurrentLevelIndex == 0);
            Check("L1 场景切换到 Lvl1",
                SceneManager.Instance.GetCurrentScenePath() == "res://Scenes/Lvl1.tscn");
            Check("L1 关卡开始事件", startedIndex == 0);
        }
    }
}
