using System;
using System.Collections.Generic;
using UnityEngine;

// LAORTICA / WORLD 2 - CAVE. All cave mobs: data, rules, AI and the Unity adapter.
// Sources: Notion "Моя гра" (Cave section) and "додаткові моби для печери".
//
// Parts:
//   CaveMobs         MonoBehaviour adapter (one per mob in the scene) + static data and rules
//   CaveMobBrain     AI of one mob. Plain C#, no Unity calls, so it can be tested
//   CaveMobInstance  runtime state of one mob (HP, provoked, dead)
//   CaveVec          simple position struct used by the brain
//   CavePlayerInfo       what the brain knows about the player each tick
//
// ASSUME marks values that the notes do not give. Confirm them before shipping.

public class CaveMobs : MonoBehaviour
{
    public enum MobType
    {
        // Main cave mobs
        Bat, Spider, Skeleton, Zombie, GolemBoss, WildCat,
        // Extra cave fauna
        Badger, Marten, CaveCricket, Turun, Staphylinid, Kosarik, Butterfly, Mosquito,
        Centipede, Woodlouse, Olm, Salamander, BlindSalamander, Newt,
        BlindTetra, NorthernBlindFish, SouthernCaveFish, Shrimp, Amphipod,
        Guahoro, Salangane, Snake, Lizard
    }

    public enum Habitat { Land, Water, Air }

    // How a mob treats the player.
    public enum PlayerRule
    {
        Never,          // peaceful: never attacks the player
        Always,         // aggressive: attacks the player when it senses them
        WhenProvoked,   // attacks only if the player hit it or is within 1 block (marten)
        WhenNearNest,   // attacks only if the player comes near its nest (guahoro)
        Flees           // runs away from the player (lizard)
    }

    // Player movement, used by the skeleton hit chance.
    public enum PlayerMove { Standing, SideStep, Walking, Running }

    public struct MobData
    {
        public int hp, damage;
        public bool blind;            // no field of view; senses only within BlindSenseRange
        public Habitat habitat;
        public PlayerRule playerRule;
        public bool attacksEveryone;  // attacks any mob it sees (wild cat, marten)
        public MobType[] targets;     // specific mobs it attacks (ignored if attacksEveryone)
        public bool dieAfterOneBite;  // mosquito
        public bool hiddenOnBottom;   // southern cave fish (behaviour not coded yet)

        public bool Hostile { get { return playerRule == PlayerRule.Always; } }
    }

    // ---------------- Constants from the notes ----------------

    // Rule 3: no cave mob leaves the cave (wild cat included).
    public const bool CannotLeaveCave = true;

    // Rule 1: blind mobs sense enemies within 5 blocks, but miss 50% of attacks.
    public const float BlindSenseRange = 5f;
    public const float BlindMissChance = 0.5f;

    // Rule 4: marten attacks the player only if hit or within 1 block.
    public const float MartenProvokeDistance = 1f;

    // Rule 2: skeleton shoots from 0 to 23 blocks, never from 24 or more.
    public const int SkeletonNoShotFrom = 24;

    // Skeleton hit chance. Rows are fixed; between rows each movement drops 3% per block
    // from its own row value. 20-23 blocks keep the 20-block row.
    static readonly int[] RowBlocks = { 1, 5, 10, 15, 20 };
    static readonly float[,] RowChance =
    {
        //  stand  side   walk   run
        { 1.00f, 0.95f, 0.80f, 0.40f }, // 1 block
        { 0.80f, 0.75f, 0.60f, 0.30f }, // 5 blocks
        { 0.65f, 0.60f, 0.45f, 0.20f }, // 10 blocks
        { 0.50f, 0.45f, 0.35f, 0.15f }, // 15 blocks
        { 0.40f, 0.35f, 0.25f, 0.10f }, // 20 blocks (also used for 20-23)
    };
    public const float DropPerBlock = 0.03f;

    // Bone drop from the skeleton (notes: 40%). Iron from skeleton and golem: chance not given yet.
    public const float SkeletonBoneChance = 0.4f;

    // ---------------- ASSUME: values not in the notes ----------------

    public const float SightRange = 25f;        // ASSUME: sighted mobs see up to here (must cover 23 for skeleton)
    public const float AttackRange = 1.7f;      // from ForestMobs attackRange
    public const float MeleeCooldown = 1.5f;    // from ForestMobs attackCooldown
    public const float ShotCooldown = 2f;       // ASSUME: skeleton reload
    public const float WanderRadius = 6f;       // ASSUME: mobs wander around their home point
    public const float NestRadius = 3f;         // ASSUME: guahoro counts the player as near nest
    public const float LizardFleeDistance = 4f; // ASSUME: lizard runs when the player is this close
    public const float LizardFleeSpeed = 6f;    // ASSUME: "швидко тікають"

    // ---------------- Data ----------------

    static readonly Dictionary<MobType, MobData> data = new Dictionary<MobType, MobData>();

    // ASSUME: "insects" means these; the notes only say "другі комахи".
    static readonly MobType[] Insects =
    {
        MobType.CaveCricket, MobType.Turun, MobType.Kosarik, MobType.Staphylinid,
        MobType.Mosquito, MobType.Butterfly
    };

    static CaveMobs()
    {
        // ----- Main cave -----
        Add(MobType.Bat,        50, 30, Habitat.Air,   PlayerRule.Always, null);
        Add(MobType.Spider,     70, 40, Habitat.Land,  PlayerRule.Always, null);
        Add(MobType.Skeleton,  125, 50, Habitat.Land,  PlayerRule.Always, null);  // bow, see SkeletonHitChance
        Add(MobType.Zombie,    125, 40, Habitat.Land,  PlayerRule.Always, null);
        Add(MobType.GolemBoss, 340, 68, Habitat.Land,  PlayerRule.Always, null);
        // Wild cat: cave only, attacks everyone. Forest cat is a separate mob in World 1.
        data[MobType.WildCat] = new MobData
        {
            hp = 175, damage = 35, habitat = Habitat.Land,
            playerRule = PlayerRule.Always, attacksEveryone = true
        };

        // ----- Extra cave fauna -----
        Add(MobType.Badger,          100, 20, Habitat.Land,  PlayerRule.Never, null);
        data[MobType.Marten] = new MobData
        {
            hp = 75, damage = 30, habitat = Habitat.Land,
            playerRule = PlayerRule.WhenProvoked, attacksEveryone = true
        };
        Add(MobType.CaveCricket,       5,  4, Habitat.Land,  PlayerRule.Never, null);
        Add(MobType.Turun,             7,  5, Habitat.Land,  PlayerRule.Always, Insects);
        Add(MobType.Staphylinid,      15,  7, Habitat.Land,  PlayerRule.Never, null);
        Add(MobType.Kosarik,          10,  8, Habitat.Land,  PlayerRule.Always, Insects);
        Add(MobType.Butterfly,        40, 20, Habitat.Air,   PlayerRule.Never, null);
        data[MobType.Mosquito] = new MobData
        {
            hp = 1, damage = 1, habitat = Habitat.Air,
            playerRule = PlayerRule.Always, dieAfterOneBite = true
        };
        Add(MobType.Centipede,        40, 15, Habitat.Land,  PlayerRule.Always, null);
        Add(MobType.Woodlouse,        10,  5, Habitat.Land,  PlayerRule.Never, null);
        Add(MobType.Olm,              20,  8, Habitat.Water, PlayerRule.Never,
            new[] { MobType.Mosquito, MobType.CaveCricket, MobType.Turun, MobType.Kosarik,
                    MobType.Woodlouse, MobType.Shrimp, MobType.Amphipod, MobType.Staphylinid });
        Add(MobType.Salamander,       50, 30, Habitat.Land,  PlayerRule.Always, null);
        // ASSUME: blind salamander is on land, so it is a blind land mob.
        Add(MobType.BlindSalamander,  50, 30, Habitat.Land,  PlayerRule.Never, null, blind: true);
        Add(MobType.Newt,             25,  7, Habitat.Water, PlayerRule.Never, null);
        Add(MobType.BlindTetra,       10,  3, Habitat.Water, PlayerRule.Never,
            new[] { MobType.Shrimp, MobType.Amphipod, MobType.Mosquito, MobType.CaveCricket },
            blind: true);
        Add(MobType.NorthernBlindFish, 15, 5, Habitat.Water, PlayerRule.Never,
            new[] { MobType.Shrimp, MobType.Amphipod, MobType.Mosquito, MobType.CaveCricket,
                    MobType.Woodlouse, MobType.BlindTetra },
            blind: true);
        data[MobType.SouthernCaveFish] = new MobData
        {
            hp = 7, damage = 3, habitat = Habitat.Water, playerRule = PlayerRule.Never,
            blind = true, hiddenOnBottom = true,
            targets = new[] { MobType.Shrimp, MobType.Amphipod, MobType.Mosquito }
        };
        Add(MobType.Shrimp,            1,  0, Habitat.Water, PlayerRule.Never, null);
        Add(MobType.Amphipod,          2,  1, Habitat.Water, PlayerRule.Never, null);
        Add(MobType.Guahoro,          50, 15, Habitat.Air,   PlayerRule.WhenNearNest, null);
        Add(MobType.Salangane,        15,  2, Habitat.Air,   PlayerRule.Never,
            new[] { MobType.Mosquito });
        Add(MobType.Snake,            55, 20, Habitat.Land,  PlayerRule.Always,
            new[] { MobType.Lizard, MobType.Newt, MobType.Salamander, MobType.BlindSalamander,
                    MobType.SouthernCaveFish, MobType.NorthernBlindFish, MobType.Salangane });
        Add(MobType.Lizard,           25, 10, Habitat.Land,  PlayerRule.Flees,
            new[] { MobType.Mosquito, MobType.CaveCricket, MobType.Turun, MobType.Kosarik,
                    MobType.Woodlouse, MobType.Staphylinid });
    }

    static void Add(MobType t, int hp, int dmg, Habitat h, PlayerRule rule, MobType[] targets, bool blind = false)
    {
        data[t] = new MobData
        {
            hp = hp, damage = dmg, habitat = h, playerRule = rule,
            targets = targets, blind = blind
        };
    }

    public static MobData Get(MobType t) { return data[t]; }

    // ---------------- Shared rules ----------------

    // Blind water mobs stay in water, blind land mobs stay on land. Other mobs are not limited.
    public static bool CanEnter(MobType t, Habitat tile)
    {
        MobData d = data[t];
        if (!d.blind) return true;
        return d.habitat == tile;
    }

    // Whether attacker may pick victim as a target (sight is checked separately).
    public static bool AttacksMob(MobType attacker, MobType victim)
    {
        MobData d = data[attacker];
        if (d.attacksEveryone) return true;
        if (d.targets == null) return false;
        return Array.IndexOf(d.targets, victim) >= 0;
    }

    // Skeleton hit chance (0..1) for a distance in blocks and the player's movement.
    public static float SkeletonHitChance(float distance, PlayerMove move)
    {
        if (distance >= SkeletonNoShotFrom) return 0f;
        int col = (int)move;
        int blocks = Mathf.Max(RowBlocks[0], Mathf.FloorToInt(distance));
        int last = RowBlocks.Length - 1;
        if (blocks >= RowBlocks[last]) return RowChance[last, col];
        int i = last;
        while (RowBlocks[i] > blocks) i--;
        if (blocks == RowBlocks[i]) return RowChance[i, col];
        return Mathf.Max(0f, RowChance[i, col] - DropPerBlock * (blocks - RowBlocks[i]));
    }

    // Movement speed in blocks per second. 0 means the mob does not move.
    public static float Speed(MobType t)
    {
        switch (t)
        {
            case MobType.Skeleton: return 0f;     // ASSUME: stands and shoots
            case MobType.Guahoro:  return 0f;     // ASSUME: stays at its nest
            case MobType.GolemBoss: return 1.5f;  // ASSUME: slow boss
            case MobType.Lizard:   return LizardFleeSpeed;
        }
        switch (Get(t).habitat)
        {
            case Habitat.Water: return 1.5f;      // ASSUME
            case Habitat.Air:   return 3f;        // ASSUME
            default:            return 2.5f;      // from ForestMobs default speed
        }
    }

    // ---------------- Unity adapter ----------------

    public MobType mobType;
    public Transform player;
    public PlayerDatabase playerDb;   // assign the player's PlayerDatabase in the Inspector
    public CaveItems caveItems;       // optional: armour reduces damage taken from mobs
    public LayerMask waterMask;       // water volumes
    public LayerMask obstacleMask;    // walls that block sight. Mobs must NOT be on this layer
    public LayerMask groundMask;      // floor, used to keep mobs on the ground
    public GameObject bonePrefab;     // item spawned when a skeleton drops a bone

    public static readonly List<CaveMobs> Active = new List<CaveMobs>();
    static readonly System.Random rng = new System.Random();

    public CaveMobBrain Brain { get; private set; }

    Vector3 lastPlayerPos;
    bool deathReported;

    void OnEnable() { Active.Add(this); }
    void OnDisable() { Active.Remove(this); }

    void Awake()
    {
        Brain = new CaveMobBrain(mobType, ToVec(transform.position));
        if (player != null) lastPlayerPos = player.position;
        if ((obstacleMask.value & (1 << gameObject.layer)) != 0)
            Debug.LogWarning(name + ": mob is on obstacleMask layer, its own body would block its sight. Move the mob to another layer.");
        if (playerDb == null)
            Debug.LogWarning(name + ": playerDb is not assigned, the mob cannot damage the player.");
    }

    void Update()
    {
        if (Brain == null || player == null) return;

        // Keep the mob on the floor before the AI moves it.
        float groundY;
        if (SnapToGround(Brain.Pos, out groundY))
            Brain.Pos = new CaveVec(Brain.Pos.X, groundY, Brain.Pos.Z);

        CavePlayerInfo info = new CavePlayerInfo
        {
            Pos = ToVec(player.position),
            Move = DetectMove(player.position),
            LineOfSight = LineOfSight
        };

        List<CaveMobBrain> others = new List<CaveMobBrain>(Active.Count);
        foreach (CaveMobs m in Active)
            if (m != this && m.Brain != null) others.Add(m.Brain);

        CaveTickResult r = Brain.Tick(Time.deltaTime, info, others, TileAt, rng);
        transform.position = ToVector(Brain.Pos);

        if (r.playerDamage > 0 && playerDb != null)
            playerDb.TakeDamage(caveItems != null ? caveItems.ReceiveDamage(r.playerDamage) : r.playerDamage);
        if (r.shotFired && rng.NextDouble() < r.shotChance && playerDb != null)
            playerDb.TakeDamage(caveItems != null ? caveItems.ReceiveDamage(r.shotDamage) : r.shotDamage);

        if (Brain.Dead && !deathReported)
        {
            deathReported = true;
            ReportDeath();
            gameObject.SetActive(false);
        }
    }

    void ReportDeath()
    {
        // Drops. TODO: iron from skeleton and golem (chance not in the notes yet).
        if (mobType == MobType.Skeleton && bonePrefab != null && rng.NextDouble() < SkeletonBoneChance)
            Instantiate(bonePrefab, transform.position, Quaternion.identity);
    }

    // Player speed decides the movement state. TODO: SideStep needs input and is not detected yet.
    PlayerMove DetectMove(Vector3 now)
    {
        float dt = Time.deltaTime > 0f ? Time.deltaTime : 0.0001f;
        Vector3 delta = now - lastPlayerPos;
        lastPlayerPos = now;
        float speed = delta.magnitude / dt;
        if (speed < 0.1f) return PlayerMove.Standing;
        if (speed < 3f) return PlayerMove.Walking;   // ASSUME thresholds
        return PlayerMove.Running;
    }

    // Finds the floor under the position. Returns false if there is no floor within 20 blocks.
    bool SnapToGround(CaveVec p, out float y)
    {
        RaycastHit hit;
        Vector3 from = ToVector(p) + Vector3.up * 5f;
        if (Physics.Raycast(from, Vector3.down, out hit, 20f, groundMask))
        {
            y = hit.point.y;
            return true;
        }
        y = p.Y;
        return false;
    }

    bool LineOfSight(CaveVec a, CaveVec b)
    {
        Vector3 eye = Vector3.up * 0.8f;             // eye height, from ForestMobs
        return !Physics.Linecast(ToVector(a) + eye, ToVector(b) + eye, obstacleMask);
    }

    CaveMobs.Habitat TileAt(CaveVec p)
    {
        return Physics.CheckSphere(ToVector(p), 0.3f, waterMask) ? Habitat.Water : Habitat.Land;
    }

    static CaveVec ToVec(Vector3 v) { return new CaveVec(v.x, v.y, v.z); }
    static Vector3 ToVector(CaveVec v) { return new Vector3(v.X, v.Y, v.Z); }
}

// ---------------- Plain C# part (testable) ----------------

public struct CaveVec
{
    public float X, Y, Z;

    public CaveVec(float x, float y, float z) { X = x; Y = y; Z = z; }

    public static CaveVec operator +(CaveVec a, CaveVec b) { return new CaveVec(a.X + b.X, a.Y + b.Y, a.Z + b.Z); }
    public static CaveVec operator -(CaveVec a, CaveVec b) { return new CaveVec(a.X - b.X, a.Y - b.Y, a.Z - b.Z); }
    public static CaveVec operator *(CaveVec a, float s) { return new CaveVec(a.X * s, a.Y * s, a.Z * s); }

    public float DistanceTo(CaveVec o)
    {
        float dx = X - o.X, dy = Y - o.Y, dz = Z - o.Z;
        return (float)Math.Sqrt(dx * dx + dy * dy + dz * dz);
    }

    public CaveVec Normalized()
    {
        float len = DistanceTo(new CaveVec(0, 0, 0));
        return len < 0.0001f ? new CaveVec(0, 0, 0) : this * (1f / len);
    }
}

public class CavePlayerInfo
{
    public CaveVec Pos;
    public CaveMobs.PlayerMove Move;
    public Func<CaveVec, CaveVec, bool> LineOfSight;   // true when nothing blocks the view
}

public struct CaveTickResult
{
    public int playerDamage;   // melee or bite damage to the player
    public bool shotFired;     // skeleton fired this tick
    public float shotChance;   // 0..1, rolled by the adapter
    public int shotDamage;
}

public class CaveMobBrain
{
    public CaveMobInstance Mob { get; private set; }
    public CaveMobs.MobType Type { get; private set; }
    public CaveVec Pos;
    public CaveVec Home;

    float cooldown;       // melee cooldown
    float shotCooldown;   // skeleton reload, separate from melee
    float wanderTimer;
    CaveVec wanderTarget;

    public CaveMobBrain(CaveMobs.MobType type, CaveVec start)
    {
        Type = type;
        Mob = new CaveMobInstance(type);
        Pos = start;
        Home = start;
        wanderTarget = start;
    }

    public bool Dead { get { return Mob.IsDead; } }

    public CaveTickResult Tick(float dt, CavePlayerInfo player, IList<CaveMobBrain> others,
                           Func<CaveVec, CaveMobs.Habitat> tileAt, System.Random rng)
    {
        CaveTickResult result = new CaveTickResult();
        if (Mob.IsDead) return result;
        cooldown -= dt;
        shotCooldown -= dt;

        float speed = CaveMobs.Speed(Type);
        float dPlayer = Pos.DistanceTo(player.Pos);
        bool sight = dPlayer <= CaveMobs.SightRange && player.LineOfSight(Pos, player.Pos);
        bool nearNest = Type == CaveMobs.MobType.Guahoro && Home.DistanceTo(player.Pos) <= CaveMobs.NestRadius;

        // Lizard: run away when the player is close.
        if (Mob.ShouldFlee(dPlayer))
        {
            Step((Pos - player.Pos).Normalized(), speed, dt, tileAt);
            return result;
        }

        // Player is a target.
        if (Mob.CanAttackPlayer(dPlayer, sight, nearNest))
        {
            if (Type == CaveMobs.MobType.Skeleton)
            {
                float chance = Mob.ShotChance(dPlayer, player.Move, sight);
                if (shotCooldown <= 0f && chance > 0f)
                {
                    result.shotFired = true;
                    result.shotChance = chance;
                    result.shotDamage = CaveMobs.Get(Type).damage;
                    shotCooldown = CaveMobs.ShotCooldown;
                }
                return result;
            }

            if (dPlayer <= CaveMobs.AttackRange)
            {
                if (cooldown <= 0f)
                {
                    result.playerDamage += Mob.BitePlayer(rng);
                    cooldown = CaveMobs.MeleeCooldown;
                }
                return result;
            }

            Step((player.Pos - Pos).Normalized(), speed, dt, tileAt);
            return result;
        }

        // Another mob is a target (nearest valid one).
        CaveMobBrain best = null;
        float bestD = float.MaxValue;
        foreach (CaveMobBrain o in others)
        {
            if (o == this || o.Dead) continue;
            float d = Pos.DistanceTo(o.Pos);
            bool s = d <= CaveMobs.SightRange && player.LineOfSight(Pos, o.Pos);
            if (d < bestD && Mob.CanAttackMob(o.Mob, d, s)) { best = o; bestD = d; }
        }
        if (best != null)
        {
            if (bestD <= CaveMobs.AttackRange)
            {
                if (cooldown <= 0f)
                {
                    best.Mob.TakeDamage(Mob.RollDamage(rng), false);
                    cooldown = CaveMobs.MeleeCooldown;
                }
            }
            else
            {
                Step((best.Pos - Pos).Normalized(), speed, dt, tileAt);
            }
            return result;
        }

        // Nothing to attack: wander around home. Skeleton and guahoro stay put.
        if (speed <= 0f) return result;
        wanderTimer -= dt;
        if (wanderTimer <= 0f || Pos.DistanceTo(wanderTarget) < 0.3f)
        {
            PickWanderTarget(rng);
            wanderTimer = 4f;   // ASSUME
        }
        if (!Step((wanderTarget - Pos).Normalized(), speed * 0.5f, dt, tileAt))
            wanderTimer = 0f;   // blocked (e.g. water mob at a dry point): choose another point next tick
        return result;
    }

    void PickWanderTarget(System.Random rng)
    {
        double angle = rng.NextDouble() * Math.PI * 2.0;
        double r = Math.Sqrt(rng.NextDouble()) * CaveMobs.WanderRadius;
        wanderTarget = Home + new CaveVec((float)(Math.Cos(angle) * r), 0f, (float)(Math.Sin(angle) * r));
    }

    // Moves if the destination is allowed for this mob (blind mobs stay in their habitat).
    bool Step(CaveVec dir, float speed, float dt, Func<CaveVec, CaveMobs.Habitat> tileAt)
    {
        if (speed <= 0f) return false;
        CaveVec next = Pos + dir * (speed * dt);
        if (!CaveMobs.CanEnter(Type, tileAt(next))) return false;
        Pos = next;
        return true;
    }
}

public class CaveMobInstance
{
    public CaveMobs.MobType Type { get; private set; }
    public int CurrentHP { get; private set; }
    public bool IsDead { get; private set; }
    public bool ProvokedByPlayer { get; private set; }

    public CaveMobInstance(CaveMobs.MobType type)
    {
        Type = type;
        CurrentHP = CaveMobs.Get(type).hp;
    }

    public CaveMobs.MobData Data { get { return CaveMobs.Get(Type); } }

    public void TakeDamage(int amount, bool fromPlayer)
    {
        if (IsDead) return;
        if (fromPlayer) ProvokedByPlayer = true;
        CurrentHP -= amount;
        if (CurrentHP <= 0)
        {
            CurrentHP = 0;
            IsDead = true;
        }
    }

    // Blind mobs sense only within the 5-block range. Sighted mobs need a clear line of sight.
    public bool Senses(float distance, bool hasSight)
    {
        if (Data.blind) return distance <= CaveMobs.BlindSenseRange;
        return hasSight;
    }

    // Damage that lands. Blind mobs miss BlindMissChance of their attacks.
    public int RollDamage(System.Random rng)
    {
        if (IsDead) return 0;
        if (Data.blind && rng.NextDouble() < CaveMobs.BlindMissChance) return 0;
        return Data.damage;
    }

    public bool CanAttackPlayer(float distanceToPlayer, bool hasSight, bool nearNest)
    {
        if (IsDead) return false;
        switch (Data.playerRule)
        {
            case CaveMobs.PlayerRule.Always:
                return Senses(distanceToPlayer, hasSight);
            case CaveMobs.PlayerRule.WhenProvoked:
                return ProvokedByPlayer || distanceToPlayer <= CaveMobs.MartenProvokeDistance;
            case CaveMobs.PlayerRule.WhenNearNest:
                return nearNest;
            default:
                return false; // Never, Flees
        }
    }

    public bool ShouldFlee(float distanceToPlayer)
    {
        return !IsDead && Data.playerRule == CaveMobs.PlayerRule.Flees
            && distanceToPlayer <= CaveMobs.LizardFleeDistance;
    }

    public bool CanAttackMob(CaveMobInstance other, float distance, bool hasSight)
    {
        if (IsDead || other == null || other.IsDead) return false;
        if (!CaveMobs.AttacksMob(Type, other.Type)) return false;
        return Senses(distance, hasSight);
    }

    // Bite on the player. Mosquito dies after one bite.
    public int BitePlayer(System.Random rng)
    {
        int dmg = RollDamage(rng);
        if (Data.dieAfterOneBite) IsDead = true;
        return dmg;
    }

    // Skeleton shot chance. Zero for other mobs and when there is no sight.
    public float ShotChance(float distance, CaveMobs.PlayerMove move, bool hasSight)
    {
        if (IsDead || Type != CaveMobs.MobType.Skeleton || !hasSight) return 0f;
        return CaveMobs.SkeletonHitChance(distance, move);
    }
}
