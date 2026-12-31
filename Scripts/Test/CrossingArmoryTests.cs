using System;
using System.Linq;
using V=Godot.Vector2;

public partial class Crossing
{
    void CheckArmory(){
        Begin();ClearEnemies();a.level=8;a.coin=140;
        ArmDrop(a.p,77);a.drops.Single().age=1;
        if(!CollectGear()||a.arsenal.Count!=1||a.bag.Count!=0)throw new Exception("arm pickup");
        a.arsenal.Add(NewArm(3,1,3));
        armIndex=1;ForgeArm();BeginFusion();ChooseMaterial(a.arsenal[1]);Combine();
        if(a.coin!=105||a.arsenal.Count!=1||CurrentArm.Forge!=1||CurrentArm.Trait!=3)throw new Exception("fusion");
        EquipArm();ForgeArm();ForgeArm();int before=a.coin;ForgeArm();
        if(a.arm.Forge!=3||a.coin!=before||WeaponPower<1.36f)throw new Exception("forge cap");
        var original=a.arm;
        Study(Primary,-1);Study(Primary,-1);Study(Primary,-1);Study(Primary,-1);
        if(Rank(Primary)!=4||a.spent!=3||SkillCooldown(Primary)>=Primary.Data.Cooldown)throw new Exception("primary rank");
        Study(config.Skills["FrostNova"],16);Study(Secondary,16);
        a.e=2;Study(config.Skills["StarRain"],18);Study(config.Skills["FrostNova"],16);
        if(a.e!=2||a.spent!=6||Rank(Secondary)!=2)throw new Exception("skill switch");
        Save();RestoreProfile();Begin(true);
        if(a.arm.Forge!=3||a.arm.Weapon!=original.Weapon||Rank(Secondary)!=2||Points!=1)throw new Exception("armory save");
        a.arm.Forge=0;EnterTraining();ForgeArm();
        if(a.arm.Forge!=1||profile.active.arm.Forge!=0)throw new Exception("practice forge leak");
        LeaveTraining();Begin();ClearEnemies();a.boss=true;a.p=Center;a.aim=V.Right;
        for(int i=0;i<6;i++){
            a.weapon=i;EnsureArm();a.attack=a.special=0;a.shots.Clear();
            Attack(false);if(a.shots.Count!=(i==3?3:Ranged?1:0))throw new Exception("weapon pattern "+i);
            a.shots.Clear();Attack(true);
            if(a.shots.Count!=(i switch{2=>2,3=>5,5=>3,_=>1}))throw new Exception("special pattern "+i);
        }
        a.shots.Clear();a.level=8;
        for(int i=16;i<=18;i++){
            ClearEnemies();Spawn(2,a.p+V.Right*(i==18?130:38));var m=a.mobs[0];m.hp=1000;
            Study(config.Skills[config.Perks[i].Skill],i);a.e=0;Skill(true);
            for(int j=0;j<60;j++)Projectiles(.02f);
            if(m.Combat.Hits!=(i==18?3:1)||i==16&&m.slow<=0)throw new Exception("skill pattern "+i);
        }
        Godot.GD.Print("ARMORY DROP FUSION FORGE RANK SAVE PRACTICE SIX WEAPONS THREE SPELLS PASS");
    }
}
