using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

// Laortica - Forest item definitions and item/effect gameplay.
// Attach to the player. Assign PlayerStats and (optionally) UI/events in Inspector.
// This script does not spawn trees, mushrooms, models, or houses.
public class ForestItems : MonoBehaviour
{
    public enum ForestItem
    {
        Apple, Carrot, Redcurrant, MagicalRing, Bow, Arrow, Sword, Armour, MagicCrystal, MagicalBook,
        FlyAgaric, DeathCap, RedFlyAgaric, PantherCap, FalseHoneyFungus, DevilsBolete,
        PlushWebcap, FalseChanterelle, TubularMushroom, BrownRedLepiota, TigerTricholoma,
        Blusher, BitterBolete, Chanterelle, HoneyFungus, PorciniSmall, PorciniMedium,
        PorciniLarge, BirchBolete, AspenBolete, SlipperyJack, BayBolete, Morel,
        ParasolLarge, ParasolSmall, Puffball, BruisingBolete, ChickenOfTheWoods,
        Russula, SaffronMilkCap, FieldMushroom
    }

    [Serializable]
    public class ItemDefinition
    {
        public ForestItem id;
        public string displayName;
        public bool dangerous;
        public int healHP;
        public int immediateDamage;
        [TextArea] public string spawnLocation;
        [TextArea] public string notes;
        public ItemDefinition(ForestItem item, string name, int heal, int damage, bool poison, string location, string description = "")
        {
            id = item; displayName = name; healHP = heal; immediateDamage = damage;
            dangerous = poison; spawnLocation = location; notes = description;
        }
    }

    [Header("References")]
    public PlayerStats player;
    public Image crystalGreenBar; // Filled Image, fillAmount 1 -> 0 in five minutes.
    [Header("Inventory")]
    [Tooltip("Inventory slots 1-9. Press a number and then C to eat/use the selected item.")]
    public ForestItem[] itemsInSlots = new ForestItem[9];
    public bool[] occupiedSlots = new bool[9];
    public int selectedSlot = -1;
    [Header("Balance")]
    public int magicRingBonusHP = 70;
    public int magicRingFireCharges = 3;
    public int bowArrowDamage = 10;
    public int swordDamage = 40;
    public int magicBookSwordBonus = 30;
    public int armourMaxHits = 7;
    [Tooltip("2 means halved damage; 3 means one third. Set in Inspector.")]
    [Range(2, 3)] public int armourDamageDivisor = 2;
    [Header("On-screen status effects (hook your visual effects here)")]
    public UnityEvent onGreenPoisonEdges;
    public UnityEvent onBlackScreenThreeSeconds;
    public UnityEvent onRedForestHallucination;
    public UnityEvent onBlueForestHallucination;
    public UnityEvent onBlackWorldHallucination;
    public UnityEvent onFrozenFireMonsterHallucination;
    public UnityEvent onMulticolourGiantHallucination;
    public UnityEvent onBlurScreen;
    public UnityEvent onDoubleVision;
    public UnityEvent onScreenShake;
    public UnityEvent onFallOver;
    public UnityEvent onPoisonVisualsEnd;

    [Header("Runtime status (read from your movement/combat scripts)")]
    public bool armourEquipped;
    public int armourHitsLeft;
    public bool ringEquipped;
    public int fireChargesLeft;
    public bool crystalEquipped;
    public float crystalSecondsLeft;
    public bool poisoned;
    public bool cannotJump;
    public bool forcedProne;
    public bool controlsDisrupted;
    public float moveSpeedMultiplier = 1f;
    public float sprintSpeedMultiplier = 1f;
    public float attackDamageMultiplier = 1f;
    public float staminaRecoveryMultiplier = 1f;
    public float crystalDuration = 300f;
    public int arrows;
    public bool bowEquipped;
    public bool swordEquipped;
    public bool swordUpgraded;

    public List<ItemDefinition> definitions = new List<ItemDefinition>();
    private readonly List<Coroutine> activeEffects = new List<Coroutine>();
    private int parasolsEaten;
    private bool debtToFood;
    private bool bitterNeedsWater;
    private bool bitterNeedsReliefFood;
    private int poisonEffectCount;
    private Coroutine crystalRoutine;

    void Awake()
    {
        if (player == null) player = GetComponent<PlayerStats>();
        BuildDefinitions();
        RefreshCrystalBar();
    }

    void Update()
    {
        for (int key = 1; key <= 9; key++)
        {
            if (Input.GetKeyDown((KeyCode)((int)KeyCode.Alpha0 + key))) selectedSlot = key - 1;
        }
        if (Input.GetKeyDown(KeyCode.C)) UseSelectedSlot();
    }

    // These are designer-authored spawn weights, NOT real-world botanical probabilities.
    // Use them in a later world-generation system; no automatic spawning happens here.
    public void BuildDefinitions()
    {
        definitions.Clear();
        Add(ForestItem.Apple, "Apple", 60, 0, false, "70% on apple tree; 30% on ground near tree");
        Add(ForestItem.Carrot, "Carrot", 60, 0, false, "Spawn location not specified", "Eat for 60 HP or feed a rabbit");
        Add(ForestItem.Redcurrant, "Redcurrant", 40, 0, false, "65% bush; 35% ground");
        Add(ForestItem.MagicalRing, "Magical Ring", 0, 0, false, "Forest loot", "+70 maximum/current HP; three fire shots");
        Add(ForestItem.Bow, "Bow", 0, 0, false, "Forest loot", "Requires arrow: 10 damage");
        Add(ForestItem.Arrow, "Arrow", 0, 0, false, "Forest loot", "Bow ammunition; not a melee weapon");
        Add(ForestItem.Sword, "Sword", 0, 0, false, "Forest loot", "40 damage; 70 with magic book");
        Add(ForestItem.Armour, "Armour", 0, 0, false, "Forest loot", "Divides incoming damage by 2 or 3; breaks after 7 hits");
        Add(ForestItem.MagicCrystal, "Magic Crystal", 0, 0, false, "Forest loot", "Five minutes of invulnerability; green draining bar");
        Add(ForestItem.MagicalBook, "Magical Book", 0, 0, false, "Forest loot", "Adds 30 sword damage");
        Add(ForestItem.FlyAgaric, "Fly agaric", 0, 50, true, "Forest floor", "Poison: 30s, 3 HP/s");
        Add(ForestItem.DeathCap, "Death cap", 0, 75, true, "Forest floor", "Delayed weakness; late damage");
        Add(ForestItem.RedFlyAgaric, "Red fly agaric", 0, 50, true, "Forest floor", "Uses fly agaric profile until separate rules are specified");
        Add(ForestItem.PantherCap, "Panther cap", 0, 80, true, "Forest floor", "60s at 5 HP/s; hallucination 25s");
        Add(ForestItem.FalseHoneyFungus, "False honey fungus", 0, 70, true, "Forest floor", "Knockdown and 2 HP/s until normal food");
        Add(ForestItem.DevilsBolete, "Devil's bolete", 0, 30, true, "Forest floor", "15s to consume relief food or water");
        Add(ForestItem.PlushWebcap, "Plush webcap", 0, 0, true, "Forest floor", "Four-minute delay, then continuous 2 HP/s");
        Add(ForestItem.FalseChanterelle, "False chanterelle", 0, 0, true, "Forest floor", "One minute of sway, half attack, -30% speed");
        Add(ForestItem.TubularMushroom, "Tubular mushroom", 0, 0, true, "Forest floor", "Effect not yet specified by designer");
        Add(ForestItem.BrownRedLepiota, "Brown-red lepiota", 0, 40, true, "Forest floor", "120s at 2 HP/s; screen shake; -25% stamina recovery");
        Add(ForestItem.TigerTricholoma, "Tiger tricholoma", 0, 0, true, "Forest floor", "-15% speed; hallucination; duration not specified");
        Add(ForestItem.Blusher, "Grey-pink fly agaric", 0, 0, true, "Forest floor", "30s dizziness, double vision, falling, no jump");
        Add(ForestItem.BitterBolete, "Bitter bolete", 0, 0, true, "Forest floor", "Water required; damage begins after 35s if untreated");
        Add(ForestItem.Chanterelle, "Chanterelle", 60, 0, false, "Forest floor");
        Add(ForestItem.HoneyFungus, "Honey fungus", 70, 0, false, "Forest floor");
        Add(ForestItem.PorciniSmall, "Small porcini", 60, 0, false, "Porcini size: 50% small");
        Add(ForestItem.PorciniMedium, "Medium porcini", 75, 0, false, "Porcini size: 30% medium");
        Add(ForestItem.PorciniLarge, "Large porcini", 90, 0, false, "Porcini size: 20% large");
        Add(ForestItem.BirchBolete, "Birch bolete", 70, 0, false, "Only under birch");
        Add(ForestItem.AspenBolete, "Aspen bolete", 60, 0, false, "Under aspen, poplar, birch");
        Add(ForestItem.SlipperyJack, "Slippery jack", 80, 0, false, "Forest floor");
        Add(ForestItem.BayBolete, "Bay bolete", 70, 0, false, "Forest floor");
        Add(ForestItem.Morel, "Edible morel", 70, 0, false, "Often under pine and oak (Laortica rules)");
        Add(ForestItem.ParasolLarge, "Large variegated parasol", 80, 0, false, "Forest floor; wide cap");
        Add(ForestItem.ParasolSmall, "Small-cap parasol", 0, 0, true, "Forest floor; small cap", "Consecutive servings escalate poisoning");
        Add(ForestItem.Puffball, "Puffball", 80, 0, false, "Rare, concealed in leaf litter");
        Add(ForestItem.BruisingBolete, "Bruising bolete", 80, 0, false, "Rare, under oak, pine, poplar");
        Add(ForestItem.ChickenOfTheWoods, "Sulphur-yellow polypore", 60, 0, false, "On oak, willow, poplar, beech, linden, aspen trunks");
        Add(ForestItem.Russula, "Russula", 70, 0, false, "Under spruce, birch, oak, pine");
        Add(ForestItem.SaffronMilkCap, "Saffron milk cap", 80, 0, false, "80% pine; 20% spruce");
        Add(ForestItem.FieldMushroom, "Field mushroom", 75, 0, false, "50% clearing; 25% meadow; 15% forest edge; 10% near trees");
    }

    private void Add(ForestItem id, string name, int healing, int damage, bool danger, string place, string note = "")
    { definitions.Add(new ItemDefinition(id, name, healing, damage, danger, place, note)); }

    public ItemDefinition GetDefinition(ForestItem item) { return definitions.Find(d => d.id == item); }

    public bool PutInSlot(int oneBasedSlot, ForestItem id)
    {
        int slot = oneBasedSlot - 1;
        if (slot < 0 || slot >= occupiedSlots.Length) return false;
        itemsInSlots[slot] = id; occupiedSlots[slot] = true;
        return true;
    }

    public bool UseSelectedSlot()
    {
        if (selectedSlot < 0 || selectedSlot >= occupiedSlots.Length || !occupiedSlots[selectedSlot]) return false;
        ForestItem id = itemsInSlots[selectedSlot];
        if (!UseItem(id)) return false;
        occupiedSlots[selectedSlot] = false;
        return true;
    }

    public bool UseItem(ForestItem id)
    {
        ItemDefinition item = GetDefinition(id);
        if (item == null || player == null) return false;
        if (id == ForestItem.MagicalRing) { EquipRing(); return true; }
        if (id == ForestItem.Armour) { EquipArmour(); return true; }
        if (id == ForestItem.MagicCrystal) { ActivateCrystal(); return true; }
        if (id == ForestItem.MagicalBook) { return UseMagicBook(); }
        if (id == ForestItem.Bow) { bowEquipped = true; return true; }
        if (id == ForestItem.Sword) { swordEquipped = true; return true; }
        if (id == ForestItem.Arrow) { arrows++; return true; }
        if (id == ForestItem.TubularMushroom) { Debug.LogWarning("Tubular mushroom effects not specified."); return false; }
        if (item.healHP > 0)
        {
            player.Heal(item.healHP);
            // Ordinary food ends the 'false honey fungus' ongoing effect.
            debtToFood = false;
            if (id == ForestItem.SlipperyJack || id == ForestItem.Chanterelle || id == ForestItem.HoneyFungus)
                bitterNeedsReliefFood = false;
        }
        Hurt(item.immediateDamage);
        ApplyMushroomEffect(id);
        return true;
    }

    private void Hurt(int amount)
    {
        if (amount > 0 && crystalSecondsLeft <= 0f && player != null) player.TakeDamage(amount);
    }

    public int ModifyIncomingDamage(int incoming)
    {
        if (crystalSecondsLeft > 0) return 0;
        if (!armourEquipped) return Mathf.Max(0, incoming);
        int damage = Mathf.Max(0, incoming) / armourDamageDivisor;
        armourHitsLeft--;
        if (armourHitsLeft <= 0) armourEquipped = false;
        return damage;
    }

    public void EquipArmour() { armourEquipped = true; armourHitsLeft = armourMaxHits; }
    public void EquipRing()
    {
        if (ringEquipped || player == null) return;
        ringEquipped = true; fireChargesLeft = magicRingFireCharges;
        player.maxHP += magicRingBonusHP; player.Heal(magicRingBonusHP);
    }
    public bool ShootFire()
    {
        if (!ringEquipped || fireChargesLeft <= 0) return false;
        fireChargesLeft--;
        // Fire projectile and hit detection must be supplied by combat system.
        return true;
    }
    public bool ShootArrow()
    {
        if (!bowEquipped || arrows <= 0) return false;
        arrows--;
        // Call target.TakeDamage(bowArrowDamage) from your combat hit detection.
        return true;
    }
    public int GetSwordDamage() { return Mathf.RoundToInt((swordDamage + (swordUpgraded ? magicBookSwordBonus : 0)) * attackDamageMultiplier); }
    public bool UseMagicBook()
    {
        if (!swordEquipped || swordUpgraded) return false;
        swordUpgraded = true; return true;
    }
    public void ActivateCrystal()
    {
        crystalEquipped = true;
        crystalSecondsLeft = crystalDuration;
        if (crystalRoutine != null) StopCoroutine(crystalRoutine);
        crystalRoutine = StartCoroutine(CrystalCountdown());
    }
    private IEnumerator CrystalCountdown()
    {
        while (crystalSecondsLeft > 0f)
        {
            crystalSecondsLeft = Mathf.Max(0f, crystalSecondsLeft - Time.deltaTime);
            RefreshCrystalBar();
            yield return null;
        }
        crystalEquipped = false; crystalRoutine = null;
    }
    private void RefreshCrystalBar()
    {
        if (crystalGreenBar != null) crystalGreenBar.fillAmount = crystalDuration > 0 ? Mathf.Clamp01(crystalSecondsLeft / crystalDuration) : 0;
    }

    public void DrinkWater() { bitterNeedsWater = false; bitterNeedsReliefFood = false; }

    private void ApplyMushroomEffect(ForestItem id)
    {
        switch (id)
        {
            case ForestItem.FlyAgaric:
            case ForestItem.RedFlyAgaric: RunEffect(DamageOverTime(30f, 3, () => true, true)); break;
            case ForestItem.DeathCap: RunEffect(DeathCapEffect()); break;
            case ForestItem.PantherCap:
                RunEffect(DamageOverTime(60f, 5, () => true, true));
                onGreenPoisonEdges?.Invoke(); onBlackScreenThreeSeconds?.Invoke();
                int roll = UnityEngine.Random.Range(0, 100);
                if (roll < 60) onRedForestHallucination?.Invoke();
                else if (roll < 90) onBlueForestHallucination?.Invoke();
                else onBlackWorldHallucination?.Invoke();
                RunEffect(VisualEndAfter(25f)); break;
            case ForestItem.FalseHoneyFungus:
                debtToFood = true; forcedProne = true; onFallOver?.Invoke();
                RunEffect(DamageOverTime(0, 2, () => debtToFood, true)); break;
            case ForestItem.DevilsBolete:
                bitterNeedsReliefFood = true; RunEffect(DevilsBoleteEffect()); break;
            case ForestItem.PlushWebcap: RunEffect(WebcapEffect()); break;
            case ForestItem.FalseChanterelle: RunEffect(FalseChanterelleEffect()); break;
            case ForestItem.BrownRedLepiota:
                RunEffect(DamageOverTime(120, 2, () => true, true)); RunEffect(StaminaDebuff(120, .75f));
                onScreenShake?.Invoke(); break;
            case ForestItem.TigerTricholoma:
                moveSpeedMultiplier = Mathf.Min(moveSpeedMultiplier, .85f); controlsDisrupted = true;
                if (UnityEngine.Random.value < .70f) onFrozenFireMonsterHallucination?.Invoke();
                else onMulticolourGiantHallucination?.Invoke();
                // Duration deliberately left open because documentation does not define it.
                break;
            case ForestItem.Blusher: RunEffect(BlusherEffect()); break;
            case ForestItem.BitterBolete:
                bitterNeedsWater = true; RunEffect(BitterBoleteEffect()); break;
            case ForestItem.ParasolSmall: EatSmallParasol(); break;
        }
    }

    private void RunEffect(IEnumerator routine) { activeEffects.Add(StartCoroutine(routine)); }

    private IEnumerator DamageOverTime(float seconds, int hpPerSecond, Func<bool> condition, bool poison)
    {
        if (poison) { poisonEffectCount++; poisoned = true; }
        float passed = 0f;
        while ((seconds <= 0f || passed < seconds) && condition())
        {
            yield return new WaitForSeconds(1f);
            passed += 1f;
            if (condition()) Hurt(hpPerSecond);
        }
        if (poison) { poisonEffectCount = Mathf.Max(0, poisonEffectCount - 1); poisoned = poisonEffectCount > 0; }
    }

    private IEnumerator DeathCapEffect()
    {
        yield return new WaitForSeconds(120f);
        sprintSpeedMultiplier = Mathf.Min(sprintSpeedMultiplier, .5f);
        yield return new WaitForSeconds(60f);
        sprintSpeedMultiplier = 1f;
        yield return new WaitForSeconds(120f);
        // Documentation specifies a 90-second late phase at 5 HP per interval;
        // here 5 HP per second is the chosen gameplay interpretation.
        yield return DamageOverTime(90f, 5, () => true, true);
    }
    private IEnumerator DevilsBoleteEffect()
    {
        yield return new WaitForSeconds(15f);
        if (!bitterNeedsReliefFood) yield break;
        forcedProne = true; onFallOver?.Invoke();
        yield return DamageOverTime(60, 2, () => bitterNeedsReliefFood, true);
        forcedProne = false; bitterNeedsReliefFood = false;
    }
    private IEnumerator WebcapEffect()
    {
        yield return new WaitForSeconds(240f);
        yield return DamageOverTime(0f, 2, () => true, true); // Continuous until death/session end.
    }
    private IEnumerator FalseChanterelleEffect()
    {
        controlsDisrupted = true;
        moveSpeedMultiplier = Mathf.Min(moveSpeedMultiplier, .7f);
        attackDamageMultiplier = Mathf.Min(attackDamageMultiplier, .5f);
        yield return new WaitForSeconds(60f);
        controlsDisrupted = false; moveSpeedMultiplier = 1f; attackDamageMultiplier = 1f;
    }
    private IEnumerator StaminaDebuff(float seconds, float multiplier)
    {
        staminaRecoveryMultiplier = Mathf.Min(staminaRecoveryMultiplier, multiplier);
        yield return new WaitForSeconds(seconds);
        staminaRecoveryMultiplier = 1f;
    }
    private IEnumerator BlusherEffect()
    {
        cannotJump = true; controlsDisrupted = true;
        onDoubleVision?.Invoke(); onFallOver?.Invoke();
        yield return new WaitForSeconds(30f);
        cannotJump = false; controlsDisrupted = false; onPoisonVisualsEnd?.Invoke();
    }
    private IEnumerator BitterBoleteEffect()
    {
        yield return new WaitForSeconds(35f);
        if (bitterNeedsWater) yield return DamageOverTime(0f, 2, () => bitterNeedsWater, true);
    }
    private IEnumerator VisualEndAfter(float seconds)
    {
        yield return new WaitForSeconds(seconds);
        onPoisonVisualsEnd?.Invoke();
    }
    private void EatSmallParasol()
    {
        parasolsEaten++;
        if (parasolsEaten == 1)
        {
            Hurt(25); RunEffect(DamageOverTime(30, 1, () => true, true));
        }
        else if (parasolsEaten <= 3)
        {
            Hurt(60); RunEffect(DamageOverTime(60, 1, () => true, true));
            RunEffect(TemporarySlow(60f, .8f));
        }
        else if (parasolsEaten >= 5)
        {
            Hurt(150); onBlurScreen?.Invoke();
            if (UnityEngine.Random.value < .70f && player != null) player.TakeDamage(player.currentHP);
        }
        // The 4th mushroom is unspecified by the design document; no extra effect assigned.
    }
    private IEnumerator TemporarySlow(float seconds, float multiplier)
    {
        moveSpeedMultiplier = Mathf.Min(moveSpeedMultiplier, multiplier);
        yield return new WaitForSeconds(seconds);
        moveSpeedMultiplier = 1f;
    }
    
    public bool FeedRabbit()
    {
        for (int i = 0; i < occupiedSlots.Length; i++)
        {
            if (occupiedSlots[i] &&
                itemsInSlots[i] == ForestItem.Carrot)
            {
                occupiedSlots[i] = false;
                Debug.Log("Rabbit has been fed a carrot!");
                return true;
            }
        }

        return false;
    }
}
