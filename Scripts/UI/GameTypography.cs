using Godot;

namespace UI;

internal static class GameTypography
{
    public static readonly Color Paper=new("f5e8c9"),Gold=new("e7c58f"),Jade=new("96dcc9"),Grey=new("b4c5be"),Ink=new("10191d"),Risk=new("ff9580");
    public static Font Face(bool heading=false)=>new SystemFont{
        FontNames=new[]{"Microsoft YaHei UI","Microsoft YaHei","Noto Sans CJK SC","SimHei"},
        FontWeight=heading?700:450
    };
    public static Font Brush()=>new SystemFont{FontNames=new[]{"KaiTi","STKaiti","SimSun","Noto Serif CJK SC"}};
    public static void Apply(Control node,Font face,int size,Color tint){
        node.AddThemeFontOverride("font",face);
        node.AddThemeFontSizeOverride("font_size",size);
        node.AddThemeColorOverride("font_color",tint);
        if(node is BaseButton){
            node.AddThemeColorOverride("font_focus_color",Gold);
            node.AddThemeColorOverride("font_hover_color",Jade);
            node.AddThemeColorOverride("font_pressed_color",Paper);
            node.AddThemeColorOverride("font_disabled_color",Grey);
        }
    }
    public static void Menu(Control root){
        var heading=Face(true);var body=Face();
        foreach(var node in root.FindChildren("*","Control",true,false)){
            if(node is not Control item||item is not (BaseButton or Label))continue;
            if(item is Label title&&title.Name=="TitleLabel"){
                title.LabelSettings=new LabelSettings{Font=Brush(),FontSize=126,FontColor=Paper,OutlineSize=5,OutlineColor=Ink};
                continue;
            }
            if(item.Name=="Title")Apply(item,heading,36,Gold);
            else if(item.Name=="VolumeValue")Apply(item,heading,24,Jade);
            else if(item.GetParent().Name=="MenuButtons")Apply(item,heading,30,item.Name=="ExitBtn"?Risk:Paper);
            else Apply(item,body,24,Paper);
        }
    }
}
