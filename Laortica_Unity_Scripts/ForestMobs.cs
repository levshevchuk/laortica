using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

// LAORTICA / WORLD 1 FOREST
// Each animal has ONLY sight: sight cone, distance and unobstructed ray.
// No smell, no invisible target chasing, no automatic roaming to locate enemies.
// The owl has the longest range ONLY at night (set isNight from your future day/night system).
public class ForestMobs : MonoBehaviour
{
    public enum MobType { Slime, Wolf, Bee, Deer, Squirrel, Cat, Dog, Mouse, Owl, Rabbit, SlimeBoss }
    public enum DogCommand { Follow, Sit, Attack, Fetch }
    [Serializable]
    public struct MobData
    {
        public int hp, damage; public bool aggressive;
        public MobData(int hp, int damage, bool aggressive)
        { this.hp = hp; this.damage = damage; this.aggressive = aggressive; }
    }

    [Header("Identity")]
    public MobType type;
    public int maxHP, currentHP, damage;
    public bool aggressive, isDead, isFed;
    [Header("Vision (no smell or tracking)")]
    public float sightDistance = 8f;
    [Range(1f, 360f)] public float viewAngle = 110f;
    public float owlNightSightDistance = 25f;
    public bool isNight; // Set by World 1 day/night controller on ALL mobs.
    public LayerMask visionBlockers = ~0;
    public float eyeHeight = 0.8f;
    [Header("Moving and battles")]
    public float movementSpeed = 2.5f, attackRange = 1.7f, attackCooldown = 1.5f;
    public Transform playerTarget;
    public PlayerStats playerStats;
    public ForestItems inventory;
    [Header("Animal companions")]
    public bool catFoodConfigured, dogFoodConfigured;
    public ForestItems.ForestItem catFood, dogFood;
    public GameObject redCollar;
    public DogCommand dogCommand = DogCommand.Follow;
    public float petFollowDistance = 2.7f;
    [Tooltip("World object thrown for Fetch; connect through item/drop mechanics.")]
    public Transform fetchingObject;
    [Tooltip("Optional object shown when dog carries a fetched item. If absent, a simple sphere is used.")]
    public GameObject fetchVisualPrefab;
    public Transform dogMouth;
    public float fetchThrowDistance = 5f;
    public bool allowDogFetch = true;
    [Header("Dog command menu")]
    public Camera interactionCamera;
    public float dogInteractionDistance = 4f;
    // Slot 10 bridge: not a full 10th inventory slot until ForestItems is upgraded.
    public bool slot10Occupied;
    public ForestItems.ForestItem slot10Item;
    [Tooltip("Only for future tenth slot; slots 1-9 are read from ForestItems.")]
    public string slot10ItemName;
    [Header("Optional Unity event hooks")]
    public UnityEvent onCatFed, onDogFed, onRabbitFed, onNightVisionGranted, onBossDefeated;
    public UnityEvent onDogFetch, onDogSit, onDogAttack;
    public GameObject openedCaveEntrance, closedCaveEntrance;
    [Header("Owl")]
    public Light playerNightVisionLight;
    public float nightVisionDuration = 60f;

    private static readonly HashSet<ForestMobs> living = new HashSet<ForestMobs>();
    private float nextAttack, nextVisionScan, nightVisionEnd;
    private ForestMobs selectedMobEnemy;
    private bool mouseDefendsAgainstCat, nightVisionGranted, showDogMenu, fetchingReturn;
    private bool hasAttackOrder;
    private int fetchSlot = -1;
    private ForestItems.ForestItem fetchedItem;
    private GameObject spawnedFetchVisual;
    private Rigidbody fetchBody;
    private ForestMobs orderedEnemy;
    private string dogMessage = "";

    public static MobData Defaults(MobType id)
    {
        switch (id)
        {
            case MobType.Slime: return new MobData(50, 30, true);
            case MobType.Wolf: return new MobData(150, 35, true);
            case MobType.Bee: return new MobData(25, 10, true);
            case MobType.Deer: return new MobData(200, 20, false);
            case MobType.Squirrel: return new MobData(75, 15, false);
            case MobType.Cat: return new MobData(150, 20, false);
            case MobType.Dog: return new MobData(170, 50, false);
            case MobType.Mouse: return new MobData(100, 20, true); // Only self-defense against cats.
            case MobType.Owl: return new MobData(125, 25, false);
            case MobType.Rabbit: return new MobData(50, 10, false);
            case MobType.SlimeBoss: return new MobData(300, 55, true);
            default: return new MobData(50, 10, false);
        }
    }
    void Awake()
    {
        MobData d = Defaults(type);
        maxHP = d.hp; currentHP = d.hp; damage = d.damage; aggressive = d.aggressive;
        if (playerStats == null && playerTarget != null) playerStats = playerTarget.GetComponent<PlayerStats>();
        if (playerStats == null) playerStats = FindObjectOfType<PlayerStats>();
        if (playerTarget == null && playerStats != null) playerTarget = playerStats.transform;
        if (inventory == null && playerStats != null) inventory = playerStats.GetComponent<ForestItems>();
        if (interactionCamera == null) interactionCamera = Camera.main;
        if (redCollar != null) redCollar.SetActive(false);
        if (type == MobType.Owl) sightDistance = 10f;
    }
    void OnEnable() { living.Add(this); }
    void OnDisable() { living.Remove(this); }
    void OnDestroy()
    {
        living.Remove(this);
        if (nightVisionGranted && playerNightVisionLight != null) playerNightVisionLight.enabled = false;
    }
    float CurrentSightRange() { return type == MobType.Owl && isNight ? owlNightSightDistance : sightDistance; }

    // A ray can hit the target collider or a child; scenery blocks sight.
    public bool CanSee(Transform target)
    {
        if (target == null || target == transform) return false;
        Vector3 origin = transform.position + Vector3.up * eyeHeight;
        Vector3 destination = target.position + Vector3.up * .6f;
        Vector3 delta = destination - origin;
        float distance = delta.magnitude;
        if (distance < .001f || distance > CurrentSightRange()) return false;
        if (Vector3.Angle(transform.forward, delta) > viewAngle * .5f) return false;
        // RaycastAll lets us ignore our own collider, while still respecting occlusion.
        RaycastHit[] hits = Physics.RaycastAll(origin, delta.normalized, distance,
            visionBlockers, QueryTriggerInteraction.Ignore);
        float nearest = float.MaxValue;
        Transform first = null;
        foreach (RaycastHit hit in hits)
        {
            if (hit.transform == transform || hit.transform.IsChildOf(transform)) continue;
            if (hit.distance < nearest) { nearest = hit.distance; first = hit.transform; }
        }
        return first == null || first == target || first.IsChildOf(target);
    }

    void Update()
    {
        if (isDead) return;
        if (nightVisionGranted && Time.time >= nightVisionEnd)
        {
            nightVisionGranted = false;
            if (playerNightVisionLight != null) playerNightVisionLight.enabled = false;
        }
        if (type == MobType.Dog && isFed) HandleDog();
        else if (type == MobType.Cat && isFed) FollowPlayer();

        // Dog left-click opens the panel, but only after feeding.
        if (type == MobType.Dog && isFed && Input.GetMouseButtonDown(0) && interactionCamera != null)
        {
            Ray ray = interactionCamera.ScreenPointToRay(Input.mousePosition);
            RaycastHit hit;
            if (Physics.Raycast(ray, out hit, dogInteractionDistance, ~0, QueryTriggerInteraction.Ignore) &&
                (hit.transform == transform || hit.transform.IsChildOf(transform)))
                showDogMenu = !showDogMenu;
        }
        if (type == MobType.Dog && isFed && Input.GetKeyDown(KeyCode.Alpha0)) selectedSlot10 = true;
        if (type == MobType.Dog && isFed &&
            (Input.GetKeyDown(KeyCode.Alpha1) || Input.GetKeyDown(KeyCode.Alpha2) ||
             Input.GetKeyDown(KeyCode.Alpha3) || Input.GetKeyDown(KeyCode.Alpha4) ||
             Input.GetKeyDown(KeyCode.Alpha5) || Input.GetKeyDown(KeyCode.Alpha6) ||
             Input.GetKeyDown(KeyCode.Alpha7) || Input.GetKeyDown(KeyCode.Alpha8) ||
             Input.GetKeyDown(KeyCode.Alpha9))) selectedSlot10 = false;
        if (Time.time < nextVisionScan) return;
        nextVisionScan = Time.time + .25f;
        UpdateVisibleTarget();
    }

    private void UpdateVisibleTarget()
    {
        selectedMobEnemy = null;
        MobType prey;
        if (NaturalPrey(type, out prey))
        {
            float best = float.MaxValue;
            foreach (ForestMobs other in living)
            {
                if (other == null || other.isDead || other == this || other.type != prey || !CanSee(other.transform)) continue;
                float sqr = (other.transform.position - transform.position).sqrMagnitude;
                if (sqr < best) { best = sqr; selectedMobEnemy = other; }
            }
        }
        if (type == MobType.Mouse && mouseDefendsAgainstCat && orderedEnemy != null &&
            !orderedEnemy.isDead && CanSee(orderedEnemy.transform)) selectedMobEnemy = orderedEnemy;

        if (type == MobType.Dog && isFed)
        {
            // An owner can order an attack on a visible hostile mob.
            float closest = float.MaxValue;
            foreach (ForestMobs other in living)
            {
                if (other == null || other == this || other.isDead || other.isFed ||
                    !other.aggressive || other.type == MobType.Mouse || !CanSee(other.transform)) continue;
                float sqr = (other.transform.position - transform.position).sqrMagnitude;
                if (sqr < closest) { closest = sqr; selectedMobEnemy = other; }
            }
            if (dogCommand == DogCommand.Attack && hasAttackOrder && orderedEnemy != null &&
                !orderedEnemy.isDead && CanSee(orderedEnemy.transform)) AttackVisibleMob(orderedEnemy);
            return;
        }
        if (selectedMobEnemy != null)
        {
            AttackVisibleMob(selectedMobEnemy);
            return;
        }
        if (type == MobType.Mouse || !aggressive) return;
        // Hostiles approach the player ONLY when visible, never from scent or last known location.
        if (playerTarget != null && CanSee(playerTarget))
            ApproachOrAttack(playerTarget, null);
    }

    private static bool NaturalPrey(MobType predator, out MobType prey)
    {
        switch (predator)
        {
            case MobType.Deer: prey = MobType.Wolf; return true;
            case MobType.Squirrel: prey = MobType.Cat; return true;
            case MobType.Cat: prey = MobType.Mouse; return true;
            default: prey = MobType.Slime; return false;
        }
    }
    private void AttackVisibleMob(ForestMobs target)
    { if (target != null && !target.isDead && CanSee(target.transform)) ApproachOrAttack(target.transform, target); }
    private void ApproachOrAttack(Transform goal, ForestMobs mob)
    {
        if (goal == null || !CanSee(goal)) return;
        float distance = Vector3.Distance(transform.position, goal.position);
        if (distance > attackRange) { StepTowards(goal.position); return; }
        if (Time.time < nextAttack) return;
        nextAttack = Time.time + Mathf.Max(.2f, attackCooldown);
        if (mob != null) mob.TakeDamage(damage, this);
        else if (playerStats != null)
        {
            ForestItems items = playerStats.GetComponent<ForestItems>();
            playerStats.TakeDamage(items != null ? items.ModifyIncomingDamage(damage) : damage);
        }
    }
    private void StepTowards(Vector3 goal)
    {
        Vector3 delta = goal - transform.position; delta.y = 0f;
        if (delta.sqrMagnitude < .05f) return;
        transform.rotation = Quaternion.RotateTowards(transform.rotation,
            Quaternion.LookRotation(delta.normalized), 240f * Time.deltaTime);
        transform.position += delta.normalized * Mathf.Min(movementSpeed * Time.deltaTime, delta.magnitude);
    }
    private void FollowPlayer()
    {
        if (playerTarget != null && Vector3.Distance(transform.position, playerTarget.position) > petFollowDistance)
            StepTowards(playerTarget.position);
    }
    private void HandleDog()
    {
        if (dogCommand == DogCommand.Sit) return;
        if (dogCommand == DogCommand.Attack && hasAttackOrder) return;
        if (dogCommand == DogCommand.Fetch && fetchingObject == null)
        {
            ReturnFetchedItem();
            dogCommand = DogCommand.Follow;
        }
        if (dogCommand == DogCommand.Fetch && fetchingObject != null)
        {
            if (!fetchingReturn)
            {
                StepTowards(fetchingObject.position);
                if (Vector3.Distance(transform.position, fetchingObject.position) <= 1.2f)
                {
                    fetchingReturn = true;
                    if (fetchBody != null) { fetchBody.isKinematic = true; fetchBody.velocity = Vector3.zero; }
                    if (fetchingObject != null)
                    {
                        fetchingObject.SetParent(dogMouth != null ? dogMouth : transform);
                        fetchingObject.localPosition = Vector3.up * 0.5f + Vector3.forward * 0.35f;
                    }
                }
            }
            else if (playerTarget != null)
            {
                StepTowards(playerTarget.position);
                if (Vector3.Distance(transform.position, playerTarget.position) <= petFollowDistance)
                {
                    ReturnFetchedItem();
                    dogCommand = DogCommand.Follow;
                    fetchingReturn = false;
                    onDogFetch?.Invoke();
                }
            }
            return;
        }
        if (dogCommand == DogCommand.Follow) FollowPlayer();
    }
    public void TakeDamage(int amount, ForestMobs attacker = null)
    {
        if (isDead || amount <= 0) return;
        currentHP = Mathf.Max(0, currentHP - amount);
        if (type == MobType.Mouse && attacker != null && attacker.type == MobType.Cat)
        { mouseDefendsAgainstCat = true; orderedEnemy = attacker; }
        if (currentHP <= 0) Die();
    }
    private void Die()
    {
        isDead = true;
        if (type == MobType.SlimeBoss)
        {
            if (closedCaveEntrance != null) closedCaveEntrance.SetActive(false);
            if (openedCaveEntrance != null) openedCaveEntrance.SetActive(true);
            onBossDefeated?.Invoke();
        }
        if (type == MobType.Dog && dogCommand == DogCommand.Fetch) ReturnFetchedItem();
        enabled = false;
    }
    public bool FeedRabbit(ForestItems items)
    {
        if (type != MobType.Rabbit || isDead || items == null || !items.FeedRabbit()) return false;
        isFed = true; onRabbitFed?.Invoke(); return true;
    }
    private bool ConsumeFood(ForestItems.ForestItem food)
    {
        if (inventory == null) return false;
        for (int i = 0; i < inventory.occupiedSlots.Length; i++)
            if (inventory.occupiedSlots[i] && inventory.itemsInSlots[i] == food)
            { inventory.occupiedSlots[i] = false; return true; }
        return false;
    }
    public bool FeedCat()
    {
        if (type != MobType.Cat || isDead || !catFoodConfigured || !ConsumeFood(catFood)) return false;
        isFed = true;
        if (redCollar != null) redCollar.SetActive(true);
        onCatFed?.Invoke(); return true;
    }
    public bool FeedDog()
    {
        if (type != MobType.Dog || isDead || !dogFoodConfigured || !ConsumeFood(dogFood)) return false;
        isFed = true; dogCommand = DogCommand.Follow; onDogFed?.Invoke(); return true;
    }
    public bool GiveNightVision()
    {
        if (type != MobType.Owl || isDead) return false;
        nightVisionGranted = true; nightVisionEnd = Time.time + Mathf.Max(0f, nightVisionDuration);
        if (playerNightVisionLight != null) playerNightVisionLight.enabled = true;
        onNightVisionGranted?.Invoke(); return true;
    }
    // Original ForestItems has 9 slots. Zero selects extension slot 10 here.
    // Upgrading ForestItems to 10 native slots is still recommended.
    private bool TryGetSelectedFood(out ForestItems.ForestItem item, out int index)
    {
        item = default(ForestItems.ForestItem);
        index = selectedSlot10 ? 9 : (inventory != null ? inventory.selectedSlot : -1);
        if (index == 9)
        {
            if (!slot10Occupied) return false;
            item = slot10Item; return true;
        }
        if (inventory == null || index < 0 || index >= inventory.occupiedSlots.Length || !inventory.occupiedSlots[index]) return false;
        item = inventory.itemsInSlots[index]; return true;
    }
    private bool selectedSlot10;
    private bool IsUkrainian()
    { return PlayerPrefs.GetString("Language", "English") == "Ukrainian"; }
    private void ReturnFetchedItem()
    {
        // Recover the selected item even if the dog was interrupted or defeated.
        if (fetchSlot >= 0)
        {
            if (fetchSlot == 9) { slot10Item = fetchedItem; slot10Occupied = true; }
            else if (inventory != null && fetchSlot >= 0 && fetchSlot < inventory.occupiedSlots.Length && !inventory.occupiedSlots[fetchSlot])
            {
                inventory.itemsInSlots[fetchSlot] = fetchedItem;
                inventory.occupiedSlots[fetchSlot] = true;
            }
            else
            {
                // If the original slot was filled during the run, keep item in world.
                if (spawnedFetchVisual != null)
                {
                    spawnedFetchVisual.transform.SetParent(null);
                    spawnedFetchVisual.transform.position = playerTarget != null ? playerTarget.position + playerTarget.forward : transform.position;
                    Destroy(spawnedFetchVisual, 30f);
                    spawnedFetchVisual = null;
                }
            }
        }
        if (spawnedFetchVisual != null) Destroy(spawnedFetchVisual);
        spawnedFetchVisual = null;
        fetchingObject = null;
        fetchBody = null;
        fetchSlot = -1;
    }
    public bool CommandFetch()
    {
        if (type != MobType.Dog || !isFed || !allowDogFetch || dogCommand == DogCommand.Fetch) return false;
        ForestItems.ForestItem chosen;
        int chosenSlot;
        if (!TryGetSelectedFood(out chosen, out chosenSlot))
        {
            dogMessage = IsUkrainian() ?
                "Знову перевірте цей слот інвентаря, бо якщо в ньому нічого нема, команда не спрацює." :
                "Check this inventory slot again: the command cannot work if it is empty.";
            return false;
        }
        if (playerTarget == null)
        {
            dogMessage = IsUkrainian() ? "Гравця не знайдено." : "Player not found.";
            return false;
        }
        fetchedItem = chosen;
        fetchSlot = chosenSlot;
        if (fetchSlot == 9) slot10Occupied = false;
        else inventory.occupiedSlots[fetchSlot] = false;
        Vector3 place = playerTarget.position + playerTarget.forward * Mathf.Max(2f, fetchThrowDistance);
        if (fetchVisualPrefab != null) spawnedFetchVisual = Instantiate(fetchVisualPrefab, place, Quaternion.identity);
        else
        {
            spawnedFetchVisual = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            spawnedFetchVisual.transform.position = place;
            spawnedFetchVisual.transform.localScale = Vector3.one * 0.4f;
        }
        spawnedFetchVisual.name = "Fetch: " + fetchedItem;
        fetchBody = spawnedFetchVisual.GetComponent<Rigidbody>();
        fetchingObject = spawnedFetchVisual.transform;
        fetchingReturn = false;
        dogCommand = DogCommand.Fetch;
        dogMessage = "";
        return true;
    }
    // Compatibility for scripts calling the earlier signature.
    public bool CommandFetch(Transform ignoredWorldObject) { return CommandFetch(); }
    public void SelectTenthSlot() { selectedSlot10 = true; }
    public void SelectRegularSlot() { selectedSlot10 = false; }
    public void CommandSit()
    { if (type == MobType.Dog && isFed) { dogCommand = DogCommand.Sit; hasAttackOrder = false; onDogSit?.Invoke(); } }
    public void CommandFollow()
    { if (type == MobType.Dog && isFed) { dogCommand = DogCommand.Follow; hasAttackOrder = false; } }
    public bool CommandAttack(ForestMobs enemy)
    {
        if (type != MobType.Dog || !isFed || enemy == null || enemy.isDead || !CanSee(enemy.transform)) return false;
        orderedEnemy = enemy; hasAttackOrder = true; dogCommand = DogCommand.Attack; onDogAttack?.Invoke(); return true;
    }
    // Simple working panel; enemy or thrown pickup must be passed by your interaction system.
    void OnGUI()
    {
        if (type != MobType.Dog || !isFed || !showDogMenu) return;
        Rect area = new Rect(20f, 50f, 340f, 235f);
        GUILayout.BeginArea(area, GUI.skin.box);
        GUILayout.Label(IsUkrainian() ? "Команди песика" : "Dog commands");
        if (GUILayout.Button(IsUkrainian() ? "Сидіти" : "Sit")) CommandSit();
        if (GUILayout.Button(IsUkrainian() ? "За мною" : "Follow")) CommandFollow();
        if (GUILayout.Button(IsUkrainian() ? "Фас" : "Attack"))
        {
            ForestMobs enemy = selectedMobEnemy;
            if (!CommandAttack(enemy)) dogMessage = IsUkrainian() ? "Немає ворога в полі зору." : "No enemy in sight.";
        }
        if (GUILayout.Button(IsUkrainian() ? "Апорт" : "Fetch")) CommandFetch();
        if (!string.IsNullOrEmpty(dogMessage)) GUILayout.Label(dogMessage);
        if (GUILayout.Button(IsUkrainian() ? "Закрити" : "Close")) showDogMenu = false;
        GUILayout.EndArea();
    }
}
