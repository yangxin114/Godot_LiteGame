@tool
extends Node2D

# Keep the painted cells authoritative. Both the editor and the game rebuild
# these small lookup textures on tile edits, never on camera movement.
const GRID := Vector2i(48,36)
const TILE := 32
var pending := false
var terrain: ImageTexture
var marks: ImageTexture
var ink: ShaderMaterial

func _ready() -> void:
    ink = ShaderMaterial.new()
    ink.shader = preload("res://Chapter/TerrainInk.gdshader")
    ink.set_shader_parameter("atlas",preload("res://Chapter/TerrainInk.png"))
    ink.set_shader_parameter("objects",preload("res://Asserts/Crossing/props.png"))
    material = ink
    for layer in get_parent().get_children():
        if layer is TileMapLayer:
            layer.changed.connect(_invalidate)
            layer.visibility_changed.connect(_invalidate)
    _refresh()

func _invalidate() -> void:
    if not pending:
        pending = true
        _refresh.call_deferred()

func _refresh() -> void:
    pending = false
    if not is_inside_tree(): return
    var field := Image.create(GRID.x, GRID.y, false, Image.FORMAT_RGBA8)
    var details := Image.create(GRID.x, GRID.y, false, Image.FORMAT_RGBA8)
    field.fill(Color(0,0,0,0))
    details.fill(Color(0,0,0,0))
    for layer in get_parent().get_children():
        if not layer is TileMapLayer or not layer.visible: continue
        for cell in layer.get_used_cells():
            if not Rect2i(Vector2i.ZERO,GRID).has_point(cell): continue
            var uv: Vector2i = layer.get_cell_atlas_coords(cell)
            var f := field.get_pixelv(cell)
            var d := details.get_pixelv(cell)
            match layer.name:
                &"Ground":
                    if layer.get_cell_source_id(cell)==1: f.a = 1
                &"Road":
                    f.r = 1
                    if uv==Vector2i(20,17): d.r = 1
                    if uv==Vector2i(23,9): d.g = 1
                &"Walls":
                    if uv.y==17: f.g = 1
                    else: f.b = 1
                    if uv==Vector2i(22,6): d.a = 0.5
                &"Props":
                    d.b = 1
                    if uv==Vector2i(0,1): d.r = 0.5
                &"Clutter": d.a = 1
            field.set_pixelv(cell,f)
            details.set_pixelv(cell,d)
    if terrain == null:
        terrain = ImageTexture.create_from_image(field)
        marks = ImageTexture.create_from_image(details)
        ink.set_shader_parameter("field",terrain)
        ink.set_shader_parameter("marks",marks)
    else:
        terrain.update(field)
        marks.update(details)
    queue_redraw()

func _draw() -> void:
    if terrain:
        draw_texture_rect(terrain,Rect2(Vector2.ZERO,GRID*TILE),false)
