using System;

namespace WorldOneEntityPhysics
{
    public enum TimeOfDayPhase
    {
        Dawn,    // Світанок
        Day,     // День
        Dusk,    // Захід сонця
        Night    // Ніч
    }

    public struct ColorRGBA
    {
        public float R;
        public float G;
        public float B;
        public float A;

        public ColorRGBA(float r, float g, float b, float a = 1f)
        {
            R = Math.Clamp(r, 0f, 1f);
            G = Math.Clamp(g, 0f, 1f);
            B = Math.Clamp(b, 0f, 1f);
            A = Math.Clamp(a, 0f, 1f);
        }

        public static ColorRGBA Lerp(ColorRGBA a, ColorRGBA b, float t)
        {
            float clamped = Math.Clamp(t, 0f, 1f);
            return new ColorRGBA(
                a.R + (b.R - a.R) * clamped,
                a.G + (b.G - a.G) * clamped,
                a.B + (b.B - a.B) * clamped,
                a.A + (b.A - a.A) * clamped);
        }

        public override string ToString()
        {
            return $"RGBA({R:F2}, {G:F2}, {B:F2}, {A:F2})";
        }
    }

    public sealed class DayNightCycle
    {
        // Палітра кольорів неба та світла для кожної фази
        private static readonly ColorRGBA NightSky = new ColorRGBA(0.05f, 0.08f, 0.22f);
        private static readonly ColorRGBA DawnSky = new ColorRGBA(0.95f, 0.58f, 0.45f);
        private static readonly ColorRGBA DaySky = new ColorRGBA(0.42f, 0.75f, 1.00f);
        private static readonly ColorRGBA DuskSky = new ColorRGBA(0.88f, 0.36f, 0.25f);

        private static readonly ColorRGBA NightLight = new ColorRGBA(0.22f, 0.28f, 0.55f);
        private static readonly ColorRGBA DawnLight = new ColorRGBA(1.00f, 0.78f, 0.62f);
        private static readonly ColorRGBA DayLight = new ColorRGBA(1.00f, 0.98f, 0.92f);
        private static readonly ColorRGBA DuskLight = new ColorRGBA(0.95f, 0.52f, 0.35f);

        // Тривалість повної доби в ігрових секундах (за замовчуванням 120 сек = 2 хв)
        public float DayDurationSeconds { get; }

        // Поточний час доби у діапазоні [0.0, 24.0) годин
        public float CurrentHour { get; private set; }

        // Лічильник прожитих днів
        public int DayCount { get; private set; } = 1;

        // Чи увімкнено плин часу
        public bool IsPaused { get; set; }

        // Множник швидкості часу (1.0 = стандартно)
        public float TimeScale { get; set; } = 1.0f;

        // Поточна фаза доби
        public TimeOfDayPhase CurrentPhase { get; private set; }

        // Поточні кольори та інтенсивність освітлення (0.0 .. 1.0)
        public ColorRGBA SkyColor { get; private set; }
        public ColorRGBA AmbientLightColor { get; private set; }
        public float LightIntensity { get; private set; }

        // Механіки, які впливають на світ та сутностей
        public float VisionRangeMultiplier { get; private set; } = 1.0f;
        public float OwlActivityMultiplier { get; private set; } = 1.0f;
        public bool AreHivesQuiet { get; private set; }

        public event Action<TimeOfDayPhase>? OnPhaseChanged;
        public event Action<int>? OnNewDay;

        public DayNightCycle(float dayDurationSeconds = 120f, float startHour = 8f)
        {
            DayDurationSeconds = dayDurationSeconds > 1f ? dayDurationSeconds : 120f;
            CurrentHour = ((startHour % 24f) + 24f) % 24f;
            RecalculateVisualsAndMechanics();
        }

        public void Update(float dt)
        {
            if (IsPaused || dt <= 0f)
            {
                return;
            }

            float hoursPerSecond = 24f / DayDurationSeconds;
            CurrentHour += dt * hoursPerSecond * TimeScale;

            while (CurrentHour >= 24f)
            {
                CurrentHour -= 24f;
                DayCount++;
                OnNewDay?.Invoke(DayCount);
            }

            while (CurrentHour < 0f)
            {
                CurrentHour += 24f;
            }

            TimeOfDayPhase previousPhase = CurrentPhase;
            RecalculateVisualsAndMechanics();

            if (CurrentPhase != previousPhase)
            {
                OnPhaseChanged?.Invoke(CurrentPhase);
            }
        }

        public void SetHour(float hour)
        {
            TimeOfDayPhase previousPhase = CurrentPhase;
            CurrentHour = ((hour % 24f) + 24f) % 24f;
            RecalculateVisualsAndMechanics();

            if (CurrentPhase != previousPhase)
            {
                OnPhaseChanged?.Invoke(CurrentPhase);
            }
        }

        public bool IsNight()
        {
            return CurrentPhase == TimeOfDayPhase.Night;
        }

        private void RecalculateVisualsAndMechanics()
        {
            // Світанок: 05:00 - 08:00
            if (CurrentHour >= 5f && CurrentHour < 8f)
            {
                CurrentPhase = TimeOfDayPhase.Dawn;
                float t = (CurrentHour - 5f) / 3f;
                SkyColor = ColorRGBA.Lerp(NightSky, DawnSky, Math.Min(t * 2f, 1f));
                if (t > 0.5f)
                {
                    SkyColor = ColorRGBA.Lerp(DawnSky, DaySky, (t - 0.5f) * 2f);
                }

                AmbientLightColor = ColorRGBA.Lerp(NightLight, DawnLight, Math.Min(t * 2f, 1f));
                if (t > 0.5f)
                {
                    AmbientLightColor = ColorRGBA.Lerp(DawnLight, DayLight, (t - 0.5f) * 2f);
                }

                LightIntensity = 0.35f + 0.65f * t;
                VisionRangeMultiplier = 0.75f + 0.25f * t;
                OwlActivityMultiplier = 1.2f - 0.4f * t;
                AreHivesQuiet = false;
            }
            // День: 08:00 - 18:00
            else if (CurrentHour >= 8f && CurrentHour < 18f)
            {
                CurrentPhase = TimeOfDayPhase.Day;
                SkyColor = DaySky;
                AmbientLightColor = DayLight;
                LightIntensity = 1.0f;
                VisionRangeMultiplier = 1.0f;
                OwlActivityMultiplier = 0.5f;
                AreHivesQuiet = false;
            }
            // Захід сонця: 18:00 - 21:00
            else if (CurrentHour >= 18f && CurrentHour < 21f)
            {
                CurrentPhase = TimeOfDayPhase.Dusk;
                float t = (CurrentHour - 18f) / 3f;
                SkyColor = ColorRGBA.Lerp(DaySky, DuskSky, Math.Min(t * 2f, 1f));
                if (t > 0.5f)
                {
                    SkyColor = ColorRGBA.Lerp(DuskSky, NightSky, (t - 0.5f) * 2f);
                }

                AmbientLightColor = ColorRGBA.Lerp(DayLight, DuskLight, Math.Min(t * 2f, 1f));
                if (t > 0.5f)
                {
                    AmbientLightColor = ColorRGBA.Lerp(DuskLight, NightLight, (t - 0.5f) * 2f);
                }

                LightIntensity = 1.0f - 0.7f * t;
                VisionRangeMultiplier = 1.0f - 0.4f * t;
                OwlActivityMultiplier = 1.0f + 0.5f * t;
                AreHivesQuiet = t > 0.6f;
            }
            // Ніч: 21:00 - 05:00
            else
            {
                CurrentPhase = TimeOfDayPhase.Night;
                SkyColor = NightSky;
                AmbientLightColor = NightLight;
                LightIntensity = 0.25f;
                VisionRangeMultiplier = 0.55f;
                OwlActivityMultiplier = 1.6f;
                AreHivesQuiet = true;
            }
        }

        public string GetFormattedClock()
        {
            int totalMinutes = (int)(CurrentHour * 60f);
            int hours = (totalMinutes / 60) % 24;
            int minutes = totalMinutes % 60;
            return $"{hours:D2}:{minutes:D2}";
        }
    }
}
