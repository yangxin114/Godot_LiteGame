using Godot;
namespace Components;

public sealed class CrossingInputComponent : InputHandlerComponent
{
    // The chapter has editable key bindings and samples them on the gameplay tick.
    public override void Update(float delta) { }
    public override void PhysicsUpdate(float delta) { }
    public Vector2 Read(Key[] keys)
    {
        int Down(int i) => Input.IsKeyPressed(keys[i]) ? 1 : 0;
        var direction = new Vector2(Down(3)-Down(2),Down(1)-Down(0)).Normalized();
        if(direction!=MoveDirection) SetMoveDirection(direction);
        return MoveDirection;
    }
    public static bool TargetsSite(Vector2 mouse, Vector2 site)
        => new Rect2(244,264,152,24).HasPoint(mouse)
           || mouse.DistanceTo(site)<=24
           || new Rect2(site.X-36,site.Y+21,72,18).HasPoint(mouse);
}
