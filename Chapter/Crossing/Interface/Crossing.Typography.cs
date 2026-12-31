using Godot;
using System;
using System.Linq;
using C=Godot.Color;
using V=Godot.Vector2;

public partial class Crossing
{
    // Every bounded line retains its column width all the way to the draw call.
    readonly record struct LineStyle(int Size,float Width){
        public static implicit operator LineStyle(int size)=>new(size,0);
        public static implicit operator int(LineStyle style)=>style.Size;
    }
    Font displayFace;
    bool textPreview;
    readonly System.Collections.Generic.HashSet<string> longLines=new();
    Font Face(int size)=>size>=13?displayFace:font;
    float TextWidth(string s,int size)=>Face(size).GetStringSize(s,HorizontalAlignment.Left,-1,size).X;
    LineStyle Fit(string text,int size,float width){
        width=Math.Max(1,width);
        int floor=Math.Min(10,size);
        while(size>floor&&TextWidth(text,size)>width)size--;
        return new(size,width);
    }
    void T(string s,float x,float y,LineStyle style,C col,bool mid=false){
        PaintLine(s,x,y,style,col,mid,true);
    }
    void Print(string text,float x,float y,LineStyle style,C color){
        PaintLine(text,x,y,style,color,true,false);
    }
    void PaintLine(string text,float x,float y,LineStyle style,C color,bool centered,bool shadow){
        if(string.IsNullOrWhiteSpace(text)||color.A<=0||y<0||y>379)return;
        int size=style.Size;
        float wide=TextWidth(text,size);
        if(wide<=0||x+wide<0||x-wide>640)return;
        float limit=style.Width>0?style.Width:630;
        if(!centered&&x>=0&&x<632)limit=Math.Min(limit,636-x);
        if(style.Width>0)while(size>10&&wide>limit){size--;wide=TextWidth(text,size);}
        float factor=Math.Min(1,limit/wide);
        if(textPreview&&factor<.94f&&longLines.Add(text))
            GD.Print($"TYPE FIT {factor:0.00} {opt.locale} {screen} {x},{y} {text}");
        if(factor<.85f){
            while(size>9&&factor<.85f){size--;wide=TextWidth(text,size);factor=Math.Min(1,limit/wide);}
        }
        if(factor<.8f){
            // Extremely long user bindings and imported labels must stay inside their columns.
            var stops=System.Globalization.StringInfo.ParseCombiningCharacters(text);
            int lo=0,hi=stops.Length;
            while(lo+1<hi){
                int q=(lo+hi)/2;
                if(TextWidth(text[..stops[q]]+"…",size)<=limit)lo=q;else hi=q;
            }
            text=text[..stops[lo]]+"…";wide=TextWidth(text,size);factor=Math.Min(1,limit/wide);
        }
        float left=x-(centered?wide*factor/2:0);
        if(centered&&x>=0&&x<=640)left=Math.Clamp(left,3,Math.Max(3,637-wide*factor));
        V at=new(Mathf.Round(left),Mathf.Round(y));
        var face=Face(size);
        if(factor<1){DrawSetTransform(at,0,new V(factor,1));at=V.Zero;}
        if(shadow)DrawString(face,at+V.Down,text,HorizontalAlignment.Left,-1,size,new C("030a0e"){A=color.A*.87f});
        DrawString(face,at,text,HorizontalAlignment.Left,-1,size,color);
        if(factor<1)DrawSetTransform(V.Zero);
    }
    static bool DamageNumber(string text){
        if(string.IsNullOrEmpty(text))return false;
        var span=text.AsSpan();
        if(span[^1]=='!')span=span[..^1];
        return int.TryParse(span,out _);
    }
    readonly System.Collections.Generic.List<Rect2> floatLabels=new();
    void WorldCaption(string label,float x,float y,C tint){
        if(x<0||x>640||y<18||y>354)return;
        float width=Math.Min(124,TextWidth(label,11)+10);
        x=Math.Clamp(x,4+width/2,636-width/2);
        Rect(x-width/2,y-12,width,16,new C(Ink,.86f));
        T(label,x,y,Column(11,width-6),tint,true);
    }
    void FloatingLabel(Fx f,V at){
        if(f.until<=clock||string.IsNullOrEmpty(f.text))return;
        bool damage=DamageNumber(f.text);
        if(damage&&!opt.numbers)return;
        if(at.X<0||at.X>640||at.Y<0||at.Y>360)return;
        bool crit=damage&&f.text.EndsWith('!');
        float life=Math.Clamp((float)(f.until-clock)/f.duration,0,1);
        int size=crit?16:12;
        float width=Math.Min(195,TextWidth(f.text,size)+6);
        float x=Math.Clamp(at.X,width/2+3,637-width/2);
        float y=Math.Clamp(at.Y-42+life*21,59+size,294);
        var rect=new Rect2(x-width/2,y-size,width,size+2);
        for(int j=0;j<4;j++){
            bool blocked=false;
            foreach(var other in floatLabels)if(rect.Intersects(other)){blocked=true;break;}
            if(!blocked)break;
            rect.Position+=new V(j==2?width:0,j==2?size+3:-size-3);
        }
        float alpha=Math.Min(1,life*4);
        if(rect.Position.Y<48||rect.End.Y>298||rect.End.X>639)rect.Position=new V(x-width/2,y-size);
        if(floatLabels.Count<48)floatLabels.Add(rect);
        if(!damage)Rect(rect.Position.X,rect.Position.Y,rect.Size.X,rect.Size.Y+2,new C(Ink,.75f*alpha));
        T(f.text,rect.GetCenter().X,rect.Position.Y+size,Fit(f.text,size,191),new C(f.color,alpha),true);
    }
    enum TextRole { Heading, Body, Label, Note, Value, Action, Warning }
    (int Size,C Tint) TypeStyle(TextRole role)=>role switch{
        TextRole.Heading=>(18,Gold), TextRole.Body=>(13,Paper), TextRole.Label=>(11,Jade),
        TextRole.Note=>(10,Grey), TextRole.Value=>(12,Gold), TextRole.Warning=>(12,new C("ff9580")),
        _=>(14,Paper)
    };
    static LineStyle Column(int size,float width)=>new(size,width);
    void Copy(string s,float x,float y,float width,TextRole role,bool mid=false){
        var style=TypeStyle(role);
        T(s,x,y,Fit(s,style.Size,width),style.Tint,mid);
    }
    // Wrap at word boundaries in English and keep punctuation on the preceding line.
    void Speech(string text,int x,int y,int width){
        for(int size=13;size>=11;size--){
            var rows=new System.Collections.Generic.List<string>();
            string line="";
            foreach(var part in System.Text.RegularExpressions.Regex.Matches(text,@"[A-Za-z0-9'’]+|.").Cast<System.Text.RegularExpressions.Match>()){
                string token=part.Value;
                if(line.Length>0&&TextWidth(line+token,size)>width-12&&!"，。！？、,.!?".Contains(token)){
                    rows.Add(line.TrimEnd());line="";
                }
                if(line!=""||token!=" ")line+=token;
            }
            rows.Add(line);
            if(rows.Count>3&&size>11)continue;
            for(int j=0;j<rows.Count;j++)T(rows[j],x,y+j*(size+4),Column(size,width),Paper);
            break;
        }
    }
    void TitlePage(){
        for(int x=0;x<410;x+=2)Rect(x,0,2,360,new C("060e15"){A=.94f*(1-Mathf.SmoothStep(28,398,x))});
        for(int y=268;y<360;y+=2)Rect(0,y,640,2,new C("050e16"){A=.74f*Mathf.SmoothStep(268,360,y)});
        for(int j=0;j<18;j++){
            float f=(float)clock*.17f+j*9.37f;
            float p=f-Mathf.Floor(f);
            Rect(321+Mathf.Sin(f*12+j)*38,144-93*p,j%3==0?2:1,2,new C(Gold,.65f*Mathf.Sin(p*Mathf.Pi)));
        }
        Rect(44,43,25,1,Gold);
        Copy(Word("归 墟   ·   荒 村 卷","REFUGE   /   THE CROSSING"),78,47,182,TextRole.Label);
        ScriptText("天",82,129,78,Paper);ScriptText("隙",158,136,78,Paper);
        Rect(208,92,20,40,new C("a53627"));
        ScriptText("归",218,109,15,Paper);ScriptText("墟",218,126,15,Paper);
        Copy(Word("天裂之后，万物皆被注视。","Beyond the rift, all are watched."),46,165,233,TextRole.Body);
        void Entry(string text,int y,Action go){
            bool focus=cursor==buttons.Count;
            if(focus){
                for(int j=0;j<180;j+=3)Rect(39+j,y,3,32,new C(Gold,.17f*(1-j/180f)));
                Rect(39,y+2,2,28,Gold);
                Rect(47,y+14,4,4,Gold);
            }
            T(text,58,y+22,focus?17:14,focus?Gold:Paper);
            buttons.Add((new Rect2(38,y,193,32),text,go));
        }
        if(profile.active!=null)Entry(Word("继续远征","Resume"),193,Depart);
        Entry(Word("踏入归墟","Enter refuge"),profile.active==null?202:231,()=>{title=false;fade=.65f;view=new(80,62);cursor=0;PhaseCue(1.12f,true);});
        Copy(profile.active!=null?Word("回营不会丢失远征进度","Camp keeps your expedition save"):Word("沿灯火找到山门，开启首次远征。","Follow the lanterns to the gate."),46,284,250,TextRole.Note);
        Copy(KeyName(8)+Word("  /  左键确认","  /  Click to confirm"),46,337,210,TextRole.Label);
    }
    void Utilities(){
        if(screen=="camp"&&!title)DrawCampStatus();
        int y=screen=="pause"?253:title?318:13;
        void Link(string text,int x,int width,Action go){
            bool focus=cursor==buttons.Count;
            Rect(x,y,width,26,new C(Ink,focus?.94f:.78f));
            if(focus)Rect(x+7,y+24,width-14,1,Gold);
            T(text,x+width/2,y+18,Fit(text,12,width-8),focus?Gold:Paper,true);
            buttons.Add((new Rect2(x,y,width,26),text,go));
        }
        int shift=screen=="pause"?119:0;
        Link(Word("手册","Guide"),451-shift,55,OpenGuide);
        Link(Word("设定","Settings"),509-shift,64,()=>settings=true);
        Link(Word("退出","Quit"),576-shift,50,()=>quitAsk=true);
    }
}
