using System;
using System.Collections.Generic;
#if UNITY_5_3_OR_NEWER
using UnityEngine;
#endif

namespace World2CaveSpawnAndHeight
{
    enum EntityKind
    {
        Mob,
        HandItem,
        EnvironmentElement
    }

    enum PlayerPose
    {
        Standing,
        Crouching
    }

    struct PlayerBodyCollider
    {
        public double HeightUnits;
        public double CenterYUnits;
        public PlayerPose Pose;
        public bool AutoCrouchedByCeiling;

        public PlayerBodyCollider(double heightUnits, PlayerPose pose, bool autoCrouchedByCeiling)
        {
            HeightUnits = heightUnits;
            CenterYUnits = heightUnits / 2.0;
            Pose = pose;
            AutoCrouchedByCeiling = autoCrouchedByCeiling;
        }

#if UNITY_5_3_OR_NEWER
        // Передає висоту та центр колайдера у компоненти гравця в Unity
        public void ApplyToUnityEngine(CharacterController characterController, CapsuleCollider capsuleCollider)
        {
            float h = (float)HeightUnits;
            float centerY = (float)CenterYUnits;

            if (characterController != null)
            {
                characterController.height = h;
                characterController.center = new Vector3(0f, centerY, 0f);
            }

            if (capsuleCollider != null)
            {
                capsuleCollider.height = h;
                capsuleCollider.center = new Vector3(0f, centerY, 0f);
            }
        }
#endif
    }

    record CaveLocation(
        string Id,
        string TitleUa,
        double CeilingHeightUnits,
        bool HasWater,
        bool HasCurrent,
        bool CanDrown,
        string[] SpawnPool
    );

    record SpawnEntityInfo(
        string Id,
        string NameUa,
        EntityKind Kind,
        double Weight,
        string SpawnNoteUa
    );

    record PickedSpawn(
        string Id,
        string NameUa,
        EntityKind Kind,
        double ChancePercent,
        string SpawnNoteUa
    );

#if UNITY_5_3_OR_NEWER
    class CaveEntityItemsSpawn : MonoBehaviour
    {
        [SerializeField] CharacterController engineCharacterController;
        [SerializeField] CapsuleCollider engineCapsuleCollider;
        [SerializeField] string startLocationId = "big_main_room";
        [SerializeField] bool startManualCrouch = false;
        [SerializeField] bool startHasOverheadObstacle = false;
#else
    class CaveEntityItemsSpawn
    {
#endif
        // Зріст гравця у юнітах (блоках): стоячи = 2.0, присівши = 1.0
        const double PlayerStandingHeightUnits = 2.0;
        const double PlayerCrouchingHeightUnits = 1.0;

        // Якщо висота стелі < 2.0 юнітів, гравець автоматично присідає
        const double AutoCrouchCeilingThresholdUnits = 2.0;

        // Шанси окремих подій у локації
        const double StalactiteDropAndPickupChance = 0.37; // 37%
        const double ChemosyntheticBacteriaChance = 0.45;  // 45%

        static readonly Random Rng = new Random();

        static readonly Dictionary<string, CaveLocation> Locations = new Dictionary<string, CaveLocation>
        {
            {
                "big_main_room",
                new CaveLocation(
                    "big_main_room",
                    "Головна кімната велика",
                    6.0,
                    false,
                    false,
                    false,
                    new[]
                    {
                        "bat",
                        "spider",
                        "skeleton",
                        "zombie",
                        "boss_golem",
                        "badger",
                        "marten",
                        "wild_cat",
                        "sharp_stone",
                        "club"
                    }
                )
            },
            {
                "low_main_room",
                new CaveLocation(
                    "low_main_room",
                    "Невисока головна кімната (треба нахилятися)",
                    1.4,
                    false,
                    false,
                    false,
                    new[]
                    {
                        "bat",
                        "spider",
                        "cave_cricket",
                        "ground_beetle",
                        "rove_beetle",
                        "harvestman",
                        "butterfly",
                        "centipede",
                        "woodlouse",
                        "lizard",
                        "mold"
                    }
                )
            },
            {
                "lake_main_room",
                new CaveLocation(
                    "lake_main_room",
                    "Головна кімната з озером",
                    5.0,
                    true,
                    false,
                    false,
                    new[]
                    {
                        "shrimp",
                        "amphipod",
                        "newt",
                        "guacharo",
                        "swiftlet",
                        "mosquito"
                    }
                )
            },
            {
                "low_water_room",
                new CaveLocation(
                    "low_water_room",
                    "Невисока головна кімната з водою",
                    1.4,
                    true,
                    false,
                    false,
                    new[]
                    {
                        "woodlouse",
                        "amphipod",
                        "shrimp",
                        "newt",
                        "mosquito"
                    }
                )
            },
            {
                "narrow_down",
                new CaveLocation(
                    "narrow_down",
                    "Вузький коридор який веде вниз",
                    2.0,
                    false,
                    false,
                    false,
                    new[]
                    {
                        "mold_mushroom",
                        "salamander",
                        "snake",
                        "olm",
                        "potion",
                        "mold",
                        "sharp_stone"
                    }
                )
            },
            {
                "narrow_current_down",
                new CaveLocation(
                    "narrow_current_down",
                    "Вузький коридор який веде вниз і по ньому йде течія з води",
                    2.0,
                    true,
                    true,
                    false,
                    new[]
                    {
                        "northern_blind_fish",
                        "southern_cave_fish",
                        "blind_tetra",
                        "shrimp",
                        "amphipod"
                    }
                )
            },
            {
                "long_narrow_current",
                new CaveLocation(
                    "long_narrow_current",
                    "Не широкий коридор але дуже довгий вниз з водою течією та можна втопитись",
                    2.0,
                    true,
                    true,
                    true,
                    new[]
                    {
                        "blind_salamander",
                        "snake"
                    }
                )
            }
        };

        static readonly Dictionary<string, SpawnEntityInfo> Entities = new Dictionary<string, SpawnEntityInfo>
        {
            // Усі 29 мобів з опису
            { "bat", new SpawnEntityInfo("bat", "Кажан", EntityKind.Mob, 14.0, "Агресивний моб, спавниться у великій та невисокій кімнатах") },
            { "spider", new SpawnEntityInfo("spider", "Павук", EntityKind.Mob, 13.0, "Агресивний моб, спавниться у великій та невисокій кімнатах") },
            { "skeleton", new SpawnEntityInfo("skeleton", "Скелет", EntityKind.Mob, 9.0, "Агресивний моб із луком, спавниться у великій головній кімнаті") },
            { "zombie", new SpawnEntityInfo("zombie", "Зомбі", EntityKind.Mob, 11.0, "Агресивний моб, спавниться у великій головній кімнаті") },
            { "boss_golem", new SpawnEntityInfo("boss_golem", "БОС Голем", EntityKind.Mob, 3.0, "Рідкісний бос великої головної кімнати") },
            { "badger", new SpawnEntityInfo("badger", "Борсук", EntityKind.Mob, 9.0, "Мирний моб великої головної кімнати") },
            { "marten", new SpawnEntityInfo("marten", "Куниця", EntityKind.Mob, 8.0, "Моб великої головної кімнати (атакує гравця лише після удару)") },
            { "wild_cat", new SpawnEntityInfo("wild_cat", "Дикий кіт", EntityKind.Mob, 7.0, "Агресивний моб великої головної кімнати") },
            { "cave_cricket", new SpawnEntityInfo("cave_cricket", "Печерний цвіркун", EntityKind.Mob, 14.0, "Мирна комаха невисокої кімнати") },
            { "ground_beetle", new SpawnEntityInfo("ground_beetle", "Турун", EntityKind.Mob, 10.0, "Комаха невисокої кімнати") },
            { "rove_beetle", new SpawnEntityInfo("rove_beetle", "Стафілін", EntityKind.Mob, 10.0, "Мирна комаха невисокої кімнати") },
            { "harvestman", new SpawnEntityInfo("harvestman", "Косарик", EntityKind.Mob, 10.0, "Комаха невисокої кімнати") },
            { "butterfly", new SpawnEntityInfo("butterfly", "Метелик", EntityKind.Mob, 7.0, "Мирний моб невисокої кімнати") },
            { "mosquito", new SpawnEntityInfo("mosquito", "Комар", EntityKind.Mob, 18.0, "Частий моб біля води (гине після одного укусу гравця)") },
            { "centipede", new SpawnEntityInfo("centipede", "Багатоніжка", EntityKind.Mob, 8.0, "Агресивний моб невисокої кімнати") },
            { "woodlouse", new SpawnEntityInfo("woodlouse", "Мокриця", EntityKind.Mob, 15.0, "Мирний моб у невисокій та низькій водній кімнатах") },
            { "olm", new SpawnEntityInfo("olm", "Олм", EntityKind.Mob, 15.0, "Водний/печерний моб вузького коридору вниз") },
            { "salamander", new SpawnEntityInfo("salamander", "Саламандра", EntityKind.Mob, 18.0, "Агресивний моб вузького коридору вниз") },
            { "blind_salamander", new SpawnEntityInfo("blind_salamander", "Сліпа саламандра", EntityKind.Mob, 55.0, "Основний моб довгого вузького коридору з течією (без поля зору)") },
            { "newt", new SpawnEntityInfo("newt", "Тритон", EntityKind.Mob, 18.0, "Мирний моб кімнати з озером і низької водної кімнати") },
            { "blind_tetra", new SpawnEntityInfo("blind_tetra", "Сліпа мексиканська тетра", EntityKind.Mob, 24.0, "Риба без поля зору у коридорі з течією") },
            { "northern_blind_fish", new SpawnEntityInfo("northern_blind_fish", "Північна сліпа риба", EntityKind.Mob, 26.0, "Одиначна риба без поля зору у коридорі з течією") },
            { "southern_cave_fish", new SpawnEntityInfo("southern_cave_fish", "Південна печерна риба", EntityKind.Mob, 26.0, "Придонна риба без поля зору у коридорі з течією") },
            { "shrimp", new SpawnEntityInfo("shrimp", "Креветка", EntityKind.Mob, 22.0, "Мирна водна істота біля озера, води та течії") },
            { "amphipod", new SpawnEntityInfo("amphipod", "Бокоплав", EntityKind.Mob, 20.0, "Мирна водна істота біля озера, води та течії") },
            { "guacharo", new SpawnEntityInfo("guacharo", "Гуахаро", EntityKind.Mob, 12.0, "Птах біля озера (нападає лише біля гнізда)") },
            { "swiftlet", new SpawnEntityInfo("swiftlet", "Салангана", EntityKind.Mob, 15.0, "Птах кімнати з озером (полює на комарів)") },
            { "snake", new SpawnEntityInfo("snake", "Змія", EntityKind.Mob, 35.0, "Хижак у вузькому коридорі вниз і довгому коридорі з течією") },
            { "lizard", new SpawnEntityInfo("lizard", "Ящірка", EntityKind.Mob, 10.0, "Мирний моб невисокої кімнати, швидко тікає від гравця") },

            // Усі 9 предметів, які можна брати в руки
            { "potion", new SpawnEntityInfo("potion", "Зілля", EntityKind.HandItem, 12.0, "Лікує +100 HP; спавниться у вузькому коридорі вниз") },
            { "bone", new SpawnEntityInfo("bone", "Кістка", EntityKind.HandItem, 8.0, "Предмет у руки (також випадає зі скелета із шансом 40%)") },
            { "stalactite", new SpawnEntityInfo("stalactite", "Сталактит", EntityKind.HandItem, 10.0, "Предмет у руки; окремий шанс появи та підбирання — 37%") },
            { "iron", new SpawnEntityInfo("iron", "Залізо", EntityKind.HandItem, 8.0, "Предмет у руки (також дроп зі скелета та голема; кидок 40 HP)") },
            { "club", new SpawnEntityInfo("club", "Кийок", EntityKind.HandItem, 12.0, "Предмет у руки; спавниться у великій головній кімнаті") },
            { "skeleton_armor", new SpawnEntityInfo("skeleton_armor", "Броня скелета", EntityKind.HandItem, 5.0, "Предмет у руки (одягання/зняття на R, ділить шкоду на 2.5)") },
            { "sharp_stone", new SpawnEntityInfo("sharp_stone", "Гостре каміння", EntityKind.HandItem, 12.0, "Предмет у руки; спавниться у великій кімнаті та вузькому коридорі вниз") },
            { "mold", new SpawnEntityInfo("mold", "Пліснява", EntityKind.HandItem, 9.0, "Предмет у руки; спавниться у невисокій кімнаті та вузькому коридорі вниз") },
            { "mold_mushroom", new SpawnEntityInfo("mold_mushroom", "Гриб з плісняви", EntityKind.HandItem, 25.0, "Предмет у руки; спавниться у вузькому коридорі вниз") },

            // Елемент середовища, який НЕ можна брати в руки
            { "chemosynthetic_bacteria", new SpawnEntityInfo("chemosynthetic_bacteria", "Хемосинтезуючі бактерії", EntityKind.EnvironmentElement, 10.0, "Елемент середовища: не можна взяти в руки, нічого не роблять") }
        };

#if UNITY_5_3_OR_NEWER
        void Start()
        {
            SyncEngineCollider(startLocationId, startManualCrouch, startHasOverheadObstacle);
        }
#endif

        // Визначає, чи вистачає простору над головою, щоб розпрямитися до зросту стоячи
        static bool CanStandUpSafely(double ceilingHeightUnits, bool hasOverheadObstacle = false)
        {
            return !hasOverheadObstacle && ceilingHeightUnits >= PlayerStandingHeightUnits;
        }

        // Оновлює розміри колайдера/тіла гравця при вході в зону або зміні пози
        static PlayerBodyCollider UpdatePlayerBodyForCeiling(
            double ceilingHeightUnits,
            bool manualCrouchRequested = false,
            bool hasOverheadObstacle = false)
        {
            bool mustCrouchByCeiling = ceilingHeightUnits < AutoCrouchCeilingThresholdUnits;

            if (mustCrouchByCeiling)
            {
                return new PlayerBodyCollider(
                    PlayerCrouchingHeightUnits,
                    PlayerPose.Crouching,
                    autoCrouchedByCeiling: true
                );
            }

            if (manualCrouchRequested)
            {
                return new PlayerBodyCollider(
                    PlayerCrouchingHeightUnits,
                    PlayerPose.Crouching,
                    autoCrouchedByCeiling: false
                );
            }

            if (!CanStandUpSafely(ceilingHeightUnits, hasOverheadObstacle))
            {
                return new PlayerBodyCollider(
                    PlayerCrouchingHeightUnits,
                    PlayerPose.Crouching,
                    autoCrouchedByCeiling: true
                );
            }

            return new PlayerBodyCollider(
                PlayerStandingHeightUnits,
                PlayerPose.Standing,
                autoCrouchedByCeiling: false
            );
        }

        // Реакція на вхід гравця в тригер локації (змінює висоту колайдера гравця)
        static PlayerBodyCollider OnPlayerEnterLocationTrigger(
            string locationId,
            bool manualCrouchRequested = false,
            bool hasOverheadObstacle = false)
        {
            if (!Locations.TryGetValue(locationId, out var loc))
            {
                return UpdatePlayerBodyForCeiling(
                    PlayerStandingHeightUnits,
                    manualCrouchRequested,
                    hasOverheadObstacle
                );
            }

            return UpdatePlayerBodyForCeiling(
                loc.CeilingHeightUnits,
                manualCrouchRequested,
                hasOverheadObstacle
            );
        }

#if UNITY_5_3_OR_NEWER
        // Застосовує розміри колайдера гравця до компонентів Unity на сцені
        public void SyncEngineCollider(string locationId, bool manualCrouchRequested = false, bool hasOverheadObstacle = false)
        {
            PlayerBodyCollider collider = OnPlayerEnterLocationTrigger(
                locationId,
                manualCrouchRequested,
                hasOverheadObstacle
            );
            collider.ApplyToUnityEngine(engineCharacterController, engineCapsuleCollider);
        }
#endif

        // Перевіряє, чи поміщається поточний колайдер гравця під стелею локації
        static bool DoesColliderFitCeiling(PlayerBodyCollider collider, double ceilingHeightUnits)
        {
            return collider.HeightUnits <= ceilingHeightUnits;
        }

        // Формує звіт про поточний колайдер гравця та автоматичне присідання при стелі < 2.0 юнітів
        static string BuildHeightStatusLine(
            string locationId,
            bool manualCrouchRequested,
            out PlayerBodyCollider collider,
            bool hasOverheadObstacle = false)
        {
            if (!Locations.TryGetValue(locationId, out var loc))
            {
                collider = UpdatePlayerBodyForCeiling(
                    PlayerStandingHeightUnits,
                    manualCrouchRequested,
                    hasOverheadObstacle
                );
                return "Помилка: локацію не знайдено.";
            }

            collider = OnPlayerEnterLocationTrigger(locationId, manualCrouchRequested, hasOverheadObstacle);

            if (collider.AutoCrouchedByCeiling)
            {
                return $"Стеля {loc.CeilingHeightUnits:0.0} юн. (< {AutoCrouchCeilingThresholdUnits:0.0} юн.): автоприсідання увімкнено, колайдер гравця = {collider.HeightUnits:0.0} юн. (центр Y = {collider.CenterYUnits:0.0} юн., стоячи 2.0 юн. не проходить).";
            }

            if (collider.Pose == PlayerPose.Crouching)
            {
                return $"Стеля {loc.CeilingHeightUnits:0.0} юн. (>= {AutoCrouchCeilingThresholdUnits:0.0} юн.): гравець присів сам, колайдер = {collider.HeightUnits:0.0} юн. (центр Y = {collider.CenterYUnits:0.0} юн.).";
            }

            return $"Стеля {loc.CeilingHeightUnits:0.0} юн. (>= {AutoCrouchCeilingThresholdUnits:0.0} юн.): гравець стоїть, колайдер = {collider.HeightUnits:0.0} юн. (центр Y = {collider.CenterYUnits:0.0} юн.).";
        }

        // Рахує загальну вагу пулу спавну у конкретній локації
        static double GetTotalWeight(string[] poolIds)
        {
            if (poolIds == null || poolIds.Length == 0)
            {
                return 0.0;
            }

            double sum = 0.0;
            foreach (string id in poolIds)
            {
                if (Entities.TryGetValue(id, out var info) && info.Weight > 0)
                {
                    sum += info.Weight;
                }
            }
            return sum;
        }

        // Рахує відсоток шансу появи конкретного об'єкта в пулі локації
        static double GetEntityChancePercent(string[] poolIds, string entityId)
        {
            double total = GetTotalWeight(poolIds);
            if (total <= 0.0 || !Entities.TryGetValue(entityId, out var info))
            {
                return 0.0;
            }

            return (info.Weight / total) * 100.0;
        }

        // Вибирає випадковий об'єкт із пулу локації за вагою
        static PickedSpawn PickWeightedFromLocation(string[] poolIds)
        {
            if (poolIds == null || poolIds.Length == 0)
            {
                return null;
            }

            double total = GetTotalWeight(poolIds);
            if (total <= 0.0)
            {
                return null;
            }

            double roll = Rng.NextDouble() * total;
            double cumulative = 0.0;
            SpawnEntityInfo lastValidInfo = null;

            foreach (string id in poolIds)
            {
                if (!Entities.TryGetValue(id, out var info) || info.Weight <= 0)
                {
                    continue;
                }

                lastValidInfo = info;
                cumulative += info.Weight;
                if (roll <= cumulative)
                {
                    double pct = (info.Weight / total) * 100.0;
                    return new PickedSpawn(info.Id, info.NameUa, info.Kind, pct, info.SpawnNoteUa);
                }
            }

            if (lastValidInfo != null)
            {
                double pct = (lastValidInfo.Weight / total) * 100.0;
                return new PickedSpawn(
                    lastValidInfo.Id,
                    lastValidInfo.NameUa,
                    lastValidInfo.Kind,
                    pct,
                    lastValidInfo.SpawnNoteUa
                );
            }

            return null;
        }

        // Форматує назву категорії об'єкта
        static string FormatKind(EntityKind kind)
        {
            return kind switch
            {
                EntityKind.Mob => "Моб",
                EntityKind.HandItem => "Предмет (можна в руки)",
                EntityKind.EnvironmentElement => "Елемент (не можна в руки)",
                _ => "Об'єкт"
            };
        }

        // Виводить відсотки спавну всіх об'єктів у заданій локації
        static void PrintLocationChances(string locationId)
        {
            if (!Locations.TryGetValue(locationId, out var loc))
            {
                Console.WriteLine($"Локацію не знайдено: {locationId}");
                return;
            }

            Console.WriteLine($"Шанси спавну — {loc.TitleUa} (стеля {loc.CeilingHeightUnits:0.0} юн.):");
            double sumPct = 0.0;

            foreach (string id in loc.SpawnPool)
            {
                if (!Entities.TryGetValue(id, out var info))
                {
                    continue;
                }

                double pct = GetEntityChancePercent(loc.SpawnPool, id);
                sumPct += pct;
                Console.WriteLine($"  • {info.NameUa} ({info.Id}) [{FormatKind(info.Kind)}]: {pct:0.0}%");
            }

            Console.WriteLine($"  Сума шансів пулу: {sumPct:0.0}%");
            Console.WriteLine($"  Окремий шанс сталактита (можна підібрати): {StalactiteDropAndPickupChance * 100.0:0.0}%");
            Console.WriteLine($"  Окремий шанс хемосинтезуючих бактерій (не в руки): {ChemosyntheticBacteriaChance * 100.0:0.0}%");
        }

        // Виконує спавн у конкретній локації та оновлює колайдер гравця
        static List<string> RunLocationSpawn(
            string locationId,
            int spawnsCount,
            bool manualCrouchRequested = false,
            bool hasOverheadObstacle = false)
        {
            var output = new List<string>();

            if (!Locations.TryGetValue(locationId, out var loc))
            {
                output.Add($"Помилка: невідома локація '{locationId}'.");
                return output;
            }

            string heightReport = BuildHeightStatusLine(
                locationId,
                manualCrouchRequested,
                out PlayerBodyCollider collider,
                hasOverheadObstacle
            );
            bool fits = DoesColliderFitCeiling(collider, loc.CeilingHeightUnits);

            output.Add($"=== {loc.TitleUa} ({loc.Id}) ===");
            output.Add($"Параметри: стеля {loc.CeilingHeightUnits:0.0} юн. | вода: {(loc.HasWater ? "так" : "ні")} | течія: {(loc.HasCurrent ? "так" : "ні")} | утоплення: {(loc.CanDrown ? "так" : "ні")}");
            output.Add(heightReport);
            output.Add($"Колайдер поміщається під стелею: {(fits ? "так" : "ні")}");

            for (int i = 0; i < spawnsCount; i++)
            {
                PickedSpawn item = PickWeightedFromLocation(loc.SpawnPool);
                if (item != null)
                {
                    output.Add($"  [{i + 1}] {FormatKind(item.Kind)}: {item.NameUa} ({item.Id}) — шанс {item.ChancePercent:0.0}% | {item.SpawnNoteUa}");
                }
            }

            // 37% шанс сталактита, який можна підібрати
            double stalactiteRoll = Rng.NextDouble();
            if (stalactiteRoll < StalactiteDropAndPickupChance && Entities.TryGetValue("stalactite", out _))
            {
                output.Add($"  [37% Сталактит] З'явився і можна підібрати ({stalactiteRoll * 100.0:0.0}% < 37.0%).");
            }
            else
            {
                output.Add($"  [37% Сталактит] Не з'явився ({stalactiteRoll * 100.0:0.0}% >= 37.0%).");
            }

            // 45% шанс хемосинтезуючих бактерій (не можна брати в руки)
            double bacteriaRoll = Rng.NextDouble();
            if (bacteriaRoll < ChemosyntheticBacteriaChance && Entities.TryGetValue("chemosynthetic_bacteria", out var bacteria))
            {
                output.Add($"  [45% Бактерії] {FormatKind(bacteria.Kind)}: {bacteria.NameUa} ({bacteriaRoll * 100.0:0.0}% < 45.0%) — {bacteria.SpawnNoteUa}.");
            }
            else
            {
                output.Add($"  [45% Бактерії] Не з'явилися ({bacteriaRoll * 100.0:0.0}% >= 45.0%).");
            }

            return output;
        }

        // Перевіряє поведінку колайдера та автоприсідання в усіх 7 локаціях
        static void PrintAllLocationsPoseBehavior(
            bool manualCrouchRequested = false,
            bool hasOverheadObstacle = false)
        {
            Console.WriteLine($"Зріст стоячи: {PlayerStandingHeightUnits:0.0} юн. | Зріст присівши: {PlayerCrouchingHeightUnits:0.0} юн. | Поріг автоприсідання: < {AutoCrouchCeilingThresholdUnits:0.0} юн.");
            foreach (var loc in Locations.Values)
            {
                string line = BuildHeightStatusLine(loc.Id, manualCrouchRequested, out _, hasOverheadObstacle);
                Console.WriteLine($"  • {loc.TitleUa}: {line}");
            }
        }

        // Виводить повний перелік сутностей у каталозі спавну
        static void PrintCatalogOverview()
        {
            int mobs = 0;
            int handItems = 0;
            int envElements = 0;

            foreach (var entity in Entities.Values)
            {
                if (entity.Kind == EntityKind.Mob) mobs++;
                else if (entity.Kind == EntityKind.HandItem) handItems++;
                else if (entity.Kind == EntityKind.EnvironmentElement) envElements++;
            }

            Console.WriteLine($"У каталозі: мобів — {mobs}, предметів у руки — {handItems}, елементів не в руки — {envElements}.");
            foreach (var entity in Entities.Values)
            {
                Console.WriteLine($"  - [{FormatKind(entity.Kind)}] {entity.NameUa} ({entity.Id}): {entity.SpawnNoteUa}");
            }
        }

#if !UNITY_5_3_OR_NEWER
        static void Main()
        {
            string[] allLocationIds =
            {
                "big_main_room",
                "low_main_room",
                "lake_main_room",
                "low_water_room",
                "narrow_down",
                "narrow_current_down",
                "long_narrow_current"
            };

            Console.WriteLine("=== СВІТ 2: ПЕЧЕРА — СПАВН, ВІДСОТКИ ТА ЗРІСТ ГРАВЦЯ (АВТОПРИСІДАННЯ < 2.0 ЮН.) ===");
            Console.WriteLine();

            PrintCatalogOverview();
            Console.WriteLine("==============================================================================");

            foreach (string locId in allLocationIds)
            {
                PrintLocationChances(locId);
                Console.WriteLine("------------------------------------------------------------------------------");
            }

            PrintAllLocationsPoseBehavior(manualCrouchRequested: false, hasOverheadObstacle: false);
            Console.WriteLine("==============================================================================");

            foreach (string locId in allLocationIds)
            {
                List<string> lines = RunLocationSpawn(
                    locId,
                    spawnsCount: 4,
                    manualCrouchRequested: false,
                    hasOverheadObstacle: false
                );
                foreach (string line in lines)
                {
                    Console.WriteLine(line);
                }
                Console.WriteLine("------------------------------------------------------------------------------");
            }
        }
#endif
    }
}
