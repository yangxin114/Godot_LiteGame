using Godot;
using System;
using System.Linq;

public partial class Crossing
{
    void CheckRefugeGrowth(){
        profile=new Profile();chosenTide=0;Begin();ClearEnemies();
        bool oldShake=opt.shake;shake=2;opt.shake=true;
        if(QuakeOffset()==Vector2.Zero)throw new Exception("missing screen shake");
        opt.shake=false;if(QuakeOffset()!=Vector2.Zero)throw new Exception("shake opt out");
        opt.shake=oldShake;shake=0;
        a.coin=250;a.hp=30;a.mp=20;a.rolls=1;a.pending="7";
        var first=StockPage();int purchase=first[0];
        BuyWare(purchase);BuyWare(purchase);
        if(a.coin!=250-Rules.ShopPrices[purchase]||a.purchases!=1)throw new Exception("duplicate purchase");
        RestoreProfile();Begin(true);
        if(!first.SequenceEqual(StockPage())||!Sold(purchase))throw new Exception("shop reload");
        RotateShop();RotateShop();
        if(first.Intersect(StockPage()).Any()||a.coin!=250-Rules.ShopPrices[purchase]-Rules.ShopRefresh)throw new Exception("shop shuffle");
        BuyWare(StockPage()[0]);
        if(a.purchases!=2||!a.done[7]||a.pending!="")throw new Exception("shop limit");
        a.pending="8";float power=Stat("skill_power");BindGaze(1);BindGaze(1);
        if(profile.gazes[1]!=1||!a.mirror||Stat("skill_power")<=power||!profile.honors.Contains("mirror"))throw new Exception("mirror");
        RestoreProfile();Begin(true);ChooseGaze(1);
        var progress=System.Text.Json.JsonSerializer.Serialize(profile,json);
        float expectedMp=Stat("mana_regen");
        EnterTraining();a.bestChain=50;CheckMilestones();
        if(a.gaze!=1||Stat("mana_regen")!=expectedMp)throw new Exception("practice snapshot");
        LeaveTraining();
        if(progress!=System.Text.Json.JsonSerializer.Serialize(profile,json))throw new Exception("practice progression leaked");
        if(profile.selectedGaze!=1||a.gazeRank!=1||!a.done[8])throw new Exception("gaze lock");
        a.bestChain=35;End(false,true);RestoreProfile();
        if(!profile.honors.Contains("chain"))throw new Exception("achievement persistence");
        for(int i=0;i<Rules.GazeCap;i++){
            Begin();a.pending="8";BindGaze(1);
            int prior=profile.gazes[1];FinishVow(1);
            if(a.vowDone)throw new Exception("vow outside boss");
            EnterBoss();FinishVow(1);FinishVow(1);
            if(profile.gazes[1]!=prior)throw new Exception("vow changed live rank");
            End(false,true);
        }
        if(profile.gazes[1]!=Rules.GazeCap)throw new Exception("gaze cap");
        profile.desiredRank=1;Begin();
        if(a.gazeRank!=1||profile.gazes[1]!=Rules.GazeCap)throw new Exception("rank selection");
        End(false,true);ChooseGaze(1);Begin();
        if(a.mirror||a.gaze!=-1)throw new Exception("sealed gaze");
        a.pending="8";BindGaze(2);
        if(DodgeTime<=Rules.RollTime||Stat("barrier")<=0)throw new Exception("stone gaze");
        End(false,true);Begin();a.pending="8";BindGaze(0);
        if(GazeRate(0)<=0||GazeRate(2)!=0)throw new Exception("stacked gaze");
        ClearEnemies();Spawn(6,a.p+Vector2.Right*60);var m=a.mobs[0];
        float before=TargetFactor(m);Equip(2,Fixed(4,"fine",("stat_metal_edge",.12f)));
        if(Math.Abs(TargetFactor(m)-before-.12f)>.001f)throw new Exception("element edge");
        Equip(0,Fixed(0,"fine",("stat_metal_ward",.1f)));
        if(IncomingGuard(Danger.Bone)<.099f||IncomingGuard(Danger.Arrow)>.001f)throw new Exception("element resist");
        for(int i=0;i<500;i++){
            var roll=config.RollGear(i,config.Items[i%config.Items.Length],false);
            var mods=roll.Affixes.Select(id=>config.AffixById[id].Stat);
            if(mods.Count(IsElement)>1||mods.Any(k=>k is "metal_edge" or "wood_edge" or "elite" or "breach" or "execute"))
                throw new Exception("supply restrictions");
        }
        var one=NewArm(0,1,1);var two=NewArm(1,2,2);
        keepTrait=false;
        if(QualityRank(Fusion(one,two))!=2||QualityRank(Fusion(one,one))!=2)throw new Exception("fusion tiers");
        keepTrait=true;if(Fusion(one,two).Trait!=1)throw new Exception("inheritance");keepTrait=false;
        EnterBoss();var boss=a.mobs[0];boss.fan=Vector2.Down;
        VolleyTick(boss,.1f);a.shots.Clear();a.p+=Vector2.Left*90;
        Projectiles(Rules.BoneEchoDelay+.01f);
        if(boss.stagger<=0)throw new Exception("echo punish");
        End(false,true);
        GD.Print("GROWTH SHOP GAZE ELEMENTS ECHO HONORS PASS");
    }
}
