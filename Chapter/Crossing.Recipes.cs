using Godot;
using System;
using System.Linq;
using Mod=Customization.CrossingCatalog.Affix;

public partial class Crossing
{
    bool catalogOpen;
    int filterMod,recipePage;
    const int RecipesPerPage=15;
    void ShowRecipes(bool open){
        catalogOpen=open;filterMod=recipePage=0;recipe=-1;confirmMelt=false;
        feedback="";cursor=6;buttons.Clear();
    }
    void RecipeView(Mod[] pool){
        var r=craftItem;
        string old=modIndex<r.Affixes.Length&&config.AffixById.TryGetValue(r.Affixes[modIndex],out var m)
            ?ModLine(m,r.Values[modIndex])+"  Lv."+ModLevel(m,r.Values[modIndex]):Word("空白","Blank");
        string head=Word("换纹  ·  ","Etch  ·  ")+GearTitle(r);
        T(head,48,85,Fit(head,13,255),Gold);
        string prev=Word("将移除   ","Remove   ")+old;
        T(prev,310,85,Fit(prev,11,280),Paper);
        string[] labels={Word("全部","All"),Word("攻伐","Attack"),Word("守御","Guard"),Word("术法","Skills"),Word("身法","Move"),Word("五行","Wu Xing")};
        for(int i=0;i<labels.Length;i++){
            int group=i,x=48+i*71;
            int count=pool.Count(mod=>group==0||ModCategory(mod)==group);
            string label=labels[i]+" "+count;
            if(group==filterMod||cursor==buttons.Count)Rect(x,92,69,22,new Color(Jade,.14f));
            if(group==filterMod)Rect(x+4,113,60,1,Jade);
            T(label,x+34,107,Fit(label,11,67),count==0?Grey:group==filterMod?Jade:Paper,true);
            if(count>0)buttons.Add((new Rect2(x,92,69,22),label,()=>{filterMod=group;recipePage=0;recipe=-1;feedback="";}));
        }
        var filtered=Enumerable.Range(0,pool.Length).Where(i=>filterMod==0||ModCategory(pool[i])==filterMod).OrderBy(i=>ModCategory(pool[i])).ToArray();
        int pages=(filtered.Length+RecipesPerPage-1)/RecipesPerPage;
        if(pages>1){
            void Jump(int step){recipePage=(recipePage+step+pages)%pages;recipe=-1;feedback="";}
            Btn(ButtonKind.Page,"◀",482,89,40,()=>Jump(-1));
            T($"{recipePage+1}/{pages}",537,107,10,Gold,true);
            Btn(ButtonKind.Page,"▶",552,89,40,()=>Jump(1));
        }
        for(int j=0;j<RecipesPerPage&&j+recipePage*RecipesPerPage<filtered.Length;j++){
            int id=filtered[j+recipePage*RecipesPerPage],x=48+j%3*183,y=120+j/3*28;
            var mod=pool[id];float v=EtchValue(mod);
            string line=ModLine(mod,v);bool picked=recipe==id;
            Explain(new Rect2(x,y,177,25),mod.Stat);
            Color tone=ModTint(mod);
            PanelStrip(x,y,177,25,picked?Gold:tone);
            if(picked||cursor==buttons.Count)Rect(x,y,177,25,new Color(Gold,picked?.2f:.1f));
            if(picked){Rect(x,y,3,25,Gold);Rect(x+3,y+24,174,1,Gold);}
            T(line,x+8,y+17,Fit(line,11,127),picked?Gold:Paper);
            Rect(x+140,y+5,33,15,new Color(tone,.1f));
            T("Lv."+ModLevel(mod,v),x+156,y+17,10,tone,true);
            buttons.Add((new Rect2(x,y,177,25),line,()=>{recipe=id;feedback="";}));
        }
        bool ready=recipe>=0&&recipe<pool.Length;
        string result=ready?old+"   →   "+ModLine(pool[recipe],EtchValue(pool[recipe]))+
            Word("   上限 ","   Cap ")+ModNumber(pool[recipe],pool[recipe].Max):
            Word("直接选择新词缀 · 仅列出适用且未持有的词缀","Pick a new mod · only compatible, non-duplicate mods shown");
        T(result,48,278,Fit(result,11,540),ready?Jade:Grey);
        Btn(ButtonKind.Return,Word("取消","Cancel"),46,296,95,()=>ShowRecipes(false));
        string note=feedback!=""?feedback:Word("保留其他词缀与刻印","Other mods and seal stay");
        T(note,152,313,Fit(note,10,247),Grey);
        Btn(ButtonKind.Craft,Word("确认换纹 ","Etch ")+Rules.EtchCost,407,295,183,()=>{if(ready)Rework(false);},ready&&a.coin>=Rules.EtchCost);
    }
}
