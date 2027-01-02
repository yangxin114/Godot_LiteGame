using System;
using System.Linq;
using V=Godot.Vector2;

public partial class Crossing
{
    void CheckSignatureDamage(){
        ClearEnemies();a.shots.Clear();a.zones.Clear();
        a.boss=true;a.p=Center;a.aim=V.Right;
        foreach(var offset in new[]{new V(30,0),new V(60,0),new V(108,22),new V(108,-22)}){
            Spawn(kindHusk,a.p+offset);
            a.mobs[^1].hp=a.mobs[^1].max=1000;
        }
        var first=a.mobs[0];var second=a.mobs[1];
        var split=new Shot{signature="bow.0",dmg=100,life=1,v=V.Right*150};
        split.struck.Add(first.id);split.struck.Add(second.id);
        AfterSignature(split,second,false,second.p);
        if(first.hp!=1000||second.hp!=1000||a.mobs.Skip(2).Any(m=>Math.Abs(m.Combat.Dealt-40*HitPower*TargetFactor(m))>.01f||m.Combat.Hits!=1))
            throw new Exception("split rays must hit two new targets once at 40%");
        var scatter=new Shot{signature="scatter.1",volleyId=172, dmg=10};
        foreach(var target in new[]{first,second,first,second})
            AfterSignature(scatter,target,false,first.p);
        if(first.Combat.Hits!=0)throw new Exception("duplicate pellet counted");
        foreach(var target in a.mobs.Skip(2))AfterSignature(scatter,target,false,first.p);
        if(first.Combat.Hits!=1||Math.Abs(first.Combat.Dealt-6*HitPower*TargetFactor(first))>.01f)
            throw new Exception("scatter must blast only once");
        FinishProjectile(scatter);
        var rifle=new Shot{signature="rifle.1",breaker=true,armEpoch=a.armEpoch};
        a.special=10;
        SignatureBonus(rifle,first,false,true);SignatureBonus(rifle,second,false,true);
        if(Math.Abs(a.special-(10-EquippedWeapon.SpecialCooldown*.2f))>.001f)throw new Exception("duplicate refund");
        rifle.signature="rifle.1";ResetArmStreak();a.special=10;
        SignatureBonus(rifle,first,false,true);
        if(a.special!=10)throw new Exception("refund after switch");
        var shot=new Shot{signature="rifle.0",armEpoch=a.armEpoch};
        for(int i=0;i<3;i++)
            if(SignatureBonus(shot,first,false,false)!=(i==2?.3f:0))throw new Exception("burst");
        a.special=0;
        Godot.GD.Print("SPLIT RAYS SCATTER UNIQUE TARGETS RIFLE STREAK REFUND SWAP PASS");
    }

    void CheckWeaponEvolutions()
    {
        Begin();
        ClearEnemies();
        a.wave=.01f;
        Populate(.02f);
        if(a.arsenal.Count!=2 || a.arsenal[0].Weapon==a.arsenal[1].Weapon)
            throw new Exception("first wave spare arms");
        var pair=a.opening.ToArray();
        Save();RestoreProfile();Begin(true);
        if(!a.opening.SequenceEqual(pair))throw new Exception("opening rerolled on load");
        var starter=a.arm;
        var gold=a.coin;
        if(!CanOpen(starter)||a.opening.Distinct().Count()!=2)throw new Exception("opening candidates");
        starter.Forge=3;Sharpen(starter,0);
        var firstTrait=starter.Trait;Sharpen(starter,1);
        if(ArmKeys(starter).Single()!=pair[0])throw new Exception("opening trait mismatch");
        Save();RestoreProfile();Begin(true);
        if(CanOpen(a.arm)||ArmKeys(a.arm).Single()!=pair[0]||a.opening.Length!=0)throw new Exception("opening reload");
        if(starter.Forge!=3||firstTrait==0||starter.Trait!=firstTrait||a.coin!=gold||a.arsenal.Count!=2)
            throw new Exception("opening once");
        foreach(var w in config.Weapons){
            var left=NewArm(w.Index,1,1);var right=NewArm((w.Index+1)%config.Weapons.Length,1,2);
            var fine=Fusion(left,right);swapSignature=true;
            var alt=Fusion(left,right);swapSignature=false;
            var rare=Fusion(fine,alt);
            if(SignatureText(fine)==""||SignatureText(alt)==""||fine.Signature==alt.Signature||
               ArmKeys(rare).Distinct().Count()!=2||rare.Signature!=fine.Signature)
                throw new Exception("signature fusion "+w.Id);
            var top=NewArm(w.Index,4,3);FillTraits(top,true);
            if(ArmKeys(top).Distinct().Count()!=3||ArmKeys(top).Any(k=>Trait(top,k)<=0))
                throw new Exception("legendary stats");
        }
        Godot.GD.Print("ARM TRAITS OPENING 16 SIGNATURES MULTI STAT PASS");
        a.boss=true;
        a.p=Center;
        a.aim=V.Right;
        foreach(var weapon in config.Weapons)
        for(int option=0;option<2;option++){
            ClearEnemies();a.shots.Clear();a.zones.Clear();
            a.weapon=weapon.Index;a.arm=NewArm(weapon.Index,2,1);
            a.arm.Signature=SignatureId(a.arm,option);
            Spawn(kindHusk,a.p+V.Right*22);Spawn(kindHusk,a.p+V.Right*44);
            Spawn(kindHusk,a.p+V.Right*61+V.Down*22);
            foreach(var enemy in a.mobs)enemy.hp=enemy.max=10000;
            a.attack=a.special=0;a.beat=2;Attack(false);
            for(int frame=0;frame<30;frame++)Projectiles(.01f);
            Attack(true);
            for(int frame=0;frame<30;frame++)Projectiles(.01f);
            if(a.mobs.All(m=>m.hp==10000))throw new Exception("weapon signature combat "+a.arm.Signature);
        }
        Godot.GD.Print("16 SIGNATURE ATTACK SMOKE PASS");
        CheckSignatureDamage();
        foreach(var weapon in config.Weapons)
        foreach(var branch in weapon.Evolutions)
        {
            ClearEnemies();
            a.shots.Clear();
            a.zones.Clear();
            a.weapon=weapon.Index;
            a.arm=NewArm(a.weapon,0,0);
            a.arm.Forge=9;
            a.arm.Evolution=branch;
            a.arm.Imprint="charge";
            a.attack=a.special=a.burst=a.charge=0;
            a.beat=2;
            a.rolls=0;
            a.roll=1;
            a.regen=1;
            Spawn(kindHusk,a.p+V.Right*(weapon.Pattern=="pike"?70:24));
            var target=a.mobs[0];
            target.hp=target.max=10000;
            bool special=weapon.Pattern is "rifle" or "hammer" or "bow" or "scatter";
            Attack(special);
            for(int f=0;f<16;f++)Projectiles(.01f);
            bool triggered=branch switch
            {
                "venom"=>target.venom?.Count>0,
                "frost"=>target.slow>0,
                "ember"=>a.zones.Any(z=>z.kind==1),
                "gale"=>Math.Abs(a.roll-.8f)<.001f,
                _=>target.Combat.Hits>=2
            };
            if(!triggered || (special && a.charge!=5))
                throw new Exception($"evolution {weapon.Id} {branch}, charge={a.charge}");
        }
        foreach (int rank in new[] { 2, 3, 6, 9 })
        {
            ClearEnemies();
            a.shots.Clear();
            a.zones.Clear();
            a.weapon=config.WeaponById["blade"].Index;
            a.arm=NewArm(a.weapon,0,0);
            a.arm.Forge=rank;
            a.arm.Evolution="ember";
            a.attack=0;
            a.beat=2;
            Spawn(kindHusk,a.p+V.Right*26);
            Spawn(kindHusk,a.p+V.Right*75);
            foreach(var mob in a.mobs) mob.hp=mob.max=10000;
            Attack(false);
            if(a.mobs[0].Combat.Hits!=(rank>=3?2:1) || a.mobs[1].Combat.Hits!=(rank>=6?1:0)
                || a.zones.Count(z=>z.kind==1)!=(rank==9?1:0))
                throw new Exception("ember unlock thresholds "+rank);
        }
        foreach(var id in new[]{"ring","cannon"})
        {
            Begin();
            ClearEnemies();
            a.boss=true;
            a.p=Center;
            a.aim=V.Right;
            a.weapon=config.WeaponById[id].Index;
            EnsureArm();
            var combo=ComboFor(id);
            a.perks[config.Perks.First(p=>p.Skill==combo.First).Index]=1;
            Spawn(kindHusk,a.p+V.Right*24);
            var enemy=a.mobs[0];
            enemy.hp=enemy.max=10000;
            a.mp=100;
            Skill(true,enemy.p);
            int hits=enemy.Combat.Hits;
            a.beat=2;
            Attack(id=="cannon");
            for(int f=0;f<16;f++)Projectiles(.01f);
            if(a.comboHits!=1 || (id=="ring" ? !a.zones.Any(z=>z.kind==1) : enemy.Combat.Hits<hits+2))
                throw new Exception("new weapon combo "+id);
        }
        Godot.GD.Print("WEAPON EVOLUTIONS +3 +6 +9 FIRST WAVE VOLLEY RING CANNON COMBOS PASS");
    }

    void CheckArmory(){
        Begin();ClearEnemies();a.level=8;a.coin=140;
        var previousBag=a.bag.ToArray();
        ArmDrop(a.p,77);a.drops.Single().age=1;
        if(!CollectGear()||a.arsenal.Count!=1||!a.bag.SequenceEqual(previousBag))throw new Exception("arm pickup");
        a.arsenal.Add(NewArm(3,1,3));
        int previousTrait=a.arsenal[0].Trait;
        armIndex=1;ForgeArm();BeginFusion();ChooseMaterial(a.arsenal[1]);Combine();
        if(a.coin!=140-Rules.ForgeCosts[0]-Rules.FusionCost||a.arsenal.Count!=1||CurrentArm.Forge!=1||CurrentArm.Trait!=previousTrait)throw new Exception("fusion");
        EquipArm();
        if (a.arm.Imprint!="blast") throw new Exception("fusion imprint");
        var path = EquippedWeapon.Evolutions[1];
        a.coin = Rules.ForgeCosts.Skip(1).Sum() + 100;
        for (int rank=2; rank<=9; rank++)
        {
            int balance = a.coin;
            ForgeArm("gale", path);
            if (a.arm.Forge!=rank || a.coin!=balance-Rules.ForgeCosts[rank-1] || EvolutionOf(a.arm)!=path)
                throw new Exception("forge rank "+rank);
        }
        ForgeArm();
        if (a.arm.Forge!=9 || a.coin!=100 || WeaponPower<1+9*Rules.ForgeGain) throw new Exception("forge cap");
        var original=a.arm;
        Study(Primary,-1);Study(Primary,-1);Study(Primary,-1);Study(Primary,-1);
        if(Rank(Primary)!=4||a.spent!=3||SkillCooldown(Primary)>=Primary.Data.Cooldown)throw new Exception("primary rank");
        Study(config.Skills["FrostNova"],16);Study(Secondary,16);
        a.e=2;Study(config.Skills["StarRain"],18);Study(config.Skills["FrostNova"],16);
        if(a.e!=2||a.spent!=3||Rank(Secondary)!=1)throw new Exception("skill switch");
        Save();RestoreProfile();Begin(true);
        if(a.arm.Forge!=9||a.arm.Evolution!=path||a.arm.Imprint!="blast"||a.arm.Weapon!=original.Weapon||Rank(Secondary)!=1||Points!=2)throw new Exception("armory save");
        a.arsenal.Add(NewArm(0,1,0));
        armIndex=1;
        int savedCoins=a.coin;
        a.coin=0;
        TransferAndEquip();
        if(a.arm.Forge!=9 || CurrentArm.Forge!=0)throw new Exception("unpaid transfer");
        a.coin=savedCoins;
        TransferAndEquip();
        if(a.arm.Forge!=9 || a.arm.Temper!="gale" || a.arsenal[0].Forge!=0 || a.coin!=savedCoins-Rules.TransferCost)
            throw new Exception("forge transfer");
        a.arm.Forge=0;EnterTraining();ForgeArm();
        if(a.arm.Forge!=1||profile.active.arm.Forge!=0)throw new Exception("practice forge leak");
        LeaveTraining();Begin();ClearEnemies();a.boss=true;a.p=Center;a.aim=V.Right;
        for(int i=0;i<config.Weapons.Length;i++){
            a.weapon=i;EnsureArm();a.attack=a.special=0;a.shots.Clear();
            Attack(false);if(a.shots.Count!=(Ranged?EquippedWeapon.Shots:0))throw new Exception("weapon pattern "+i);
            a.shots.Clear();Attack(true);
            if(a.shots.Count!=EquippedWeapon.SpecialShots)throw new Exception("special pattern "+i);
        }
        a.shots.Clear();a.level=8;
        for(int i=16;i<=18;i++){
            ClearEnemies();Spawn(2,a.p+V.Right*(i==18?130:38));var m=a.mobs[0];m.hp=1000;
            Study(config.Skills[config.Perks[i].Skill],i);a.e=0;Skill(true);
            for(int j=0;j<60;j++)Projectiles(.02f);
            if(m.Combat.Hits!=(i==18?3:1)||i==16&&m.slow<=0)throw new Exception("skill pattern "+i);
        }
        CheckWeaponEvolutions();
        Godot.GD.Print("ARMORY DROP FUSION FORGE RANK SAVE PRACTICE EIGHT WEAPONS THREE SPELLS PASS");
    }
}
