using Godot;
using Logs;

namespace Tools
{
    /// <summary>
    /// EnemySpriteFramesGenerator:把 Asserts/Enemy 动作条图切成 SpriteFrames .tres(占位美术)。
    /// 128×128 帧格;动画名契约 idle/walk/attack1/hurt/dead(dead/hurt 不循环)。
    /// 注意:Knight_1 的攻击条图为 "Attack 1.png"(空格),其余目录为 "Attack_1.png",按候选名解析。
    /// 运行:godot --headless res://Scenes/Tools/EnemySpriteFramesGenerator.tscn --quit-after 30
    /// </summary>
    public partial class EnemySpriteFramesGenerator : Node
    {
        private const int CellSize = 128;

        private static readonly (string anim, string[] files, float speed)[] Actions =
        {
            ("idle", new[] { "Idle.png" }, 4f),
            ("walk", new[] { "Walk.png" }, 6f),
            ("attack1", new[] { "Attack_1.png", "Attack 1.png" }, 8f),
            ("hurt", new[] { "Hurt.png" }, 6f),
            ("dead", new[] { "Dead.png" }, 4f)
        };

        private static readonly (string dir, string output)[] Targets =
        {
            ("Knight_1", "res://UI/EnemyKnightSpriteFrames.tres"),
            ("Karasu_tengu", "res://UI/EnemyKarasuSpriteFrames.tres"),
            ("Yamabushi_tengu", "res://UI/EnemyYamabushiSpriteFrames.tres")
        };

        public override void _Ready()
        {
            int generated = 0;
            foreach (var (dir, output) in Targets)
            {
                var frames = BuildFrames($"res://Asserts/Enemy/{dir}");
                if (frames == null) continue;
                var err = ResourceSaver.Save(frames, output);
                if (err != Error.Ok)
                {
                    Logger2.Error($"EnemySpriteFramesGenerator: save failed {output} - {err}");
                    continue;
                }
                generated++;
                Logger2.Info($"EnemySpriteFramesGenerator: saved {output}");
            }
            Logger2.Info($"EnemySpriteFramesGenerator: done, {generated}/{Targets.Length} generated");
            GetTree().Quit(generated == Targets.Length ? 0 : 1);
        }

        private static SpriteFrames BuildFrames(string dir)
        {
            var frames = new SpriteFrames();
            // 移除内置空 default 动画,保证 .tres 只含五动画契约,避免 FirstAnimation 兜底选到空动画
            if (frames.HasAnimation("default"))
                frames.RemoveAnimation("default");
            bool complete = true;
            foreach (var (anim, files, speed) in Actions)
            {
                string path = null;
                foreach (var file in files)
                {
                    var candidate = $"{dir}/{file}";
                    if (ResourceLoader.Exists(candidate)) { path = candidate; break; }
                }
                if (path == null)
                {
                    Logger2.Warn($"EnemySpriteFramesGenerator: missing {string.Join("/", files)} in {dir}, animation {anim} skipped");
                    complete = false;
                    continue;
                }
                var texture = ResourceLoader.Load<Texture2D>(path);
                int count = (int)(texture.GetWidth() / CellSize);
                if (count <= 0)
                {
                    Logger2.Warn($"EnemySpriteFramesGenerator: zero frames for {anim} ({path}, width={texture.GetWidth()}), animation skipped");
                    complete = false;
                    continue;
                }
                frames.AddAnimation(anim);
                frames.SetAnimationSpeed(anim, speed);
                frames.SetAnimationLoopMode(anim, anim != "dead" && anim != "hurt"
                    ? Godot.SpriteFrames.LoopMode.Linear : Godot.SpriteFrames.LoopMode.None);
                for (int i = 0; i < count; i++)
                    frames.AddFrame(anim, new AtlasTexture
                    {
                        Atlas = texture,
                        Region = new Rect2(i * CellSize, 0, CellSize, CellSize)
                    });
                Logger2.Info($"EnemySpriteFramesGenerator: {dir} {anim} = {count} frames ({path})");
            }
            // 契约完整性:五动画任一缺失(文件缺失或零帧)即视为失败,让退出码真实把关
            return complete ? frames : null;
        }
    }
}
