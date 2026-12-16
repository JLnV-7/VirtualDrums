using System.Collections;
using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(AudioSource))]
public partial class DrumPad : MonoBehaviour
{
    [Header("Identity")]
    [SerializeField] private string padId = "Snare";

    [Header("Audio")]
    [Tooltip("Sample base. Se usa si no hay capas cargadas.")]
    [SerializeField] private AudioClip clip;

    [Tooltip("Variantes para golpes suaves (round-robin). Opcional.")]
    [SerializeField] private AudioClip[] softLayer;

    [Tooltip("Variantes para golpes fuertes (round-robin). Opcional.")]
    [SerializeField] private AudioClip[] hardLayer;

    [Tooltip("Por debajo de este valor de intensidad se usa la capa suave")]
    [SerializeField, Range(0.1f, 0.9f)] private float layerThreshold = 0.55f;

    [Tooltip("Cómo se traduce la intensidad (eje X) en volumen (eje Y)")]
    [SerializeField] private AnimationCurve volumeCurve = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);

    [SerializeField, Range(0f, 1f)] private float minVolume = 0.2f;

    [Header("Feedback visual")]
    [SerializeField] private float sinkDistance = 0.05f;
    [SerializeField] private float hitDuration = 0.08f;
    [SerializeField] private Color flashColor = Color.white;
    [SerializeField] private float flashIntensity = 2f;

    private static readonly Dictionary<string, DrumPad> PadRegistry = new Dictionary<string, DrumPad>(8);
    private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

    private AudioSource source;
    private Renderer rend;
    private MaterialPropertyBlock propBlock;
    private Vector3 restLocalPosition;
    private Coroutine hitRoutine;

    // Último índice usado por capa (0 = suave, 1 = fuerte) para no repetir el mismo sample dos veces seguidas
    private readonly int[] lastIndex = { -1, -1 };

    public string PadId => padId;

    public static void HandlePadHit(string id, float intensity)
    {
        if (!string.IsNullOrEmpty(id) && PadRegistry.TryGetValue(id, out DrumPad pad))
        {
            pad.TriggerHit(intensity);
        }
    }

    private void Awake()
    {
        source = GetComponent<AudioSource>();
        source.playOnAwake = false;
        source.spatialBlend = 0f; // 2D: sin atenuación por distancia

        rend = GetComponent<Renderer>();
        if (rend != null)
        {
            propBlock = new MaterialPropertyBlock();
            ApplyEmission(Color.black);
        }

        restLocalPosition = transform.localPosition;
    }

    private void OnEnable()
    {
        if (!string.IsNullOrEmpty(padId))
        {
            PadRegistry[padId] = this;
        }
    }

    private void OnDisable()
    {
        if (!string.IsNullOrEmpty(padId) &&
            PadRegistry.TryGetValue(padId, out DrumPad current) &&
            current == this)
        {
            PadRegistry.Remove(padId);
        }
    }

    public void Hit(float intensity) => TriggerHit(intensity);

    public void SetWorldPosition(Vector3 worldPos)
    {
        if (hitRoutine != null)
        {
            StopCoroutine(hitRoutine);
            hitRoutine = null;
        }
        transform.position = worldPos;
        restLocalPosition = transform.localPosition;
        ApplyEmission(Color.black);
    }

    /// <summary>
    /// Dispara el pad. intensity va de 0.0 a 1.0.
    /// </summary>
    public void TriggerHit(float intensity)
    {
        intensity = Mathf.Clamp01(intensity);

        // 1) Audio primero: nunca debe esperar a la animación
        AudioClip chosen = PickClip(intensity);
        if (chosen != null)
        {
            float shaped = Mathf.Clamp01(volumeCurve.Evaluate(intensity));
            float volume = Mathf.Lerp(minVolume, 1f, shaped);
            source.PlayOneShot(chosen, volume);
        }

        // 2) Feedback visual
        if (hitRoutine != null)
        {
            StopCoroutine(hitRoutine);
            ResetVisuals();
        }
        hitRoutine = StartCoroutine(HitAnimation(intensity));
    }

    private AudioClip PickClip(float intensity)
    {
        bool wantSoft = intensity < layerThreshold;

        AudioClip[] primary = wantSoft ? softLayer : hardLayer;
        AudioClip[] secondary = wantSoft ? hardLayer : softLayer;
        int primaryLayer = wantSoft ? 0 : 1;
        int secondaryLayer = wantSoft ? 1 : 0;

        if (HasClips(primary)) return PickFrom(primary, primaryLayer);
        if (HasClips(secondary)) return PickFrom(secondary, secondaryLayer);
        return clip;
    }

    private static bool HasClips(AudioClip[] pool)
    {
        return pool != null && pool.Length > 0;
    }

    private AudioClip PickFrom(AudioClip[] pool, int layer)
    {
        if (pool.Length == 1)
        {
            lastIndex[layer] = 0;
            return pool[0];
        }

        int idx;
        do
        {
            idx = Random.Range(0, pool.Length);
        } while (idx == lastIndex[layer]);

        lastIndex[layer] = idx;
        return pool[idx];
    }

    private IEnumerator HitAnimation(float intensity)
    {
        float elapsed = 0f;
        float sink = sinkDistance * Mathf.Lerp(0.4f, 1f, intensity);
        Color flash = flashColor * (flashIntensity * intensity);

        while (elapsed < hitDuration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / hitDuration);

            // Curva 0 -> 1 -> 0: se hunde y vuelve
            float pulse = Mathf.Sin(t * Mathf.PI);

            transform.localPosition = restLocalPosition + Vector3.down * (sink * pulse);
            ApplyEmission(flash * pulse);

            yield return null;
        }

        ResetVisuals();
        hitRoutine = null;
    }

    private void ResetVisuals()
    {
        transform.localPosition = restLocalPosition;
        ApplyEmission(Color.black);
    }

    private void ApplyEmission(Color color)
    {
        if (rend == null || propBlock == null) return;
        rend.GetPropertyBlock(propBlock);
        propBlock.SetColor(EmissionColorId, color);
        rend.SetPropertyBlock(propBlock);
    }
}
