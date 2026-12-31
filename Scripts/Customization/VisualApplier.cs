using Godot;
using Logs;

namespace Customization
{
    /// <summary>
    /// VisualApplier:把 SpriteFrames 路径或占位色应用到实体上的 AnimatedSprite2D。
    /// 调用时机:实体已进入场景树(节点与组件就绪)之后。
    /// </summary>
    public static class VisualApplier
    {
        private const string DefaultColor = "#CCCCCCFF";
        private const string FallbackAnimation = "idle";

        /// <summary>应用外观。spriteFramesPath 为空或加载失败时退回占位色。</summary>
        public static void Apply(Node2D entity, string spriteFramesPath, string colorHex)
        {
            var sprite = entity.GetNodeOrNull<AnimatedSprite2D>("AnimatedSprite2D");
            if (sprite == null)
            {
                Logger2.Warn($"VisualApplier: {entity.Name} missing AnimatedSprite2D child");
                return;
            }

            var frames = TryLoadFrames(spriteFramesPath);
            if (frames != null)
            {
                sprite.SpriteFrames = frames;
            }
            else
            {
                if (!string.IsNullOrEmpty(spriteFramesPath))
                    Logger2.Warn($"VisualApplier: failed to load SpriteFrames {spriteFramesPath}, falling back to placeholder color");
                sprite.SpriteFrames = CreateColorFrames(colorHex);
            }

            // 优先播放 idle;没有 idle 就播第一个动画
            // 动画名契约:idle/walk/hurt/dead/attack* 为状态机所需,缺 idle 时告警并回退首个动画
            var framesNow = sprite.SpriteFrames;
            string anim = framesNow.HasAnimation(FallbackAnimation) ? FallbackAnimation : FirstAnimation(framesNow);
            if (!framesNow.HasAnimation(FallbackAnimation))
                Logger2.Warn($"VisualApplier: {entity.Name} SpriteFrames lacks 'idle' animation; Player state machine expects idle/walk/hurt/dead/attack*, falling back to first animation");
            if (!string.IsNullOrEmpty(anim))
                sprite.Play(anim);
        }

        private static SpriteFrames TryLoadFrames(string path)
        {
            if (string.IsNullOrEmpty(path) || !ResourceLoader.Exists(path)) return null;
            return ResourceLoader.Load<SpriteFrames>(path);
        }

        private static string FirstAnimation(SpriteFrames frames)
        {
            var names = frames.GetAnimationNames();
            return names.Length > 0 ? names[0] : "";
        }

        /// <summary>生成单帧占位色 SpriteFrames(动画名 idle)</summary>
        public static SpriteFrames CreateColorFrames(string colorHex)
        {
            var color = ColorFromHex(colorHex);
            var image = Image.CreateEmpty(32, 32, false, Image.Format.Rgba8);
            image.Fill(color);
            var texture = ImageTexture.CreateFromImage(image);

            var frames = new SpriteFrames();
            frames.AddAnimation("idle");
            frames.SetAnimationLoopMode("idle", Godot.SpriteFrames.LoopMode.Linear);
            frames.AddFrame("idle", texture);
            frames.SetAnimationSpeed("idle", 5f);
            return frames;
        }

        private static Color ColorFromHex(string hex)
        {
            if (!string.IsNullOrEmpty(hex) && Color.HtmlIsValid(hex))
                return Color.FromHtml(hex);
            return Color.FromHtml(DefaultColor);
        }
    }
}
