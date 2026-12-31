using Godot;
using Logs;

namespace UI
{
    /// <summary>
    /// 浮动伤害/治疗数字:生成于事件瞬间的屏幕坐标,0.8 秒内上浮 40px 后自毁。
    /// 生成后不跟随实体(短生存期内位移误差可接受)。
    /// </summary>
    public partial class FloatingDamageLabel : Label
    {
        private const float Lifetime = 0.8f;
        private const float RisePixels = 40f;

        public void Launch(Font font)
        {
            if (font != null) AddThemeFontOverride("font", font);
            AddThemeFontSizeOverride("font_size", 18);
            AddThemeColorOverride("font_outline_color", new Color(0, 0, 0, 0.85f));
            AddThemeConstantOverride("outline_size", 2);
            float startY = Position.Y;
            var tween = CreateTween();
            tween.TweenProperty(this, "position:y", startY - RisePixels, Lifetime)
                .SetEase(Tween.EaseType.Out);
            tween.TweenCallback(Callable.From(QueueFree));
        }
    }
}
