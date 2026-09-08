using System;
using System.Collections.Generic;
using Godot;
using Logs;
using Customization;
using Numerical;

namespace Test
{
    /// <summary>
    /// ConfigLoaderTest:WorkshopLoader 控制台自检。
    /// 运行方式:编辑器运行本场景(F6)或 `godot --headless res://Scenes/ConfigLoaderTest.tscn`。
    /// 全部断言通过打印 PASS 并退出;任一失败打印 FAIL。
    /// </summary>
    public partial class ConfigLoaderTest : Node2D
    {
        private readonly List<string> _writtenFiles = new();
        private readonly List<string> _createdDirs = new();
        private bool _failed = false;

        public override void _Ready()
        {
            try
            {
                SetupFixture();
                WorkshopLoader.LoadAll();

                Check("内置玩家 >= 2", WorkshopLoader.AllPlayers().Count >= 2);
                Check("内置敌人 >= 1", WorkshopLoader.AllEnemies().Count >= 1);
                Check("技能注册表含 FireBallSkill", SkillRegistry.Contains("FireBallSkill"));

                // 外部覆盖内置:user:// 下 fire_wizard 的 max_health 应为覆盖值 999
                var overwritten = WorkshopLoader.GetPlayer("fire_wizard");
                Check("外部覆盖内置玩家生效",
                    overwritten != null && overwritten.Stats.TryGetValue("max_health", out var hp) && Math.Abs(hp - 999f) < 0.001f);

                // 外部覆盖内置:user:// 下 karasu_tengu 的 max_health 应为覆盖值 777(与玩家覆盖对称)
                var enemyOverwritten = WorkshopLoader.GetEnemy("karasu_tengu");
                Check("外部覆盖内置敌人生效",
                    enemyOverwritten != null && enemyOverwritten.Stats.TryGetValue("max_health", out var ehp) && Math.Abs(ehp - 777f) < 0.001f);

                // 未注册属性被剔除
                var badStat = WorkshopLoader.GetPlayer("bad_stat");
                Check("未知属性被剔除", badStat != null && !badStat.Stats.ContainsKey("unknown_key"));

                // 缺 Name 的文件被跳过
                Check("坏文件被跳过(缺 Name)", WorkshopLoader.GetPlayer("bad_no_name") == null);

                Logger2.Info($"ConfigLoaderTest: Summary = {WorkshopLoader.LastSummary}");

                // 负向断言:player 目录 2 个坏文件均被计入 skipped;未知技能返回 null
                Check("坏文件跳过数=2", WorkshopLoader.LastSummary.Contains("skipped=2"));
                Check("未知技能返回 null", SkillRegistry.Get("NoSuchSkill") == null);

                Logger2.Info(_failed ? "ConfigLoaderTest: FAIL" : "ConfigLoaderTest: PASS");
            }
            finally
            {
                // 无论断言失败或抛异常都清理 fixture 并退出,避免污染后续 Demo(user:// 会跨运行保留)
                CleanupFixture();
                GetTree().Quit();
            }
        }

        /// <summary>写入 user:// fixture,模拟第三方目录与坏文件(结束后按登记文件清理)</summary>
        private void SetupFixture()
        {
            var playerRoot = $"{WorkshopLoader.UserRoot}/players";
            var enemyRoot = $"{WorkshopLoader.UserRoot}/enemies";
            var playerAbsolute = ProjectSettings.GlobalizePath(playerRoot + "/");
            var enemyAbsolute = ProjectSettings.GlobalizePath(enemyRoot + "/");
            _createdDirs.Add(playerAbsolute);
            _createdDirs.Add(enemyAbsolute);
            System.IO.Directory.CreateDirectory(playerAbsolute);
            System.IO.Directory.CreateDirectory(enemyAbsolute);

            WriteFixture($"{playerRoot}/override_fire_wizard.json",
                "{\"Id\":\"fire_wizard\",\"Name\":\"覆盖火法\",\"Stats\":{\"max_health\":999}}");
            WriteFixture($"{playerRoot}/bad_no_name.json",
                "{\"Id\":\"bad_no_name\"}");
            WriteFixture($"{playerRoot}/bad_stat.json",
                "{\"Id\":\"bad_stat\",\"Name\":\"坏属性\",\"Stats\":{\"unknown_key\":5,\"max_health\":50}}");
            WriteFixture($"{playerRoot}/bad_syntax.json",
                "{ not valid json ");
            // 敌人目录也写覆盖文件,校验敌方覆盖链路
            WriteFixture($"{enemyRoot}/override_karasu_tengu.json",
                "{\"Id\":\"karasu_tengu\",\"Name\":\"覆盖鸦天狗\",\"Stats\":{\"max_health\":777}}");
        }

        /// <summary>写入单个 fixture 文件并登记完整路径;写失败记日志并置 _failed</summary>
        private void WriteFixture(string filePath, string content)
        {
            _writtenFiles.Add(filePath);
            using var f = FileAccess.Open(filePath, FileAccess.ModeFlags.Write);
            if (f == null)
            {
                Logger2.Error($"ConfigLoaderTest: failed to write fixture {filePath}");
                _failed = true;
                return;
            }
            f.StoreString(content);
        }

        /// <summary>清理自检写入的 fixture:只删登记过的文件,目录非空则保留不动</summary>
        private void CleanupFixture()
        {
            foreach (var file in _writtenFiles)
            {
                try
                {
                    var absolute = ProjectSettings.GlobalizePath(file);
                    if (System.IO.File.Exists(absolute)) System.IO.File.Delete(absolute);
                }
                catch (Exception ex)
                {
                    Logger2.Warn($"ConfigLoaderTest: failed to delete fixture {file} - {ex.Message}");
                }
            }
            _writtenFiles.Clear();

            // 仅当目录变空才删除;非空说明含第三方/历史文件,保留以免误删
            foreach (var dir in _createdDirs)
            {
                if (!System.IO.Directory.Exists(dir)) continue;
                if (!IsDirEmpty(dir))
                {
                    Logger2.Debug($"ConfigLoaderTest: dir not empty, kept {dir}");
                    continue;
                }
                try
                {
                    System.IO.Directory.Delete(dir, false);
                }
                catch (Exception ex)
                {
                    Logger2.Warn($"ConfigLoaderTest: failed to delete dir {dir} - {ex.Message}");
                }
            }
        }

        private static bool IsDirEmpty(string path)
        {
            using var it = System.IO.Directory.EnumerateFileSystemEntries(path).GetEnumerator();
            return !it.MoveNext();
        }

        private void Check(string label, bool condition)
        {
            Logger2.Info($"ConfigLoaderTest: [{(condition ? "PASS" : "FAIL")}] {label}");
            if (!condition) _failed = true;
        }
    }
}
