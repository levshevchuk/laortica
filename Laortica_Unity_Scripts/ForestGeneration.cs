using System;
using System.Collections.Generic;
using UnityEngine;

public class ForestLocationAndSpawnGenerator : MonoBehaviour
{
    [Header("Сід та параметри світу")]
    public int seed = 1001;
    public int worldSize = 22000;
    public int viewRadius = 24;
    public float blockSize = 1f;

    [Header("Шанси печери та речей")]
    [Range(0, 100)] public float caveChanceField = 30f;
    [Range(0, 100)] public float caveChanceForest = 45f; // 40-50%
    [Range(0, 100)] public float caveChanceSwamp = 70f;
    [Range(0, 100)] public float appleOnTreeChance = 70f; // 30% біля дерева
    [Range(0, 100)] public float redcurrantInBushChance = 65f; // 35% на землі

    [Header("Посилання та префаби")]
    public Transform player;
    public GameObject groundPrefab;
    public GameObject treePrefab;
    public GameObject housePrefab;
    public GameObject bushPrefab;
    public GameObject cavePrefab;
    public GameObject mushroomPrefab;
    public GameObject itemPrefab;
    public GameObject entityPrefab;

    public enum LocationType { Lake, River, Swamp, Field, Forest, Meadow, Cave }

    public enum TreeKind
    {
        Birch,  // береза
        Oak,    // дуб
        Pine,   // сосна
        Aspen,  // осика
        Poplar, // тополя
        Willow, // верба
        Beech,  // бук
        Linden, // липа
        Spruce  // ялина
    }

    public enum WorldItemType
    {
        Apple,          // яблуко
        Redcurrant,     // червона смородина
        MagicRing,      // магічне кільце
        Bow,            // лук
        Arrow,          // стріла
        Sword,          // меч
        Armour,         // броня
        MagicCrystal,   // магічний кристал
        MagicalBook,    // магічна книга
        Carrot,         // морква (для годування кролика)
        WaterFlask,     // вода (від гіркоти / для запивання грибів)
        Torch,          // смолоскип для печери
        Bandage,        // перев'язка
        WoodenShield,   // дерев'яний щит
        ForestKey       // ключ від дверей/скрині
    }

    public enum MushroomType
    {
        FlyAgaric,          // мухомор
        DeathCap,           // бліда поганка
        PantherCap,         // пантерний мухомор
        FalseHoneyFungus,   // несправжній опеньок
        SatanBolete,        // чортів гриб
        WoollyWebcap,       // павутинник (плюшевий)
        FalseChanterelle,   // несправжня лисичка
        BrownRedLepiota,    // лепіота коричнево-червона
        TigerTricholoma,    // рядовка тигриста
        Blusher,            // мухомор сіро-рожевий
        BitterBolete,       // жовчний гриб
        Chanterelle,        // лисичка
        HoneyFungus,        // опеньок
        Porcini,            // білий гриб
        BirchBolete,        // підберезник (під березою)
        AspenBolete,        // підосиковик (осика, тополя, береза)
        SlipperyJack,       // маслюк
        BayBolete,          // польський гриб
        Morel,              // зморшок (під соснами та дубами)
        ParasolMushroom,    // парасолька строкатий
        Puffball,           // дощовик (рідкісний, в листі)
        BlueStainingBolete, // синяк (дуб, сосна, тополя, рідкісний)
        SulphurShelf,       // трутовик сірчано-жовтий (дуб, верба, тополя, бук, липа, осика)
        Russula,            // сироїжка (ялина, береза, дуб, сосна)
        SaffronMilkCap,     // рудик (сосна 80%, ялина 20%)
        FieldMushroom       // печериця (галявини, луки 50%, узлісся 25%, біля дерев 15%, інше 10%)
    }

    public enum EntityType
    {
        Slime,      // найчастіше на болоті
        Wolf,
        Bee,
        Deer,
        Squirrel,
        Cat,
        Dog,
        Mouse,
        Owl,
        Rabbit,
        BossSlime   // біля входу в печеру
    }

    private readonly Dictionary<Vector2Int, GameObject> activeChunks = new Dictionary<Vector2Int, GameObject>();
    private int lastX = int.MinValue;
    private int lastZ = int.MinValue;

    void Start()
    {
        UnityEngine.Random.InitState(seed);
        if (player == null && Camera.main != null) player = Camera.main.transform;
    }

    void Update()
    {
        if (player == null) return;
        int px = Mathf.FloorToInt(player.position.x / blockSize);
        int pz = Mathf.FloorToInt(player.position.z / blockSize);

        if (px != lastX || pz != lastZ)
        {
            lastX = px;
            lastZ = pz;
            UpdateVisibleArea(px, pz);
        }
    }

    // Визначення локації (озеро, річка, болото, поле, ліс, луки) за сідом
    public LocationType GetLocation(int x, int z)
    {
        float n1 = Mathf.PerlinNoise((x + seed * 0.17f) * 0.007f, (z + seed * 0.23f) * 0.007f);
        float n2 = Mathf.PerlinNoise((x + seed * 0.41f) * 0.015f, (z + seed * 0.11f) * 0.015f);

        // Річка хвилями через світ
        float riverX = Mathf.Sin((z + seed) * 0.025f) * 30f + Mathf.Cos((z - seed) * 0.01f) * 10f;
        if (Mathf.Abs(x - riverX) < 3.2f)
        {
            return LocationType.River;
        }

        if (n1 < 0.14f) return LocationType.Lake;
        if (n1 < 0.29f) return LocationType.Swamp;
        if (n1 < 0.46f) return LocationType.Field;
        if (n1 < 0.64f) return LocationType.Meadow;
        if (n2 > 0.85f && n1 > 0.55f) return LocationType.Meadow; // галявини/луки всередині лісу
        return LocationType.Forest;
    }

    public TreeKind GetTreeKind(int x, int z)
    {
        float r = Hash01(x, z, seed + 505);
        TreeKind[] kinds = (TreeKind[])Enum.GetValues(typeof(TreeKind));
        int idx = Mathf.Clamp(Mathf.FloorToInt(r * kinds.Length), 0, kinds.Length - 1);
        return kinds[idx];
    }

    void UpdateVisibleArea(int px, int pz)
    {
        int half = worldSize / 2;
        List<Vector2Int> removeKeys = new List<Vector2Int>();

        foreach (var pair in activeChunks)
        {
            if (Mathf.Abs(pair.Key.x - px) > viewRadius + 2 || Mathf.Abs(pair.Key.y - pz) > viewRadius + 2)
            {
                if (pair.Value != null) Destroy(pair.Value);
                removeKeys.Add(pair.Key);
            }
        }

        foreach (var k in removeKeys) activeChunks.Remove(k);

        for (int x = px - viewRadius; x <= px + viewRadius; x++)
        {
            for (int z = pz - viewRadius; z <= pz + viewRadius; z++)
            {
                if (x < -half || x > half || z < -half || z > half) continue;
                Vector2Int coord = new Vector2Int(x, z);
                if (!activeChunks.ContainsKey(coord))
                {
                    activeChunks[coord] = BuildTile(x, z);
                }
            }
        }
    }

    GameObject BuildTile(int x, int z)
    {
        GameObject tile = new GameObject($"Tile_{x}_{z}");
        tile.transform.parent = transform;
        tile.transform.position = new Vector3(x * blockSize, 0f, z * blockSize);

        LocationType loc = GetLocation(x, z);
        SpawnGround(tile.transform, loc);

        float rTree = Hash01(x, z, seed + 101);
        float rHouse = Hash01(x, z, seed + 202);
        float rBush = Hash01(x, z, seed + 303);
        float rMush = Hash01(x, z, seed + 404);
        float rEnt = Hash01(x, z, seed + 606);
        float rCave = Hash01(x, z, seed + 707);

        // 1. Варіант спавну: Печера + Бос Слайм
        if (TrySpawnCaveWithBoss(tile.transform, x, z, loc, rCave))
        {
            return tile;
        }

        // 2. Варіант спавну: Будинок + багато речей першого світу всередині
        if ((loc == LocationType.Forest || loc == LocationType.Field || loc == LocationType.Meadow) && rHouse < 0.007f)
        {
            SpawnHouseWithLoot(tile.transform, x, z);
            return tile;
        }

        // 3. Варіант спавну: Дерева та яблука (70% на дереві, 30% біля дерева)
        TreeKind nearbyTree = GetTreeKind(x, z);
        bool hasTreeHere = false;
        if (loc == LocationType.Forest && rTree < 0.15f)
        {
            hasTreeHere = true;
            SpawnTree(tile.transform, nearbyTree);
            SpawnAppleForTree(tile.transform, x, z);
        }

        // 4. Варіант спавну: Кущі та смородина (65% у кущі, 35% на землі)
        if ((loc == LocationType.Forest || loc == LocationType.Meadow) && rBush < 0.08f)
        {
            SpawnBushWithRedcurrant(tile.transform, x, z);
        }

        // 5. Варіант спавну: Гриби за правилами «де що росте»
        if (loc != LocationType.Lake && loc != LocationType.River && rMush < 0.10f)
        {
            MushroomType mType = PickMushroomByLocationAndTree(loc, nearbyTree, hasTreeHere, Hash01(x, z, seed + 808));
            SpawnMarker(tile.transform, new Vector3(0, blockSize * 1.05f, 0), GetMushroomColor(mType), mushroomPrefab, $"Mushroom_{mType}");
        }

        // 6. Варіант спавну: Моби (на болоті найчастіше слайми)
        if (loc != LocationType.Lake && loc != LocationType.River && rEnt < 0.055f)
        {
            EntityType eType = PickEntityByLocation(loc, Hash01(x, z, seed + 909));
            SpawnMarker(tile.transform, new Vector3(0, blockSize * 1.15f, 0), GetEntityColor(eType), entityPrefab, $"Entity_{eType}");
        }

        return tile;
    }

    bool TrySpawnCaveWithBoss(Transform parent, int x, int z, LocationType loc, float roll)
    {
        float chance = loc switch
        {
            LocationType.Field => caveChanceField,
            LocationType.Forest => caveChanceForest,
            LocationType.Swamp => caveChanceSwamp,
            _ => 0f
        };

        if (chance <= 0f) return false;
        if (Hash01(x, z, seed + 777) > 0.0025f) return false;
        if ((roll * 100f) > chance) return false;

        SpawnMarker(parent, new Vector3(0, blockSize * 1.1f, 0), new Color(0.25f, 0.25f, 0.25f), cavePrefab, "CaveEntrance");
        SpawnMarker(parent, new Vector3(1.5f * blockSize, blockSize * 1.2f, 0), new Color(0.15f, 0.85f, 0.35f), entityPrefab, "BOSS_Slime");
        return true;
    }

    void SpawnHouseWithLoot(Transform parent, int x, int z)
    {
        SpawnMarker(parent, new Vector3(0, blockSize * 1.2f, 0), new Color(0.55f, 0.35f, 0.18f), housePrefab, "House");

        // У будинку може з'явитися одразу кілька речей першого світу (від 2 до 5 штук)
        int itemCount = 2 + Mathf.FloorToInt(Hash01(x, z, seed + 1201) * 4f);
        for (int i = 0; i < itemCount; i++)
        {
            float r = Hash01(x + i * 13, z - i * 7, seed + 1300 + i);
            WorldItemType item = PickHouseItem(r);
            Vector3 offset = new Vector3((i - 1.5f) * 0.35f * blockSize, blockSize * 1.15f, (i % 2 == 0 ? 0.3f : -0.3f) * blockSize);
            SpawnMarker(parent, offset, GetItemColor(item), itemPrefab, $"HouseLoot_{i}_{item}");
        }
    }

    void SpawnTree(Transform parent, TreeKind kind)
    {
        SpawnMarker(parent, new Vector3(0, blockSize * 1.4f, 0), GetTreeColor(kind), treePrefab, $"Tree_{kind}");
    }

    void SpawnAppleForTree(Transform parent, int x, int z)
    {
        float rSpawn = Hash01(x, z, seed + 1401);
        if (rSpawn > 0.35f) return;

        float rPos = Hash01(x, z, seed + 1402) * 100f;
        bool onTree = rPos < appleOnTreeChance; // 70% на дереві, 30% біля дерева
        Vector3 pos = onTree
            ? new Vector3(0f, blockSize * 2.3f, 0f)
            : new Vector3(0.55f * blockSize, blockSize * 1.05f, 0.35f * blockSize);

        SpawnMarker(parent, pos, Color.red, itemPrefab, onTree ? "Apple_OnTree" : "Apple_NearTree");
    }

    void SpawnBushWithRedcurrant(Transform parent, int x, int z)
    {
        SpawnMarker(parent, new Vector3(0, blockSize * 1.05f, 0), new Color(0.18f, 0.62f, 0.22f), bushPrefab, "Bush");

        float rSpawn = Hash01(x, z, seed + 1501);
        if (rSpawn > 0.35f) return;

        float rPos = Hash01(x, z, seed + 1502) * 100f;
        bool inBush = rPos < redcurrantInBushChance; // 65% у кущі, 35% на землі
        Vector3 pos = inBush
            ? new Vector3(0f, blockSize * 1.25f, 0f)
            : new Vector3(-0.45f * blockSize, blockSize * 1.05f, -0.35f * blockSize);

        SpawnMarker(parent, pos, new Color(0.85f, 0.1f, 0.25f), itemPrefab, inBush ? "Redcurrant_InBush" : "Redcurrant_OnGround");
    }

    WorldItemType PickHouseItem(float r)
    {
        WorldItemType[] housePool =
        {
            WorldItemType.Apple,
            WorldItemType.Redcurrant,
            WorldItemType.MagicRing,
            WorldItemType.Bow,
            WorldItemType.Arrow,
            WorldItemType.Sword,
            WorldItemType.Armour,
            WorldItemType.MagicCrystal,
            WorldItemType.MagicalBook,
            WorldItemType.Carrot,
            WorldItemType.WaterFlask,
            WorldItemType.Torch,
            WorldItemType.Bandage,
            WorldItemType.WoodenShield,
            WorldItemType.ForestKey
        };
        int idx = Mathf.Clamp(Mathf.FloorToInt(r * housePool.Length), 0, housePool.Length - 1);
        return housePool[idx];
    }

    MushroomType PickMushroomByLocationAndTree(LocationType loc, TreeKind tree, bool hasTreeHere, float r)
    {
        // Болото
        if (loc == LocationType.Swamp)
        {
            return r < 0.5f ? MushroomType.Blusher : MushroomType.BitterBolete;
        }

        // Луки та галявини — часто печериця
        if (loc == LocationType.Meadow || loc == LocationType.Field)
        {
            if (r < 0.50f) return MushroomType.FieldMushroom;
            if (r < 0.70f) return MushroomType.Chanterelle;
            if (r < 0.85f) return MushroomType.FalseChanterelle;
            return MushroomType.SatanBolete;
        }

        // Ліс: враховуємо вид дерева поруч
        if (hasTreeHere)
        {
            if (tree == TreeKind.Birch && r < 0.35f) return MushroomType.BirchBolete;
            if ((tree == TreeKind.Aspen || tree == TreeKind.Poplar || tree == TreeKind.Birch) && r < 0.50f)
                return MushroomType.AspenBolete;
            if ((tree == TreeKind.Pine || tree == TreeKind.Oak) && r < 0.65f)
                return MushroomType.Morel;
            if (tree == TreeKind.Pine && r < 0.80f)
                return MushroomType.SaffronMilkCap;
            if (tree == TreeKind.Spruce && r < 0.85f)
                return MushroomType.Russula;
            if ((tree == TreeKind.Oak || tree == TreeKind.Willow || tree == TreeKind.Poplar || tree == TreeKind.Beech || tree == TreeKind.Linden || tree == TreeKind.Aspen) && r < 0.92f)
                return MushroomType.SulphurShelf;
        }

        MushroomType[] generalForest =
        {
            MushroomType.FlyAgaric,
            MushroomType.DeathCap,
            MushroomType.PantherCap,
            MushroomType.FalseHoneyFungus,
            MushroomType.WoollyWebcap,
            MushroomType.BrownRedLepiota,
            MushroomType.TigerTricholoma,
            MushroomType.HoneyFungus,
            MushroomType.Porcini,
            MushroomType.SlipperyJack,
            MushroomType.BayBolete,
            MushroomType.ParasolMushroom,
            MushroomType.Puffball,
            MushroomType.BlueStainingBolete,
            MushroomType.FieldMushroom
        };
        int idx = Mathf.Clamp(Mathf.FloorToInt(r * generalForest.Length), 0, generalForest.Length - 1);
        return generalForest[idx];
    }

    EntityType PickEntityByLocation(LocationType loc, float r)
    {
        if (loc == LocationType.Swamp)
        {
            // На болоті найчастіше слайми
            return r < 0.78f ? EntityType.Slime : EntityType.Bee;
        }

        EntityType[] entities =
        {
            EntityType.Slime,
            EntityType.Wolf,
            EntityType.Bee,
            EntityType.Deer,
            EntityType.Squirrel,
            EntityType.Cat,
            EntityType.Dog,
            EntityType.Mouse,
            EntityType.Owl,
            EntityType.Rabbit
        };
        int idx = Mathf.Clamp(Mathf.FloorToInt(r * entities.Length), 0, entities.Length - 1);
        return entities[idx];
    }

    void SpawnGround(Transform parent, LocationType loc)
    {
        SpawnMarker(parent, Vector3.zero, GetLocationColor(loc), groundPrefab, $"Ground_{loc}");
    }

    void SpawnMarker(Transform parent, Vector3 localPos, Color col, GameObject prefab, string objName)
    {
        GameObject go = prefab != null
            ? Instantiate(prefab, parent)
            : GameObject.CreatePrimitive(objName.StartsWith("Ground_") ? PrimitiveType.Cube : PrimitiveType.Sphere);

        go.name = objName;
        go.transform.localPosition = localPos;
        if (prefab == null && !objName.StartsWith("Ground_"))
        {
            go.transform.localScale = Vector3.one * 0.55f;
        }

        Renderer r = go.GetComponent<Renderer>();
        if (r != null) r.material.color = col;
    }

    Color GetLocationColor(LocationType loc)
    {
        return loc switch
        {
            LocationType.Lake => new Color(0.1f, 0.35f, 0.85f),
            LocationType.River => new Color(0.2f, 0.65f, 0.95f),
            LocationType.Swamp => new Color(0.22f, 0.34f, 0.14f),
            LocationType.Field => new Color(0.85f, 0.72f, 0.25f),
            LocationType.Meadow => new Color(0.45f, 0.85f, 0.32f),
            LocationType.Forest => new Color(0.14f, 0.52f, 0.19f),
            LocationType.Cave => Color.darkGray,
            _ => Color.green
        };
    }

    Color GetTreeColor(TreeKind kind)
    {
        return kind switch
        {
            TreeKind.Birch => Color.white,
            TreeKind.Pine => new Color(0.09f, 0.36f, 0.14f),
            TreeKind.Spruce => new Color(0.07f, 0.28f, 0.12f),
            TreeKind.Oak => new Color(0.18f, 0.48f, 0.18f),
            TreeKind.Willow => new Color(0.32f, 0.65f, 0.25f),
            _ => new Color(0.24f, 0.58f, 0.22f)
        };
    }

    Color GetMushroomColor(MushroomType m)
    {
        return m switch
        {
            MushroomType.FlyAgaric => Color.red,
            MushroomType.PantherCap => new Color(0.45f, 0.15f, 0.15f),
            MushroomType.Chanterelle => new Color(1f, 0.75f, 0.1f),
            MushroomType.Porcini => new Color(0.55f, 0.35f, 0.2f),
            MushroomType.FieldMushroom => new Color(0.92f, 0.90f, 0.85f),
            _ => new Color(0.75f, 0.45f, 0.75f)
        };
    }

    Color GetItemColor(WorldItemType item)
    {
        return item switch
        {
            WorldItemType.Apple => Color.red,
            WorldItemType.Redcurrant => new Color(0.85f, 0.1f, 0.3f),
            WorldItemType.MagicCrystal => Color.cyan,
            WorldItemType.MagicalBook => new Color(0.5f, 0.2f, 0.8f),
            WorldItemType.MagicRing => Color.yellow,
            _ => new Color(0.95f, 0.8f, 0.3f)
        };
    }

    Color GetEntityColor(EntityType e)
    {
        return e switch
        {
            EntityType.Slime => new Color(0.25f, 0.9f, 0.35f),
            EntityType.BossSlime => new Color(0.05f, 0.65f, 0.25f),
            EntityType.Wolf => Color.gray,
            EntityType.Owl => new Color(0.6f, 0.45f, 0.25f),
            _ => Color.white
        };
    }

    float Hash01(int x, int z, int salt)
    {
        unchecked
        {
            uint h = (uint)(x * 374761393 + z * 668265263 + salt * 1442695041);
            h = (h ^ (h >> 13)) * 1274126177;
            return (h & 0x00FFFFFF) / (float)0x01000000;
        }
    }
}
