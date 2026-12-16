using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(AudioSource), typeof(Renderer))]
public class DrumPad : MonoBehaviour
{
    [Header("Identity")]
    [SerializeField] private string padId = "Snare";

    [Header("Audio")]
    [SerializeField] private AudioClip[] clips;
    [SerializeField, Range(0f, 1f)] private float minVolume = 0.2f;
    [SerializeField, Range(0f, 2f)] private float maxVolume = 1f;

    [Header("Visual Feedback")]
    [SerializeField] private float sinkDepth = 0.035f;
    [SerializeField] private float recoverySpeed = 24f;
    [SerializeField] private Color hitEmissionColor = new Color(0.2f, 0.8f, 1f, 1f);
    [SerializeField] private float emissionIntensity = 2.5f;

    private static readonly Dictionary<string, DrumPad> PadRegistry = new Dictionary<string, DrumPad>(8);
    private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

    private AudioSource _audioSource;
    private Renderer _renderer;
    private MaterialPropertyBlock _propBlock;
    private Vector3 _restLocalPos;
    private float _hitEnvelope;
    private int _sampleIndex;

    public string PadId => padId;

    public static void HandlePadHit(string id, float intensity)
    {
        if (!string.IsNullOrEmpty(id) && PadRegistry.TryGetValue(id, out DrumPad pad))
        {
            pad.Hit(intensity);
        }
    }

    private void Awake()
    {
        _audioSource = GetComponent<AudioSource>();
        _audioSource.playOnAwake = false;
        _audioSource.spatialBlend = 0f;

        _renderer = GetComponent<Renderer>();
        _propBlock = new MaterialPropertyBlock();
        _restLocalPos = transform.localPosition;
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

    public void TriggerHit(float intensity) => Hit(intensity);

    public void Hit(float intensity)
    {
        float clamped = Mathf.Clamp01(intensity);

        if (clips != null && clips.Length > 0)
        {
            AudioClip clip = clips[_sampleIndex];
            _sampleIndex = (_sampleIndex + 1) % clips.Length;

            if (clip != null)
            {
                float volume = Mathf.Lerp(minVolume, maxVolume, clamped);
                _audioSource.PlayOneShot(clip, volume);
            }
        }

        _hitEnvelope = clamped;
        ApplyVisual(_hitEnvelope);
    }

    private void Update()
    {
        if (_hitEnvelope <= 0f) return;

        _hitEnvelope *= Mathf.Exp(-recoverySpeed * Time.deltaTime);
        if (_hitEnvelope < 0.002f)
        {
            _hitEnvelope = 0f;
        }

        ApplyVisual(_hitEnvelope);
    }

    private void ApplyVisual(float amount)
    {
        Vector3 pos = _restLocalPos;
        pos.y -= sinkDepth * amount;
        transform.localPosition = pos;

        _renderer.GetPropertyBlock(_propBlock);
        _propBlock.SetColor(EmissionColorId, hitEmissionColor * (emissionIntensity * amount));
        _renderer.SetPropertyBlock(_propBlock);
    }
}
