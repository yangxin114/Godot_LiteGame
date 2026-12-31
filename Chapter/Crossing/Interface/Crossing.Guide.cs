using System;
using System.Linq;
using Godot;

public partial class Crossing
{
    bool guideBook;
    int guidePage;
    string hintId="",hintScene="";
    float hintElapsed,hintGap;
    string MoveKeys()=>string.Join(" ",new[]{0,2,1,3}.Select(KeyName));
    void OpenGuide(){
        guidePage=screen=="camp"?0:1;
        guideBook=settings=true;buttons.Clear();cursor=0;
    }
    void CloseGuide(){
        guideBook=settings=false;cursor=0;buttons.Clear();
    }
    void ToggleTips(){
        opt.tips=!opt.tips;hintId="";hintElapsed=hintGap=0;
        ApplyOptions();
    }
    void ReplayTips(){
        opt.seen.Clear();opt.tips=true;
        hintId="";hintElapsed=hintGap=0;
        ApplyOptions();CloseGuide();
    }
    string HintText(string id)=>id switch{
        "camp"=>Word($"{MoveKeys()} 移动 · 靠近按 {KeyName(8)} 交谈 · 点「前往山门」开始远征",
            $"{MoveKeys()} move · {KeyName(8)} talk · select To gate to begin"),
        "practice"=>Word($"左键攻击木桩 · {SlotKey(2)} 主技 · {KeyName(8)} 更换自动副技",
            $"Attack a dummy · {SlotKey(2)} main skill · {KeyName(8)} cycle auto skill"),
        "attack"=>Word($"按住左键连续攻击 · 右键打断蓄力 · {SlotKey(2)} 施放主技",
            $"Hold LMB to attack · RMB interrupts a charge · {SlotKey(2)} casts your main skill"),
        "map"=>Word($"{KeyName(9)} 打开地图，点选电源追踪 · 三处任选两处，守过两波隙潮",
            $"{KeyName(9)} map · mark a power site · power any two and survive both waves"),
        "dodge"=>Word($"敌人蓄力时准备移动 · 命中前按 {SlotKey(4)} 闪避，触发返刃",
            $"Watch the windup · press {SlotKey(4)} just before impact to counter"),
        "loot"=>Word($"靠近掉落按 {KeyName(8)} 或左键拾取 · {KeyName(11)} 行囊 · {KeyName(12)} 兵器",
            $"Near loot press {KeyName(8)} or click · {KeyName(11)} bag · {KeyName(12)} weapons"),
        "level"=>Word($"{KeyName(12)} 打开行装 · 在术法与修行分别加点，两者互不消耗",
            $"{KeyName(12)} opens gear · Skills and Paths spend separate points"),
        "auto"=>Word($"副技随攻击自动施放 · 会为 {SlotKey(2)} 预留一次主技的灵力",
            $"Your auto skill fires on attack and reserves MP for {SlotKey(2)}"),
        "branch"=>Word($"{KeyName(12)} → 术法 · 金色菱形表示有免费分支可选",
            $"{KeyName(12)} → Skills · a gold diamond means a free choice is ready"),
        "burst"=>Word($"源质已满 · 按 {SlotKey(5)} 爆发，提升攻速、移速和施法效率",
            $"Essence full · {SlotKey(5)} boosts attacks, movement and spell recovery"),
        "gate"=>Word($"总闸已开 · 先拾取遗留装备，入闸后无法返回 · {KeyName(9)} 定位",
            $"Gate open · pick up loot before leaving · {KeyName(9)} to locate the gate"),
        "boss"=>Word($"百骸蓄力时用右键打断 · 留一次 {SlotKey(4)} 躲骨雨",
            $"RMB to interrupt the boss · save a {SlotKey(4)} dash for bone rain"),
        _=>""
    };
    string NextHint(){
        bool Fresh(string id)=>!opt.seen.Contains(id);
        if(screen=="camp")return Fresh("camp")?"camp":"";
        if(training)return Fresh("practice")?"practice":"";
        if(a.boss)return Fresh("boss")?"boss":"";
        if(a.waves>=2&&Fresh("gate"))return "gate";
        if(Fresh("attack")&&a.time<30)return "attack";
        if(Fresh("loot")&&a.drops.Any(d=>d.gear!=null&&d.p.DistanceTo(a.p)<160))return "loot";
        if(Fresh("map")&&a.cleared<2)return "map";
        if(Fresh("level")&&a.level>1&&(TrainingPoints>0||Points>0))return "level";
        if(Fresh("auto")&&Secondary!=null)return "auto";
        if(Fresh("branch")&&PendingArts)return "branch";
        if(Fresh("burst")&&a.charge>=100)return "burst";
        if(Fresh("dodge")&&a.dodges==0)return "dodge";
        return "";
    }
    bool HintVisible()=>opt.tips&&!settings&&!quitAsk&&!mapOpen&&after<=0&&passage<=0&&fade<=0&&clock>=notice&&
        (screen=="camp"&&!title&&talk<0||(training||screen=="play")&&a.pending==""&&!OnSkills&&(training||near<0));
    void UpdateHint(float dt){
        if(!HintVisible())return;
        string scene=screen=="play"&&a.boss?"boss":screen;
        if(scene!=hintScene){hintScene=scene;hintId="";hintGap=.65f;hintElapsed=0;}
        if(hintId switch{
            "loot"=>!a.drops.Any(d=>d.gear!=null&&d.p.DistanceTo(a.p)<160),
            "branch"=>!PendingArts,"burst"=>a.charge<100,"map"=>a.cleared>=2,
            "level"=>Points==0&&TrainingPoints==0,"dodge"=>a.dodges>0,_=>false
        }){
            hintId="";hintElapsed=0;hintGap=1;
        }
        if((hintGap-=dt)>0)return;
        if(hintId==""){hintId=NextHint();if(hintId==""){hintGap=.5f;return;}}
        if((hintElapsed+=dt)<6)return;
        opt.seen.Add(hintId);hintId="";hintElapsed=0;hintGap=3;
        StoreOptions();
    }
    void DrawHint(){
        if(hintId==""||!HintVisible())return;
        string text=HintText(hintId);
        int y=screen=="camp"?299:285;
        var size=Fit(text,12,375);
        float width=font.GetStringSize(text,HorizontalAlignment.Left,-1,size).X;
        Rect(296-width/2,y-13,width+48,25,new Color("071316c4"));
        Rect(296-width/2,y-13,2,25,Jade);
        T("◆",309-width/2,y+4,10,Gold,true);
        T(text,327,y+4,size,Paper,true);
    }
    void DrawGuide(){
        Box(23,14,594,332,Gold);
        T(Word("行 路 手 册","Field guide"),53,50,17,Gold);
        T(Word("按键随设定更新    Esc 返回","Uses current bindings    Esc back"),469,49,10,Grey,true);
        string[] tabs={Word("初入归墟","First steps"),Word("战斗","Combat"),Word("成长","Growth"),Word("行装","Equipment"),Word("注视与攻防","Gaze & stats")};
        for(int j=0;j<tabs.Length;j++){
            int i=j,x=50+j*109;
            if(i==guidePage||cursor==buttons.Count)Rect(x,62,105,26,new Color(Gold,i==guidePage?.18f:.07f));
            if(i==guidePage)Rect(x,87,105,2,Gold);
            T(tabs[i],x+52,80,Fit(tabs[i],12,100),i==guidePage?Gold:Paper,true);
            buttons.Add((new Rect2(x,62,105,27),tabs[i],()=>guidePage=i));
        }
        int row=0;
        void Entry(string title,string body){
            int y=100+row++*45;
            PanelStrip(50,y,539,41,row%2==1?Jade:Grey);
            T(title,62,y+16,Column(13,512),Gold);
            T(body,62,y+32,Fit(body,12,512),Paper);
        }
        switch(guidePage){
            case 0:
                Entry(Word("一   找到山门","1   Find the gate"),HintText("camp"));
                Entry(Word("二   先试招","2   Practice"),Word("试剑桩可免费试配。远征带回灯芯后，找守灯人选择传承。","Practice at the post. Spend earned wicks on one active camp Legacy."));
                Entry(Word("三   恢复供电","3   Restore power"),HintText("map"));
                Entry(Word("四   挑战百骸","4   Face the boss"),Word("两波结束后，先捡齐装备，再去总闸机房。进入后无法返回荒村。","After both waves, gather loot before entering the gate. You cannot return."));
                break;
            case 1:
                Entry(Word("兵刃与主技","Attacks"),HintText("attack"));
                Entry(Word("完美闪避","Perfect dodge"),HintText("dodge"));
                Entry(Word("自动副技","Automatic skill"),Word($"默认预留主技灵力，可改为积极或暂停。治疗要求生命不超过 {Percent(Rules.AutoHealAt)}。",$"Auto reserves MP by default. Switch to aggressive or pause. Heal at ≤ {Percent(Rules.AutoHealAt)} HP."));
                Entry(Word("源质爆发","Burst"),Word($"积攒源质，满时按 {SlotKey(5)} 爆发。悬停技能图标查看效果和冷却。",$"Build essence, then press {SlotKey(5)}. Hover skill icons for effects and cooldown."));
                break;
            case 2:
                Entry(Word("升级","Level up"),HintText("level"));
                Entry(Word("术法","Skills"),Word($"共享 {Rules.StudyCap} 点，三级免费试学。换副技返还升级点，保留冷却。霜环与星陨可切手动。",$"{Rules.StudyCap} shared SP. Free trials at Lv3. Swaps refund upgrades. Frost and Rain can be manual."));
                Entry(Word("分支","Branches"),Word($"术法达到 {Rules.BranchRank} 级和 {Rules.AwakenRank} 级各选一项。猎灯、诱闸或胜精英可解锁专精。",$"Choose at ranks {Rules.BranchRank} and {Rules.AwakenRank}. Hunt, trap or defeat an elite to specialize."));
                Entry(Word("修行","Paths"),Word("加点时先看右侧属性变化，再确认。铁衣防近战，护心防飞射，镇隙防裂地。","Preview before applying. Armor guards melee, ward blocks shots, rift resists ruptures."));
                break;
            case 4:
                Entry(Word("照骨镜 · 每局一次","Mirror · once per run"),Word("荒村刻印，立即生效并永久保留。只带一种。回营找观测者切换或封存。","Bind at the mirror. One gaze stays active. Switch or seal it at the camp Seer."));
                Entry(Word("霜环 → 雷击","Frost → Shock"),Word($"迟缓时挨雷击，伤害提高{Percent(Rules.DischargeBoost)}。同一敌人每{Rules.ReactDelay}秒可导电一次。",$"Shock a slowed target for +{Percent(Rules.DischargeBoost)} damage once per {Rules.ReactDelay}s."));
                Entry(Word("招式减伤","Defense"),Word("护甲抵御近战与冲锋。招式减伤作用于余下伤害，再扣灯盾，最后扣生命。悬停属性查看实际减伤。","Armor covers melee and rush. Guards reduce the remainder before ward and HP. Hover for totals."));
                Entry(Word("火焰 → 隙蚀","Fire → Rift"),Word($"火球留下{Rules.CinderTime}秒烬印。用星陨或武器技打断引爆，闪避冷却缩短{Rules.CinderRefund}秒，间隔{Rules.ReactDelay}秒。",$"Mark with fire for {Rules.CinderTime}s. Starfall or interrupt to detonate. Dodge −{Rules.CinderRefund}s every {Rules.ReactDelay}s."));
                break;
            default:
                Entry(Word("拾取","Pickup"),HintText("loot"));
                Entry(Word("穿戴","Equip"),Word("悬停查看详情。金色标题是选中装备，青色是已穿戴。点击穿戴或按回车替换。","Hover for details. Gold is selected, jade is worn. Click Equip or press Enter."));
                Entry(Word("灯炉","Forge"),Word("磨砺提高指定词缀，换纹可分类替换。拆解会消耗物品并返还旧币。","Polish raises one mod. Etch replaces it. Salvage destroys gear for coins."));
                Entry(Word("兵器","Weapons"),Word("消耗两把备用兵器。同阶升品，异阶取高。可选继承哪把的词缀。","Fuse two spares. Equal tiers rise, else keep the higher. Choose the trait."));
                break;
        }
        Btn(ButtonKind.Option,Word("引导提示 ","Hints ")+(opt.tips?L("开启"):L("关闭")),51,294,161,ToggleTips);
        Btn(ButtonKind.Quiet,Word("重新显示提示","Replay hints"),230,294,158,ReplayTips);
        Btn(ButtonKind.Return,Word("返回","Back"),449,294,138,CloseGuide);
    }
}