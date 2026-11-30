using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 효과음 중요도 계층.
/// 낮은 티어는 높은 티어가 울릴 때 자동으로 덕킹(볼륨 감소)되어 중요한 소리가 묻히지 않게 한다.
/// </summary>
public enum SfxTier
{
    Ambient = 0,
    Combat = 1,
    Hazard = 2,
    Priority = 3
}

/// <summary>
/// 효과음 재생기. 티어별 AudioSource를 재사용해서 오브젝트를 만들지 않고,
/// 피치 랜덤화와 덕킹이 티어별로 독립적으로 동작하게 한다.
/// </summary>
public static class SfxPlayer
{
    /// <summary>같은 클립을 이 시간 안에 다시 재생하지 않는다. 폭발이 여러 명을 맞힐 때 귀 아픈 것 방지.</summary>
    public const float DefaultInterval = 0.05f;

    const int TierCount = 4;
    const float DuckRecoveryRate = 4f;

    struct TierConfig
    {
        public float baseScale;
        public float minGap;
        public float pitchMin;
        public float pitchMax;
    }

    static readonly TierConfig[] Configs =
    {
        // Ambient
        new() { baseScale = 0.26f, minGap = 0.075f, pitchMin = 0.93f, pitchMax = 1.07f },
        // Combat
        new() { baseScale = 0.48f, minGap = 0.045f, pitchMin = 0.96f, pitchMax = 1.04f },
        // Hazard
        new() { baseScale = 0.78f, minGap = 0.025f, pitchMin = 1.00f, pitchMax = 1.00f },
        // Priority
        new() { baseScale = 1.00f, minGap = 0.000f, pitchMin = 1.00f, pitchMax = 1.00f },
    };

    static readonly AudioSource[] sources = new AudioSource[TierCount];
    static readonly float[] lastTierPlayed = { float.NegativeInfinity, float.NegativeInfinity, float.NegativeInfinity, float.NegativeInfinity };
    static readonly float[] duckMultipliers = { 1f, 1f, 1f, 1f };
    static readonly float[] duckHoldRemain = new float[TierCount];
    static readonly Dictionary<AudioClip, float> lastPlayed = new();
    static DuckUpdater updater;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics()
    {
        lastPlayed.Clear();
        for (int i = 0; i < TierCount; i++)
        {
            sources[i] = null;
            lastTierPlayed[i] = float.NegativeInfinity;
            duckMultipliers[i] = 1f;
            duckHoldRemain[i] = 0f;
        }
        updater = null;
    }

    /// <summary>기존 시그니처 호환용 (기본 티어: <see cref="SfxTier.Combat"/>).</summary>
    public static void Play(AudioClip clip, float volume = 1f, float minInterval = 0f)
        => Play(clip, volume, minInterval, SfxTier.Combat);

    /// <summary>티어를 지정해 효과음을 재생한다.</summary>
    public static void Play(AudioClip clip, float volume, SfxTier tier)
        => Play(clip, volume, 0f, tier);

    /// <param name="minInterval">
    /// 같은 클립을 다시 틀기까지의 최소 간격(초). 0 이하면 <see cref="DefaultInterval"/> (Priority는 0).
    ///
    /// 부르는 쪽마다 달라야 한다 — 관통 투사체가 열 명을 스치는 것과
    /// 단발 근접이 한 명을 치는 것은 필요한 간격이 다르다.
    /// </param>
    public static void Play(AudioClip clip, float volume, float minInterval, SfxTier tier)
        => PlayInternal(clip, volume, minInterval, tier, pitchOverride: -1f);

    /// <summary>지정한 피치로 효과음을 재생한다 (연속 획득 상승음 등).</summary>
    public static void PlayPitched(AudioClip clip, float volume, float pitch, float minInterval = 0f, SfxTier tier = SfxTier.Combat)
        => PlayInternal(clip, volume, minInterval, tier, pitchOverride: Mathf.Clamp(pitch, 0.25f, 3f));

    static void PlayInternal(AudioClip clip, float volume, float minInterval, SfxTier tier, float pitchOverride)
    {
        if (clip == null) return;

        int idx = Mathf.Clamp((int)tier, 0, TierCount - 1);
        TierConfig cfg = Configs[idx];
        float now = Time.unscaledTime;

        if (cfg.minGap > 0f && now - lastTierPlayed[idx] < cfg.minGap) return;

        float clipGap = minInterval > 0f ? minInterval : (tier == SfxTier.Priority ? 0f : DefaultInterval);
        if (clipGap > 0f && lastPlayed.TryGetValue(clip, out float last) && now - last < clipGap) return;

        lastTierPlayed[idx] = now;
        lastPlayed[clip] = now;

        Ensure();

        if (tier == SfxTier.Hazard)
        {
            ApplyDuck(SfxTier.Ambient, 0.45f, 0.20f);
            ApplyDuck(SfxTier.Combat, 0.68f, 0.20f);
        }
        else if (tier == SfxTier.Priority)
        {
            ApplyDuck(SfxTier.Ambient, 0.38f, 0.24f);
            ApplyDuck(SfxTier.Combat, 0.58f, 0.24f);
        }

        AudioSource src = sources[idx];
        src.pitch = pitchOverride > 0f
            ? pitchOverride
            : (cfg.pitchMin < cfg.pitchMax ? Random.Range(cfg.pitchMin, cfg.pitchMax) : cfg.pitchMin);
        src.PlayOneShot(clip, volume * cfg.baseScale * SoundSettings.SfxScale);
    }

    /// <summary>기존 시그니처 호환용 (기본 티어: <see cref="SfxTier.Combat"/>).</summary>
    public static void PlayAny(AudioClip[] clips, float volume = 1f, float minInterval = 0f)
        => PlayAny(clips, volume, minInterval, SfxTier.Combat);

    /// <summary>
    /// 여러 후보 중 하나를 랜덤으로 골라 지정한 티어로 재생한다.
    ///
    /// <b>같은 소리가 반복되는 것이 효과음이 피곤해지는 제일 큰 원인이다.</b>
    /// 적 사망음처럼 짧은 시간에 수십 번 울리는 것일수록 변형이 필요하다.
    /// </summary>
    public static void PlayAny(AudioClip[] clips, float volume, float minInterval, SfxTier tier)
    {
        AudioClip clip = PickClip(clips);
        if (clip != null) Play(clip, volume, minInterval, tier);
    }

    /// <summary>여러 후보 중 하나를 골라 지정한 피치로 재생한다.</summary>
    public static void PlayAnyPitched(AudioClip[] clips, float volume, float pitch, float minInterval = 0f, SfxTier tier = SfxTier.Combat)
    {
        AudioClip clip = PickClip(clips);
        if (clip != null) PlayPitched(clip, volume, pitch, minInterval, tier);
    }

    static AudioClip PickClip(AudioClip[] clips)
    {
        if (clips == null || clips.Length == 0) return null;

        AudioClip clip = clips[Random.Range(0, clips.Length)];

        // 빈 칸이 섞여 있어도 소리가 사라지지 않게 한 번 더 훑는다
        if (clip == null)
        {
            for (int i = 0; i < clips.Length && clip == null; i++) clip = clips[i];
        }

        return clip;
    }

    static void ApplyDuck(SfxTier targetTier, float targetVolume, float duration)
    {
        int i = (int)targetTier;
        duckMultipliers[i] = Mathf.Min(duckMultipliers[i], targetVolume);
        duckHoldRemain[i] = Mathf.Max(duckHoldRemain[i], duration);
        if (sources[i] != null) sources[i].volume = duckMultipliers[i];
    }

    static void Ensure()
    {
        if (updater != null && sources[0] != null) return;

        var go = new GameObject("SfxPlayer") { hideFlags = HideFlags.HideAndDontSave };
        Object.DontDestroyOnLoad(go);

        for (int i = 0; i < TierCount; i++)
        {
            AudioSource src = go.AddComponent<AudioSource>();
            src.playOnAwake = false;
            src.volume = duckMultipliers[i];
            sources[i] = src;
        }

        updater = go.AddComponent<DuckUpdater>();
    }

    sealed class DuckUpdater : MonoBehaviour
    {
        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            for (int i = 0; i < TierCount; i++)
            {
                if (duckHoldRemain[i] > 0f)
                {
                    duckHoldRemain[i] -= dt;
                }
                else if (duckMultipliers[i] < 1f)
                {
                    duckMultipliers[i] = Mathf.MoveTowards(duckMultipliers[i], 1f, dt * DuckRecoveryRate);
                    if (sources[i] != null) sources[i].volume = duckMultipliers[i];
                }
            }
        }
    }
}
