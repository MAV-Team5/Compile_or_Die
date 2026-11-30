using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

public static class GameplayBalanceTool
{
    [MenuItem("Compile or Die/Apply Tension & Wave Balance")]
    public static void ApplyAndVerify()
    {
        BuffEnemyData();
        BuffEnemyPrefabs();
        ExpandStage01Waves();
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
        Verify();
    }

    static void BuffEnemyData()
    {
        SetEnemyStats("Assets/_Project/Data/Enemy_Data/DDoS.asset", 14f, 11f);
        SetEnemyStats("Assets/_Project/Data/Enemy_Data/XSS.asset", 28f, 12f);
        SetEnemyStats("Assets/_Project/Data/Enemy_Data/MemoryLeak.asset", 36f, 13f);
        SetEnemyStats("Assets/_Project/Data/Enemy_Data/Overheat.asset", 42f, 12f);
        SetEnemyStats("Assets/_Project/Data/Enemy_Data/Trojan.asset", 78f, 24f);
        SetEnemyStats("Assets/_Project/Data/Enemy_Data/201 BlueScreen.asset", 160f, 22f);
        SetEnemyStats("Assets/_Project/Data/Enemy_Data/008 DeadLock.asset", 115f, 10f);
    }

    static void SetEnemyStats(string path, float hp, float dmg)
    {
        EnemyData data = AssetDatabase.LoadAssetAtPath<EnemyData>(path);
        if (data == null) throw new Exception($"EnemyData missing at {path}");
        var so = new SerializedObject(data);
        so.FindProperty("health").floatValue = hp;
        so.FindProperty("contactDamage").floatValue = dmg;
        so.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(data);
    }

    static void BuffEnemyPrefabs()
    {
        EditPrefab("Assets/_Project/Prefabs/Enemy_Prefabs/Overheat.prefab", root =>
        {
            OverheatBomb bomb = root.GetComponent<OverheatBomb>();
            if (bomb == null) throw new Exception("OverheatBomb missing on Overheat.prefab");
            var so = new SerializedObject(bomb);
            so.FindProperty("fuseDuration").floatValue = 2.0f;
            so.FindProperty("blastRadius").floatValue = 5.4f;
            so.FindProperty("blastDamage").floatValue = 36f;
            so.FindProperty("fuseChaseSpeedMultiplier").floatValue = 1.28f;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(bomb);
        });

        EditPrefab("Assets/_Project/Prefabs/Enemy_Prefabs/XSS_Bullet.prefab", root =>
        {
            SemicolonProjectile proj = root.GetComponent<SemicolonProjectile>();
            if (proj == null) throw new Exception("SemicolonProjectile missing on XSS_Bullet.prefab");
            var so = new SerializedObject(proj);
            so.FindProperty("damage").floatValue = 14f;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(proj);
        });

        EditPrefab("Assets/_Project/Prefabs/Enemy_Prefabs/003 Bullet.prefab", root =>
        {
            SemicolonProjectile proj = root.GetComponent<SemicolonProjectile>();
            if (proj == null) throw new Exception("SemicolonProjectile missing on 003 Bullet.prefab");
            var so = new SerializedObject(proj);
            so.FindProperty("damage").floatValue = 12f;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(proj);
        });

        EditPrefab("Assets/_Project/Prefabs/Enemy_Prefabs/MemoryLeakPuddle.prefab", root =>
        {
            MemoryLeakPuddle puddle = root.GetComponent<MemoryLeakPuddle>();
            if (puddle == null) throw new Exception("MemoryLeakPuddle missing on MemoryLeakPuddle.prefab");
            var so = new SerializedObject(puddle);
            so.FindProperty("damagePerTick").floatValue = 5.0f;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(puddle);
        });

        EditPrefab("Assets/_Project/Prefabs/Enemy_Prefabs/RansomwareBoss.prefab", root =>
        {
            RansomwareBoss boss = root.GetComponent<RansomwareBoss>();
            if (boss == null) throw new Exception("RansomwareBoss missing on RansomwareBoss.prefab");
            var so = new SerializedObject(boss);
            so.FindProperty("patternDelay").vector2Value = new Vector2(0.45f, 0.85f);
            so.FindProperty("phase2CooldownScale").floatValue = 0.45f;
            so.FindProperty("firstPatternDelay").floatValue = 0.65f;
            so.FindProperty("zoneWarn").floatValue = 0.65f;
            so.FindProperty("zoneDps").floatValue = 18f;
            so.FindProperty("zoneDpsPhase2").floatValue = 22f;
            so.FindProperty("beamSpin").floatValue = 46f;
            so.FindProperty("beamSpinPhase2").floatValue = 65f;
            so.FindProperty("beamDps").floatValue = 36f;
            so.FindProperty("beamDpsPhase2").floatValue = 48f;
            so.FindProperty("fanBullets").intValue = 18;
            so.FindProperty("fanVolleys").intValue = 4;
            so.FindProperty("fanInterval").floatValue = 0.20f;
            so.FindProperty("barrageRingBullets").intValue = 22;
            so.FindProperty("bulletSpeed").floatValue = 13.5f;
            so.FindProperty("bulletDamage").floatValue = 15f;
            so.FindProperty("dashWarn").floatValue = 0.42f;
            so.FindProperty("dashSpeed").floatValue = 52f;
            so.FindProperty("dashDamage").floatValue = 26f;
            so.FindProperty("dashRingBullets").intValue = 28;
            so.FindProperty("cageWallDamage").floatValue = 18f;
            so.FindProperty("cageRingInterval").floatValue = 1.05f;
            so.FindProperty("laserTrackTime").floatValue = 1.40f;
            so.FindProperty("laserTrackTimePhase2").floatValue = 0.90f;
            so.FindProperty("laserDamage").floatValue = 28f;
            so.FindProperty("laserDamagePhase2").floatValue = 22f;
            so.FindProperty("shockwaveDamage").floatValue = 30f;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(boss);
        });
    }

    static void EditPrefab(string path, Action<GameObject> edit)
    {
        GameObject root = PrefabUtility.LoadPrefabContents(path);
        try
        {
            edit(root);
            PrefabUtility.SaveAsPrefabAsset(root, path);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    static void ExpandStage01Waves()
    {
        string stagePath = "Assets/_Project/Data/Stage_Data/Stage 01.asset";
        StageData stage = AssetDatabase.LoadAssetAtPath<StageData>(stagePath);
        if (stage == null) throw new Exception($"StageData missing at {stagePath}");

        EnemyData ddos = LoadEnemy("Assets/_Project/Data/Enemy_Data/DDoS.asset");
        EnemyData memLeak = LoadEnemy("Assets/_Project/Data/Enemy_Data/MemoryLeak.asset");
        EnemyData xss = LoadEnemy("Assets/_Project/Data/Enemy_Data/XSS.asset");
        EnemyData overheat = LoadEnemy("Assets/_Project/Data/Enemy_Data/Overheat.asset");
        EnemyData trojan = LoadEnemy("Assets/_Project/Data/Enemy_Data/Trojan.asset");
        EnemyData deadlock = LoadEnemy("Assets/_Project/Data/Enemy_Data/008 DeadLock.asset");
        EnemyData blueScreen = LoadEnemy("Assets/_Project/Data/Enemy_Data/201 BlueScreen.asset");
        EnemyData dataBox = LoadEnemy("Assets/_Project/Data/Enemy_Data/401 DATA_BOX.asset");

        GameObject expSmall = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Enemy_Prefabs/Item_Prefabs/Exp01.prefab");
        GameObject expElite = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Enemy_Prefabs/Item_Prefabs/Exp0A.prefab");
        if (expSmall == null || expElite == null)
            throw new Exception("Exp01.prefab or Exp0A.prefab not found");

        Undo.RecordObject(stage, "Expand Stage 01 Waves");
        stage.waves = new List<StageWave>
        {
            // Act 1 (0 - 60s)
            Wave("Act 1 - DDoS Steady Packs",     0f, 60f, ddos,       2.8f, 5, 0, true,  2.5f, 1.0f, 0.95f, 1.00f, 0.85f, expSmall, 1f),
            Wave("Act 1 - MemoryLeak Intro",     10f, 22f, memLeak,    4.5f, 1, 4, false, 2.5f, 1.0f, 1.00f, 1.00f, 1.15f, expSmall, 2f),
            Wave("Act 1 - XSS Intro",            18f, 22f, xss,        4.2f, 1, 4, false, 2.5f, 1.0f, 1.00f, 1.00f, 1.00f, expSmall, 2f),
            Wave("Act 1 - DATA_BOX",             25f, 40f, dataBox,   28.0f, 1, 2, false, 2.5f, 1.0f, 1.00f, 1.00f, 1.00f, null,     0f),
            Wave("Act 1 - Overheat Intro",       26f, 22f, overheat,   5.2f, 1, 3, false, 2.5f, 1.0f, 1.05f, 1.00f, 1.15f, expSmall, 2f),
            Wave("Act 1 - Trojan Intro",         35f, 20f, trojan,     7.0f, 1, 3, false, 2.5f, 1.0f, 1.05f, 1.00f, 1.00f, expSmall, 2f),
            Wave("Act 1 - Mini Surge DDoS",      46f, 10f, ddos,       1.8f, 6, 0, true,  2.5f, 1.1f, 1.05f, 1.05f, 0.85f, expSmall, 1f),
            Wave("Act 1 - Mini Surge Overheat",  48f,  8f, overheat,   3.5f, 1, 3, false, 2.5f, 1.1f, 1.05f, 1.05f, 1.15f, expSmall, 2f),
            Wave("Act 1 Elite - DeadLock",       52f,  6f, deadlock,   6.0f, 1, 1, false, 2.5f, 1.2f, 1.00f, 1.05f, 1.00f, expElite, 2f),
            Wave("Act 1 Elite - BlueScreen",     58f,  6f, blueScreen, 6.0f, 1, 1, false, 2.5f, 1.2f, 1.05f, 1.05f, 1.00f, expElite, 2f),

            // Act 2 (60 - 120s)
            Wave("Act 2 Base - DDoS",            60f, 60f, ddos,       2.3f, 7, 0, true,  2.5f, 1.5f, 1.05f, 1.15f, 0.85f, expSmall, 1f),
            Wave("Act 2 Base - MemoryLeak",      60f, 60f, memLeak,    4.5f, 1, 0, false, 2.5f, 1.5f, 1.05f, 1.15f, 1.15f, expSmall, 2f),
            Wave("Act 2 Base - XSS",             60f, 60f, xss,        4.0f, 1, 0, false, 2.5f, 1.3f, 1.05f, 1.15f, 1.00f, expSmall, 2f),
            Wave("Act 2 Base - Overheat",        60f, 60f, overheat,   5.2f, 1, 0, false, 2.5f, 1.4f, 1.10f, 1.15f, 1.15f, expSmall, 2f),
            Wave("Act 2 Base - DATA_BOX",        65f, 90f, dataBox,   20.0f, 1, 0, false, 2.5f, 1.0f, 1.00f, 1.00f, 1.00f, null,     0f),
            Wave("Surge 1 - DDoS Rush",          66f, 14f, ddos,       1.4f, 8, 0, true,  2.5f, 1.5f, 1.12f, 1.15f, 0.85f, expSmall, 1f),
            Wave("Surge 1 - Overheat Detach",    68f, 12f, overheat,   3.8f, 1, 0, false, 2.5f, 1.5f, 1.12f, 1.15f, 1.15f, expSmall, 2f),
            Wave("Act 2 Base - Trojan",          75f, 45f, trojan,    12.0f, 1, 0, false, 2.5f, 1.4f, 1.10f, 1.15f, 1.00f, expElite, 1f),
            Wave("Act 2 Base - BlueScreen",      84f, 36f, blueScreen,18.0f, 1, 0, false, 2.5f, 1.4f, 1.05f, 1.15f, 1.10f, expElite, 2f),
            Wave("Surge 2 - XSS Crossfire",      88f, 14f, xss,        2.3f, 2, 0, false, 2.5f, 1.4f, 1.08f, 1.20f, 1.00f, expSmall, 2f),
            Wave("Surge 2 - Trojan Ambush",      90f, 12f, trojan,     4.5f, 1, 0, false, 2.5f, 1.5f, 1.12f, 1.20f, 1.05f, expSmall, 2f),
            Wave("Surge 3 - DeadLock Wall",     105f,  4f, deadlock,   2.0f, 2, 2, false, 2.5f, 1.6f, 0.95f, 1.20f, 1.15f, expElite, 2f),
            Wave("Surge 3 - BlueScreen Duo",    106f,  6f, blueScreen, 5.0f, 2, 2, false, 2.5f, 1.5f, 1.05f, 1.20f, 1.10f, expElite, 2f),

            // Act 3 (120 - 175s)
            Wave("Act 3 Base - DDoS",           120f, 55f, ddos,       1.9f, 8, 0, true,  2.5f, 1.9f, 1.15f, 1.32f, 0.85f, expSmall, 1f),
            Wave("Act 3 Base - MemoryLeak",     120f, 55f, memLeak,    3.8f, 1, 0, false, 2.5f, 1.8f, 1.12f, 1.32f, 1.15f, expSmall, 2f),
            Wave("Surge 4 - DDoS Flood",        122f, 14f, ddos,       1.1f, 9, 0, true,  2.5f, 2.0f, 1.18f, 1.35f, 0.85f, expSmall, 1f),
            Wave("Surge 4 - Overheat Swarm",    122f, 14f, overheat,   2.6f, 2, 0, false, 2.5f, 1.8f, 1.15f, 1.35f, 1.15f, expSmall, 2f),
            Wave("Surge 5 - Elite Pressure",    140f, 14f, blueScreen, 6.5f, 2, 0, false, 2.5f, 1.7f, 1.10f, 1.35f, 1.10f, expElite, 2f),
            Wave("Surge 5 - Trojan Pack",       140f, 14f, trojan,     4.5f, 2, 0, false, 2.5f, 1.8f, 1.15f, 1.35f, 1.10f, expSmall, 2f),
            Wave("Surge 6 - DDoS Climax",       156f, 18f, ddos,       1.0f,11, 0, true,  2.5f, 2.3f, 1.22f, 1.40f, 0.85f, expSmall, 1f),
            Wave("Surge 6 - XSS Climax",        156f, 18f, xss,        2.2f, 3, 0, false, 2.5f, 1.7f, 1.12f, 1.40f, 1.00f, expSmall, 2f),
            Wave("Surge 6 - Overheat Climax",   156f, 18f, overheat,   3.0f, 2, 0, false, 2.5f, 1.9f, 1.18f, 1.40f, 1.15f, expSmall, 2f),
            Wave("Surge 6 - Trojan Climax",     156f, 18f, trojan,     4.2f, 2, 0, false, 2.5f, 1.8f, 1.15f, 1.40f, 1.10f, expElite, 2f),
        };

        if (stage.bosses != null && stage.bosses.Count > 0)
        {
            stage.bosses[0].atSeconds = 180f;
            stage.bosses[0].healthScale = 1600f;
            stage.bosses[0].speedScale = 1.15f;
            stage.bosses[0].damageScale = 12f;
            stage.bosses[0].endsRun = true;
        }

        EditorUtility.SetDirty(stage);
    }

    static EnemyData LoadEnemy(string path)
    {
        EnemyData e = AssetDatabase.LoadAssetAtPath<EnemyData>(path);
        if (e == null) throw new Exception($"EnemyData missing at {path}");
        return e;
    }

    static StageWave Wave(
        string label, float startAt, float duration, EnemyData enemy,
        float interval, int burst, int maxSpawns, bool cluster, float clusterRadius,
        float hpScale, float spdScale, float dmgScale, float sizeScale,
        GameObject expOrb, float expPerKill)
    {
        return new StageWave
        {
            label = label,
            startAt = startAt,
            duration = duration,
            enemy = enemy,
            interval = interval,
            burst = burst,
            maxSpawns = maxSpawns,
            clusterSpawn = cluster,
            clusterRadius = clusterRadius,
            healthScale = hpScale,
            speedScale = spdScale,
            damageScale = dmgScale,
            sizeScale = sizeScale,
            expOrb = expOrb,
            expPerKill = expPerKill
        };
    }

    public static void Verify()
    {
        AssertEnemyStats("Assets/_Project/Data/Enemy_Data/DDoS.asset", 14f, 11f);
        AssertEnemyStats("Assets/_Project/Data/Enemy_Data/Overheat.asset", 42f, 12f);
        AssertEnemyStats("Assets/_Project/Data/Enemy_Data/Trojan.asset", 78f, 24f);
        AssertEnemyStats("Assets/_Project/Data/Enemy_Data/201 BlueScreen.asset", 160f, 22f);

        GameObject overheatPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Enemy_Prefabs/Overheat.prefab");
        OverheatBomb bomb = overheatPrefab != null ? overheatPrefab.GetComponent<OverheatBomb>() : null;
        if (bomb == null || !Mathf.Approximately(bomb.fuseDuration, 2.0f) || !Mathf.Approximately(bomb.blastRadius, 5.4f) || !Mathf.Approximately(bomb.blastDamage, 36f))
            throw new Exception("BALANCE AUDIT FAIL: Overheat.prefab values mismatch");

        StageData stage = AssetDatabase.LoadAssetAtPath<StageData>("Assets/_Project/Data/Stage_Data/Stage 01.asset");
        if (stage == null || stage.waves.Count < 26)
            throw new Exception($"BALANCE AUDIT FAIL: Stage 01 waves count={stage?.waves.Count}");
        if (stage.bosses.Count == 0 || !Mathf.Approximately(stage.bosses[0].atSeconds, 180f))
            throw new Exception("BALANCE AUDIT FAIL: Stage 01 boss time not 180s");

        foreach (StageWave w in stage.waves)
        {
            if (w == null || !w.IsValid || w.startAt >= 180f)
                throw new Exception($"BALANCE AUDIT FAIL: Invalid wave '{w?.label}'");
        }

        Debug.Log($"GAMEPLAY_BALANCE_AND_WAVES_PASS: Waves={stage.waves.Count}, BossAt={stage.bosses[0].atSeconds}s, Overheat=({bomb.fuseDuration}s, r={bomb.blastRadius}, dmg={bomb.blastDamage})");
    }

    static void AssertEnemyStats(string path, float expectedHp, float expectedDmg)
    {
        EnemyData e = AssetDatabase.LoadAssetAtPath<EnemyData>(path);
        if (e == null || !Mathf.Approximately(e.health, expectedHp) || !Mathf.Approximately(e.contactDamage, expectedDmg))
            throw new Exception($"BALANCE AUDIT FAIL: {path} hp={e?.health}/dmg={e?.contactDamage}, expected={expectedHp}/{expectedDmg}");
    }
}
