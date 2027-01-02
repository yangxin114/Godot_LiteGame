using System;
using System.Linq;
using Roll=Customization.CrossingCatalog.GearRoll;
using System.Text.Json;
using Godot;
using Disk = System.IO.File;

public partial class Crossing
{
    bool damagedPrimary;
    string saveWarning="";
    string SavePath => ProjectSettings.GlobalizePath(PathSlot);

    /// <summary>
    /// 读取一份存档。营地部分无法解析时返回 null；只有远征无法解析或校验失败时返回营地档案，active 置空并标记 droppedRun。
    /// </summary>
    Profile ReadProfile(string path)
    {
        try
        {
            if(!Disk.Exists(path)) return null;
            var data=JsonSerializer.Deserialize<Profile>(Disk.ReadAllText(path),json);
            if(data==null)return null;
            if(data.wins>0){data.honors??=new();data.honors.Add("win");}
            data.mastered??=new();data.variants??=new();data.variants.IntersectWith(data.mastered);
            data.studies??=new();data.honors??=new();
            if(data.gazes?.Length!=3)Array.Resize(ref data.gazes,3);
            for(int i=0;i<3;i++)data.gazes[i]=Math.Clamp(data.gazes[i],0,Rules.GazeCap);
            if(data.selectedGaze is <0 or >2||data.gazes[data.selectedGaze]==0)data.selectedGaze=-1;
            if(!data.studies.Contains(data.legacy))data.legacy="";
            // Order matters: decode ids, then check the run against current content.
            if(data.active is Run run && (!ResolveContentIds(data) || !ValidRun(run))){data.active=null;data.droppedRun=true;}
            return data;
        }
        catch(Exception e) when(e is JsonException or System.IO.IOException or UnauthorizedAccessException or FormatException or InvalidOperationException)
        {
            if(!testing)GD.PushWarning(e.Message);
            return null;
        }
    }
    bool ValidRoll(Roll r,bool weapon){
        if(r==null||r.Affixes==null||r.Values==null||r.Affixes.Length!=r.Values.Length||
            r.Affixes.Any(string.IsNullOrEmpty))return false;
        return weapon?r.Weapon>=0&&r.Weapon<config.Weapons.Length:
            r.Weapon<0&&r.Item>=0&&r.Item<config.Items.Length;
    }
    bool ValidRun(Run run){
        if(run.loc==null||run.loc.Length<config.Sites.Length||run.done?.Length!=config.Sites.Length||run.gear?.Length!=5||
            run.hero<0||run.hero>=config.Actors.Length||config.Actors[run.hero].Kind!="hero"||run.weapon<0||run.weapon>=config.Weapons.Length||
            run.max<=0||run.perks==null||run.relayCd?.Length!=3||run.broken==null||
            run.mobs==null||run.drops==null||run.shots==null||run.zones==null||
            run.mobs.Any(m=>m==null||m.k<0||m.k>=config.Actors.Length||config.Actors[m.k].Kind!="enemy")||
            run.boss&&(run.mobs.Count==0||config.Actors[run.mobs[0].k].Role!="boss")||
            run.shots.Any(s=>s?.struck==null)||run.zones.Any(z=>z==null))return false;
        if(run.pending is not ("" or "3" or "4" or "5" or "6" or "7" or "8" or "9" or "upgrade"))return false;
        if(run.pending=="upgrade"&&(run.cards?.Length!=3||run.cards.Any(i=>i<0||i>=config.Perks.Length)))return false;
        if(run.pending is "4" or "5" && (run.stock<0||run.stock>=config.Items.Length))return false;
        // Missing fields from older saves have safe defaults. Invalid item indices need backup recovery.
        run.branches??=new();run.awakenings??=new();run.bag??=new();run.arsenal??=new();
        run.gearRolls??=new Roll[5];
        if(run.gearRolls.Length!=5||run.gear.Any(i=>i< -1||i>=config.Items.Length)||
            run.gearRolls.Any(r=>r!=null&&!ValidRoll(r,false))||run.bag.Any(r=>!ValidRoll(r,false))||
            run.arm!=null&&!ValidRoll(run.arm,true)||run.arsenal.Any(r=>!ValidRoll(r,true))||
            run.drops.Any(d=>d==null||d.gear!=null&&!ValidRoll(d.gear,d.gear.Weapon>=0)))return false;
        if(run.purchases is <0 or >2||run.shopSold?.Length!=2||run.shopSold.Any(x=>x is <0 or >255)||run.shopPage is <0 or >1||run.gaze is < -1 or >2)return false;
        if(run.vow is < -1 or >2||run.vow!=run.gaze){run.vow=-1;run.vowDone=false;}
        if(!config.Skills.TryGetValue(run.mainArt??"",out var art)||!Customization.CrossingCatalog.Swappable(art))run.mainArt="";
        run.artLocks??=new();
        if(run.autoMode is <0 or >2)run.autoMode=2;
        run.specialty=Math.Clamp(run.specialty,0,3);
        run.gazeRank=Math.Clamp(run.gazeRank,0,Rules.GazeCap);
        var study=Rules.Legacy.FirstOrDefault(x=>x.Id==run.legacy);
        run.charges=Math.Clamp(run.charges,0,study?.Value??0);
        return true;
    }
    void RestoreProfile()
    {
        var path=SavePath;
        var current=ReadProfile(path);
        bool exists=Disk.Exists(path),hasBackup=Disk.Exists(path+".bak");
        // A usable primary wins; a primary whose run is broken falls back to the backup run before giving the run up.
        if(current!=null&&!current.droppedRun){ profile=current; return; }
        damagedPrimary=exists;
        var backup=ReadProfile(path+".bak");
        if(backup!=null&&!backup.droppedRun){
            profile=backup;
            Say(Word("已从上次备份恢复进度","Previous backup restored"));
        }else if(current!=null){
            profile=current;
            Say(Word("远征记录无法读取，营地进度已保留","Expedition record unreadable · camp progress kept"));
        }else if(backup!=null){
            profile=backup;
            Say(Word("已从上次备份恢复进度","Previous backup restored"));
        }else if(damagedPrimary || hasBackup){
            Say(Word("存档损坏，原文件将单独保留","Damaged save retained separately"));
        }
    }

    // Serialize before touching the active slot. The temporary file stays on the same volume.
    bool Save()
    {
        try{
            string path=SavePath, temp=path+".tmp";
            StampContentIds(profile);
            byte[] bytes=JsonSerializer.SerializeToUtf8Bytes(profile,json);
            using(var file=Disk.Open(temp,System.IO.FileMode.Create,System.IO.FileAccess.Write,System.IO.FileShare.None)){
                file.Write(bytes);
                file.Flush(true);
            }
            if(Disk.Exists(path))
                Disk.Replace(temp,path,path+(damagedPrimary?".damaged":".bak"));
            else Disk.Move(temp,path);
            honorDirty=false;damagedPrimary=false;
            saveWarning="";
            return true;
        }
        catch(Exception e) when(e is JsonException or System.IO.IOException or UnauthorizedAccessException or NotSupportedException){
            GD.PushError(e.Message);
            saveWarning=Word("保存失败 · 请检查磁盘空间和写入权限","Save failed · check space and permissions");
            return false;
        }
    }
}
