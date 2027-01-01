using System;
using System.Linq;

/// <summary>
/// 远征遥测：按阶段统计受伤次数、按来源统计击杀，并记录近五秒的每秒伤害。不依赖场景节点，由 Crossing 持有。
/// </summary>
class CrossingTelemetry
{
    // Damage dealt per second over the last five seconds.
    readonly float[] dealtPerSecond=new float[5];
    int dealtSecond;
    // Test telemetry: hits taken explore/horde/elite/boss, kills weapon/skill/environment.
    readonly int[] phaseHits=new int[4],sourceKills=new int[3];
    string via="weapon";
    /// <summary>当前伤害来源：weapon、skill、env 或 fire。</summary>
    public string Source=>via;
    /// <summary>一局开始或继续时清零。</summary>
    /// <param name="time">远征内的当前时间。</param>
    public void Reset(float time){Array.Clear(phaseHits);Array.Clear(sourceKills);Array.Clear(dealtPerSecond);dealtSecond=(int)time;}
    /// <summary>在 act 执行期间把伤害来源记为 tag，结束后恢复。</summary>
    /// <param name="tag">来源标记。</param>
    /// <param name="act">执行的结算。</param>
    public void Via(string tag,Action act){var previous=via;via=tag;try{act();}finally{via=previous;}}
    /// <summary>记一次对敌人造成的伤害。</summary>
    /// <param name="dealt">伤害量。</param>
    /// <param name="time">远征内的当前时间。</param>
    public void Meter(float dealt,float time){RollSeconds(time);dealtPerSecond[dealtSecond%5]+=dealt;}
    /// <summary>记一次玩家受伤，按当前阶段归类。</summary>
    /// <param name="run">远征状态。</param>
    public void Hit(Run run)=>phaseHits[Phase(run)]++;
    /// <summary>记一次击杀，按当前伤害来源归类。</summary>
    public void Kill()=>sourceKills[via=="skill"?1:via is "env" or "fire"?2:0]++;
    /// <summary>测试输出的一行遥测。</summary>
    public string Text=>"TELEMETRY hits explore/horde/elite/boss "+string.Join("/",phaseHits)+"   kills weapon/skill/terrain "+string.Join("/",sourceKills);
    void RollSeconds(float time){
        int now=(int)time;
        for(int s=dealtSecond+1;s<=now;s++)dealtPerSecond[s%5]=0;
        dealtSecond=Math.Max(dealtSecond,now);
    }
    public Func<Mob,bool> IsElite=m=>false;
    int Phase(Run run)=>run.boss?3:run.hunter>0||run.mobs.Any(m=>m.hp>0&&IsElite(m))?2:run.wave>0?1:0;
}
