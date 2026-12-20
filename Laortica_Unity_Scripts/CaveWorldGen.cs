using System;
using System.Collections.Generic;

// LAORTICA / WORLD 2 - CAVE world generation.
// Plain C#, no Unity calls. Same seed gives the same cave, so it can be tested and shared.
// Sources: Notion "Моя гра" (Cave) and the author's generation notes.
//
// Layout: entrance -> tunnel -> main room -> tunnel -> main room -> ... -> last main room (exit).
//   tunnels: long tunnels, narrow tunnels, narrow tunnels with water (can drown)
//   main rooms: not tall, not wide, each with an underground lake
//   exit: blue sign at the top of the last room (leads to World 3, the volcano)
//   spikes: fall on the player and deal 30 HP, placed along long tunnels
//
// ASSUME marks sizes and chances that the notes do not give.

public enum CaveSegmentKind { LongTunnel, NarrowTunnel, NarrowWaterTunnel, MainRoom }

public class CaveSegment
{
    public CaveSegmentKind Kind;
    public CaveVec Start;       // planar position (X, Z), Y = floor height
    public CaveVec End;
    public float Width;
    public float Height;
    public float WaterDepth;    // tunnels with water; 0 = dry
    public bool HasLake;        // main rooms only
    public float LakeRadius;

    public float Length { get { return Start.DistanceTo(End); } }
    public bool IsTunnel { get { return Kind != CaveSegmentKind.MainRoom; } }
    // Tunnels with water can drown the player (notes). Rooms with a lake too: ASSUME.
    public bool CanDrown { get { return WaterDepth > 0f || HasLake; } }
}

public struct CaveItemSpawn
{
    public CaveItems.CaveItem Item;
    public CaveVec Position;
}

public struct CaveMobSpawn
{
    public CaveMobs.MobType Mob;
    public CaveVec Position;
}

// Where the exit leads. The notes: climb the rock after the exit, then the screen covers and World 3 starts.
public class CaveExit
{
    public CaveVec Position;             // blue sign, top of the last room
    public string TargetWorld = "Volcano";   // World 3
    public bool NeedsClimb = true;       // player climbs the rock after the sign
    public bool FullScreenTransition = true;
}

public class CaveWorldLayout
{
    public int UsedSeed;                 // the seed that produced this layout (see Generate)
    public CaveVec Entrance;
    public CaveExit Exit = new CaveExit();
    public List<CaveSegment> Segments = new List<CaveSegment>();
    public List<CaveVec> SpikeSpots = new List<CaveVec>();
    public List<CaveItemSpawn> Items = new List<CaveItemSpawn>();
    public List<CaveMobSpawn> Mobs = new List<CaveMobSpawn>();
}

public static class CaveWorldGen
{
    public const float WorldSize = 31000f;         // user: 31000 x 31000 blocks
    public const float EdgeMargin = 300f;          // ASSUME: keep away from the world edge
    public const int DefaultMainRooms = 8;         // ASSUME
    public const int MaxPlacementAttempts = 200;   // ASSUME
    public const float MinRoomGap = 60f;           // ASSUME: free space between rooms
    public const float TunnelRoomClearance = 10f;  // ASSUME: tunnels keep this far from other rooms

    // Tunnels
    public const float TunnelMinStep = 400f;       // ASSUME: distance between main rooms
    public const float TunnelMaxStep = 900f;
    public const float LongTunnelMinLength = 300f; // ASSUME: "довгі тунелі"
    public const float LongTunnelWidth = 3f;       // ASSUME
    public const float NarrowWidth = 2f;           // "вузькі тунелі"
    public const float NarrowHeight = 2.5f;        // ASSUME
    public const float WaterTunnelDepth = 1.5f;    // ASSUME: "тунелі з водою, де можна втонути"
    public const float LongTunnelChance = 0.4f;    // ASSUME
    public const float WaterTunnelChance = 0.3f;   // ASSUME
    public const float SpikeSpacing = 200f;        // ASSUME: spikes every 200 blocks in long tunnels

    // Main rooms
    public const float RoomHeight = 6f;            // "головні кімнати не високі"
    public const float RoomMinSize = 20f;          // ASSUME: room footprint
    public const float RoomMaxSize = 30f;          // ASSUME: "не широкі"
    public const float LakeMinRadius = 4f;         // ASSUME: underground lake
    public const float LakeMaxRadius = 7f;         // ASSUME

    // Fauna in narrow tunnels. ASSUME: which fauna lives where (the notes do not say).
    public const float FaunaChancePerNarrowTunnel = 0.6f;
    static readonly CaveMobs.MobType[] DryNarrowFauna =
    {
        CaveMobs.MobType.CaveCricket, CaveMobs.MobType.Staphylinid, CaveMobs.MobType.Woodlouse,
        CaveMobs.MobType.Centipede, CaveMobs.MobType.Kosarik, CaveMobs.MobType.Turun,
        CaveMobs.MobType.Lizard, CaveMobs.MobType.Salamander, CaveMobs.MobType.BlindSalamander
    };
    static readonly CaveMobs.MobType[] WaterNarrowFauna =
    {
        CaveMobs.MobType.Shrimp, CaveMobs.MobType.Amphipod, CaveMobs.MobType.BlindTetra,
        CaveMobs.MobType.NorthernBlindFish, CaveMobs.MobType.SouthernCaveFish,
        CaveMobs.MobType.Newt, CaveMobs.MobType.Olm
    };

    // Items and mobs
    public const float PotionChancePerNarrowTunnel = 0.5f; // ASSUME
    public const int StalactitesPerRoom = 3;               // ASSUME
    public const int MobsPerRoom = 2;                      // ASSUME
    public const float MobChancePerTunnel = 0.5f;          // ASSUME

    static readonly CaveMobs.MobType[] RoomMobs =
    {
        CaveMobs.MobType.Bat, CaveMobs.MobType.Spider,
        CaveMobs.MobType.Skeleton, CaveMobs.MobType.Zombie
    };

    public const int MaxSeedTries = 1000;          // ASSUME: safety limit, never reached in practice

    // Builds a layout that fits every rule. If a seed cannot place all rooms, the next seed is tried
    // (seed, seed+1, ...), so there is never a room that overlaps another one. UsedSeed says which one worked.
    public static CaveWorldLayout Generate(int seed, int mainRooms = DefaultMainRooms)
    {
        if (mainRooms < 1) mainRooms = 1;
        for (int k = 0; k < MaxSeedTries; k++)
        {
            CaveWorldLayout layout = TryBuild(seed + k, mainRooms);
            if (layout != null) return layout;
        }
        throw new InvalidOperationException("Cave layout failed for " + MaxSeedTries + " seeds starting at " + seed);
    }

    // Returns null when some room cannot be placed clear of the others.
    static CaveWorldLayout TryBuild(int seed, int mainRooms)
    {
        System.Random rng = new System.Random(seed);
        CaveWorldLayout layout = new CaveWorldLayout { UsedSeed = seed };

        // ASSUME: the entrance from World 1 is at the western edge, mid-height of the map.
        layout.Entrance = new CaveVec(EdgeMargin, 0f, WorldSize / 2f);
        CaveVec current = layout.Entrance;

        List<CaveVec> roomCenters = new List<CaveVec> { layout.Entrance };
        List<CaveSegment> tunnels = new List<CaveSegment>();

        for (int i = 0; i < mainRooms; i++)
        {
            CaveVec next;
            if (!PickNext(rng, current, roomCenters, tunnels, out next)) return null;
            roomCenters.Add(next);
            CaveSegment tunnel = MakeTunnel(rng, current, next);
            layout.Segments.Add(tunnel);
            tunnels.Add(tunnel);
            RollTunnelExtras(rng, tunnel, layout);

            CaveSegment room = MakeRoom(rng, next);
            layout.Segments.Add(room);
            RollRoomExtras(rng, room, i == mainRooms - 1, layout);

            current = next;
        }

        CaveSegment last = layout.Segments[layout.Segments.Count - 1];
        layout.Exit.Position = new CaveVec(last.Start.X, RoomHeight, last.Start.Z);
        return layout;
    }

    // Next room position: random direction, distance in [TunnelMinStep, TunnelMaxStep], kept inside the world.
    // Retries until the spot is clear of every earlier room, so rooms do not overlap.
    static bool PickNext(System.Random rng, CaveVec from, List<CaveVec> existing, List<CaveSegment> tunnels, out CaveVec next)
    {
        for (int attempt = 0; attempt < MaxPlacementAttempts; attempt++)
        {
            double angle = rng.NextDouble() * Math.PI * 2.0;
            double dist = TunnelMinStep + rng.NextDouble() * (TunnelMaxStep - TunnelMinStep);
            float x = from.X + (float)(Math.Cos(angle) * dist);
            float z = from.Z + (float)(Math.Sin(angle) * dist);
            CaveVec candidate = new CaveVec(Clamp(x), 0f, Clamp(z));
            if (IsClear(candidate, existing) && TunnelIsClear(from, candidate, existing)
                && RoomClearOfTunnels(candidate, tunnels))
            {
                next = candidate;
                return true;
            }
        }
        next = from;
        return false;   // no clear spot for this seed; the caller tries the next seed
    }

    // The new room must not sit on top of an earlier room.
    static bool IsClear(CaveVec p, List<CaveVec> existing)
    {
        foreach (CaveVec e in existing)
        {
            if (p.DistanceTo(e) < RoomMaxSize * 2f + MinRoomGap) return false;
        }
        return true;
    }

    // The new room must not sit on an earlier tunnel.
    static bool RoomClearOfTunnels(CaveVec p, List<CaveSegment> tunnels)
    {
        float keepOut = RoomMaxSize / 2f + TunnelRoomClearance;
        foreach (CaveSegment t in tunnels)
        {
            if (DistToSegment(p, t.Start, t.End) < keepOut) return false;
        }
        return true;
    }

    // The tunnel line must not pass through any earlier room (its start room is allowed).
    static bool TunnelIsClear(CaveVec from, CaveVec to, List<CaveVec> existing)
    {
        float keepOut = RoomMaxSize / 2f + TunnelRoomClearance;
        foreach (CaveVec e in existing)
        {
            if (e.DistanceTo(from) < 0.01f) continue;   // the room we leave
            if (DistToSegment(e, from, to) < keepOut) return false;
        }
        return true;
    }

    static float DistToSegment(CaveVec p, CaveVec a, CaveVec b)
    {
        float vx = b.X - a.X, vz = b.Z - a.Z;
        float len2 = vx * vx + vz * vz;
        float t = len2 <= 0.0001f ? 0f : ((p.X - a.X) * vx + (p.Z - a.Z) * vz) / len2;
        t = Math.Max(0f, Math.Min(1f, t));
        float cx = a.X + vx * t - p.X, cz = a.Z + vz * t - p.Z;
        return (float)Math.Sqrt(cx * cx + cz * cz);
    }

    static float Clamp(float v)
    {
        if (v < EdgeMargin) return EdgeMargin;
        if (v > WorldSize - EdgeMargin) return WorldSize - EdgeMargin;
        return v;
    }

    // Long tunnels need enough length; otherwise the tunnel is narrow (dry or with water).
    static CaveSegment MakeTunnel(System.Random rng, CaveVec from, CaveVec to)
    {
        CaveSegment t = new CaveSegment { Start = from, End = to };
        float len = t.Length;
        double roll = rng.NextDouble();

        if (len >= LongTunnelMinLength && roll < LongTunnelChance)
        {
            t.Kind = CaveSegmentKind.LongTunnel;
            t.Width = LongTunnelWidth;
            t.Height = NarrowHeight;
        }
        else if (roll < LongTunnelChance + WaterTunnelChance)
        {
            t.Kind = CaveSegmentKind.NarrowWaterTunnel;
            t.Width = NarrowWidth;
            t.Height = NarrowHeight;
            t.WaterDepth = WaterTunnelDepth;
        }
        else
        {
            t.Kind = CaveSegmentKind.NarrowTunnel;
            t.Width = NarrowWidth;
            t.Height = NarrowHeight;
        }
        return t;
    }

    static CaveSegment MakeRoom(System.Random rng, CaveVec center)
    {
        float size = RoomMinSize + (float)rng.NextDouble() * (RoomMaxSize - RoomMinSize);
        return new CaveSegment
        {
            Kind = CaveSegmentKind.MainRoom,
            Start = center,
            End = center,
            Width = size,
            Height = RoomHeight,
            HasLake = true,
            LakeRadius = LakeMinRadius + (float)rng.NextDouble() * (LakeMaxRadius - LakeMinRadius)
        };
    }

    // Spikes along long tunnels, potions in narrow tunnels, one mob sometimes.
    static void RollTunnelExtras(System.Random rng, CaveSegment t, CaveWorldLayout layout)
    {
        if (t.Kind == CaveSegmentKind.LongTunnel)
        {
            int count = (int)(t.Length / SpikeSpacing);
            for (int k = 1; k <= count; k++)
            {
                CaveVec sp = Along(t, k * SpikeSpacing);
                layout.SpikeSpots.Add(new CaveVec(sp.X, t.Height, sp.Z));   // spikes fall from the ceiling
            }
        }

        bool narrow = t.Kind == CaveSegmentKind.NarrowTunnel || t.Kind == CaveSegmentKind.NarrowWaterTunnel;
        if (narrow && rng.NextDouble() < PotionChancePerNarrowTunnel)
        {
            layout.Items.Add(new CaveItemSpawn
            {
                Item = CaveItems.CaveItem.Potion,
                Position = Along(t, t.Length / 2f)
            });
        }

        if (rng.NextDouble() < MobChancePerTunnel)
        {
            layout.Mobs.Add(new CaveMobSpawn
            {
                Mob = RoomMobs[rng.Next(RoomMobs.Length)],
                Position = Along(t, t.Length / 2f)
            });
        }

        // Fauna lives in narrow tunnels: water fauna in water tunnels, land fauna in dry ones.
        if (narrow && rng.NextDouble() < FaunaChancePerNarrowTunnel)
        {
            CaveMobs.MobType[] pool = t.Kind == CaveSegmentKind.NarrowWaterTunnel ? WaterNarrowFauna : DryNarrowFauna;
            layout.Mobs.Add(new CaveMobSpawn
            {
                Mob = pool[rng.Next(pool.Length)],
                Position = Along(t, (float)(rng.NextDouble() * t.Length))
            });
        }
    }

    // Stalactites on the ceiling, mobs in the room, golem boss in the last room.
    static void RollRoomExtras(System.Random rng, CaveSegment room, bool isLast, CaveWorldLayout layout)
    {
        for (int i = 0; i < StalactitesPerRoom; i++)
        {
            layout.Items.Add(new CaveItemSpawn
            {
                Item = CaveItems.CaveItem.Stalactite,
                Position = RandomInRoom(rng, room, RoomHeight)
            });
        }

        for (int i = 0; i < MobsPerRoom; i++)
        {
            layout.Mobs.Add(new CaveMobSpawn
            {
                Mob = RoomMobs[rng.Next(RoomMobs.Length)],
                Position = RandomInRoom(rng, room, 0f)     // mobs stand on the floor
            });
        }

        if (isLast)
        {
            layout.Mobs.Add(new CaveMobSpawn { Mob = CaveMobs.MobType.GolemBoss, Position = room.Start });
        }
    }

    static CaveVec Along(CaveSegment t, float dist)
    {
        float len = t.Length;
        if (len <= 0.0001f) return t.Start;
        float f = dist / len;
        return new CaveVec(
            t.Start.X + (t.End.X - t.Start.X) * f,
            0f,
            t.Start.Z + (t.End.Z - t.Start.Z) * f);
    }

    static CaveVec RandomInRoom(System.Random rng, CaveSegment room, float y)
    {
        double half = room.Width / 2.0;
        float x = room.Start.X + (float)((rng.NextDouble() * 2 - 1) * half);
        float z = room.Start.Z + (float)((rng.NextDouble() * 2 - 1) * half);
        return new CaveVec(x, y, z);
    }
}
