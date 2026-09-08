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
        private bool _failed = false;
        private string _fixtureRoot = "";

        public override void _Ready()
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

            // 未注册属性被剔除
            var badStat = WorkshopLoader.GetPlayer("bad_stat");
            Check("未知属性被剔除", badStat != null && !badStat.Stats.ContainsKey("unknown_key"));

            // 缺 Name 的文件被跳过
            Check("坏文件被跳过(缺 Name)", WorkshopLoader.GetPlayer("bad_no_name") == null);

            Logger2.Info($"ConfigLoaderTest: Summary = {WorkshopLoader.LastSummary}");
            Logger2.Info(_failed ? "ConfigLoaderTest: FAIL" : "ConfigLoaderTest: PASS");

            CleanupFixture();
            GetTree().Quit();
        }

        /// <summary>写入 user:// fixture,模拟第三方目录与坏文件(结束后清理)</summary>
        private void SetupFixture()
        {
            _fixtureRoot = $"{WorkshopLoader.UserRoot}/players";
            var absolute = ProjectSettings.GlobalizePath(_fixtureRoot + "/");
            System.IO.Directory.CreateDirectory(absolute);
            WriteFixture("override_fire_wizard.json",
                "{\"Id\":\"fire_wizard\",\"Name\":\"覆盖火法\",\"Stats\":{\"max_health\":999}}");
            WriteFixture("bad_no_name.json",
                "{\"Id\":\"bad_no_name\"}");
            WriteFixture("bad_stat.json",
                "{\"Id\":\"bad_stat\",\"Name\":\"坏属性\",\"Stats\":{\"unknown_key\":5,\"max_health\":50}}");
            WriteFixture("bad_syntax.json",
                "{ not valid json ");
        }

        private void WriteFixture(string fileName, string content)
        {
            var full = $"{_fixtureRoot}/{fileName}";
            using var f = FileAccess.Open(full, FileAccess.ModeFlags.Write);
            if (f != null) f.StoreString(content);
        }

        /// <summary>清理自检写入的 fixture,避免污染后续 Demo(user:// 会跨运行保留)</summary>
        private void CleanupFixture()
        {
            try
            {
                var absolute = ProjectSettings.GlobalizePath(_fixtureRoot + "/");
                if (System.IO.Directory.Exists(absolute)) System.IO.Directory.Delete(absolute, true);
            }
            catch (Exception ex)
            {
                Logger2.Warn($"ConfigLoaderTest: cleanup failed - {ex.Message}");
            }
        }

        private void Check(string label, bool condition)
        {
            Logger2.Info($"ConfigLoaderTest: [{(condition ? "PASS" : "FAIL")}] {label}");
            if (!condition) _failed = true;
        }
    }
}
