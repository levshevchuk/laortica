using System;
using System.Collections.Generic;

namespace WorldOneEntityPhysics
{
    /// <summary>
    /// Структура для представлення тривимірних координат або вектора швидкості у світі.
    /// </summary>
    public struct Vector3D
    {
        public float X;
        public float Y;
        public float Z;

        public Vector3D(float x, float y, float z)
        {
            X = x;
            Y = y;
            Z = z;
        }

        public static Vector3D Zero => new Vector3D(0f, 0f, 0f);

        public static Vector3D Forward => new Vector3D(1f, 0f, 0f);

        /// <summary>
        /// Обчислює повну 3D-відстань до іншої точки.
        /// </summary>
        public float DistanceTo(Vector3D other)
        {
            float dx = X - other.X;
            float dy = Y - other.Y;
            float dz = Z - other.Z;
            return MathF.Sqrt(dx * dx + dy * dy + dz * dz);
        }

        /// <summary>
        /// Обчислює горизонтальну відстань (тільки по площині X та Z).
        /// </summary>
        public float HorizontalDistanceTo(Vector3D other)
        {
            float dx = X - other.X;
            float dz = Z - other.Z;
            return MathF.Sqrt(dx * dx + dz * dz);
        }

        public override string ToString()
        {
            return $"({X:F2}, {Y:F2}, {Z:F2})";
        }
    }

    /// <summary>
    /// Опис середовища Першого Світу: блоки, дерева, вулики та горішки.
    /// </summary>
    public sealed class WorldEnvironment
    {
        public float GroundLevel { get; set; } = 0f;
        public float WorldBoundary { get; set; } = 100f;

        private readonly Dictionary<(int x, int z), float> _blocks = new Dictionary<(int x, int z), float>
        {
            { (2, 0), 0.5f },
            { (5, 0), 1.0f },
            { (10, 2), 2.0f },
            { (7, -1), 1.5f }
        };

        private readonly Dictionary<(int x, int z), float> _trees = new Dictionary<(int x, int z), float>
        {
            { (4, 4), 3.0f },
            { (-3, 5), 4.0f },
            { (8, 6), 3.5f }
        };

        public List<Vector3D> Hives { get; } = new List<Vector3D>
        {
            new Vector3D(6f, 3.5f, 4f),
            new Vector3D(-2f, 4.2f, 5f)
        };

        public List<Vector3D> Nuts { get; } = new List<Vector3D>
        {
            new Vector3D(3f, 0f, 2f),
            new Vector3D(4.5f, 0f, 3.5f),
            new Vector3D(1f, 0f, 4f)
        };

        /// <summary>
        /// Повертає висоту поверхні (землі або блоку) у вказаних координатах.
        /// </summary>
        public float GetGroundHeight(float x, float z)
        {
            int gx = (int)MathF.Round(x);
            int gz = (int)MathF.Round(z);
            return _blocks.TryGetValue((gx, gz), out float height) ? height : GroundLevel;
        }

        /// <summary>
        /// Перевіряє, чи є попереду блок, на який сутність може застрибнути.
        /// </summary>
        public bool HasStepBlockAhead(Vector3D pos, float dirX, float dirZ, float maxStep)
        {
            int nx = (int)MathF.Round(pos.X + dirX);
            int nz = (int)MathF.Round(pos.Z + dirZ);
            float targetY = _blocks.TryGetValue((nx, nz), out float h) ? h : GroundLevel;
            float diff = targetY - pos.Y;
            return diff > 0f && diff <= maxStep;
        }

        /// <summary>
        /// Повертає висоту початку листя дерева, якщо сутність знаходиться поруч зі стовбуром.
        /// </summary>
        public float? GetTreeLeavesHeight(float x, float z)
        {
            foreach (KeyValuePair<(int x, int z), float> entry in _trees)
            {
                float dx = x - entry.Key.x;
                float dz = z - entry.Key.z;
                float dist = MathF.Sqrt(dx * dx + dz * dz);
                if (dist <= 1.5f)
                {
                    return entry.Value;
                }
            }
            return null;
        }

        /// <summary>
        /// Утримує координати сутності в межах ігрового світу.
        /// </summary>
        public Vector3D ClampToWorld(Vector3D pos)
        {
            pos.X = Math.Clamp(pos.X, -WorldBoundary, WorldBoundary);
            pos.Z = Math.Clamp(pos.Z, -WorldBoundary, WorldBoundary);
            return pos;
        }
    }

    /// <summary>
    /// Базовий абстрактний клас для всіх живих сутностей та гравця.
    /// </summary>
    public abstract class Entity
    {
        public const float Gravity = 20.0f;

        public string Name { get; }
        public Vector3D Position;
        public Vector3D Velocity;
        public Vector3D Facing;

        public float WalkSpeed { get; }
        public float RunSpeed { get; }
        public float JumpHeight { get; }
        public float JumpLength { get; }

        public bool CanJump { get; }
        public bool CanFly { get; }

        public bool IsRunning { get; set; }
        public bool IsMoving { get; set; }
        public bool OnGround { get; protected set; } = true;
        public bool IsJumping { get; protected set; }
        public string AnimationState { get; protected set; } = "idle";

        protected Vector3D JumpStartPos;

        protected Entity(
            string name,
            Vector3D position,
            float walkSpeed,
            float runSpeed,
            float jumpHeight,
            float jumpLength,
            bool canJump = true,
            bool canFly = false)
        {
            Name = name;
            Position = position;
            Velocity = Vector3D.Zero;
            Facing = Vector3D.Forward;
            WalkSpeed = walkSpeed;
            RunSpeed = runSpeed;
            JumpHeight = jumpHeight;
            JumpLength = jumpLength;
            CanJump = canJump;
            CanFly = canFly;
        }

        /// <summary>
        /// Задає нормалізований вектор напрямку руху сутності.
        /// </summary>
        public void SetDirection(float dx, float dz)
        {
            float len = MathF.Sqrt(dx * dx + dz * dz);
            if (len > 0.0001f)
            {
                Facing = new Vector3D(dx / len, 0f, dz / len);
                IsMoving = true;
            }
            else
            {
                IsMoving = false;
            }
        }

        /// <summary>
        /// Повертає поточну швидкість залежно від того, біжить сутність чи йде.
        /// </summary>
        public float GetCurrentSpeed()
        {
            if (!IsMoving)
            {
                return 0f;
            }
            return IsRunning ? RunSpeed : WalkSpeed;
        }

        /// <summary>
        /// Починає стандартний стрибок, розраховуючи початкову вертикальну швидкість.
        /// </summary>
        public virtual bool StartJump(WorldEnvironment world)
        {
            if (!CanJump || !OnGround || IsJumping)
            {
                return false;
            }

            IsJumping = true;
            OnGround = false;
            JumpStartPos = Position;
            AnimationState = "jumping";
            Velocity.Y = MathF.Sqrt(2f * Gravity * JumpHeight);
            return true;
        }

        /// <summary>
        /// Оновлює горизонтальне переміщення сутності по землі.
        /// </summary>
        protected void MoveHorizontal(float dt)
        {
            float speed = GetCurrentSpeed();
            Velocity.X = Facing.X * speed;
            Velocity.Z = Facing.Z * speed;

            Position.X += Velocity.X * dt;
            Position.Z += Velocity.Z * dt;

            if (OnGround && !IsJumping)
            {
                if (!IsMoving)
                {
                    AnimationState = "idle";
                }
                else
                {
                    AnimationState = IsRunning ? "run" : "walk";
                }
            }
        }

        /// <summary>
        /// Застосовує силу тяжіння та обробляє зіткнення із землею.
        /// </summary>
        protected void ApplyGravity(float dt, WorldEnvironment world)
        {
            if (CanFly)
            {
                return;
            }

            float groundY = world.GetGroundHeight(Position.X, Position.Z);

            if (!OnGround)
            {
                Velocity.Y -= Gravity * dt;
                Position.Y += Velocity.Y * dt;

                if (Position.Y <= groundY)
                {
                    Position.Y = groundY;
                    Velocity.Y = 0f;
                    OnGround = true;
                    IsJumping = false;
                    AnimationState = IsRunning ? "run" : "walk";
                }
            }
            else if (Position.Y > groundY)
            {
                OnGround = false;
            }
        }

        /// <summary>
        /// Головний метод оновлення фізики сутності за один тік.
        /// </summary>
        public virtual void Update(float dt, WorldEnvironment world, Player? player = null)
        {
            MoveHorizontal(dt);
            ApplyGravity(dt, world);
            Position = world.ClampToWorld(Position);
        }
    }

    /// <summary>
    /// Гравець: біг 3 бл/с, ходьба 1 бл/с, стрибок 0.5 блоку лише на наступний блок.
    /// </summary>
    public sealed class Player : Entity
    {
        public Player(Vector3D position)
            : base("Player", position, walkSpeed: 1.0f, runSpeed: 3.0f, jumpHeight: 0.5f, jumpLength: 1.0f, canJump: true)
        {
        }

        public bool TryStepJump(WorldEnvironment world)
        {
            if (world.HasStepBlockAhead(Position, Facing.X, Facing.Z, maxStep: 0.5f))
            {
                return StartJump(world);
            }
            return false;
        }
    }

    /// <summary>
    /// Слимак: біг 1.5, ходьба 0.5, стрибає на 1 блок вгору та 2 вперед під час руху.
    /// </summary>
    public sealed class Slime : Entity
    {
        private float _jumpCooldown;

        public Slime(Vector3D position)
            : base("Slime", position, walkSpeed: 0.5f, runSpeed: 1.5f, jumpHeight: 1.0f, jumpLength: 2.0f, canJump: true)
        {
        }

        public override void Update(float dt, WorldEnvironment world, Player? player = null)
        {
            if (_jumpCooldown > 0f)
            {
                _jumpCooldown -= dt;
            }

            if (IsMoving && OnGround && _jumpCooldown <= 0f)
            {
                if (StartJump(world))
                {
                    float flightTime = 2f * MathF.Sqrt(2f * JumpHeight / Gravity);
                    float horizSpeed = JumpLength / flightTime;
                    Velocity.X = Facing.X * horizSpeed;
                    Velocity.Z = Facing.Z * horizSpeed;
                    _jumpCooldown = 0.3f;
                }
            }

            if (IsJumping)
            {
                Position.X += Velocity.X * dt;
                Position.Z += Velocity.Z * dt;
            }
            else
            {
                MoveHorizontal(dt);
            }

            ApplyGravity(dt, world);
            Position = world.ClampToWorld(Position);
        }
    }

    /// <summary>
    /// Вовк: біг 6 бл/с, ходьба 0.5 бл/с, стрибок 2 блоки вгору та 3 блоки у довжину.
    /// </summary>
    public sealed class Wolf : Entity
    {
        public Wolf(Vector3D position)
            : base("Wolf", position, walkSpeed: 0.5f, runSpeed: 6.0f, jumpHeight: 2.0f, jumpLength: 3.0f, canJump: true)
        {
        }

        public override bool StartJump(WorldEnvironment world)
        {
            if (base.StartJump(world))
            {
                float flightTime = 2f * MathF.Sqrt(2f * JumpHeight / Gravity);
                float horizSpeed = JumpLength / flightTime;
                Velocity.X = Facing.X * horizSpeed;
                Velocity.Z = Facing.Z * horizSpeed;
                return true;
            }
            return false;
        }

        public override void Update(float dt, WorldEnvironment world, Player? player = null)
        {
            if (IsJumping)
            {
                Position.X += Velocity.X * dt;
                Position.Z += Velocity.Z * dt;
            }
            else
            {
                MoveHorizontal(dt);
            }

            ApplyGravity(dt, world);
            Position = world.ClampToWorld(Position);
        }
    }

    /// <summary>
    /// Бджола: літає 0.3 бл/с, тримається біля вулика, не вище +2 блоки над листям, не стрибає.
    /// </summary>
    public sealed class Bee : Entity
    {
        private float _hoverTimer;
        private readonly Random _rng = new Random();

        public Bee(Vector3D position)
            : base("Bee", position, walkSpeed: 0.3f, runSpeed: 0.3f, jumpHeight: 0f, jumpLength: 0f, canJump: false, canFly: true)
        {
            OnGround = false;
        }

        public override void Update(float dt, WorldEnvironment world, Player? player = null)
        {
            _hoverTimer += dt;
            AnimationState = "flying";

            if (world.Hives.Count > 0 && _rng.NextDouble() < 0.8)
            {
                Vector3D nearestHive = world.Hives[0];
                float bestDist = Position.DistanceTo(nearestHive);
                foreach (Vector3D hive in world.Hives)
                {
                    float d = Position.DistanceTo(hive);
                    if (d < bestDist)
                    {
                        bestDist = d;
                        nearestHive = hive;
                    }
                }

                if (bestDist > 2.5f)
                {
                    SetDirection(nearestHive.X - Position.X, nearestHive.Z - Position.Z);
                }
            }

            float waveY = MathF.Sin(_hoverTimer * 3.0f) * 0.15f;
            Position.X += Facing.X * WalkSpeed * dt;
            Position.Z += Facing.Z * WalkSpeed * dt;
            Position.Y += waveY * dt;

            float? leavesY = world.GetTreeLeavesHeight(Position.X, Position.Z);
            float maxAllowedY = leavesY.HasValue ? (leavesY.Value + 2.0f) : 5.0f;

            if (Position.Y > maxAllowedY)
            {
                Position.Y = maxAllowedY;
            }
            else if (Position.Y < 0.5f)
            {
                Position.Y = 0.5f;
            }

            Position = world.ClampToWorld(Position);
        }
    }

    /// <summary>
    /// Олень: біг 4, ходьба 1, стрибок 3x3 (пік висоти рівно на 1.5 довжини, потім падіння).
    /// </summary>
    public sealed class Deer : Entity
    {
        private float _traveledJumpDist;

        public Deer(Vector3D position)
            : base("Deer", position, walkSpeed: 1.0f, runSpeed: 4.0f, jumpHeight: 3.0f, jumpLength: 3.0f, canJump: true)
        {
        }

        public override bool StartJump(WorldEnvironment world)
        {
            if (!OnGround || IsJumping)
            {
                return false;
            }

            IsJumping = true;
            OnGround = false;
            JumpStartPos = Position;
            _traveledJumpDist = 0f;
            AnimationState = "deer_leap";
            return true;
        }

        public override void Update(float dt, WorldEnvironment world, Player? player = null)
        {
            if (IsJumping)
            {
                float stepSpeed = IsRunning ? RunSpeed : 3.0f;
                float step = stepSpeed * dt;
                Position.X += Facing.X * step;
                Position.Z += Facing.Z * step;
                _traveledJumpDist += step;

                float halfLen = JumpLength * 0.5f;
                float norm = (_traveledJumpDist - halfLen) / halfLen;
                float heightOffset = JumpHeight * (1f - norm * norm);

                float groundY = world.GetGroundHeight(Position.X, Position.Z);
                if (_traveledJumpDist >= JumpLength || heightOffset < 0f)
                {
                    Position.Y = groundY;
                    IsJumping = false;
                    OnGround = true;
                    AnimationState = IsRunning ? "run" : "walk";
                }
                else
                {
                    Position.Y = JumpStartPos.Y + heightOffset;
                }
            }
            else
            {
                MoveHorizontal(dt);
                ApplyGravity(dt, world);
            }

            Position = world.ClampToWorld(Position);
        }
    }

    /// <summary>
    /// Білка: біг 2, ходьба 0.3, шукає горішки, лазить по деревах до початку листя.
    /// </summary>
    public sealed class Squirrel : Entity
    {
        public bool IsClimbing { get; private set; }

        public Squirrel(Vector3D position)
            : base("Squirrel", position, walkSpeed: 0.3f, runSpeed: 2.0f, jumpHeight: 0f, jumpLength: 0f, canJump: false)
        {
        }

        public override void Update(float dt, WorldEnvironment world, Player? player = null)
        {
            if (world.Nuts.Count > 0 && !IsClimbing)
            {
                Vector3D nearestNut = world.Nuts[0];
                float bestDist = Position.DistanceTo(nearestNut);
                foreach (Vector3D nut in world.Nuts)
                {
                    float d = Position.DistanceTo(nut);
                    if (d < bestDist)
                    {
                        bestDist = d;
                        nearestNut = nut;
                    }
                }

                if (bestDist < 6.0f)
                {
                    IsRunning = true;
                    SetDirection(nearestNut.X - Position.X, nearestNut.Z - Position.Z);
                }
            }

            float? leavesHeight = world.GetTreeLeavesHeight(Position.X, Position.Z);
            if (leavesHeight.HasValue && IsMoving)
            {
                IsClimbing = true;
                OnGround = false;
                AnimationState = "climbing_tree";

                if (Position.Y < leavesHeight.Value)
                {
                    Position.Y += WalkSpeed * dt;
                    if (Position.Y >= leavesHeight.Value)
                    {
                        Position.Y = leavesHeight.Value;
                    }
                }
                return;
            }

            IsClimbing = false;
            MoveHorizontal(dt);
            ApplyGravity(dt, world);
            Position = world.ClampToWorld(Position);
        }
    }

    /// <summary>
    /// Кіт: біг 3.5, ходьба 0.3, стрибок 2 м, під час стрибка спина дугою, усі 4 лапи до землі.
    /// </summary>
    public sealed class Cat : Entity
    {
        public float SpineArchAngle { get; private set; }
        public bool PawsStretchDown { get; private set; }

        public Cat(Vector3D position)
            : base("Cat", position, walkSpeed: 0.3f, runSpeed: 3.5f, jumpHeight: 2.0f, jumpLength: 2.0f, canJump: true)
        {
        }

        public override void Update(float dt, WorldEnvironment world, Player? player = null)
        {
            MoveHorizontal(dt);
            ApplyGravity(dt, world);

            if (IsJumping || !OnGround)
            {
                AnimationState = "cat_arched_jump";
                SpineArchAngle = 45.0f;
                PawsStretchDown = true;
            }
            else
            {
                SpineArchAngle = 0.0f;
                PawsStretchDown = false;
            }

            Position = world.ClampToWorld(Position);
        }
    }

    /// <summary>
    /// Собака: біг 5, ходьба 0.5, стрибок 2 м на наступний блок, шанс 1/300 потягнутися до стелі.
    /// </summary>
    public sealed class Dog : Entity
    {
        private float _stretchTimer;
        private readonly Random _rng = new Random();

        public Dog(Vector3D position)
            : base("Dog", position, walkSpeed: 0.5f, runSpeed: 5.0f, jumpHeight: 2.0f, jumpLength: 1.0f, canJump: true)
        {
        }

        public bool TryJump(WorldEnvironment world)
        {
            if (!OnGround || _stretchTimer > 0f)
            {
                return false;
            }

            if (_rng.Next(1, 301) == 1)
            {
                _stretchTimer = 2.0f;
                IsMoving = false;
                AnimationState = "standing_on_hind_legs_stretching_to_ceiling";
                return true;
            }

            if (world.HasStepBlockAhead(Position, Facing.X, Facing.Z, maxStep: 2.0f))
            {
                return StartJump(world);
            }

            return false;
        }

        public override void Update(float dt, WorldEnvironment world, Player? player = null)
        {
            if (_stretchTimer > 0f)
            {
                _stretchTimer -= dt;
                AnimationState = "standing_on_hind_legs_stretching_to_ceiling";
                if (_stretchTimer <= 0f)
                {
                    AnimationState = "idle";
                }
                return;
            }

            MoveHorizontal(dt);
            ApplyGravity(dt, world);
            Position = world.ClampToWorld(Position);
        }
    }

    /// <summary>
    /// Миша: біг 1 бл/с, ходьба 0.2 бл/с, не стрибає.
    /// </summary>
    public sealed class Mouse : Entity
    {
        public Mouse(Vector3D position)
            : base("Mouse", position, walkSpeed: 0.2f, runSpeed: 1.0f, jumpHeight: 0f, jumpLength: 0f, canJump: false)
        {
        }
    }

    /// <summary>
    /// Сова: літає 2 бл/с з гілки на гілку по 3 блоки, ніколи не сідає на землю.
    /// </summary>
    public sealed class Owl : Entity
    {
        private float _flightDistanceLeft;
        private const float MinAltitude = 2.5f;

        public Owl(Vector3D position)
            : base(
                "Owl",
                new Vector3D(position.X, MathF.Max(position.Y, 3.0f), position.Z),
                walkSpeed: 2.0f,
                runSpeed: 2.0f,
                jumpHeight: 0f,
                jumpLength: 3.0f,
                canJump: false,
                canFly: true)
        {
            OnGround = false;
        }

        public void FlyToNextBranch()
        {
            if (_flightDistanceLeft <= 0f)
            {
                _flightDistanceLeft = 3.0f;
                IsMoving = true;
                AnimationState = "flying_between_branches";
            }
        }

        public override void Update(float dt, WorldEnvironment world, Player? player = null)
        {
            if (_flightDistanceLeft > 0f)
            {
                float step = MathF.Min(WalkSpeed * dt, _flightDistanceLeft);
                Position.X += Facing.X * step;
                Position.Z += Facing.Z * step;
                _flightDistanceLeft -= step;
                AnimationState = "flying_between_branches";
            }
            else
            {
                IsMoving = false;
                AnimationState = "perched_on_branch";
            }

            float groundY = world.GetGroundHeight(Position.X, Position.Z);
            if (Position.Y < groundY + MinAltitude)
            {
                Position.Y = groundY + MinAltitude;
            }

            Position = world.ClampToWorld(Position);
        }
    }

    /// <summary>
    /// Кролик: біг 3 бл/с, ходьба 0.5 бл/с, стрибки 2x2 під час руху.
    /// </summary>
    public sealed class Rabbit : Entity
    {
        private float _hopCooldown;

        public Rabbit(Vector3D position)
            : base("Rabbit", position, walkSpeed: 0.5f, runSpeed: 3.0f, jumpHeight: 2.0f, jumpLength: 2.0f, canJump: true)
        {
        }

        public override void Update(float dt, WorldEnvironment world, Player? player = null)
        {
            if (_hopCooldown > 0f)
            {
                _hopCooldown -= dt;
            }

            if (IsMoving && OnGround && _hopCooldown <= 0f)
            {
                if (StartJump(world))
                {
                    float flightTime = 2f * MathF.Sqrt(2f * JumpHeight / Gravity);
                    float horizSpeed = JumpLength / flightTime;
                    Velocity.X = Facing.X * horizSpeed;
                    Velocity.Z = Facing.Z * horizSpeed;
                    _hopCooldown = 0.25f;
                }
            }

            if (IsJumping)
            {
                Position.X += Velocity.X * dt;
                Position.Z += Velocity.Z * dt;
            }
            else
            {
                MoveHorizontal(dt);
            }

            ApplyGravity(dt, world);
            Position = world.ClampToWorld(Position);
        }
    }

    /// <summary>
    /// Бос Слимак: біг 1.5, ходьба 0.3, стрибок 1.2x2, не стрибає на гравця, має візуальну ілюзію висоти та падіння.
    /// </summary>
    public sealed class BossSlime : Entity
    {
        public float VisualY { get; private set; }
        public float VisualSquashFactor { get; private set; } = 1.0f;

        public BossSlime(Vector3D position)
            : base("BossSlime", position, walkSpeed: 0.3f, runSpeed: 1.5f, jumpHeight: 1.2f, jumpLength: 2.0f, canJump: true)
        {
            VisualY = position.Y;
        }

        public bool IsSafeToJumpNearPlayer(Player? player)
        {
            if (player == null)
            {
                return true;
            }

            Vector3D landingPos = new Vector3D(
                Position.X + Facing.X * JumpLength,
                Position.Y,
                Position.Z + Facing.Z * JumpLength);

            float distNow = Position.HorizontalDistanceTo(player.Position);
            float distLanding = landingPos.HorizontalDistanceTo(player.Position);

            if (distNow < 1.8f || distLanding < 1.5f)
            {
                return false;
            }

            return true;
        }

        public override void Update(float dt, WorldEnvironment world, Player? player = null)
        {
            if (IsMoving && OnGround && IsSafeToJumpNearPlayer(player))
            {
                if (StartJump(world))
                {
                    float flightTime = 2f * MathF.Sqrt(2f * JumpHeight / Gravity);
                    float horizSpeed = JumpLength / flightTime;
                    Velocity.X = Facing.X * horizSpeed;
                    Velocity.Z = Facing.Z * horizSpeed;
                }
            }

            if (IsJumping)
            {
                Position.X += Velocity.X * dt;
                Position.Z += Velocity.Z * dt;
            }
            else
            {
                MoveHorizontal(dt);
            }

            ApplyGravity(dt, world);
            Position = world.ClampToWorld(Position);

            float groundY = world.GetGroundHeight(Position.X, Position.Z);
            float realAirHeight = MathF.Max(0f, Position.Y - groundY);

            VisualY = groundY + (realAirHeight * 0.72f);
            VisualSquashFactor = (!OnGround && Velocity.Y < 0f) ? 1.25f : 1.0f;
        }
    }

    internal static class Program
    {
        private static void Main()
        {
            const int tickRate = 60;
            const float dt = 1.0f / tickRate;
            const float seconds = 3.0f;

            WorldEnvironment world = new WorldEnvironment();
            Player player = new Player(new Vector3D(0f, 0f, 0f));
            player.SetDirection(1f, 0f);
            player.IsRunning = true;

            List<Entity> entities = new List<Entity>
            {
                player,
                new Slime(new Vector3D(0f, 0f, 2f)),
                new Wolf(new Vector3D(-2f, 0f, 1f)),
                new Bee(new Vector3D(6f, 3.5f, 4f)),
                new Deer(new Vector3D(1f, 0f, -2f)),
                new Squirrel(new Vector3D(3.5f, 0f, 3.5f)),
                new Cat(new Vector3D(-1f, 0f, -1f)),
                new Dog(new Vector3D(4.5f, 0f, 0f)),
                new Mouse(new Vector3D(0.5f, 0f, 0.5f)),
                new Owl(new Vector3D(4f, 4f, 4f)),
                new Rabbit(new Vector3D(-3f, 0f, 2f)),
                new BossSlime(new Vector3D(-5f, 0f, 0f))
            };

            foreach (Entity ent in entities)
            {
                if (ent is not Player)
                {
                    ent.SetDirection(1f, 0.2f);
                    ent.IsRunning = true;
                }
            }

            int totalTicks = (int)(seconds * tickRate);
            for (int tick = 0; tick < totalTicks; tick++)
            {
                foreach (Entity ent in entities)
                {
                    if (ent is Player p)
                    {
                        p.TryStepJump(world);
                    }
                    else if (ent is Dog d)
                    {
                        d.TryJump(world);
                    }
                    else if (ent is Owl o && tick % 90 == 0)
                    {
                        o.FlyToNextBranch();
                    }
                    else if ((ent is Wolf || ent is Deer || ent is Cat) && tick == 30)
                    {
                        ent.StartJump(world);
                    }

                    ent.Update(dt, world, player);
                }
            }

            Console.WriteLine("=== C# РЕЗУЛЬТАТ ПЕРЕВІРКИ ФІЗИКИ (3 СЕКУНДИ) ===");
            foreach (Entity ent in entities)
            {
                string extra = ent is BossSlime boss ? $" | Візуальна Y: {boss.VisualY:F2}" : string.Empty;
                Console.WriteLine(
                    $"{ent.Name,-10} | Позиція: {ent.Position} | Стан: {ent.AnimationState}{extra}");
            }
        }
    }
}
