using Godot;

namespace Skills
{
    /// <summary>
    /// SkillCastRequest:一次施放的输入(不可变)。
    /// TargetNode 指定单目标;Direction/TargetPosition 分别服务方向型与点型技能。
    /// </summary>
    public readonly struct SkillCastRequest
    {
        public readonly string SkillId;
        public readonly Vector2 Direction;
        public readonly Vector2 TargetPosition;
        public readonly Node2D TargetNode;

        public SkillCastRequest(string skillId, Vector2 direction = default,
            Vector2 targetPosition = default, Node2D targetNode = null)
        {
            SkillId = skillId;
            Direction = direction;
            TargetPosition = targetPosition;
            TargetNode = targetNode;
        }
    }
}
