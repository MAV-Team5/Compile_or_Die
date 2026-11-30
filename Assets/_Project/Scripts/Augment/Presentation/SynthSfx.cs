using UnityEngine;

/// <summary>
/// <c>Resources/Sfx/</c> 에 배치된 전용 CC0 1.0 효과음을 캐시해 재생하는 런타임 효과음 허브.
/// 모든 재생은 <see cref="SfxPlayer"/> 를 거쳐 볼륨 설정·티어 덕킹·피치 변조를 따른다.
/// </summary>
public static class SynthSfx
{
    const int SampleRate = 22050;

    static AudioClip perfectDodgeClip;
    static AudioClip[] overclockClips;
    static AudioClip overclockSurgeClip;
    static AudioClip critClip;
    static AudioClip eliteDownClip;
    static AudioClip levelShockClip;
    static AudioClip ultReadyClip;
    static AudioClip overdriveBashClip;
    static AudioClip overdriveZshClip;
    static AudioClip overdriveCmdClip;
    static AudioClip domeBlockClip;
    static AudioClip domeDetonateClip;
    static AudioClip synergyUnlockClip;
    static AudioClip syncTickClip;
    static AudioClip eventCompleteClip;
    static AudioClip bossWarningClip;
    static AudioClip achievementClip;
    static AudioClip leashLockClip;
    static AudioClip leashSnapClip;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics()
    {
        perfectDodgeClip = null;
        overclockClips = null;
        overclockSurgeClip = null;
        critClip = null;
        eliteDownClip = null;
        levelShockClip = null;
        ultReadyClip = null;
        overdriveBashClip = null;
        overdriveZshClip = null;
        overdriveCmdClip = null;
        domeBlockClip = null;
        domeDetonateClip = null;
        synergyUnlockClip = null;
        syncTickClip = null;
        eventCompleteClip = null;
        bossWarningClip = null;
        achievementClip = null;
        leashLockClip = null;
        leashSnapClip = null;
    }

    static AudioClip LoadOrFallback(ref AudioClip cache, string resourceName, System.Func<AudioClip> fallback)
    {
        if (cache == null)
            cache = Resources.Load<AudioClip>("Sfx/" + resourceName);
        if (cache == null && fallback != null)
            cache = fallback();
        return cache;
    }

    public static void PlayPerfectDodge()
    {
        AudioClip clip = LoadOrFallback(ref perfectDodgeClip, "sfx_perfect_dodge",
            () => BuildArpeggio("Synth_Evade", new[] { 660f, 990f, 1320f }, 0.055f, 0.14f, 0.55f));
        SfxPlayer.Play(clip, 0.72f, 0.15f, SfxTier.Priority);
    }

    public static void PlayOverclockUp(int tier)
    {
        overclockClips ??= new AudioClip[4];
        int idx = Mathf.Clamp(tier - 1, 0, overclockClips.Length - 1);

        if (overclockClips[idx] == null)
        {
            float baseHz = 440f + idx * 110f;
            LoadOrFallback(ref overclockClips[idx], $"sfx_overclock_{idx + 1}", () => BuildArpeggio(
                $"Synth_Overclock_{tier}",
                new[] { baseHz, baseHz * 1.25f, baseHz * 1.5f, baseHz * 2f },
                0.048f, 0.13f, 0.50f));
        }

        SfxPlayer.Play(overclockClips[idx], 0.65f, 0.12f, SfxTier.Priority);
    }

    public static void PlayOverclockSurge()
    {
        AudioClip clip = LoadOrFallback(ref overclockSurgeClip, "sfx_overclock_surge",
            () => BuildSweep("Synth_Surge", 190f, 880f, 0.28f, 0.60f, addPunch: true));
        SfxPlayer.Play(clip, 0.78f, 0.2f, SfxTier.Priority);
    }

    public static void PlayCrit()
    {
        AudioClip clip = LoadOrFallback(ref critClip, "sfx_crit",
            () => BuildSweep("Synth_Crit", 1350f, 1950f, 0.055f, 0.35f, addPunch: false));
        SfxPlayer.Play(clip, 0.28f, 0.09f, SfxTier.Combat);
    }

    public static void PlayEliteDown()
    {
        AudioClip clip = LoadOrFallback(ref eliteDownClip, "sfx_elite_down",
            () => BuildArpeggio("Synth_EliteDown", new[] { 523.25f, 659.25f, 783.99f, 1046.5f }, 0.06f, 0.18f, 0.55f));
        SfxPlayer.Play(clip, 0.75f, 0.15f, SfxTier.Priority);
    }

    public static void PlayLevelShock()
    {
        AudioClip clip = LoadOrFallback(ref levelShockClip, "sfx_level_shock",
            () => BuildSweep("Synth_LevelShock", 260f, 780f, 0.22f, 0.48f, addPunch: true));
        SfxPlayer.Play(clip, 0.62f, 0.15f, SfxTier.Priority);
    }

    public static void PlayUltReady()
    {
        AudioClip clip = LoadOrFallback(ref ultReadyClip, "sfx_ult_ready",
            () => BuildArpeggio("Synth_UltReady", new[] { 523.25f, 659.25f, 783.99f, 1046.5f }, 0.05f, 0.18f, 0.55f));
        SfxPlayer.Play(clip, 0.78f, 0.25f, SfxTier.Priority);
    }

    public static void PlayOverdriveActivate() => PlayOverdriveBash();

    public static void PlayOverdriveBash()
    {
        AudioClip clip = LoadOrFallback(ref overdriveBashClip, "sfx_overdrive_bash",
            () => BuildSweep("Synth_Overdrive_Bash", 120f, 1180f, 0.36f, 0.70f, addPunch: true));
        SfxPlayer.Play(clip, 0.85f, 0.2f, SfxTier.Priority);
    }

    public static void PlayOverdriveZsh()
    {
        AudioClip clip = LoadOrFallback(ref overdriveZshClip, "sfx_overdrive_zsh",
            () => BuildSweep("Synth_Overdrive_Zsh", 220f, 1380f, 0.30f, 0.65f, addPunch: true));
        SfxPlayer.Play(clip, 0.82f, 0.2f, SfxTier.Priority);
    }

    public static void PlayOverdriveCmd()
    {
        AudioClip clip = LoadOrFallback(ref overdriveCmdClip, "sfx_overdrive_cmd",
            () => BuildSweep("Synth_Overdrive_Cmd", 160f, 920f, 0.32f, 0.65f, addPunch: true));
        SfxPlayer.Play(clip, 0.82f, 0.2f, SfxTier.Priority);
    }

    public static void PlayDomeBlock()
    {
        AudioClip clip = LoadOrFallback(ref domeBlockClip, "sfx_dome_block",
            () => BuildSweep("Synth_DomeBlock", 900f, 1450f, 0.06f, 0.45f, addPunch: false));
        SfxPlayer.Play(clip, 0.58f, 0.12f, SfxTier.Priority);
    }

    public static void PlayDomeDetonate()
    {
        AudioClip clip = LoadOrFallback(ref domeDetonateClip, "sfx_dome_detonate",
            () => BuildSweep("Synth_DomeDetonate", 140f, 760f, 0.35f, 0.70f, addPunch: true));
        SfxPlayer.Play(clip, 0.85f, 0.2f, SfxTier.Priority);
    }

    public static void PlaySynergyUnlock()
    {
        AudioClip clip = LoadOrFallback(ref synergyUnlockClip, "sfx_synergy_unlock",
            () => BuildArpeggio("Synth_Synergy", new[] { 523.25f, 659.25f, 783.99f, 1046.50f, 1318.51f }, 0.055f, 0.20f, 0.58f));
        SfxPlayer.Play(clip, 0.78f, 0.2f, SfxTier.Priority);
    }

    public static void PlaySyncTick(float progress)
    {
        AudioClip clip = LoadOrFallback(ref syncTickClip, "sfx_sync_tick",
            () => BuildSweep("Synth_SyncTick", 620f, 760f, 0.045f, 0.32f, addPunch: false));
        float pitch = Mathf.Lerp(0.85f, 1.55f, Mathf.Clamp01(progress));
        SfxPlayer.PlayPitched(clip, 0.35f, pitch, 0.1f, SfxTier.Ambient);
    }

    public static void PlayEventComplete()
    {
        AudioClip clip = LoadOrFallback(ref eventCompleteClip, "sfx_event_complete",
            () => BuildArpeggio("Synth_EventDone", new[] { 587.33f, 880f, 1174.66f }, 0.055f, 0.22f, 0.58f));
        SfxPlayer.Play(clip, 0.80f, 0.2f, SfxTier.Priority);
    }

    public static void PlayBossWarning()
    {
        AudioClip clip = LoadOrFallback(ref bossWarningClip, "sfx_boss_warning",
            () => BuildArpeggio("Synth_BossWarn", new[] { 311.13f, 233.08f, 311.13f, 233.08f }, 0.14f, 0.22f, 0.65f));
        SfxPlayer.Play(clip, 0.82f, 0.5f, SfxTier.Priority);
    }

    public static void PlayAchievement()
    {
        AudioClip clip = LoadOrFallback(ref achievementClip, "sfx_achievement",
            () => BuildArpeggio("Synth_Achieve", new[] { 587.33f, 739.99f, 880f, 1174.66f }, 0.06f, 0.25f, 0.55f));
        SfxPlayer.Play(clip, 0.78f, 0.2f, SfxTier.Priority);
    }

    public static void PlayLeashLock()
    {
        AudioClip clip = LoadOrFallback(ref leashLockClip, "sfx_leash_lock",
            () => BuildArpeggio("Synth_LeashLock", new[] { 440f, 660f, 880f }, 0.045f, 0.12f, 0.55f));
        SfxPlayer.Play(clip, 0.75f, 0.2f, SfxTier.Hazard);
    }

    public static void PlayLeashSnap()
    {
        AudioClip clip = LoadOrFallback(ref leashSnapClip, "sfx_leash_snap",
            () => BuildSweep("Synth_LeashSnap", 240f, 900f, 0.16f, 0.60f, addPunch: true));
        SfxPlayer.Play(clip, 0.80f, 0.2f, SfxTier.Priority);
    }

    static AudioClip BuildArpeggio(string name, float[] notes, float stepSec, float tailSec, float gain)
    {
        float totalSec = notes.Length * stepSec + tailSec;
        int totalSamples = Mathf.Max(1, Mathf.CeilToInt(totalSec * SampleRate));
        var data = new float[totalSamples];

        for (int n = 0; n < notes.Length; n++)
        {
            int start = Mathf.RoundToInt(n * stepSec * SampleRate);
            int len = Mathf.RoundToInt((stepSec + tailSec) * SampleRate);
            float freq = notes[n];

            for (int i = 0; i < len && start + i < totalSamples; i++)
            {
                float t = (float)i / SampleRate;
                float env = Mathf.Exp(-t * 14f) * Mathf.Min(1f, t / 0.004f);
                float wave = Mathf.Sin(2f * Mathf.PI * freq * t) * 0.7f
                           + Mathf.Sin(4f * Mathf.PI * freq * t) * 0.3f;
                data[start + i] = Mathf.Clamp(data[start + i] + wave * env * gain, -1f, 1f);
            }
        }

        AudioClip clip = AudioClip.Create(name, totalSamples, 1, SampleRate, false);
        clip.SetData(data, 0);
        return clip;
    }

    static AudioClip BuildSweep(string name, float startHz, float endHz, float durationSec, float gain, bool addPunch)
    {
        int totalSamples = Mathf.Max(1, Mathf.CeilToInt(durationSec * SampleRate));
        var data = new float[totalSamples];
        float phase = 0f;

        for (int i = 0; i < totalSamples; i++)
        {
            float p = (float)i / totalSamples;
            float t = (float)i / SampleRate;
            float freq = Mathf.Lerp(startHz, endHz, p * p);
            phase += 2f * Mathf.PI * freq / SampleRate;

            float env = (1f - p) * (1f - p) * Mathf.Min(1f, t / 0.003f);
            float sample = Mathf.Sin(phase) * 0.75f + Mathf.Sign(Mathf.Sin(phase)) * 0.15f;

            if (addPunch && t < 0.09f)
            {
                float subEnv = Mathf.Exp(-t * 32f);
                sample += Mathf.Sin(2f * Mathf.PI * 110f * t) * subEnv * 0.6f;
            }

            data[i] = Mathf.Clamp(sample * env * gain, -1f, 1f);
        }

        AudioClip clip = AudioClip.Create(name, totalSamples, 1, SampleRate, false);
        clip.SetData(data, 0);
        return clip;
    }
}
