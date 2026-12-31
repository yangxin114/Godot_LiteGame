using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;
using V = Godot.Vector2;
using C = Godot.Color;

public partial class Crossing
{
    void Rect(float x, float y, float w, float h, C c) => DrawRect(new(x, y, w, h), c);
    void Box(float x, float y, float w, float h, C edge)
    {
        if (h >= 65)
        {
            Rect(x+2,y+4,w,h,new("09101392"));
            // Keep the thread and folded corners clear of text on every panel size.
            Span<float> sx = stackalloc float[]{0,65,545,618};
            Span<float> sy = stackalloc float[]{0,48,232,280};
            Span<float> dx = stackalloc float[]{x-8,x+12,x+w-12,x+w+8};
            Span<float> dy = stackalloc float[]{y-9,y+6,y+h-6,y+h+9};
            for(int row=0;row<3;row++) for(int col=0;col<3;col++)
                DrawTextureRectRegion(book,new(dx[col],dy[row],dx[col+1]-dx[col],dy[row+1]-dy[row]),
                    new(sx[col],sy[row],sx[col+1]-sx[col],sy[row+1]-sy[row]));
        }
        else
        {
            Wash(x-4,y-2,w+8,h+4);
            DrawLine(new(x+9,y+h-2),new(x+w-9,y+h-2),new C(edge,.32f));
        }
    }
    void Wash(float x,float y,float w,float h)
    {
        DrawTextureRect(brush,new(x,y,w,h),false);
    }
    void Print(string text,float x,float y,int size,C color)
    {
        DrawString(font,new V(Mathf.Round(x-font.GetStringSize(text,HorizontalAlignment.Left,-1,size).X/2),y),text,HorizontalAlignment.Left,-1,size,color);
    }
    void Orbit(V at,float r,C c,float progress=1)
    {
        for(int i=0;i<3;i++) {
            float start = i*Mathf.Tau/3-.5f;
            DrawArc(at,r,start,start+1.92f,24,c,1);
        }
        if(progress>.001f) DrawArc(at,r+2,-Mathf.Pi/2,Mathf.Tau*progress-Mathf.Pi/2,64,new C(c,.75f),1);
        Rect(at.X-1,at.Y-r-2,3,3,new("d05138"));
    }
    void T(string s, float x, float y, int size, C col, bool mid = false)
    {
        V at = new(Mathf.Round(x - (mid ? font.GetStringSize(s, HorizontalAlignment.Left, -1, size).X / 2 : 0)), Mathf.Round(y));
        DrawString(font, at + V.Down, s, HorizontalAlignment.Left, -1, size, Colors.Black);
        DrawString(font, at, s, HorizontalAlignment.Left, -1, size, col);
    }
    void Sprite(int k, V p, float z, C? tint = null)
    {
        if(k<8) { Frame(actorSheets[k],16,p,z,false,tint??Colors.White); return; }
        k-=8;
        DrawTextureRectRegion(atlas, new((p - V.One * z / 2).Round(), V.One * z), new(k % 4 * 64, k / 4 * 64, 64, 64), tint ?? Colors.White);
    }
    int Fit(string text,int size,float width)
    {
        while(size>8 && font.GetStringSize(text,HorizontalAlignment.Left,-1,size).X>width) size--;
        return size;
    }
    Texture2D tab,focusTab;
    void TabSkin(Rect2 rect,bool active)
    {
        var sheet=active?focusTab:tab;
        float l=Math.Min(22,rect.Size.X*.17f);
        float r=Math.Min(17,rect.Size.X*.15f);
        float u=active?111:53, v=active?427:459;
        float x=rect.Position.X,y=rect.Position.Y,w=rect.Size.X,h=rect.Size.Y;
        DrawTextureRectRegion(sheet,new(x,y,l,h),new(0,0,u,76));
        DrawTextureRectRegion(sheet,new(x+l,y,w-l-r,h),new(u,0,v-u,76));
        DrawTextureRectRegion(sheet,new(x+w-r,y,r,h),new(v,0,512-v,76));
    }
    // The caller assigns intent. Localized captions and input order stay independent of presentation.
    enum ButtonKind { Secondary, Primary, Return, Craft, Risk, ConfirmRisk, Step, Page, Option, Binding, Quiet, Locked }

    void Btn(ButtonKind kind,string s,float x,float y,float w,Action go,bool available=true,string keycap=null)
    {
        var bounds=new Rect2(x,y,w,27);
        bool focus=cursor==buttons.Count;
        buttons.Add((bounds,keycap==null?s:s+"   "+keycap,go));
        // Keep unavailable controls in navigation so existing denial messages and bindings still work.
        if(!available&&kind!=ButtonKind.Step)kind=ButtonKind.Locked;
        float cx=Mathf.Round(x+w/2),cy=y+13;
        C rust=new("f09176"),blood=new("a03c30");
        bool danger=kind is ButtonKind.Risk or ButtonKind.ConfirmRisk;
        bool small=kind is ButtonKind.Step or ButtonKind.Page;
        C edge=danger?rust:kind is ButtonKind.Craft or ButtonKind.Step or ButtonKind.Binding?Jade:Gold;
        if(kind==ButtonKind.Locked||!available)edge=new C("84918e");

        void Stroke(float l,float t,float width,float height,C color)=>
            DrawTextureRect(stroke,new Rect2(l,t,width,height),false,color);
        void Diamond(float px,float py,C color){
            Rect(px-1,py-2,3,5,color);Rect(px-2,py-1,5,3,color);
        }
        void Stamp(float l,C color){
            // Notched square seal, carved exclamation or hammer.
            Rect(l+1,cy-7,12,14,color);Rect(l,cy-6,14,12,color);
            if(danger){Rect(l+6,cy-5,2,6,Paper);Rect(l+6,cy+3,2,2,Paper);}
            else{
                Rect(l+3,cy-4,8,3,Ink);Rect(l+8,cy-5,3,5,Ink);
                Rect(l+6,cy-1,2,6,Ink);
            }
        }
        switch(kind)
        {
            case ButtonKind.Primary:
                TabSkin(bounds,true);
                Print(s,cx,y+18,Fit(s,12,w-27),Ink);
                break;
            case ButtonKind.Secondary:
                TabSkin(bounds,false);
                T(s,cx,y+18,Fit(s,11,w-24),focus?Gold:Paper,true);
                break;
            case ButtonKind.Page:
            case ButtonKind.Step:{
                bool page=kind==ButtonKind.Page;
                bool arrow=page&&s is "◀" or "▶";
                float span=arrow||!page?12:w/2-3;
                Rect(cx-span,cy-9,span*2,19,new C(Ink,.84f));
                Rect(cx-span+2,cy-11,span*2-4,23,new C(edge,focus?.32f:.11f));
                Rect(cx-span+3,cy-11,span*2-6,1,edge);
                Rect(cx-span+3,cy+11,span*2-6,1,new C(edge,.65f));
                if(arrow){
                    int dir=s=="▶"?1:-1;
                    for(int i=0;i<5;i++){
                        Rect(cx+dir*(i-2)-1,cy-4+i,3,1,edge);
                        Rect(cx+dir*(i-2)-1,cy+4-i,3,1,edge);
                    }
                }else if(page)T(s,cx,y+18,Fit(s,11,w-12),edge,true);
                else{
                    Rect(cx-5,cy-1,11,2,edge);
                    if(s=="+")Rect(cx-1,cy-5,2,11,edge);
                }
                break;
            }
            case ButtonKind.Return:
            case ButtonKind.Quiet:{
                bool back=kind==ButtonKind.Return;
                int size=Fit(s,11,w-(back?23:9));
                float width=font.GetStringSize(s,HorizontalAlignment.Left,-1,size).X;
                float start=Mathf.Round(cx-(width+(back?16:0))/2);
                Stroke(start-5,y+21,width+(back?25:10),2,new C(edge,focus?.9f:.38f));
                if(back){
                    Rect(start,cy,10,1,edge);Rect(start+9,cy-4,1,5,edge);
                    for(int i=0;i<4;i++){Rect(start+i,cy-i,2,1,edge);Rect(start+i,cy+i,2,1,edge);}
                }
                T(s,cx+(back?8:0),y+17,size,focus?Gold:Paper,true);
                break;
            }
            case ButtonKind.Craft:
            case ButtonKind.Risk:
            case ButtonKind.ConfirmRisk:{
                bool confirm=kind==ButtonKind.ConfirmRisk;
                var tint=danger?blood:new C("377a71");
                Stroke(x+1,y+2,w-2,23,new C(tint,confirm?.95f:focus?.66f:.38f));
                Stroke(x+5,y+23,w-10,2,new C(edge,focus?.9f:.6f));
                int size=Fit(s,11,w-34);
                float width=font.GetStringSize(s,HorizontalAlignment.Left,-1,size).X;
                Stamp(Mathf.Round(cx-width/2-16),danger?blood:Jade);
                T(s,cx+10,y+18,size,confirm||focus?Paper:edge,true);
                break;
            }
            case ButtonKind.Binding:
            case ButtonKind.Option:
            case ButtonKind.Locked:{
                bool option=kind==ButtonKind.Option;
                Rect(x+2,y+2,w-4,23,new C(edge,focus?.19f:.055f));
                Rect(x+2,y+24,w-4,1,new C(edge,focus?.95f:.32f));
                if(kind==ButtonKind.Binding&&keycap!=null){
                    float kw=Math.Clamp(font.GetStringSize(keycap,HorizontalAlignment.Left,-1,10).X+12,27,62);
                    float kx=x+w-9-kw;
                    Rect(kx,cy-8,kw,17,new C(Ink,.85f));
                    Rect(kx+1,cy+8,kw-2,1,edge);
                    T(s,x+10,y+18,Fit(s,11,w-kw-23),Paper);
                    T(keycap,kx+kw/2,y+17,Fit(keycap,10,kw-4),Jade,true);
                }else if(option){
                    T(s,x+11,y+18,Fit(s,11,w-36),Paper);
                    T("›",x+w-15,y+18,15,edge,true);
                }else{
                    Rect(x+2,y+5,2,17,edge);
                    T(s,cx,y+18,Fit(s,11,w-15),kind==ButtonKind.Locked?Grey:focus?Jade:Paper,true);
                }
                break;
            }
        }
        if(focus){
            float pad=small&&w<65?(w-31)/2:2;
            var marker=kind==ButtonKind.Primary?Jade:edge;
            if(kind==ButtonKind.Primary){
                Rect(x+pad-3,cy-3,7,7,Ink);Rect(x+w-pad-3,cy-3,7,7,Ink);
            }
            Diamond(x+pad,cy,marker);Diamond(x+w-pad,cy,marker);
        }
    }
    void Bar(float x, float y, float w, float f, C c)
    {
        Rect(x,y,w,5,Ink);
        float width = Math.Clamp(f,0,1)*w;
        if(width>0) DrawTextureRect(stroke,new(x,y-1,width,7),false,c);
    }
    void Floor()
    {
        DrawTextureRect(hills,new(-22,-23,684,407),false,new C(.67f,.71f,.75f));
    }
    // Apply the same limited palette to idle, directional, attack and corpse frames.
    static Texture2D InkSheet(Texture2D source)
    {
        using var img=source.GetImage();
        img.Convert(Image.Format.Rgba8);
        var data=img.GetData();
        C[] neutral={new("10161e"),new("212832"),new("39434a"),new("556269"),new("748083"),new("a29e8d"),new("c8bda4"),new("e4d6b9"),new("fff0cf")};
        C[] cinnabar={new("251821"),new("522525"),new("83352b"),new("b24631"),new("df6440"),new("ffae74")};
        for(int i=0;i<data.Length;i+=4)
        {
            if(data[i+3]==0) continue;
            int r=data[i],g=data[i+1],b=data[i+2];
            int tone=(r*3+g*6+b)/10;
            var c=g>r*1.22 && b>r*1.1 ? neutral[(tone+16)/32].Lerp(new C("44887c"),.32f) : r>g*1.55 && r>b*1.4 ? cinnabar[r/43] : neutral[(tone+16)/32];
            data[i]=(byte)c.R8; data[i+1]=(byte)c.G8; data[i+2]=(byte)c.B8;
        }
        img.SetData(img.GetWidth(),img.GetHeight(),false,Image.Format.Rgba8,data);
        return ImageTexture.CreateFromImage(img);
    }
    void Unlock(bool forge)
    {
        if (profile.active != null) { Say(L("远征结束后开放")); return; }
        int cost = forge ? 5 : 6;
        if (forge ? profile.forge : profile.library) return;
        if (profile.lamps < cost) { Say(forge ? L("灯芯不足 · 工坊解锁巡游机、弹簧足具") : L("灯芯不足 · 藏架解锁冰纹")); return; }
        profile.lamps -= cost; if (forge) profile.forge = true; else profile.library = true; Save(); Sound(6);
    }
    void World()
    {
        V offset=QuakeOffset();
        cam-=offset;
        if (a.boss) DrawTextureRectRegion(village,new(offset.X-3,offset.Y-3,646,366),new(village.GetSize()*new V(.27f,.065f),village.GetSize()*new V(.46f,.38f)),new C(.78f,.82f,.86f));
        if (!a.boss)
        {
            foreach (var (p, k, z) in scenery) if (!a.broken.Contains(p) && (p - cam - Center).Length() < 410) Sprite(k, p - cam, z, new C(.95f, .98f, .98f));
            DrawRect(new(-cam, SizeMap), Gold, false, 4);
            for (int i = 0; i < 10; i++)
            {
                V s = a.loc[i] - cam;
                if ((i < 3 && !a.done[i] || i == 3 && a.waves == 2) && !new Rect2(22, 63, 596, 222).HasPoint(s))
                {

                    V delta = s - Center;
                    V mark = Center + delta / Math.Max(1, Math.Max(Math.Abs(delta.X) / 287, Math.Abs(delta.Y) / 99));
                    if (mark.X < 40 || mark.X > 600) mark.Y = 92 + i * 52;
                    DrawLine(mark, mark + mark.DirectionTo(s) * 10, Gold, 2); DrawCircle(mark, 4, Gold); T(Sites[i], mark.X, mark.Y - 9, 11, Gold, true);
                }
                if (s.DistanceTo(Center) > 404) continue;
                if(i<4) {
                    DrawCircle(s,14,Ink);
                    Orbit(s,15,a.done[i]?Grey:Gold);
                    T(Sites[i][0].ToString(),s.X,s.Y+5,14,a.done[i]?Grey:Paper,true);
                } else Sprite(Icons[i], s, 49, a.done[i] ? Grey : Colors.White);
                if(i<3 && a.done[i]) {
                    Orbit(s,20,Jade,1-a.relayCd[i]/24);
                    if(a.relayCd[i]<=0) for(int j=0;j<5;j++) {
                        float t=(motion*.6f+j*.2f)%1;
                        DrawCircle(s+new V(Mathf.Sin(j*4+t)*18,-35*t),1.4f,new C(Jade,1-t));
                    }
                }
                T(a.done[i] ? i<3 ? RelayNames[i] : L("已完成") : Sites[i], s.X, s.Y + 33, 10, a.done[i] && i>=3 ? Grey : Paper, true);
                if (i == 0 && !a.barrier) Rect(s.X - 25, s.Y + 10, 50, 6, new("986141"));
            }
        }
        else
        {
            Rect(0,0,W,H,new("21172628"));
        }
        Remains();
        var nearestDrop=NearbyGear();
        foreach (var prize in a.drops)
        {
            V p = prize.p - cam;
            DrawLoot(prize,p);
        }
        foreach (var z in a.zones)
        {
            if (z.kind == 1) DrawCircle(z.p - cam, z.r, new("ff8d3466"));
            else if(z.kind==5){
                DrawCircle(z.p-cam,z.r,new C(Gold,.09f));Orbit(z.p-cam,z.r,Gold,1-z.t);
            }
            else if(z.kind==6)DrawCross(z);
            else if(z.kind is 4 or 7){
                V at=z.p-cam;
                DrawCircle(at,z.r,new C("bc2f2745"));
                DrawArc(at,z.r,0,Mathf.Tau,48,Red,2);
                DrawArc(at,Math.Max(1,z.r*z.t/(z.kind==7?Rules.BoneEchoDelay:.85f)),0,Mathf.Tau,48,Gold,2);
                T(z.kind==7?Word("骨鸣 · 撤离","Echo · move"):Word("裂地","Rupture"),at.X,at.Y-z.r-4,11,Paper,true);
            }
            else
            {
                var zone = new Rect2(z.p.X-cam.X-z.r,a.boss?0:z.p.Y-cam.Y-105,z.r*2,a.boss?360:210);
                DrawRect(zone, new("ea36265a")); DrawRect(zone, Red, false, 2);
                float inset=z.r*Math.Clamp(z.t/1.3f,0,1);
                foreach(int side in new[]{-1,1}){
                    float x=zone.GetCenter().X+side*inset;
                    DrawLine(new V(x,zone.Position.Y),new V(x,zone.End.Y),Gold,1);
                }
                T(L("落闸  ") + (Math.Ceiling(z.t*10)/10).ToString("0.0"), zone.GetCenter().X, a.boss?76:zone.GetCenter().Y, 12, Paper, true);
            }
        }
        foreach (var m in a.mobs)
        {
            if (m.hp <= 0) continue; V p = m.p - cam; float size = m.k == 7 ? 94 : m.k == 6 ? 53 : 32;
            if(m.id==a.hunter){Orbit(p,31,Gold);T(Word("守印者","Keeper"),p.X,p.Y-38,11,Gold,true);}
            else if(m.k==6){Orbit(p,29,Gold);T(Word("铁甲","Armored"),p.X,p.Y-38,10,Gold,true);}
            if(m.volley>0)DrawVolley(m,p);
            if (m.wind > 0) Warning(m, p);
            if (m.rush > 0) for (int j = 1; j <= 3; j++) Actor(m.k, p - m.dir * j * 10, size, m.dir, true, .3f, new C(1, .3f, .2f, .4f / j));
            DrawCircle(p + V.Down * size * .37f, size * .26f, new("080e12aa"));
            V look = m.rush > 0 || m.wind > 0 || m.follow > 0 ? m.dir : m.facing==V.Zero?V.Down:m.facing;
            float action = m.wind > 0 ? Math.Clamp(.55f + m.wind * .45f, .55f, 1) : Math.Max(0, m.follow * 3);
            Actor(m.k, p, size, look, m.moving && m.wind <= 0 && m.stagger<=0, action, m.flash > 0 ? new C(4, 4, 4) : m.wind > 0 ? new C(1.6f, .76f, .76f) : Colors.White);
            if(m.stagger>0) {
                DrawArc(p,size*.51f,-1.57f,-1.57f+Mathf.Tau*m.stagger/Rules.StaggerSeconds,40,Jade,2);
                T(L("破势"),p.X,Math.Max(65,p.Y-size*.6f-6),11,Jade,true);
            }
            if (opt.bars && m.k != 7) { float width = m.k == 6 ? 44 : 23; Bar(p.X - width / 2, p.Y - size * .59f, width, m.hp / m.max, Red); }
        }
        V player = a.p - cam;
        if (a.hp > 0) { DrawHero(player); if (opt.bars) Bar(player.X - 16, player.Y - 28, 32, a.hp / a.max, Jade); }
        Sparks();
        foreach (var s in a.shots)
        {
            V at = s.p - cam; C col = s.kind == 2 ? Red : s.kind == 1 ? Gold : Jade;
            DrawLine(at, at - s.v * .045f, col, 3); if (s.kind == 1) Frame(particles, 9, at, 26, false, Paper); else DrawCircle(at, 4, col);
        }
        foreach (var f in fx)
        {
            V at = f.p - cam;
            if (f.end != V.Zero) DrawLine(at, f.end - cam, f.color, 2);
            if (f.radius > 14) {
                float fade=Math.Clamp((float)(f.until-clock)/.23f,0,1);
                DrawCircle(at,f.radius*(1-.65f*fade*fade),new C(f.color,fade),false,1+fade);
            }
            if(f.text!="" && f.until>clock){
                bool number=int.TryParse(f.text,out _);
                if(number && !opt.numbers)continue;
                float life=Math.Clamp((float)(f.until-clock)/f.duration,0,1);
                int size=number && f.color==Gold?15:11;
                T(f.text,at.X,at.Y-38+life*21,size,new C(f.color,Math.Min(1,life*4)),true);
            }
        }
        FieldLight();Atmosphere();
        if(nearestDrop!=null && !OnSkills)LootLabel(nearestDrop);
        cam+=offset;
        if (after <= 0) DrawPanel();
    }
    void Modal()
    {
        if(screen=="play"&&a.pending is "7" or "8"){TradeView(a.pending=="8");return;}
        if(screen=="gear"){DrawGear();return;}
        Rect(0, 0, 640, 360, new("071117ae")); Box(102,56,436,screen is "win" or "dead"?274:248,Gold);
        void Head(string h, string detail)
        {
            DrawLine(new V(131, 91), new V(181, 91), Gold, 1);
            DrawLine(new V(459, 91), new V(509, 91), Gold, 1);
            if (screen == "play" && a.pending != "upgrade") T(L("左键或交互键确认    Esc 返回"), 320, 282, 10, Grey, true);
            T(h, 320, 96, 20, Gold, true); T(detail, 320, 123, Fit(detail,11,386), Paper, true);
        }
        void Choice(string label, Action action,ButtonKind kind=ButtonKind.Secondary)
        {
            int index = buttons.Count;
            Btn(kind,label, 133, (a?.pending=="5"?133+index*35:144+index*37), 374, action);
        }
        if (screen == "pause")
        {
            Head(L("暂停 · 过闸"), L("左键普攻 / 右键武器技 / 悬停图标查看技能和按键"));
            Choice(L("继续"), () => screen = "play",ButtonKind.Primary);
            Choice(Word("保存并返回营地","Save and return to camp"), () => { if(!Save())return; DetachActors(); screen = "camp"; });
            Choice(L("放弃远征"), () => screen = "confirm",ButtonKind.Risk);
            Btn(ButtonKind.Quiet,Word("行装与属性   ","Equipment   ")+KeyName(12),133,252,374,OpenGear);
            T(string.Join(" ", Enumerable.Range(0, config.Perks.Length).Where(Has).Select(i => Perks[i])), 320, 285, 10, Paper, true);
        }
        else if (screen == "confirm")
        {
            Head(L("确定结束远征？"), L("清空本局构筑，保留已获得的灯芯。"));
            Choice(L("继续冒险"), () => screen = "play",ButtonKind.Primary); Choice(L("确定放弃"), () => End(false,true),ButtonKind.ConfirmRisk);
        }
        else if (screen != "play") Results();
        else if (a.pending == "upgrade")
        {
            Head(L("源质共鸣    /    ") + a.level + L(" 级"), L("选择一项强化    ·    方向键选择 / 左键或交互键确认"));
            foreach (int id in a.cards)
            {
                float y = 136 + buttons.Count * 45;
                bool active = cursor == buttons.Count;
                var tint = active ? Jade : Gold;
                buttons.Add((new Rect2(124, y, 392, 41), Perks[id], () => Take(id)));
                Box(124, y, 392, 41, tint);
                if (active) DrawTextureRect(brush,new(124,y,392,41),false,new C(2,3,2.6f));
                var stat=id switch{2=>"max_hp",5=>"damage",9=>"crit",13=>"speed",14=>"mana_regen",_=>""};
                if(stat!="")Explain(new Rect2(124,y,392,41),stat);
                Icon(config.Perks[id].Icon,new(151,y+20),32);
                T(Perks[id], 179, y + 25, Fit(Perks[id],13,70), tint);
                string detail=ChoiceDetail(id);
                string combo=LinkPreview(id);
                T(detail,252,y+(combo==""?25:18),Fit(detail,11,224),Paper);
                if(combo!="")T(combo,252,y+33,Fit(combo,10,225),Gold);
                if (active) T(KeyName(8), 492, y + 25, 13, Jade);
            }
            DrawUpgradeGate();
            if(CanRedraw && GateOpen)Btn(ButtonKind.Secondary,Word("重抽一次","Redraw"),249,267,142,Redraw);
        }
        else
        {
            int i = int.Parse(a.pending);
            void Finish() { a.done[i] = true; a.pending = ""; Sound(6); Save(); }
            if (i == 3) { Head(L("总闸机房"), L("入场后无法返回。避开落闸，右键命中蓄力中的百骸可打断冲锋。")); Choice(L("进入总闸"), EnterBoss,ButtonKind.Primary);
                if(BestUnclaimed()!=null)Choice(Word("返回并追踪遗留装备","Return and track loot"),ReturnForLoot);
                EntranceNotice(); }
            if(i is 4 or 5){
                Head(Gear[a.stock],ItemEffect(a.stock));
                KitIcon(a.stock,new V(208,89),32);
                Choice(Word("打开补给","Open crate"),()=>{ScatterGear(a.loc[i],a.seed+i,SupplyRoll(i));Finish();});
                if(i==5){
                    Choice(Word("挑战守印者 · ","Fight keeper · ")+SealName(SealOffer)+" · "+SealEffect(SealOffer),AcceptHunt);
                    Choice(Word("守印者 · ","Keeper · ")+SealName(DefenseOffer)+" · "+SealEffect(DefenseOffer),()=>AcceptHunt(true));
                }
            }
            if (i == 6) { Head(L("荒村药棚"), L("柜底还藏着一个钱袋。")); Choice(a.hp>=a.max?L("生命已满"):L("草药 · 治疗 20"), () => { if(a.hp>=a.max){Cue(3,.57f,-6);return;} Heal(20); Finish(); }); Choice(L("带走旧币 15"), () => { a.coin += 15; Finish(); }); }
            if (i == 9) { Head(L("遗世兵炉"), L("选择一次武器强化")); Choice(L("快攻 · 提高攻击速度"), () => { a.rapid = true; Finish(); }); Choice(!Ranged ? L("延伸 · 扩大剑围") : Word("兵刃伤害 +","Weapon damage +")+Percent(PowerOf(5)), () => { if (!Ranged) a.wide = true; else a.perks[5]++; Finish(); }); }
            Choice(L("离开"), () => {a.pending = "";notice=0;},ButtonKind.Return);
            if(i==7 && clock<notice)T(message,320,261,11,Gold,true);
        }
    }
}
