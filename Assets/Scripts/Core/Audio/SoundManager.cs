using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Quản lý âm thanh trung tâm (Zero-GC AudioSource Pool + SoundLibrarySO + Procedural AudioClip.Create fallback).
/// Giải phóng sạch các procedural AudioClip trong OnDestroy().
/// </summary>
public class SoundManager : MonoBehaviour
{
    public static SoundManager Instance { get; private set; }

    private const int SampleRate = 22050;
    private const int AudioSourcePoolSize = 6;

    [Header("Cấu hình Âm thanh")]
    [SerializeField] private SoundLibrarySO soundLibrary;
    [SerializeField, Range(0f, 1f)] private float masterVolume = 0.85f;
    [SerializeField] private bool isMuted = false;

    private AudioSource[] sourcePool;
    private int sourceCursor;
    private AudioClip[] resolvedClips;
    private float[] lastPlayUnscaledTimes;
    private readonly List<AudioClip> generatedClips = new List<AudioClip>();

    private bool isCombatSubscribed;
    private bool isGameManagerSubscribed;
    private GameManager subscribedGameManager;

    public bool IsMuted => isMuted;
    public float MasterVolume => masterVolume;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        InitializeAudioPool();
        BuildClipCache();
    }

    private void OnEnable()
    {
        SubscribeEvents();
    }

    private void Start()
    {
        SubscribeEvents();
    }

    private void OnDisable()
    {
        UnsubscribeEvents();
    }

    private void OnDestroy()
    {
        UnsubscribeEvents();

        for (int i = 0; i < generatedClips.Count; i++)
        {
            if (generatedClips[i] != null)
            {
                if (Application.isPlaying) Destroy(generatedClips[i]);
                else DestroyImmediate(generatedClips[i]);
            }
        }
        generatedClips.Clear();

        if (Instance == this)
        {
            Instance = null;
        }
    }

    public void SetMasterVolume(float volume)
    {
        masterVolume = Mathf.Clamp01(volume);
    }

    public void SetMuted(bool muted)
    {
        isMuted = muted;
    }

    public bool HasClipFor(SoundEffectId id)
    {
        int idx = (int)id;
        return resolvedClips != null && idx >= 0 && idx < resolvedClips.Length && resolvedClips[idx] != null;
    }

    public void PlaySfx(SoundEffectId id, float volumeScale = 1f)
    {
        if (isMuted || masterVolume <= 0.001f || sourcePool == null || sourcePool.Length == 0)
        {
            return;
        }

        int idx = (int)id;
        if (resolvedClips == null || idx < 0 || idx >= resolvedClips.Length)
        {
            return;
        }

        float minInterval = GetMinCooldown(id);
        float now = Time.unscaledTime;
        if (now - lastPlayUnscaledTimes[idx] < minInterval)
        {
            return;
        }
        lastPlayUnscaledTimes[idx] = now;

        AudioClip clip = resolvedClips[idx];
        if (clip == null)
        {
            return;
        }

        float libMaster = soundLibrary != null ? soundLibrary.masterVolume : 1f;
        float libSfx = soundLibrary != null ? soundLibrary.sfxVolume : 0.8f;
        float finalVol = Mathf.Clamp01(masterVolume * libMaster * libSfx * volumeScale);

        AudioSource src = sourcePool[sourceCursor];
        sourceCursor = (sourceCursor + 1) % sourcePool.Length;
        if (src != null)
        {
            src.pitch = GetPitchVariation(id);
            src.PlayOneShot(clip, finalVol);
        }
    }

    private void InitializeAudioPool()
    {
        sourcePool = new AudioSource[AudioSourcePoolSize];
        for (int i = 0; i < AudioSourcePoolSize; i++)
        {
            GameObject ch = new GameObject($"SFX_Channel_{i}");
            ch.transform.SetParent(transform, false);
            AudioSource src = ch.AddComponent<AudioSource>();
            src.playOnAwake = false;
            src.loop = false;
            src.spatialBlend = 0f;
            sourcePool[i] = src;
        }
    }

    private void BuildClipCache()
    {
        int enumCount = Enum.GetValues(typeof(SoundEffectId)).Length;
        resolvedClips = new AudioClip[enumCount];
        lastPlayUnscaledTimes = new float[enumCount];

        for (int i = 0; i < enumCount; i++)
        {
            lastPlayUnscaledTimes[i] = -10f;
            SoundEffectId id = (SoundEffectId)i;
            AudioClip configured = soundLibrary != null ? soundLibrary.GetClip(id) : null;
            if (configured != null)
            {
                resolvedClips[i] = configured;
            }
            else
            {
                AudioClip synth = CreateProceduralClip(id);
                resolvedClips[i] = synth;
                if (synth != null)
                {
                    generatedClips.Add(synth);
                }
            }
        }
    }

    private AudioClip CreateProceduralClip(SoundEffectId id)
    {
        return id switch
        {
            SoundEffectId.Shoot => SynthesizeTone("SFX_Proc_Shoot", 0.08f, 520f, 190f, 0.28f, addNoise: true),
            SoundEffectId.ReloadStart => SynthesizeTone("SFX_Proc_ReloadStart", 0.11f, 310f, 440f, 0.25f, addNoise: false),
            SoundEffectId.ReloadComplete => SynthesizeTwoStepTone("SFX_Proc_ReloadComplete", 0.16f, 520f, 780f, 0.30f),
            SoundEffectId.Hit => SynthesizeTone("SFX_Proc_Hit", 0.055f, 240f, 120f, 0.20f, addNoise: true),
            SoundEffectId.CritHit => SynthesizeTwoStepTone("SFX_Proc_CritHit", 0.12f, 720f, 1080f, 0.28f),
            SoundEffectId.Kill => SynthesizeTone("SFX_Proc_Kill", 0.14f, 380f, 110f, 0.28f, addNoise: false),
            SoundEffectId.LevelUp => SynthesizeTwoStepTone("SFX_Proc_LevelUp", 0.30f, 523f, 784f, 0.32f),
            SoundEffectId.PlayerHurt => SynthesizeTone("SFX_Proc_PlayerHurt", 0.18f, 210f, 85f, 0.36f, addNoise: true),
            SoundEffectId.PlayerHeal => SynthesizeTwoStepTone("SFX_Proc_PlayerHeal", 0.22f, 440f, 660f, 0.28f),
            SoundEffectId.BossSpawn => SynthesizeTone("SFX_Proc_BossSpawn", 0.45f, 145f, 68f, 0.40f, addNoise: true),
            SoundEffectId.Victory => SynthesizeTwoStepTone("SFX_Proc_Victory", 0.38f, 587f, 880f, 0.34f),
            SoundEffectId.GameOver => SynthesizeTone("SFX_Proc_GameOver", 0.42f, 260f, 95f, 0.36f, addNoise: false),
            _ => SynthesizeTone("SFX_Proc_Default", 0.08f, 440f, 440f, 0.22f, addNoise: false)
        };
    }

    private static AudioClip SynthesizeTone(
        string clipName,
        float duration,
        float startFreq,
        float endFreq,
        float amplitude,
        bool addNoise)
    {
        int sampleCount = Mathf.Max(64, Mathf.RoundToInt(SampleRate * duration));
        float[] samples = new float[sampleCount];
        double phase = 0.0;
        uint rngState = 2463534242u;

        for (int i = 0; i < sampleCount; i++)
        {
            float t = i / (float)(sampleCount - 1);
            float env = (1f - t) * Mathf.Min(1f, t * 18f);
            float freq = Mathf.Lerp(startFreq, endFreq, t);
            phase += (2.0 * Math.PI * freq) / SampleRate;
            float wave = (float)Math.Sin(phase);

            if (addNoise)
            {
                rngState ^= rngState << 13;
                rngState ^= rngState >> 17;
                rngState ^= rngState << 5;
                float noise = ((rngState & 0xFFFF) / 32768f) - 1f;
                wave = wave * 0.72f + noise * 0.28f;
            }

            samples[i] = Mathf.Clamp(wave * env * amplitude, -0.95f, 0.95f);
        }

        AudioClip clip = AudioClip.Create(clipName, sampleCount, 1, SampleRate, false);
        clip.SetData(samples, 0);
        return clip;
    }

    private static AudioClip SynthesizeTwoStepTone(
        string clipName,
        float duration,
        float freqA,
        float freqB,
        float amplitude)
    {
        int sampleCount = Mathf.Max(64, Mathf.RoundToInt(SampleRate * duration));
        float[] samples = new float[sampleCount];
        double phase = 0.0;

        for (int i = 0; i < sampleCount; i++)
        {
            float t = i / (float)(sampleCount - 1);
            float env = (1f - t) * Mathf.Min(1f, t * 20f);
            float freq = t < 0.45f ? freqA : freqB;
            phase += (2.0 * Math.PI * freq) / SampleRate;
            samples[i] = Mathf.Clamp((float)Math.Sin(phase) * env * amplitude, -0.95f, 0.95f);
        }

        AudioClip clip = AudioClip.Create(clipName, sampleCount, 1, SampleRate, false);
        clip.SetData(samples, 0);
        return clip;
    }

    private static float GetMinCooldown(SoundEffectId id)
    {
        return id switch
        {
            SoundEffectId.Shoot => 0.04f,
            SoundEffectId.Hit => 0.04f,
            SoundEffectId.CritHit => 0.05f,
            SoundEffectId.Kill => 0.06f,
            _ => 0.02f
        };
    }

    private static float GetPitchVariation(SoundEffectId id)
    {
        return id switch
        {
            SoundEffectId.Shoot => UnityEngine.Random.Range(0.95f, 1.06f),
            SoundEffectId.Hit => UnityEngine.Random.Range(0.92f, 1.08f),
            SoundEffectId.CritHit => UnityEngine.Random.Range(0.98f, 1.08f),
            _ => 1f
        };
    }

    private void SubscribeEvents()
    {
        if (!isCombatSubscribed)
        {
            CombatEventBus.OnShoot += HandleShoot;
            CombatEventBus.OnHit += HandleHit;
            CombatEventBus.OnKill += HandleKill;
            CombatEventBus.OnReload += HandleReload;
            CombatEventBus.OnTakeDamage += HandleTakeDamage;
            CombatEventBus.OnHeal += HandleHeal;
            isCombatSubscribed = true;
        }

        if (!isGameManagerSubscribed && GameManager.Instance != null)
        {
            subscribedGameManager = GameManager.Instance;
            subscribedGameManager.OnGameStateChanged += HandleGameStateChanged;
            isGameManagerSubscribed = true;
        }
    }

    private void UnsubscribeEvents()
    {
        if (isCombatSubscribed)
        {
            CombatEventBus.OnShoot -= HandleShoot;
            CombatEventBus.OnHit -= HandleHit;
            CombatEventBus.OnKill -= HandleKill;
            CombatEventBus.OnReload -= HandleReload;
            CombatEventBus.OnTakeDamage -= HandleTakeDamage;
            CombatEventBus.OnHeal -= HandleHeal;
            isCombatSubscribed = false;
        }

        if (isGameManagerSubscribed)
        {
            if (subscribedGameManager != null)
            {
                subscribedGameManager.OnGameStateChanged -= HandleGameStateChanged;
            }
            subscribedGameManager = null;
            isGameManagerSubscribed = false;
        }
    }

    private void HandleShoot(WeaponEventContext ctx) => PlaySfx(SoundEffectId.Shoot, 0.9f);
    private void HandleHit(HitEventContext ctx) => PlaySfx(ctx.IsCrit ? SoundEffectId.CritHit : SoundEffectId.Hit, 0.7f);
    private void HandleKill(KillEventContext ctx) => PlaySfx(SoundEffectId.Kill, 0.85f);
    private void HandleReload(WeaponEventContext ctx) => PlaySfx(SoundEffectId.ReloadComplete, 0.95f);
    private void HandleTakeDamage(PlayerDamageEventContext ctx) => PlaySfx(SoundEffectId.PlayerHurt, 1f);
    private void HandleHeal(PlayerHealEventContext ctx) => PlaySfx(SoundEffectId.PlayerHeal, 0.9f);

    private void HandleGameStateChanged(GameState newState)
    {
        switch (newState)
        {
            case GameState.LevelUp:
                PlaySfx(SoundEffectId.LevelUp, 0.95f);
                break;
            case GameState.BossPhase:
                PlaySfx(SoundEffectId.BossSpawn, 1f);
                break;
            case GameState.Victory:
                PlaySfx(SoundEffectId.Victory, 1f);
                break;
            case GameState.GameOver:
                PlaySfx(SoundEffectId.GameOver, 1f);
                break;
        }
    }
}
