using System;
using System.Collections.Generic;
using UnityEngine;

public class HitDetector : MonoBehaviour
{
    [Header("One Euro Filter (suave en reposo, sin lag al golpear)")]
    [Tooltip("Frecuencia de corte mínima en Hz (bajar si tiembla en reposo)")]
    [SerializeField, Range(0.5f, 15f)] private float minCutoffHz = 2.0f;
    [Tooltip("Cuánto reduce el suavizado al mover rápido (subir para menos lag)")]
    [SerializeField, Range(0f, 12f)] private float speedBeta = 4.0f;
    [SerializeField, Range(1f, 30f)] private float derivativeCutoffHz = 12f;

    [Header("Detección (velocidad en alturas de imagen por segundo)")]
    [Tooltip("Velocidad descendente mínima para considerar que arrancó un golpe")]
    [SerializeField] private float downSpeedThreshold = 0.8f;
    [Tooltip("Velocidad pico que se mapea a intensidad 1.0")]
    [SerializeField] private float maxSpeedForIntensity = 3.5f;
    [Tooltip("El golpe se dispara cuando la velocidad cae por debajo de pico * este valor")]
    [Range(0.1f, 0.95f)]
    [SerializeField] private float brakeRatio = 0.5f;
    [Tooltip("Si el movimiento descendente dura más que esto, se descarta")]
    [SerializeField] private float maxStrokeDuration = 0.5f;
    [Tooltip("Tiempo muerto por mano después de un golpe")]
    [SerializeField] private float cooldown = 0.10f;
    [SerializeField, Range(0f, 0.5f)] private float minIntensity = 0.15f;

    [Header("Visibilidad de manos")]
    [Tooltip("Segundos sin paquetes antes de ocultar una mano perdida")]
    [SerializeField] private float handTimeoutSeconds = 0.25f;

    public event Action<HitEvent> OnHit;

    private class HandState
    {
        public bool initialized;
        public Vector2 position;
        public Vector2 rawPosition;
        public double lastTime;
        public double lastWallTime;
        public float vy;          // positiva = bajando
        public bool armed;
        public float peakSpeed;
        public double armedTime;
        public double cooldownUntil;
    }

    private readonly Dictionary<int, HandState> hands = new Dictionary<int, HandState>();

    public bool TryGetPosition(int handId, out Vector2 position)
    {
        if (hands.TryGetValue(handId, out var s) &&
            s.initialized &&
            (Time.unscaledTimeAsDouble - s.lastWallTime) <= handTimeoutSeconds)
        {
            position = s.position;
            return true;
        }
        position = default;
        return false;
    }

    public bool IsArmed(int handId)
    {
        return hands.TryGetValue(handId, out var s) &&
               s.armed &&
               (Time.unscaledTimeAsDouble - s.lastWallTime) <= handTimeoutSeconds;
    }

    public void ResetHand(int handId)
    {
        hands.Remove(handId);
    }

    public void Feed(HandSample sample)
    {
        if (!hands.TryGetValue(sample.HandId, out var s))
        {
            s = new HandState();
            hands[sample.HandId] = s;
        }

        s.lastWallTime = Time.unscaledTimeAsDouble;

        if (!s.initialized)
        {
            s.position = sample.Position;
            s.rawPosition = sample.Position;
            s.lastTime = sample.Timestamp;
            s.initialized = true;
            return;
        }

        float dt = (float)(sample.Timestamp - s.lastTime);
        if (dt <= 1e-5f) return;
        s.lastTime = sample.Timestamp;

        if (dt > 0.25f)
        {
            s.position = sample.Position;
            s.rawPosition = sample.Position;
            s.vy = 0f;
            s.armed = false;
            return;
        }

        // One Euro Filter: derivada filtrada + corte adaptativo según velocidad
        float rawVy = (sample.Position.y - s.rawPosition.y) / dt;
        float dAlpha = SmoothingFactor(dt, derivativeCutoffHz);
        float filteredVy = Mathf.Lerp(s.vy, rawVy, dAlpha);

        float speed = Mathf.Max(
            Vector2.Distance(sample.Position, s.rawPosition) / dt,
            Mathf.Abs(filteredVy));
        float cutoff = minCutoffHz + speedBeta * speed;
        float posAlpha = SmoothingFactor(dt, cutoff);

        Vector2 newPos = Vector2.Lerp(s.position, sample.Position, posAlpha);
        s.vy = Mathf.Lerp(s.vy, (newPos.y - s.position.y) / dt, dAlpha);
        s.position = newPos;
        s.rawPosition = sample.Position;

        Evaluate(sample.HandId, s, sample.Timestamp, rawVy);
    }

    private static float SmoothingFactor(float dt, float cutoffHz)
    {
        float tau = 1f / (2f * Mathf.PI * Mathf.Max(cutoffHz, 0.01f));
        return 1f / (1f + tau / dt);
    }

    private void Evaluate(int handId, HandState s, double t, float rawVy)
    {
        if (!s.armed)
        {
            if (s.vy > downSpeedThreshold && rawVy > 0f && t >= s.cooldownUntil)
            {
                s.armed = true;
                s.peakSpeed = s.vy;
                s.armedTime = t;
            }
            return;
        }

        if (t - s.armedTime > maxStrokeDuration)
        {
            s.armed = false;
            return;
        }

        if (s.vy > s.peakSpeed)
        {
            s.peakSpeed = s.vy;
            return;
        }

        // Dispara al frenar o en rebote inmediato (rawVy <= 0)
        if (s.vy <= s.peakSpeed * brakeRatio || rawVy <= -0.15f)
        {
            s.armed = false;
            s.cooldownUntil = t + cooldown;

            float k = Mathf.InverseLerp(downSpeedThreshold, maxSpeedForIntensity, s.peakSpeed);
            float intensity = Mathf.Lerp(minIntensity, 1f, Mathf.Clamp01(k));

            OnHit?.Invoke(new HitEvent(handId, s.position, intensity, t));
        }
    }
}
