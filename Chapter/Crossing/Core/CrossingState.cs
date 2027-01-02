using Godot;
using Characters;
using Components;
using Entities;
using Combat;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;
using V = Godot.Vector2;
using C = Godot.Color;

// 挂到场景节点上的角色状态。旧存档沿用 p 字段；挂接后位置由节点持有。
// 伤害与术法的元素类型。
enum Element { Plain, Frost, Shock, Ember, Rift, Poison, Soul }

abstract class ActorState
{
    V stored;
    [System.Text.Json.Serialization.JsonIgnore] public CrossingActor Node;
    [System.Text.Json.Serialization.JsonIgnore] public CrossingCombatComponent Combat;
    public V p
    {
        get => Node == null ? stored : Node.Position;
        set { stored = value; if (Node != null) Node.Position = value; }
    }
    public void Attach(Node parent, bool player)
    {
        if(Node!=null) return;
        Node = new CrossingActor {
            Position=stored, Type=player?EntityType.Player:EntityType.Enemy,
            Faction=player?FactionType.Player:FactionType.Enemy
        };
        parent.AddChild(Node);
        Combat=Node.GetComponent<CrossingCombatComponent>();
    }
    public void Release()
    {
        if(Node==null) return;
        stored=Node.Position;
        Node.Free();
        Node=null;
        Combat=null;
    }
}

// 掉落物、毒层与受伤来源：战斗和记录共用的数据类型。
sealed class Venom
{
    public int ticks;
    public float clock, damage;
    public string source;
    public float Remaining=>damage*ticks;
}
class Prize { public float age; public Customization.CrossingCatalog.GearRoll gear; public string id; public V p; public int icon; public float t = 16; }
enum Danger { Unknown, Strike, Rush, Arrow, Blast, Gate, Rupture, Bone, Crosscut, Echo }

class Mob : ActorState
{
    [JsonIgnore] public bool moving;
    [JsonIgnore] public V facing,beforeMove;
    public List<Venom> venom; public float bleedTime,bleedTick,bleedPower; public string bleedSource;
    public float cinder,shockAt,collapseAt; public float bloomUntil; public bool rehearsal; public float expires; public int lastBlast; public int lastVolley,volleyHits; public int sprouts; public float nextSeed,fracture,thaw; public float burnCd; public float volley; public V fan; public float stagger; public float rush; public bool contacted; public float follow; public V kick;
    public V dir; public int k, id; public string kindId; public float hp, max, cd, wind, flash, slow; public bool guard;
}
// Freeze weapon-derived damage attributes once per volley, including during save/resume.
sealed record LaunchStats(float Crit,float CritPower,float Power,float Elite,float Execute,float Breach,float Rift);
class Shot
{
    public LaunchStats launch;
    public string signature;
    public int armEpoch;
    public bool firstImpact;
    public string evolution, imprint;
    public int forgeStage;
    public bool fan,gather,trailMade; public int firstTarget=-1; public bool coated,detonate; public Element element; public bool automatic; public int volleyId; public int castId; public string weaponId; public float technique; public HashSet<int> struck = new(); public V p, v; public int kind; public float life, dmg, radius=54; public float slow; public bool back, breaker,bone;
}
class Zone { public Element element; public bool poisonBlade; public bool comboBlast,fresh,followHero,automatic,relayGate; public float power; public V p; public float t, r; public int kind; }
record Fx(V p, V end, float radius, C color, double until, string text, float duration=.23f);
class Run : ActorState
{
    public HashSet<V> broken = new(); public List<Prize> drops = new();
    public float speedBonus=.6f;
    public bool ignited,thunder; public int sweeps,hunter,huntItem; public float sweepTimer;
    public string comboArt=""; public float cinderReady; public float comboUntil,comboReady; public int comboVolley,comboHits; public bool conserve=true; public bool coatedBow;
    public string[] opening;
    public int armEpoch, streakTarget, streakCount, punishTarget;
    public float lastRound, punishUntil;
    public Dictionary<int,HashSet<int>> scatterHits=new();
    public int volleyId; public int vow=-1; public bool vowDone; public float weaponTotal,spellTotal,terrainTotal,restored,shielded,overflow; public int reactions; public float lastRaw,lastShield; public float standing; public float parryUntil,rootAt; public int sealChoice,retried,retryPending; public string mainArt=""; public bool stagedPaths; public bool swapArts; [System.Text.Json.Serialization.JsonIgnore] public bool requestAuto; public int autoMode=2; public float emberUntil,emberPower; public Dictionary<string,float> artLocks=new(); public float huntUntil; public int specialty; public int lantern, chain, beat, bestChain, hitsTaken, dodges; public float lastDamage;
    public Danger lastDanger, priorDanger, earlierDanger;
    public float priorLoss,earlierLoss;
    public float chainTime, cadence, counter;
    public float[] relayCd = new float[3];
    public int gaze=-1,gazeRank,shopPage,purchases,fusions;
    public int[] shopSold=new int[2];
    public bool proven;
    public string legacy="";
    public bool alternate;
    public int charges,terrainKills,terrainChain,interrupts;
    public float terrainTime;
    public float rupture=1.7f; public Dictionary<string,int> paths=new();
    public float barrierHp,drained,drainWindow;
    public Dictionary<string,int> ranks=new(), branches=new(), awakenings=new();
    public int spent,starter=-1;
    public Customization.CrossingCatalog.GearRoll arm;
    public List<Customization.CrossingCatalog.GearRoll> arsenal=new();
    public int depth; public int serial; public int seed, hero, weapon, kills, cleared, waves, coin, level = 1, xp, pool = 200, earned, guardPhase, bossTurn, stock;
    public float hp = 100, max = 100, mp = 100, charge, time, spawn = 4, wave, rest, attack, special, q, e, roll, immune, burst, haste, auto, regen, lightning, hurt = 9, track, dashTime, trail;
    public int rolls = 2, killCharge; public float chargeWindow;
    // Talent marks stay in memory only: counters restart with every run.
    [JsonIgnore] public Dictionary<string,float> marks=new();
    // Stable content ids for the indices above, written at save time and preferred when loading.
    public string heroId,weaponId,starterId,stockId,huntItemId; public string[] gearIds,cardIds;
    public Run() { p = new(760,930); }
    public V dash, aim = V.Right;
    public V[] loc;
    public bool[] done = new bool[10]; public int[] gear = { -1, -1, -1, -1, -1 }, perks = new int[16];
    // Parallel to gear by slot. Old saves and plain item indices leave null entries, which behave as unrolled base items.
    public Customization.CrossingCatalog.GearRoll[] gearRolls = new Customization.CrossingCatalog.GearRoll[5];
    public List<Customization.CrossingCatalog.GearRoll> bag = new();
    public bool boss, mirror, rapid, wide, wind, shield, perfect, first, barrier;
    public List<Mob> mobs = new(); public List<Zone> zones = new(); public List<Shot> shots = new();
    public string pending = ""; public int[] cards = Array.Empty<int>();
}
class Profile
{
    public List<Customization.CrossingCatalog.GearRoll> storedGear=new(), wornGear=new();
    public HashSet<int> discoveredSlots=new();
    // Format 0 (missing) stores indices only; from 1 on every index is accompanied by its content id.
    public int Format; public string Content="";
    [JsonIgnore] public bool droppedRun;
    public int selectedGaze=-1;
    public int desiredRank; public int[] gazes=new int[3];
    public HashSet<string> honors=new();
    public HashSet<string> studies=new(),mastered=new(),variants=new();
    public string legacy="";
    public bool redraw; public int unlockedTide; public int lamps, wins, best, deaths; public bool forge, library; public Run active;
}
class VectorConverter : JsonConverter<V>
{
    public override V Read(ref Utf8JsonReader r, Type t, JsonSerializerOptions o)
    {
        r.Read(); float x = r.GetSingle(); r.Read(); float y = r.GetSingle(); r.Read(); return new(x, y);
    }
    public override void Write(Utf8JsonWriter w, V v, JsonSerializerOptions o)
    {
        w.WriteStartArray(); w.WriteNumberValue(v.X); w.WriteNumberValue(v.Y); w.WriteEndArray();
    }
}
