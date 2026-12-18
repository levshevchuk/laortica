using System;
using System.Collections.Generic;

namespace StarFieldSystem
{
    public enum EntityKind
    {
        Player,
        Slime,
        Wolf,
        Bee,
        Deer,
        Squirrel,
        Cat,
        Dog,
        Mouse,
        Owl,
        Rabbit,
        SlimeBoss
    }

    public class FieldProfile
    {
        public int ForwardBlocks { get; }
        public int WidthBlocks { get; }
        public bool NightOnlyBonus { get; }

        public FieldProfile(int forwardBlocks, int widthBlocks, bool nightOnlyBonus = false)
        {
            ForwardBlocks = forwardBlocks;
            WidthBlocks = widthBlocks;
            NightOnlyBonus = nightOnlyBonus;
        }
    }

    public class FieldEntity
    {
        public string Name { get; }
        public EntityKind Kind { get; }
        public int DistanceFromStarCenter { get; set; }

        public FieldEntity(string name, EntityKind kind, int distanceFromStarCenter)
        {
            Name = name;
            Kind = kind;
            DistanceFromStarCenter = distanceFromStarCenter;
        }
    }

    public class FieldCheckResult
    {
        public string EntityName { get; }
        public int FinalForwardBlocks { get; }
        public int FinalWidthBlocks { get; }
        public int DistanceFromCenter { get; }
        public bool FitsInsideStarRadius { get; }
        public bool IsWithinStarZone { get; }

        public FieldCheckResult(
            string entityName,
            int finalForwardBlocks,
            int finalWidthBlocks,
            int distanceFromCenter,
            bool fitsInsideStarRadius,
            bool isWithinStarZone)
        {
            EntityName = entityName;
            FinalForwardBlocks = finalForwardBlocks;
            FinalWidthBlocks = finalWidthBlocks;
            DistanceFromCenter = distanceFromCenter;
            FitsInsideStarRadius = fitsInsideStarRadius;
            IsWithinStarZone = isWithinStarZone;
        }
    }

    public class StarFieldController
    {
        private const int BaseForwardBlocks = 35;
        private const int BaseWidthBlocks = 18;
        private readonly Dictionary<EntityKind, FieldProfile> _profiles;

        public int StarFieldRadius { get; set; }
        public bool IsNight { get; set; }

        public StarFieldController(int starFieldRadius, bool isNight)
        {
            StarFieldRadius = starFieldRadius;
            IsNight = isNight;
            _profiles = CreateDefaultProfiles();
        }

        private Dictionary<EntityKind, FieldProfile> CreateDefaultProfiles()
        {
            return new Dictionary<EntityKind, FieldProfile>
            {
                { EntityKind.Player, new FieldProfile(0, 0, false) },
                { EntityKind.Slime, new FieldProfile(0, 0, false) },
                { EntityKind.Wolf, new FieldProfile(6, 8, false) },
                { EntityKind.Bee, new FieldProfile(0, 0, false) },
                { EntityKind.Deer, new FieldProfile(12, 10, false) },
                { EntityKind.Squirrel, new FieldProfile(-6, -5, false) },
                { EntityKind.Cat, new FieldProfile(10, 10, true) },
                { EntityKind.Dog, new FieldProfile(0, 0, false) },
                { EntityKind.Mouse, new FieldProfile(10, 5, false) },
                { EntityKind.Owl, new FieldProfile(12, 0, true) },
                { EntityKind.Rabbit, new FieldProfile(0, 0, false) },
                { EntityKind.SlimeBoss, new FieldProfile(0, 0, false) }
            };
        }

        public (int forward, int width) CalculateDimensions(EntityKind kind)
        {
            int forward = BaseForwardBlocks;
            int width = BaseWidthBlocks;

            if (_profiles.TryGetValue(kind, out FieldProfile profile))
            {
                if (!profile.NightOnlyBonus || IsNight)
                {
                    forward += profile.ForwardBlocks;
                    width += profile.WidthBlocks;
                }
            }

            return (forward, width);
        }

        public FieldCheckResult EvaluateEntity(FieldEntity entity)
        {
            var (forward, width) = CalculateDimensions(entity.Kind);
            bool fitsRadius = forward <= StarFieldRadius && width <= StarFieldRadius;
            bool inZone = entity.DistanceFromStarCenter <= StarFieldRadius && fitsRadius;

            return new FieldCheckResult(
                entity.Name,
                forward,
                width,
                entity.DistanceFromStarCenter,
                fitsRadius,
                inZone
            );
        }

        public List<FieldCheckResult> EvaluateAll(IEnumerable<FieldEntity> entities)
        {
            List<FieldCheckResult> results = new List<FieldCheckResult>();
            foreach (FieldEntity entity in entities)
            {
                results.Add(EvaluateEntity(entity));
            }
            return results;
        }

        public void PrintReport(IEnumerable<FieldEntity> entities)
        {
            string timeLabel = IsNight ? "Ніч" : "День";
            Console.WriteLine($"Поле зорі | Радіус: {StarFieldRadius} блоків | Час: {timeLabel}");
            Console.WriteLine(new string('-', 76));

            List<FieldCheckResult> results = EvaluateAll(entities);
            foreach (FieldCheckResult item in results)
            {
                string fitsText = item.FitsInsideStarRadius ? "Так" : "Ні";
                string zoneText = item.IsWithinStarZone ? "У полі" : "Поза полем";
                Console.WriteLine(
                    $"{item.EntityName,-12} | Вперед: {item.FinalForwardBlocks,2} бл. | " +
                    $"Ширина: {item.FinalWidthBlocks,2} бл. | Відстань: {item.DistanceFromCenter,2} бл. | " +
                    $"Вміщається: {fitsText,-3} | Статус: {zoneText}"
                );
            }
            Console.WriteLine();
        }
    }

    public class Program
    {
        public static List<FieldEntity> CreateEntityList()
        {
            return new List<FieldEntity>
            {
                new FieldEntity("player", EntityKind.Player, 15),
                new FieldEntity("slime", EntityKind.Slime, 10),
                new FieldEntity("wolf", EntityKind.Wolf, 22),
                new FieldEntity("bee", EntityKind.Bee, 8),
                new FieldEntity("deer", EntityKind.Deer, 30),
                new FieldEntity("squirrel", EntityKind.Squirrel, 12),
                new FieldEntity("cat", EntityKind.Cat, 18),
                new FieldEntity("dog", EntityKind.Dog, 14),
                new FieldEntity("mouse", EntityKind.Mouse, 9),
                new FieldEntity("owl", EntityKind.Owl, 25),
                new FieldEntity("rabbit", EntityKind.Rabbit, 16),
                new FieldEntity("slime boss", EntityKind.SlimeBoss, 38)
            };
        }

        public static void Main()
        {
            List<FieldEntity> entities = CreateEntityList();

            StarFieldController dayController = new StarFieldController(starFieldRadius: 45, isNight: false);
            dayController.PrintReport(entities);

            StarFieldController nightController = new StarFieldController(starFieldRadius: 45, isNight: true);
            nightController.PrintReport(entities);
        }
    }
}
