using System.Collections.Generic;
using UnityEngine;

public class FirstWorldAdvancedPhysics : MonoBehaviour
{
    public enum ZoneMode
    {
        Gravity,
        Water,
        Waves,
        Wind
    }

    [Header("Загальні налаштування зони")]
    public ZoneMode zoneMode = ZoneMode.Gravity;

    [Range(0.1f, 20f)]
    public float blendSpeed = 6f;

    [Header("1. Гравітація")]
    [Tooltip("1 = як у звичайному світі. Менше 1 = падіння повільніше, вище стрибок. Більше 1 = падіння швидше")]
    public float gravityScale = 1f;

    [Header("2. Вода")]
    [Range(0f, 95f)]
    [Tooltip("На скільки % вода сповільнює рух")]
    public float waterSlowPercent = 45f;
    public float buoyancyForce = 11f;
    public Vector3 currentDirection = Vector3.zero;
    public float currentForce = 0f;

    [Header("3. Хвилі")]
    public Vector3 waveDirection = Vector3.forward;
    public float wavePushForce = 14f;
    public float waveFrequency = 2.5f;
    public float waveHeight = 4.5f;
    [Range(0f, 90f)]
    [Tooltip("На скільки % гальмує рух, якщо йти проти хвилі")]
    public float againstWaveSlowPercent = 25f;

    [Header("4. Вітер")]
    public Vector3 windDirection = Vector3.right;
    public float windForce = 15f;
    public float gustStrength = 4f;
    public float gustSpeed = 2f;
    [Range(0f, 90f)]
    [Tooltip("На скільки % гальмує рух, якщо йти проти вітру")]
    public float againstWindSlowPercent = 30f;

    private readonly HashSet<Rigidbody> activeBodies = new HashSet<Rigidbody>();
    private float wavePhase = 0f;
    private float windPhase = 0f;
    private float currentInfluence = 0f;

    private void OnTriggerEnter(Collider other)
    {
        Rigidbody rb = other.GetComponentInParent<Rigidbody>();
        if (rb != null)
        {
            activeBodies.Add(rb);
        }
    }

    private void OnTriggerExit(Collider other)
    {
        Rigidbody rb = other.GetComponentInParent<Rigidbody>();
        if (rb != null)
        {
            activeBodies.Remove(rb);
        }
    }

    private void FixedUpdate()
    {
        wavePhase += Time.fixedDeltaTime * waveFrequency;
        windPhase += Time.fixedDeltaTime * gustSpeed;

        // Прибираємо знищені або вимкнені об'єкти з набору
        activeBodies.RemoveWhere(rb => rb == null || !rb.gameObject.activeInHierarchy);

        bool hasAnyInside = activeBodies.Count > 0;
        float targetInfluence = hasAnyInside ? 1f : 0f;

        currentInfluence = Mathf.MoveTowards(
            currentInfluence,
            targetInfluence,
            Time.fixedDeltaTime * blendSpeed
        );

        if (currentInfluence <= 0.0001f && !hasAnyInside)
        {
            currentInfluence = 0f;
            return;
        }

        float weight = Mathf.Clamp01(currentInfluence);

        foreach (Rigidbody rb in activeBodies)
        {
            ApplyZoneToBody(rb, weight);
        }
    }

    private void ApplyZoneToBody(Rigidbody rb, float weight)
    {
        switch (zoneMode)
        {
            case ZoneMode.Gravity:
                ApplyGravityZone(rb, weight);
                break;

            case ZoneMode.Water:
                ApplyWaterZone(rb, weight);
                break;

            case ZoneMode.Waves:
                ApplyWavesZone(rb, weight);
                break;

            case ZoneMode.Wind:
                ApplyWindZone(rb, weight);
                break;
        }
    }

    // Гравітація: < 1 сповільнює падіння, > 1 прискорює падіння
    private void ApplyGravityZone(Rigidbody rb, float weight)
    {
        Vector3 extraGravity = Physics.gravity * (gravityScale - 1f) * weight;
        rb.AddForce(extraGravity, ForceMode.Acceleration);
    }

    // Вода: підтримує вгору, додає течію та зменшує швидкість через опір
    private void ApplyWaterZone(Rigidbody rb, float weight)
    {
        rb.AddForce(Vector3.up * (buoyancyForce * weight), ForceMode.Acceleration);

        if (currentDirection.sqrMagnitude > 0.001f && currentForce != 0f)
        {
            rb.AddForce(currentDirection.normalized * (currentForce * weight), ForceMode.Acceleration);
        }

        float keepRatio = 1f - Mathf.Clamp01(waterSlowPercent / 100f);
        float effectiveRatio = Mathf.Lerp(1f, keepRatio, weight);
        float lerpStep = Mathf.Clamp01(Time.fixedDeltaTime * blendSpeed);

        Vector3 vel = rb.linearVelocity;
        vel.x = Mathf.Lerp(vel.x, vel.x * effectiveRatio, lerpStep);
        vel.z = Mathf.Lerp(vel.z, vel.z * effectiveRatio, lerpStep);
        vel.y = Mathf.Lerp(vel.y, vel.y * Mathf.Lerp(1f, keepRatio, 0.5f), lerpStep);
        rb.linearVelocity = vel;
    }

    // Хвилі: штовхають за хвилею і гальмують рух проти хвилі
    private void ApplyWavesZone(Rigidbody rb, float weight)
    {
        Vector3 dir = waveDirection.sqrMagnitude > 0.001f
            ? waveDirection.normalized
            : Vector3.forward;

        float waveSin = Mathf.Sin(wavePhase);
        float forwardBoost = Mathf.Max(0.15f, waveSin + 0.5f);

        rb.AddForce(dir * (wavePushForce * forwardBoost * weight), ForceMode.Acceleration);
        rb.AddForce(Vector3.up * (waveSin * waveHeight * weight), ForceMode.Acceleration);

        Vector3 flatVel = new Vector3(rb.linearVelocity.x, 0f, rb.linearVelocity.z);
        Vector3 flatWave = new Vector3(dir.x, 0f, dir.z).normalized;

        if (flatVel.sqrMagnitude > 0.01f && flatWave.sqrMagnitude > 0.001f)
        {
            float alignment = Vector3.Dot(flatVel.normalized, flatWave);
            if (alignment < -0.25f)
            {
                float keepRatio = 1f - Mathf.Clamp01(againstWaveSlowPercent / 100f);
                float slowStep = Mathf.Lerp(1f, keepRatio, Mathf.Clamp01(Time.fixedDeltaTime * blendSpeed * weight));

                rb.linearVelocity = new Vector3(
                    rb.linearVelocity.x * slowStep,
                    rb.linearVelocity.y,
                    rb.linearVelocity.z * slowStep
                );
            }
        }
    }

    // Вітер: прискорює за вітром (з поривами) і гальмує проти вітру
    private void ApplyWindZone(Rigidbody rb, float weight)
    {
        Vector3 dir = windDirection.sqrMagnitude > 0.001f
            ? windDirection.normalized
            : Vector3.right;

        float gust = Mathf.Sin(windPhase) * gustStrength;
        float totalWindForce = Mathf.Max(0f, windForce + gust);

        rb.AddForce(dir * (totalWindForce * weight), ForceMode.Acceleration);

        Vector3 flatVel = new Vector3(rb.linearVelocity.x, 0f, rb.linearVelocity.z);
        Vector3 flatWind = new Vector3(dir.x, 0f, dir.z).normalized;

        if (flatVel.sqrMagnitude > 0.01f && flatWind.sqrMagnitude > 0.001f)
        {
            float alignment = Vector3.Dot(flatVel.normalized, flatWind);
            if (alignment < -0.25f)
            {
                float keepRatio = 1f - Mathf.Clamp01(againstWindSlowPercent / 100f);
                float slowStep = Mathf.Lerp(1f, keepRatio, Mathf.Clamp01(Time.fixedDeltaTime * blendSpeed * weight));

                rb.linearVelocity = new Vector3(
                    rb.linearVelocity.x * slowStep,
                    rb.linearVelocity.y,
                    rb.linearVelocity.z * slowStep
                );
            }
        }
    }

    private void OnDrawGizmosSelected()
    {
        Vector3 origin = transform.position;

        if (zoneMode == ZoneMode.Wind && windDirection.sqrMagnitude > 0.001f)
        {
            Gizmos.color = Color.cyan;
            Vector3 tip = origin + windDirection.normalized * 4f;
            Gizmos.DrawLine(origin, tip);
            Gizmos.DrawSphere(tip, 0.25f);
        }
        else if (zoneMode == ZoneMode.Waves && waveDirection.sqrMagnitude > 0.001f)
        {
            Gizmos.color = Color.blue;
            Vector3 tip = origin + waveDirection.normalized * 4f;
            Gizmos.DrawLine(origin, tip);
            Gizmos.DrawSphere(tip, 0.25f);
        }
        else if (zoneMode == ZoneMode.Water && currentDirection.sqrMagnitude > 0.001f)
        {
            Gizmos.color = new Color(0f, 0.7f, 0.7f);
            Vector3 tip = origin + currentDirection.normalized * 3.5f;
            Gizmos.DrawLine(origin, tip);
            Gizmos.DrawSphere(tip, 0.2f);
        }
    }
}
