using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Stage 01 데이터를 복제해 더 빠른 웨이브와 매운 배율의 <c>Stage 02 : KERNEL PANIC</c> 을 런타임 생성한다.
/// 씬 YAML을 건드리지 않고도 상위 도전 스테이지를 제공한다.
/// </summary>
public static class Stage02Factory
{
    static StageData cached;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() => cached = null;

    public static StageData GetOrCreate(StageData baseStage)
    {
        if (cached != null) return cached;
        if (baseStage == null) return null;

        StageData s = Object.Instantiate(baseStage);
        s.name = "Stage 02 Kernel Panic";
        s.hideFlags = HideFlags.DontUnloadUnusedAsset;
        s.stageId = 2;
        s.displayName = "Stage 02 : KERNEL PANIC";
        s.bootLines = new[]
        {
            "$ gcc -O3 -DKERNEL_PANIC -o stage_02 kernel.c",
            "> WARNING: critical memory pressure detected",
            "> wave pace ×1.22 · enemy HP ×1.25 · boss @ 1:55",
            "> attaching debugger : PLAYER_01"
        };

        var waves = new List<StageWave>(baseStage.waves.Count);
        for (int i = 0; i < baseStage.waves.Count; i++)
        {
            StageWave src = baseStage.waves[i];
            if (src == null) continue;
            waves.Add(new StageWave
            {
                label = src.label,
                startAt = src.startAt * 0.85f,
                duration = src.duration,
                enemy = src.enemy,
                interval = Mathf.Max(0.4f, src.interval * 0.82f),
                burst = src.burst,
                maxSpawns = src.maxSpawns,
                clusterSpawn = src.clusterSpawn,
                clusterRadius = src.clusterRadius,
                healthScale = src.healthScale * 1.25f,
                speedScale = src.speedScale * 1.08f,
                damageScale = src.damageScale * 1.15f,
                sizeScale = src.sizeScale,
                expOrb = src.expOrb,
                expPerKill = src.expPerKill
            });
        }
        s.waves = waves;

        var bosses = new List<BossSpawn>(baseStage.bosses.Count);
        for (int i = 0; i < baseStage.bosses.Count; i++)
        {
            BossSpawn src = baseStage.bosses[i];
            if (src == null) continue;
            bosses.Add(new BossSpawn
            {
                enemy = src.enemy,
                nameOverride = src.endsRun ? "Ransomware v2" : src.nameOverride,
                atSeconds = src.endsRun ? 115f : src.atSeconds * 0.85f,
                spawnDistance = src.spawnDistance,
                endsRun = src.endsRun,
                healthScale = src.healthScale * 1.35f,
                speedScale = src.speedScale * 1.06f,
                damageScale = src.damageScale * 1.15f,
                sizeScale = src.sizeScale
            });
        }
        s.bosses = bosses;

        s.startingRerolls = 4;
        s.killValue = Mathf.RoundToInt(baseStage.killValue * 1.4f);
        s.timeValue = baseStage.timeValue * 1.6f;
        s.clearBonus = 220;

        cached = s;
        return cached;
    }
}
