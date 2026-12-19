using System;
using System.Collections.Generic;
using UnityEngine;

// LAORTICA / WORLD 2 - CAVE items and hazards.
// Sources: Notion "Моя гра" (Cave items) and "додаткові моби для печери" (cave items list).
//
// Parts:
//   CaveItems       MonoBehaviour on the player: bag, keys, eating, poison, throwing, armour, hazards
//   CaveItemRules   numbers and formulas, plain C#, testable
//
// Needs PlayerDatabase on the same object (or assign it in Inspector).
// ASSUME marks values that the notes do not give. Confirm them before shipping.

public class CaveItems : MonoBehaviour
{
    public enum CaveItem
    {
        Potion,         // eat: heals 100 HP
        Bone,           // falls from skeleton (40%); no use in notes
        Stalactite,     // may fall; picked up with 37% chance; damage not in notes
        Iron,           // thrown: 40 HP on hit; drops from golem and skeleton
        Stick,          // held: 10 HP, 0 against golem and skeleton
        SkeletonArmour, // equip with R: damage divided by 2.5
        SharpStone,     // thrown: 40 HP on hit
        Mold,           // eat: poison 1 HP per second for 1 minute
        MoldMushroom    // eat: poison 2 HP per second for 1 minute
    }

    // Keys. ASSUME: number keys select a slot, C eats/uses, R equips armour, F throws.
    public const KeyCode UseKey = KeyCode.C;
    public const KeyCode ArmourKey = KeyCode.R;
    public const KeyCode ThrowKey = KeyCode.F;
    public const int BagSlots = 9;

    public PlayerDatabase playerDb;
    public CaveItem[] bag = new CaveItem[BagSlots];
    public bool[] occupied = new bool[BagSlots];
    public int selectedSlot = 0;

    public bool ArmourEquipped { get; private set; }
    public bool PoisonActive { get { return poisonLeft > 0f; } }

    float poisonLeft;        // seconds left
    int poisonPerSecond;     // HP per second
    float poisonBuffer;      // fractional HP waiting to be applied

    void Update()
    {
        for (int i = 0; i < BagSlots; i++)
        {
            if (Input.GetKeyDown((KeyCode)((int)KeyCode.Alpha1 + i))) selectedSlot = i;
        }
        if (Input.GetKeyDown(UseKey)) UseSelected();
        if (Input.GetKeyDown(ArmourKey)) ToggleArmour();
        TickPoison(Time.deltaTime);
    }

    // ---------------- Bag ----------------

    // Every cave item can be taken into the hand (notes: "предмети можна брати в руки").
    public bool AddItem(CaveItem item)
    {
        for (int i = 0; i < BagSlots; i++)
        {
            if (occupied[i]) continue;
            bag[i] = item;
            occupied[i] = true;
            return true;
        }
        return false; // bag full
    }

    public bool RemoveSelected(out CaveItem item)
    {
        item = CaveItem.Potion;
        if (!occupied[selectedSlot]) return false;
        item = bag[selectedSlot];
        occupied[selectedSlot] = false;
        return true;
    }

    // ---------------- Eating ----------------

    // C key: eats potion, mold or mold mushroom. Other items cannot be eaten.
    public void UseSelected()
    {
        if (!occupied[selectedSlot]) return;
        CaveItem item = bag[selectedSlot];
        if (!CaveItemRules.IsEdible(item)) return;

        CaveItem eaten;
        RemoveSelected(out eaten);

        switch (item)
        {
            case CaveItem.Potion:
                if (playerDb != null) playerDb.Heal(CaveItemRules.PotionHeal);
                break;
            case CaveItem.Mold:
                StartPoison(CaveItemRules.MoldPoisonPerSecond, CaveItemRules.PoisonDuration);
                break;
            case CaveItem.MoldMushroom:
                StartPoison(CaveItemRules.MushroomPoisonPerSecond, CaveItemRules.PoisonDuration);
                break;
        }
    }

    // ASSUME: eating again refreshes the timer and uses the newest damage per second.
    public void StartPoison(int perSecond, float duration)
    {
        poisonPerSecond = perSecond;
        poisonLeft = duration;
    }

    // Applies poison damage over time. Poison ignores armour (ASSUME).
    public void TickPoison(float dt)
    {
        if (poisonLeft <= 0f || dt <= 0f) return;

        float step = Math.Min(dt, poisonLeft);
        poisonLeft -= step;
        poisonBuffer += poisonPerSecond * step;

        int whole = (int)poisonBuffer;
        if (whole > 0)
        {
            poisonBuffer -= whole;
            if (playerDb != null) playerDb.TakeDamage(whole);
        }

        // Float error can leave a tiny remainder; treat it as finished.
        if (poisonLeft < 0.001f)
        {
            poisonLeft = 0f;
            poisonBuffer = 0f;
        }
    }

    // ---------------- Throwing ----------------

    // F key: throws the selected item. Returns the damage if it hit, 0 if it missed.
    // ASSUME: a thrown item is lost whether it hits or misses.
    public int ThrowSelected(bool hit)
    {
        CaveItem item;
        if (!RemoveSelected(out item)) return 0;
        if (!hit) return 0;
        return CaveItemRules.ThrowDamage(item);
    }

    // ---------------- Melee and armour ----------------

    // Damage of a melee hit with the selected item. Empty hand or a non-weapon uses bare hands.
    public int MeleeDamageAgainst(CaveMobs.MobType target)
    {
        int bareHands = playerDb != null ? playerDb.GetBareHandsDamage() : 0;
        if (!occupied[selectedSlot]) return bareHands;
        CaveItem item = bag[selectedSlot];
        if (CaveItemRules.IsMeleeWeapon(item)) return CaveItemRules.StickDamageAgainst(target);
        return bareHands;
    }

    public void ToggleArmour()
    {
        if (ArmourEquipped)
        {
            ArmourEquipped = false;
            return;
        }
        for (int i = 0; i < BagSlots; i++)
        {
            if (occupied[i] && bag[i] == CaveItem.SkeletonArmour)
            {
                ArmourEquipped = true;
                return;
            }
        }
    }

    // Damage taken from mobs after armour. Every mob hit should go through this.
    public int ReceiveDamage(int incoming)
    {
        return CaveItemRules.ApplyArmour(incoming, ArmourEquipped);
    }

    // Called when the player lands on spikes (notes: 30 HP). Armour does not apply (ASSUME).
    public void OnLandedOnSpikes()
    {
        if (playerDb != null) playerDb.TakeDamage(CaveItemRules.SpikeFallDamage);
    }
}

// Plain C# numbers and formulas. No Unity calls.
public static class CaveItemRules
{
    public const int PotionHeal = 100;
    public const int IronThrowDamage = 40;
    public const int SharpStoneThrowDamage = 40;
    public const int StickDamage = 10;
    public const float ArmourDivisor = 2.5f;     // notes: armour reduces damage by factor 2.5
    public const int SpikeFallDamage = 30;       // notes: spikes take 30 HP when falling on them
    public const float StalactitePickUpChance = 0.37f;
    public const float SkeletonBoneChance = 0.4f;
    public const int MoldPoisonPerSecond = 1;    // notes: 1 HP per second
    public const int MushroomPoisonPerSecond = 2; // notes: 2 HP per second
    public const float PoisonDuration = 60f;     // notes: one minute

    public static bool IsEdible(CaveItems.CaveItem item)
    {
        return item == CaveItems.CaveItem.Potion
            || item == CaveItems.CaveItem.Mold
            || item == CaveItems.CaveItem.MoldMushroom;
    }

    public static bool IsMeleeWeapon(CaveItems.CaveItem item)
    {
        return item == CaveItems.CaveItem.Stick;
    }

    // Stick damage. Zero against golem and skeleton.
    public static int StickDamageAgainst(CaveMobs.MobType target)
    {
        bool immune = target == CaveMobs.MobType.Skeleton || target == CaveMobs.MobType.GolemBoss;
        return immune ? 0 : StickDamage;
    }

    // Damage of a thrown item on hit. Non-throwable items give 0.
    public static int ThrowDamage(CaveItems.CaveItem item)
    {
        switch (item)
        {
            case CaveItems.CaveItem.Iron: return IronThrowDamage;
            case CaveItems.CaveItem.SharpStone: return SharpStoneThrowDamage;
            default: return 0;
        }
    }

    // Incoming damage after armour. Rounds to the nearest whole HP.
    public static int ApplyArmour(int incoming, bool armourEquipped)
    {
        if (incoming <= 0) return 0;
        if (!armourEquipped) return incoming;
        return (int)Math.Round(incoming / ArmourDivisor, MidpointRounding.AwayFromZero);
    }

    public static bool StalactitePickedUp(System.Random rng)
    {
        return rng.NextDouble() < StalactitePickUpChance;
    }
}
