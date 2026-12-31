using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;
using V = Godot.Vector2;
using C = Godot.Color;

public partial class Crossing
{
    class Mob : ActorState
    {
        [JsonIgnore] public bool moving;
        [JsonIgnore] public V facing,beforeMove;
        public float bloomUntil; public bool rehearsal; public float expires; public int lastBlast; public int lastVolley,volleyHits; public int sprouts; public float nextSeed,fracture,thaw; public float burnCd; public float volley; public V fan; public float stagger; public float rush; public bool contacted; public float follow; public V kick;
        public V dir; public int k, id; public float hp, max, cd, wind, flash, slow; public bool guard;
    }
    class Shot
    {
        public bool automatic; public int volleyId; public string weaponId; public float technique; public HashSet<int> struck = new(); public V p, v; public int kind; public float life, dmg, radius=54; public float slow; public bool back, breaker,bone;
    }
    class Zone { public bool comboBlast,fresh,followHero,automatic,relayGate; public float power; public V p; public float t, r; public int kind; }
    record Fx(V p, V end, float radius, C color, double until, string text, float duration=.23f);
    class Run : ActorState
    {
        public HashSet<V> broken = new(); public List<Prize> drops = new();
        public float speedBonus=.6f;
        public bool ignited,thunder; public int sweeps,hunter,huntItem; public float sweepTimer;
        public string comboArt=""; public float comboUntil,comboReady; public int comboVolley,comboHits; public bool conserve;
        public int volleyId; public int vow=-1; public bool vowDone; public float weaponTotal,spellTotal,terrainTotal,restored,shielded,overflow; public int reactions; public float lastRaw,lastShield; public float standing; public float parryUntil,rootAt; public int sealChoice,retried,retryPending; public string mainArt=""; public bool stagedPaths; public bool swapArts; public int autoMode; public float huntUntil; public int specialty; public int lantern, chain, beat, bestChain, hitsTaken, dodges; public float lastDamage;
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
        public float hp = 100, max = 100, mp = 100, charge, time, spawn = 4, wave, rest, attack, special, q, e, roll, immune, burst, haste, auto, regen, lightning, combo, hurt = 9, track, dashTime, trail;
        public int rolls = 2, killCharge; public float chargeWindow;
        public Run() { p = new(760,930); }
        public V dash, aim = V.Right;
        public V[] loc;
        public bool[] done = new bool[10]; public int[] gear = { -1, -1, -1 }, perks = new int[16];
        // Parallel to gear by slot. Old saves and plain item indices leave null entries, which behave as unrolled base items.
        public Customization.CrossingCatalog.GearRoll[] gearRolls = new Customization.CrossingCatalog.GearRoll[3];
        public List<Customization.CrossingCatalog.GearRoll> bag = new();
        public bool boss, mirror, rapid, wide, wind, shield, perfect, first, barrier;
        public List<Mob> mobs = new(); public List<Zone> zones = new(); public List<Shot> shots = new();
        public string pending = ""; public int[] cards = Array.Empty<int>();
    }
    class Profile
    {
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
}
