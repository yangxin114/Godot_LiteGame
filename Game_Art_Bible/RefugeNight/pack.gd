extends SceneTree
func _initialize():
    var sheet=Image.load_from_file("res://.gpt-test/stand.png")
    var art=Image.load_from_file("res://.gpt-test/trim.png")
    print(sheet.get_size(),art.get_size())
    var cell=sheet.get_size()/Vector2i(4,2)
    for k in 2:
        var name=["scavenger","hunter"][k]
        var path="res://Asserts/Crossing/"+name+".png"
        var src=Image.load_from_file(path)
        if src.get_height()==320:
            src.save_png("res://.gpt-test/"+name+"_old.png")
        var dst=Image.create_empty(256,384,false,Image.FORMAT_RGBA8)
        dst.blit_rect(src,Rect2(0,0,256,320),Vector2i.ZERO)
        for j in 4:
            var idle=sheet.get_region(Rect2(Vector2i(j,k)*cell,cell))
            idle.resize(64,64,Image.INTERPOLATE_LANCZOS)
            dst.blit_rect(idle,Rect2(0,0,64,64),Vector2i(j*64,320))
        print(dst.save_png(path))
    var h=art.get_height()
    var cuts=[0,roundi(h*.604),roundi(h*.789),h]
    for i in 3:
        var part=art.get_region(Rect2(0,cuts[i],art.get_width(),cuts[i+1]-cuts[i]))
        print(part.get_used_rect())
        part=art.get_region([Rect2(1,83,1247,647),Rect2(11,788,1231,177),Rect2(8,1011,1236,186)][i])
        part.resize(618 if i==0 else 512,280 if i==0 else 76,Image.INTERPOLATE_LANCZOS)
        part.save_png("res://Chapter/"+["night_book","night_tab","night_focus"][i]+".png")
    quit()

