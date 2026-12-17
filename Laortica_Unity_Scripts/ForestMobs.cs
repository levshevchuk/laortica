using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.AI;

// LAORTICA / WORLD 1 - FOREST. One script for all 11 mob types.
// Configure via Inspector. Day/night SYSTEM is NOT here: an external script sets isNight.
// Uses ForestItems (original enum ForestItem, occupiedSlots, itemsInSlots, FeedRabbit)
// and PlayerStats (TakeDamage) from the existing project.
public class ForestMobs : MonoBehaviour
{
    public enum MobType { Slime, Wolf, Bee, Deer, Squirrel, Cat, Dog, Mouse, Owl, Rabbit, SlimeBoss }
    public enum DogMode { Follow, Sit, Attack, Fetch }
    public struct Stats
    {
        public int hp, damage; public bool hostile;
        public Stats(int h, int d, bool a) { hp = h; damage = d; hostile = a; }
    }
    public static Stats GetStats(MobType m)
    {
        switch (m)
        {
            case MobType.Slime: return new Stats(50, 30, true);
            case MobType.Wolf: return new Stats(150, 35, true);
            case MobType.Bee: return new Stats(25, 10, true);
            case MobType.Deer: return new Stats(200, 20, false);
            case MobType.Squirrel: return new Stats(75, 15, false);
            case MobType.Cat: return new Stats(150, 20, false);
            case MobType.Dog: return new Stats(170, 50, false);
            case MobType.Mouse: return new Stats(100, 20, true); // Defends only against cat.
            case MobType.Owl: return new Stats(125, 25, false);
            case MobType.Rabbit: return new Stats(50, 10, false);
            case MobType.SlimeBoss: return new Stats(300, 55, true);
            default: return new Stats(50, 10, false);
        }
    }

    [Header("Identity")]
    public MobType type;
    public int maxHP, currentHP, damage;
    public bool hostile, isDead, isFed;
    [Header("Eyesight only. Night state supplied by another script")]
    public bool isNight;
    public float sightRange = 8f;
    public float owlNightRange = 30f;
    [Range(1, 360)] public float fieldOfView = 110f;
    public float eyeHeight = 0.8f;
    public LayerMask sightAndObstacleLayers = ~0;
    [Header("Movement")]
    public float speed = 2.5f, attackRange = 1.7f, attackCooldown = 1.5f;
    public float bodyRadius = 0.35f;
    public float followDistance = 2.5f;
    public Transform player;
    public PlayerStats playerStats;
    public ForestItems playerInventory;
    [Header("Feeding (set food types in Inspector)")]
    public bool catFoodSet, dogFoodSet;
    public ForestItems.ForestItem catFood, dogFood;
    public GameObject redCatCollar;
    [Header("Dog commands")]
    public DogMode dogMode = DogMode.Follow;
    public Camera playerCamera;
    public float clickDistance = 4f;
    public GameObject fetchVisualPrefab;
    public Transform dogMouth;
    public float fetchDropDistance = 5f;
    [Tooltip("10th slot bridge for apportioning. ForestItems itself only supports 1-9.")]
    public bool tenthOccupied;
    public ForestItems.ForestItem tenthItem;
    [Header("Owl and boss")]
    public Light nightVisionPlayerLight;
    public float nightVisionDuration = 60f;
    public GameObject closedCaveEntrance, openCaveEntrance;
    [Header("Events for animation/audio")]
    public UnityEvent onCatFed, onDogFed, onRabbitFed, onOwlVision, onBossDefeated;
    public UnityEvent onSit, onAttackCommand, onFetchFinished;

    private static readonly HashSet<ForestMobs> activeMobs = new HashSet<ForestMobs>();
    private float nextAttack, nextScan, owlVisionUntil;
    private Transform movingTarget;
    private ForestMobs mobTarget, retaliateCat, dogAttackTarget;
    private bool owlVisionOn, dogPanelOpen, selectedTenth, fetchReturning;
    private GameObject fetchedWorldObject;
    private ForestItems.ForestItem fetchedItem;
    private int fetchedSlot = -1;
    private string panelMessage = "";
    private CharacterController characterController;
    private NavMeshAgent navAgent;
    private static readonly Dictionary<GameObject, ForestItems.ForestItem> droppedFetchItems =
        new Dictionary<GameObject, ForestItems.ForestItem>();
    public float pickupDistance = 3f;
    public KeyCode pickupKey = KeyCode.E;
    private float nextPathUpdate;

    void Awake()
    {
        Stats data = GetStats(type);
        maxHP = data.hp; currentHP = data.hp; damage = data.damage; hostile = data.hostile;
        characterController = GetComponent<CharacterController>();
        navAgent = GetComponent<NavMeshAgent>();
        if (playerStats == null && player != null) playerStats = player.GetComponent<PlayerStats>();
        if (playerStats == null) playerStats = FindObjectOfType<PlayerStats>();
        if (player == null && playerStats != null) player = playerStats.transform;
        if (playerInventory == null && playerStats != null) playerInventory = playerStats.GetComponent<ForestItems>();
        if (playerCamera == null) playerCamera = Camera.main;
        if (redCatCollar != null) redCatCollar.SetActive(isFed && type == MobType.Cat);
    }
    void OnEnable() { activeMobs.Add(this); }
    void OnDisable() { activeMobs.Remove(this); }
    void OnDestroy()
    {
        activeMobs.Remove(this);
        if (owlVisionOn && nightVisionPlayerLight != null) nightVisionPlayerLight.enabled = false;
    }
    public float ActualSightRange() { return type == MobType.Owl && isNight ? owlNightRange : sightRange; }

    public bool Sees(Transform target)
    {
        if (target == null || target == transform) return false;
        Vector3 origin = transform.position + Vector3.up * eyeHeight;
        Vector3 difference = target.position + Vector3.up * .6f - origin;
        float distance = difference.magnitude;
        if (distance <= 0.01f || distance > ActualSightRange()) return false;
        if (Vector3.Angle(transform.forward, difference) > fieldOfView / 2f) return false;
        // RaycastAll is not distance sorted. Skip our colliders, then take nearest hit.
        RaycastHit[] hits = Physics.RaycastAll(origin, difference.normalized, distance,
            sightAndObstacleLayers, QueryTriggerInteraction.Ignore);
        float nearest = distance + .01f;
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
        if (owlVisionOn && Time.time >= owlVisionUntil)
        {
            owlVisionOn = false;
            if (nightVisionPlayerLight != null) nightVisionPlayerLight.enabled = false;
        }
        if (type == MobType.Dog && isFed)
        {
            DogInput();
            if (Input.GetKeyDown(pickupKey)) TryPickupDroppedItem();
        }
        if (Time.time >= nextScan)
        {
            nextScan = Time.time + .25f; // Scan at 4Hz, move EVERY frame.
            ScanVisibleTargets();
        }
        ActEveryFrame();
    }
    void ScanVisibleTargets()
    {
        movingTarget = null; mobTarget = null;
        if (type == MobType.Dog && isFed) return;
        if (type == MobType.Cat && isFed) return; // Companions prioritize owner.
        MobType prey;
        if (NaturalEnemy(type, out prey))
        {
            float nearest = float.MaxValue;
            foreach (ForestMobs mob in activeMobs)
            {
                if (mob == null || mob == this || mob.isDead || mob.type != prey || !Sees(mob.transform)) continue;
                float sq = (mob.transform.position - transform.position).sqrMagnitude;
                if (sq < nearest) { nearest = sq; mobTarget = mob; }
            }
        }
        if (type == MobType.Mouse && retaliateCat != null && !retaliateCat.isDead && Sees(retaliateCat.transform))
            mobTarget = retaliateCat;
        if (mobTarget != null) { movingTarget = mobTarget.transform; return; }
        if (type != MobType.Mouse && hostile && player != null && Sees(player)) movingTarget = player;
    }
    static bool NaturalEnemy(MobType hunter, out MobType prey)
    {
        switch (hunter)
        {
            case MobType.Deer: prey = MobType.Wolf; return true;
            case MobType.Squirrel: prey = MobType.Cat; return true;
            case MobType.Cat: prey = MobType.Mouse; return true;
            default: prey = MobType.Slime; return false;
        }
    }
    void ActEveryFrame()
    {
        if (type == MobType.Dog && isFed) { DogAction(); return; }
        if (type == MobType.Cat && isFed) { FollowOwner(); return; }
        if (movingTarget == null || !Sees(movingTarget)) return;
        ChaseOrHit(movingTarget, mobTarget);
    }
    void ChaseOrHit(Transform target, ForestMobs targetMob)
    {
        if (target == null || !Sees(target)) return;
        if (Vector3.Distance(transform.position, target.position) > attackRange)
        { MoveTo(target.position); return; }
        if (Time.time < nextAttack) return;
        nextAttack = Time.time + Mathf.Max(.2f, attackCooldown);
        if (targetMob != null) targetMob.TakeDamage(damage, this);
        else if (playerStats != null)
        {
            ForestItems items = playerStats.GetComponent<ForestItems>();
            playerStats.TakeDamage(items != null ? items.ModifyIncomingDamage(damage) : damage);
        }
    }
    // On a baked NavMesh, the optional NavMeshAgent avoids trees and buildings.
    // Otherwise use short range steering to get around simple obstacles.
    void MoveTo(Vector3 destination)
    {
        Vector3 direction = destination - transform.position; direction.y = 0f;
        if (direction.sqrMagnitude < .01f) return;
        if (navAgent != null && navAgent.enabled && navAgent.isOnNavMesh)
        {
            navAgent.speed = Mathf.Max(0f, speed);
            if (Time.time >= nextPathUpdate)
            {
                navAgent.SetDestination(destination);
                nextPathUpdate = Time.time + .2f;
            }
            return;
        }
        direction.Normalize();
        Vector3 moveDirection = direction;
        float check = Mathf.Max(.5f, speed * Time.deltaTime + .5f);
        if (Blocked(moveDirection, check))
        {
            Vector3 left = Quaternion.Euler(0f, -55f, 0f) * direction;
            Vector3 right = Quaternion.Euler(0f, 55f, 0f) * direction;
            if (!Blocked(left, check)) moveDirection = left;
            else if (!Blocked(right, check)) moveDirection = right;
            else return;
        }
        transform.rotation = Quaternion.RotateTowards(transform.rotation,
            Quaternion.LookRotation(moveDirection), 360f * Time.deltaTime);
        Vector3 delta = moveDirection * Mathf.Min(speed * Time.deltaTime,
            Vector3.Distance(transform.position, destination));
        if (characterController != null && characterController.enabled)
            characterController.Move(delta);
        else transform.position += delta;
    }
    bool Blocked(Vector3 direction, float distance)
    {
        Vector3 origin = transform.position + Vector3.up * eyeHeight;
        RaycastHit[] hits = Physics.SphereCastAll(origin, Mathf.Max(.05f, bodyRadius),
            direction, distance, sightAndObstacleLayers, QueryTriggerInteraction.Ignore);
        foreach (RaycastHit hit in hits)
        {
            if (hit.transform == transform || hit.transform.IsChildOf(transform)) continue;
            if (hit.distance < distance) return true;
        }
        return false;
    }
    void FollowOwner()
    {
        if (player != null && Vector3.Distance(transform.position, player.position) > followDistance)
            MoveTo(player.position);
    }
    public void TakeDamage(int amount, ForestMobs source = null)
    {
        if (isDead || amount <= 0) return;
        currentHP = Mathf.Max(0, currentHP - amount);
        if (type == MobType.Mouse && source != null && source.type == MobType.Cat) retaliateCat = source;
        if (currentHP == 0) Die();
    }
    void Die()
    {
        isDead = true;
        if (type == MobType.Dog && fetchedSlot >= 0) ReturnFetch();
        if (type == MobType.SlimeBoss)
        {
            if (closedCaveEntrance != null) closedCaveEntrance.SetActive(false);
            if (openCaveEntrance != null) openCaveEntrance.SetActive(true);
            if (onBossDefeated != null) onBossDefeated.Invoke();
        }
        enabled = false;
    }

    public bool FeedRabbit(ForestItems items)
    {
        if (type != MobType.Rabbit || isDead || isFed || items == null || !items.FeedRabbit()) return false;
        isFed = true; if (onRabbitFed != null) onRabbitFed.Invoke(); return true;
    }
    bool ConsumeFood(ForestItems.ForestItem food)
    {
        if (playerInventory == null) return false;
        for (int i = 0; i < playerInventory.occupiedSlots.Length; i++)
            if (playerInventory.occupiedSlots[i] && playerInventory.itemsInSlots[i] == food)
            { playerInventory.occupiedSlots[i] = false; return true; }
        return false;
    }
    public bool FeedCat()
    {
        if (type != MobType.Cat || isDead || isFed || !catFoodSet || !ConsumeFood(catFood)) return false;
        isFed = true;
        if (redCatCollar != null) redCatCollar.SetActive(true);
        if (onCatFed != null) onCatFed.Invoke(); return true;
    }
    public bool FeedDog()
    {
        if (type != MobType.Dog || isDead || isFed || !dogFoodSet || !ConsumeFood(dogFood)) return false;
        isFed = true; dogMode = DogMode.Follow;
        if (onDogFed != null) onDogFed.Invoke(); return true;
    }
    public bool GiveNightVision()
    {
        if (type != MobType.Owl || isDead) return false;
        owlVisionOn = true; owlVisionUntil = Time.time + nightVisionDuration;
        if (nightVisionPlayerLight != null) nightVisionPlayerLight.enabled = true;
        if (onOwlVision != null) onOwlVision.Invoke(); return true;
    }

    void DogInput()
    {
        if (Input.GetKeyDown(KeyCode.Alpha0)) selectedTenth = true;
        for (int i = 1; i <= 9; i++)
            if (Input.GetKeyDown((KeyCode)((int)KeyCode.Alpha0 + i))) selectedTenth = false;
        if (!Input.GetMouseButtonDown(0) || playerCamera == null || dogPanelOpen) return;
        RaycastHit hit;
        if (Physics.Raycast(playerCamera.ScreenPointToRay(Input.mousePosition), out hit, clickDistance)
            && (hit.transform == transform || hit.transform.IsChildOf(transform))) dogPanelOpen = true;
    }
    public void DogSit() { if (type == MobType.Dog && isFed) { dogMode = DogMode.Sit; dogAttackTarget = null; if (onSit != null) onSit.Invoke(); } }
    public void DogFollow() { if (type == MobType.Dog && isFed) { dogMode = DogMode.Follow; dogAttackTarget = null; } }
    public bool DogAttack(ForestMobs enemy)
    {
        if (type != MobType.Dog || !isFed || enemy == null || enemy.isDead || !Sees(enemy.transform)) return false;
        dogAttackTarget = enemy; dogMode = DogMode.Attack;
        if (onAttackCommand != null) onAttackCommand.Invoke(); return true;
    }
    ForestMobs VisibleHostile()
    {
        ForestMobs closest = null; float distance = float.MaxValue;
        foreach (ForestMobs other in activeMobs)
        {
            if (other == null || other == this || other.isDead || !other.hostile || other.isFed ||
                other.type == MobType.Mouse || !Sees(other.transform)) continue;
            float d = (other.transform.position - transform.position).sqrMagnitude;
            if (d < distance) { distance = d; closest = other; }
        }
        return closest;
    }
    void DogAction()
    {
        if (dogMode == DogMode.Sit) return;
        if (dogMode == DogMode.Follow) { FollowOwner(); return; }
        if (dogMode == DogMode.Attack)
        {
            if (dogAttackTarget == null || dogAttackTarget.isDead || !Sees(dogAttackTarget.transform))
            { DogFollow(); return; } // Never chase an unseen enemy.
            ChaseOrHit(dogAttackTarget.transform, dogAttackTarget);
            return;
        }
        if (dogMode != DogMode.Fetch) return;
        if (fetchedWorldObject == null) { ReturnFetch(); DogFollow(); return; }
        if (!fetchReturning)
        {
            MoveTo(fetchedWorldObject.transform.position);
            if (Vector3.Distance(transform.position, fetchedWorldObject.transform.position) < 1.2f)
            {
                fetchReturning = true;
                var body = fetchedWorldObject.GetComponent<Rigidbody>();
                if (body != null) body.isKinematic = true;
                fetchedWorldObject.transform.SetParent(dogMouth == null ? transform : dogMouth);
                fetchedWorldObject.transform.localPosition = Vector3.up * .5f;
            }
        }
        else if (player != null)
        {
            MoveTo(player.position);
            if (Vector3.Distance(transform.position, player.position) < followDistance)
            { ReturnFetch(); DogFollow(); if (onFetchFinished != null) onFetchFinished.Invoke(); }
        }
    }
    bool Ukrainian() { return PlayerPrefs.GetString("Language", "English") == "Ukrainian"; }
    bool SelectedItem(out ForestItems.ForestItem item, out int index)
    {
        item = default(ForestItems.ForestItem);
        index = selectedTenth ? 9 : (playerInventory != null ? playerInventory.selectedSlot : -1);
        if (index == 9) { if (!tenthOccupied) return false; item = tenthItem; return true; }
        if (playerInventory == null || index < 0 || index >= playerInventory.occupiedSlots.Length ||
            !playerInventory.occupiedSlots[index]) return false;
        item = playerInventory.itemsInSlots[index]; return true;
    }
    public bool DogFetch()
    {
        if (type != MobType.Dog || !isFed || dogMode == DogMode.Fetch) return false;
        ForestItems.ForestItem selected; int slot;
        if (!SelectedItem(out selected, out slot))
        {
            panelMessage = Ukrainian() ? "Знову перевірте цей слот інвентаря, бо якщо в ньому нічого нема, команда не спрацює." :
                "Check this inventory slot again. The command cannot work if it is empty.";
            return false;
        }
        if (player == null) { panelMessage = Ukrainian() ? "Гравця не знайдено." : "Player not found."; return false; }
        // Remove selected item to throw. The dog restores the exact item on return.
        fetchedItem = selected; fetchedSlot = slot;
        if (slot == 9) tenthOccupied = false;
        else playerInventory.occupiedSlots[slot] = false;
        Vector3 position = player.position + player.forward * fetchDropDistance;
        fetchedWorldObject = fetchVisualPrefab != null ? Instantiate(fetchVisualPrefab, position, Quaternion.identity)
            : GameObject.CreatePrimitive(PrimitiveType.Sphere);
        fetchedWorldObject.transform.position = position;
        fetchedWorldObject.name = "Fetch - " + selected;
        if (fetchVisualPrefab == null) fetchedWorldObject.transform.localScale = Vector3.one * .4f;
        fetchReturning = false; dogMode = DogMode.Fetch; panelMessage = "";
        return true;
    }
    // If the original slot fills up, find another free slot rather than destroy the fetched item.
    void ReturnFetch()
    {
        if (fetchedSlot < 0) return;
        bool restored = false;
        if (fetchedSlot == 9 && !tenthOccupied)
        { tenthItem = fetchedItem; tenthOccupied = true; restored = true; }
        else if (playerInventory != null)
        {
            int preferred = fetchedSlot < playerInventory.occupiedSlots.Length ? fetchedSlot : -1;
            if (preferred >= 0 && !playerInventory.occupiedSlots[preferred])
            { playerInventory.itemsInSlots[preferred] = fetchedItem; playerInventory.occupiedSlots[preferred] = true; restored = true; }
            else for (int i = 0; i < playerInventory.occupiedSlots.Length; i++)
                if (!playerInventory.occupiedSlots[i])
                { playerInventory.itemsInSlots[i] = fetchedItem; playerInventory.occupiedSlots[i] = true; restored = true; break; }
        }
        if (restored && fetchedWorldObject != null)
        {
            droppedFetchItems.Remove(fetchedWorldObject);
            Destroy(fetchedWorldObject);
        }
        else if (fetchedWorldObject != null)
        {
            // Leave physical item next to the player, don't delete it.
            fetchedWorldObject.transform.SetParent(null);
            fetchedWorldObject.transform.position = player != null ? player.position + player.forward : transform.position;
            var body = fetchedWorldObject.GetComponent<Rigidbody>();
            if (body != null) body.isKinematic = false;
            droppedFetchItems[fetchedWorldObject] = fetchedItem;
            panelMessage = Ukrainian() ? "Інвентар заповнений. Предмет залишився поруч." : "Inventory full. Item left nearby.";
        }
        fetchedWorldObject = null; fetchedSlot = -1; fetchReturning = false;
    }
    // Reclaim an item left by an interrupted/finished fetch using E nearby.
    // This uses exactly the item identity stored during fetch, never a placeholder.
    public bool TryPickupDroppedItem()
    {
        if (player == null || playerInventory == null || droppedFetchItems.Count == 0) return false;
        GameObject nearest = null;
        float best = pickupDistance * pickupDistance;
        foreach (var entry in droppedFetchItems)
        {
            if (entry.Key == null) continue;
            float sqr = (entry.Key.transform.position - player.position).sqrMagnitude;
            if (sqr < best) { best = sqr; nearest = entry.Key; }
        }
        if (nearest == null) return false;
        int freeSlot = -1;
        for (int i = 0; i < playerInventory.occupiedSlots.Length; i++)
            if (!playerInventory.occupiedSlots[i]) { freeSlot = i; break; }
        if (freeSlot < 0 && !tenthOccupied)
        {
            tenthItem = droppedFetchItems[nearest]; tenthOccupied = true;
        }
        else if (freeSlot >= 0)
        {
            playerInventory.itemsInSlots[freeSlot] = droppedFetchItems[nearest];
            playerInventory.occupiedSlots[freeSlot] = true;
        }
        else return false;
        droppedFetchItems.Remove(nearest);
        Destroy(nearest);
        return true;
    }
    // 10th-slot bridge can be filled by your future inventory UI.
    public void SetTenthSlot(ForestItems.ForestItem item) { tenthItem = item; tenthOccupied = true; }
    public bool TryTakeTenthSlot(out ForestItems.ForestItem item)
    {
        item = tenthItem;
        if (!tenthOccupied) return false;
        tenthOccupied = false;
        return true;
    }
    public void SelectTenthSlot() { selectedTenth = true; }
    void OnGUI()
    {
        if (type != MobType.Dog || !isFed || !dogPanelOpen) return;
        GUILayout.BeginArea(new Rect(15, 35, 360, 250), GUI.skin.box);
        GUILayout.Label(Ukrainian() ? "Команди песика" : "Dog commands");
        if (GUILayout.Button(Ukrainian() ? "Сидіти" : "Sit")) DogSit();
        if (GUILayout.Button(Ukrainian() ? "За мною" : "Follow")) DogFollow();
        if (GUILayout.Button(Ukrainian() ? "Фас" : "Attack") && !DogAttack(VisibleHostile()))
            panelMessage = Ukrainian() ? "Немає ворога в полі зору." : "No enemy in sight.";
        if (GUILayout.Button(Ukrainian() ? "Апорт" : "Fetch")) DogFetch();
        if (!string.IsNullOrEmpty(panelMessage)) GUILayout.Label(panelMessage);
        if (GUILayout.Button(Ukrainian() ? "Закрити" : "Close")) dogPanelOpen = false;
        GUILayout.EndArea();
    }
}
