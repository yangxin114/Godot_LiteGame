using System;
using System.Linq;
using Godot;

public partial class Crossing
{
    // Damage dealt per second over the last five seconds, used to keep fodder enemies quick to clear.
    readonly float[] dealtPerSecond=new float[5];
    int dealtSecond;
    // Test telemetry: hits taken explore/horde/elite/boss, kills weapon/skill/environment.
    readonly int[] phaseHits=new int[4],sourceKills=new int[3];
    string via="weapon";
    void Via(string tag,Action act){var previous=via;via=tag;try{act();}finally{via=previous;}}
    void RollSeconds(){
        int now=(int)a.time;
        for(int s=dealtSecond+1;s<=now;s++)dealtPerSecond[s%5]=0;
        dealtSecond=Math.Max(dealtSecond,now);
    }
    float RecentDps{get{RollSeconds();return dealtPerSecond.Sum()/5f;}}
    void Meter(float dealt){RollSeconds();dealtPerSecond[dealtSecond%5]+=dealt;}
    void ResetMeter(){Array.Clear(phaseHits);Array.Clear(sourceKills);Array.Clear(dealtPerSecond);dealtSecond=(int)a.time;}
    int Phase()=>a.boss?3:a.hunter>0||a.mobs.Any(m=>m.hp>0&&m.k==6)?2:a.wave>0?1:0;
    string Telemetry=>"TELEMETRY hits explore/horde/elite/boss "+string.Join("/",phaseHits)+"   kills weapon/skill/terrain "+string.Join("/",sourceKills);
}
