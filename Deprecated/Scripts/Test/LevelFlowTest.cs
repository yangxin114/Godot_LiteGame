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
                await L3_AdvanceChain();
                await L4_DeathRestart();
                await L5_Stats();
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

        private async Task L3_AdvanceChain()
        {
            Logger2.Info("LevelFlowTest: -- section L3 清波推进 --");
            var lm = LevelManager.Instance;
            var root = GetTree().CurrentScene;
            var spawner = FindRecursive<WaveSpawner>(root);
            Check("L3 找到 WaveSpawner", spawner != null);
            if (spawner == null) return;

            int clearedIndex = -1;
            lm.LevelCleared += i => clearedIndex = i;

            // 清空全部波次:循环杀敌直到 AllWavesCleared
            int safety = 0;
            while (!spawner.IsFinished && safety++ < 600)
            {
                foreach (var e in EntityService.Instance.AllInRange(
                    FactionType.Enemy, Vector2.Zero, float.MaxValue))
                {
                    if (!DamageService.Instance.IsDead(e))
                        DamageService.Instance.ApplyDamage(e, new DamageInfo(99999f, "Physical"));
                }
                await PhysicsFrames(10);
            }
            Check("L3 全波次清空", spawner.IsFinished);
            await PhysicsFrames(6);
            Check("L3 清波事件", clearedIndex == 0);
            Check("L3 出口解锁", lm.State == LevelManager.LevelFlowState.LevelCleared
                && FindRecursive<ExitDoor>(GetTree().CurrentScene)?.IsUnlocked == true);

            // 玩家走进出口 → 推进到 Lvl2
            var players = EntityService.Instance.AllInRange(FactionType.Player, Vector2.Zero, float.MaxValue);
            Check("L3 玩家存在", players.Count > 0);
            if (players.Count == 0) return;
            var door = FindRecursive<ExitDoor>(GetTree().CurrentScene);
            if (door == null) return;
            players[0].GlobalPosition = door.GlobalPosition;
            await PhysicsFrames(12);

            Check("L3 推进到 Lvl2", lm.CurrentLevelIndex == 1
                && lm.State == LevelManager.LevelFlowState.Running
                && SceneManager.Instance.GetCurrentScenePath() == "res://Scenes/Lvl2.tscn");
        }

        private async Task L4_DeathRestart()
        {
            Logger2.Info("LevelFlowTest: -- section L4 死亡重开 --");
            var lm = LevelManager.Instance;
            Check("L4 前置在 Lvl2", SceneManager.Instance.GetCurrentScenePath() == "res://Scenes/Lvl2.tscn");

            bool defeated = false;
            lm.PlayerDefeated += () => defeated = true;

            // 等待 Lvl2 玩家实体注册:场景切换后实体 _Ready 晚于帧等待完成,headless 下有竞态
            var players = EntityService.Instance.AllInRange(FactionType.Player, Vector2.Zero, float.MaxValue);
            for (int i = 0; i < 300 && players.Count == 0; i++)
            {
                await PhysicsFrames(2);
                players = EntityService.Instance.AllInRange(FactionType.Player, Vector2.Zero, float.MaxValue);
            }
            Check("L4 玩家存在", players.Count > 0);
            if (players.Count == 0) return;

            // 第一时间击杀玩家:避免 Lvl2 残敌在等待期先行击杀造成时序扰动
            // (若等待期已被击杀则不再补刀,断言仍然成立)
            if (!defeated && !DamageService.Instance.IsDead(players[0]))
                DamageService.Instance.ApplyDamage(players[0], new DamageInfo(99999f, "Physical"));
            await PhysicsFrames(6);

            Check("L4 死亡事件", defeated);
            Check("L4 失败态", lm.State == LevelManager.LevelFlowState.Defeat);
            Check("L4 结算显示", lm.SettlementActive);

            await lm.RestartLevel();
            await PhysicsFrames(4);
            Check("L4 重试回到 Lvl2", lm.State == LevelManager.LevelFlowState.Running
                && SceneManager.Instance.GetCurrentScenePath() == "res://Scenes/Lvl2.tscn");
            Check("L4 结算关闭", !lm.SettlementActive);
        }

        private Task L5_Stats()
        {
            Logger2.Info("LevelFlowTest: -- section L5 结算统计 --");
            var lm = LevelManager.Instance;
            Check("L5 击杀数累计", lm.KillCount > 0);
            Check("L5 用时累计", lm.RunElapsed > 0);
            Check("L5 关卡下标", lm.CurrentLevelIndex == 1);
            return Task.CompletedTask;
        }

        private static T FindRecursive<T>(Node root) where T : Node
        {
            if (root is T match) return match;
            foreach (Node child in root.GetChildren())
            {
                var found = FindRecursive<T>(child);
                if (found != null) return found;
            }
            return null;
        }
    }
}
