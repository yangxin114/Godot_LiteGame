using Godot;
using System;
using System.Linq;

public partial class Crossing
{
    // One shuffle per run. A paid refresh reveals the second half of the same deck.
    int[] StockPage(){
        var rng=new Random(a.seed^0x4263);
        // Each page offers two consumables and two lasting upgrades or gear.
        var supplies=new[]{0,1,2,5}.OrderBy(_=>rng.Next()).Skip(2*a.shopPage).Take(2);
        var upgrades=new[]{3,4,6,7}.OrderBy(_=>rng.Next()).Skip(2*a.shopPage).Take(2);
        return supplies.Concat(upgrades).OrderBy(_=>rng.Next()).ToArray();
    }
    bool Sold(int id)=>((a.shopSold[0]|a.shopSold[1])&(1<<id))!=0;
    bool Useful(int id)=>id switch{
        0=>a.hp<a.max,1=>a.mp<100,2=>a.burst<=0&&a.charge<100,5=>a.rolls<2,_=>true
    };
    string Ware(int id)=>id switch{
        0=>Word("药汤 · 恢复 35 生命","Tonic · heal 35 HP"),
        1=>Word("灵茶 · 恢复 60 灵力","Tea · restore 60 MP"),
        2=>Word("源晶 · 补充 40 源质","Shard · 40 essence"),
        3=>Word("行囊 · 随机基础装备落地","Satchel · basic gear drop"),
        4=>Word("风符 · 本局出手速度 +6%","Wind · +6% attack speed"),
        5=>Word("燕羽 · 补满闪避次数","Feather · refill dodges"),
        6=>Word("玄甲符 · 本局铁衣 +8","Plate · +8 armor"),
        _=>Word("灵墨 · 本局术法威力 +9%","Ink · +9% spell power")
    };
    void BuyWare(int id){
        if(a.pending!=Site("shop").ToString()||a.done[Site("shop")]||Demo||!StockPage().Contains(id)||Sold(id)||!Useful(id)||a.coin<Rules.ShopPrices[id])return;
        a.coin-=Rules.ShopPrices[id];a.shopSold[a.shopPage]|=1<<id;a.purchases++;
        switch(id){
            case 0:Heal(35);break;
            case 1:a.mp=Math.Min(100,a.mp+60);break;
            case 2:Charge(40);break;
            case 3:
                var pool=config.Items.Where(x=>!x.NeedsForge&&string.IsNullOrEmpty(x.Requires)).ToArray();
                int seed=a.seed^83473;
                ScatterGear(a.loc[Site("shop")],seed,config.RollGear(seed,pool[(int)((uint)seed%pool.Length)],false));break;
            case 5:a.rolls=2;a.roll=DodgeTime;break;
        }
        a.done[Site("shop")]=a.purchases>=2;
        if(a.done[Site("shop")])a.pending="";
        Sound(6);buttons.Clear();Save();Say(Ware(id));
    }
    float ShopBonus(string key){
        int bought=a.shopSold[0]|a.shopSold[1];
        return key switch{
            "speed" when (bought&16)!=0=>.06f,"armor" when (bought&64)!=0=>8,
            "skill_power" when (bought&128)!=0=>.09f,_=>0
        };
    }
    void RotateShop(){
        if(a.pending!=Site("shop").ToString()||a.done[Site("shop")]||a.shopPage!=0||a.coin<Rules.ShopRefresh)return;
        a.coin-=Rules.ShopRefresh;a.shopPage=1;buttons.Clear();cursor=0;Save();Sound(6);
    }
    void TradeView(bool mirror){
        Rect(0,0,640,360,new Color("071117b8"));Box(52,24,536,312,Gold);
        T(mirror?Word("照骨镜  ·  刻印","Mirror  ·  Bind"):Word("行脚商摊","Wayside market"),81,60,18,Gold);
        string tip=mirror?Word("首刻得一阶 · 再访接试炼，完成后回营解锁，携带强度不变","Bind rank I or take a trial. New ranks unlock on return."):
            Word($"旧币 {a.coin}   ·   还能买 {2-a.purchases} 件   ·   换货后旧货不保留",$"{a.coin} coins  ·  {2-a.purchases} buys left  ·  Refresh replaces unsold stock");
        T(tip,81,85,Fit(tip,12,481),Paper);
        if(mirror){
            T(GazeName(a.gaze)+(a.gaze<0?"":" "+a.gazeRank),493,59,12,Jade,true);
            for(int i=0;i<3;i++){
                int id=i,y=98+i*60,rank=profile.gazes[i],next=Math.Min(rank+1,Rules.GazeCap);
                PanelStrip(78,y,484,55,id==a.gaze?Jade:Gold);
                T(GazeName(id)+$"   {rank} → {next} / {Rules.GazeCap}",93,y+21,Column(14,315),Gold);
                string detail=GazeText(id,id==a.gaze?a.gazeRank:Math.Max(1,rank))+(rank>0&&rank<next?" · "+VowTask(id):"");T(detail,93,y+42,Fit(detail,11,330),Paper);
                bool full=rank==next&&a.gaze==id;
                Btn(ButtonKind.Secondary,full?Word("已满阶","Max"):rank==next?Word("切换","Switch"):rank>0?Word("接试炼","Trial"):Word("刻印","Bind"),433,y+14,117,()=>{if(!full)BindGaze(id);},!full);
            }
            T(Word("赤瞳追闸 · 听潮避骨鸣回灵 · 石心走入截江回盾","Red tracks · Echo restores MP · Crosscut restores ward"),81,304,Column(11,470),Grey);
        }else{
            int j=0;
            foreach(int id in StockPage()){
                int y=98+j++*45;
                bool sold=Sold(id),use=Useful(id);int price=Rules.ShopPrices[id];
                PanelStrip(78,y,484,40,sold?Grey:Jade);
                Icon(new[]{13,14,15,12,19,16,24,17}[id],new(101,y+20),25);
                string title=Ware(id);T(title,123,y+24,Fit(title,14,290),sold?Grey:Paper);
                string label=sold?Word("售罄","Sold"):!use?Word("无需补充","Full"):a.coin<price?Word("还差 ","Need ")+(price-a.coin):Word("买入 ","Buy ")+price;
                Btn(ButtonKind.Secondary,label,433,y+6,117,()=>BuyWare(id),!sold&&use&&a.coin>=price);
            }
            Btn(ButtonKind.Quiet,a.shopPage==0?Word("换货 · 旧币 ","Refresh · ")+Rules.ShopRefresh:Word("已换货","Refreshed"),80,284,163,RotateShop,a.shopPage==0&&a.coin>=Rules.ShopRefresh);
        }
        Btn(ButtonKind.Return,Word("离开","Leave"),430,284,130,()=>{a.pending="";buttons.Clear();});
    }
}
