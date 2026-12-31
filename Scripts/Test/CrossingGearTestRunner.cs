using Godot;

// Standalone entry: godot --headless --path . res://Scripts/Test/CrossingGearTestRunner.tscn
public partial class CrossingGearTestRunner : Node
{
    public override void _Ready() => GetNode<Crossing>("Crossing").RunGearTests();
}
