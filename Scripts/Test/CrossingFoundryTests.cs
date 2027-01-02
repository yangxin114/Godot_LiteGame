using System;
using System.Linq;

public partial class Crossing
{
    void CheckFoundry(){
        chosenTide=0;Begin();ClearEnemies();a.level=8;a.coin=0;Page(1);
        var w=a.arm;
        ForgeArm("gale");
        if(w.Forge!=0||a.coin!=0)throw new Exception("unpaid forge");
        a.coin=300;float interval=AttackInterval();ForgeArm("gale");
        if(AttackInterval()>=interval||w.Temper!="gale")throw new Exception("gale speed");
        float formerPower=Stat("skill_power");Retune("ember");
        int coins=a.coin;Retune("ember");
        if(coins!=a.coin||Stat("skill_power")<=formerPower||w.Forge!=1||AttackInterval()!=interval)throw new Exception("retune");
        var fused=Fusion(w,NewArm(2,1,2));
        if(fused.Temper!="ember"||fused.Forge!=1)throw new Exception("temper fusion");
        foreach(var mod in config.Affixes){
            float value=mod.Min;int last=ModLevel(mod,value);
            for(int i=0;i<10&&value<mod.Max;i++){
                value=Polished(mod,value);
                if(ModLevel(mod,value)!=last+1)throw new Exception("polish grade "+mod.Id);
                last++;
            }
            if(last!=ModCap(mod)||value!=mod.Max)throw new Exception("grade cap "+mod.Id);
        }
        var mail=Fixed(0,"fine",("vital",10),("keen",.07f));mail.Seal=1;
        Equip(0,mail);a.hp=a.max*.5f;float before=a.max;
        OpenCraft(mail);Rework(true);
        if(a.max<=before||Math.Abs(a.hp/a.max-.5f)>.001f)throw new Exception("worn polish HP");
        modIndex=1;Rework(true);
        if(modIndex!=1||craftItem.Values[1]<=.07f)throw new Exception("polish selection");
        modIndex=0;coins=a.coin;ShowRecipes(true);Rework(false);
        if(coins!=a.coin||!catalogOpen)throw new Exception("unselected recipe");
        ShowRecipes(false);recipe=0;
        var choices=Recipes(craftItem);
        if(choices.Any(x=>x.Id=="keen"||x.Id=="vital"||x.Slots?.Length>0&&!x.Slots.Contains(0)))throw new Exception("recipe slots");
        Rework(false);
        if(craftItem.Seal!=1||craftItem.Affixes[1]!="keen"||craftItem.Affixes[0]!=choices[0].Id||Math.Abs(a.hp/a.max-.5f)>.001f)throw new Exception("etch preservation");
        var spare=Fixed(0,"rough");a.bag.Add(spare);OpenCraft(spare);
        coins=a.coin;a.coin=0;Rework(false);
        if(spare.Affixes.Length!=0||a.coin!=0)throw new Exception("unpaid etch");
        a.coin=coins;Rework(false);spare=craftItem;
        if(spare.Affixes.Length!=1)throw new Exception("blank socket");
        spare.Seal=1;Melt();Melt();if(!a.bag.Contains(spare))throw new Exception("seal lost");
        spare.Seal=0;coins=a.coin;Melt();
        if(!a.bag.Contains(spare)||a.coin!=coins)throw new Exception("melt prompt");
        Melt();if(a.bag.Contains(spare)||a.coin!=coins+MeltValue(spare))throw new Exception("salvage");
        a.proven=true;var c=Primary;BindArt(c,false,1);
        if(School(c)!=0)throw new Exception("early branch");
        a.ranks[c.Id]=4;float mp=SkillCost(c),cd=SkillCooldown(c);
        BindArt(c,false,2);
        if(SkillCost(c)>=mp||SkillCooldown(c)>=cd)throw new Exception("flow");
        coins=a.coin;BindArt(c,false,1);BindArt(c,true,1);
        if(a.coin!=coins-Rules.RespecCost)throw new Exception("path price");
        a.charge=0;a.mp=100;a.shots.Clear();Skill(false);
        if(a.charge<Rules.AwakenCharge||c.Form=="projectile"&&a.shots.Count!=c.Data.ProjectileCount+Rules.ShapeShots)throw new Exception("cast trigger");
        BindArt(c,true,2);a.rolls=0;a.roll=2;Awaken(c);
        if(a.roll!=2-Rules.AwakenRoll)throw new Exception("roll recovery");
        foreach(var spell in config.Skills.Values){
            a.ranks[spell.Id]=4;a.branches.Remove(spell.Id);
            if(!PendingArt(spell))throw new Exception("missing art hint");
            BindArt(spell,false,1);BindArt(spell,true,2);
            bool shaped=spell.Form switch {
                "projectile" when spell.Id=="FireFan"=>Shots(spell)==spell.Data.ProjectileCount&&SpreadScale(spell)==1.3f,
                "projectile"=>Shots(spell)>spell.Data.ProjectileCount,
                "arc"=>ArcCount(spell)>spell.Targets,
                "rain"=>Waves(spell)>spell.Waves,
                "area"=>SkillArea(spell)>spell.Radius,
                "heal"=>HealValue(spell)>spell.Data.Effects[0].BaseValue*Growth(spell),
                "frost" or "speed"=>ShapeTime(spell)>0,
                _=>false
            };
            if(!shaped||PendingArt(spell))throw new Exception("shape "+spell.Id);
        }
        Save();RestoreProfile();Begin(true);
        if(School(Primary)!=1||School(Primary,true)!=2||a.arm.Temper!="ember"||EquippedRoll(0).Seal!=1)throw new Exception("craft save");
        EnterTraining();OpenGear();
        if(a.bag.Select(r=>config.Items[r.Item].Slot).Distinct().Count()<3)throw new Exception("practice samples");
        OpenCraft(EquippedRoll(0));
        var old=profile.active.gearRolls[0];Rework(false);
        if(old.Affixes[0]==EquippedRoll(0).Affixes[0]||old!=profile.active.gearRolls[0])throw new Exception("practice etch leak");
        screen="train";LeaveTraining();ResetCraft();
        Begin();Page(1);a.coin=100;
        var one=NewArm(1,1,1);var two=NewArm(2,1,2);
        a.arsenal.Add(one);a.arsenal.Add(two);BeginFusion();SwapMaterials();
        if(material!=two||donorChoice!=one)throw new Exception("material swap");
        EquipArm();ChooseMaterial(a.arm);
        if(material!=two||donorChoice!=one)throw new Exception("worn protection");
        LeaveFusion();
        if(a.arsenal.Count!=2||a.coin!=100||material!=null)throw new Exception("fusion cancel");
        BeginFusion();a.coin=0;Combine();
        if(a.arsenal.Count!=2||a.coin!=0)throw new Exception("unpaid fusion");
        a.coin=100;Combine();Combine();
        if(a.coin!=100-Rules.FusionCost||a.arsenal.Count!=1||CurrentArm.Weapon!=two.Weapon||CurrentArm.Trait!=two.Trait)
            throw new Exception("fusion confirm once");
        Godot.GD.Print("GRADE SELECTION FUSION CANCEL SWAP PASS");
        Godot.GD.Print("FOUNDRY TEMPER ETCH MELT ARTS SAVE PRACTICE PASS");
    }
}