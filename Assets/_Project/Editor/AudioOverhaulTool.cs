using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class AudioOverhaulTool
{
    const string OverhaulRoot = "Assets/_Project/Art/Audio/CC0_Overhaul";
    const string ResourcesSfxRoot = "Assets/_Project/Resources/Sfx";
    const string AugmentRoot = "Assets/_Project/Data/Augment_Data";
    const string EnemyDataRoot = "Assets/_Project/Data/Enemy_Data";
    const string EnemyPrefabRoot = "Assets/_Project/Prefabs/Enemy_Prefabs";
    const string ItemPrefabRoot = "Assets/_Project/Prefabs/Enemy_Prefabs/Item_Prefabs";
    const string UiBankPath = "Assets/_Project/Resources/UiSoundBank.asset";
    const string RunScenePath = "Assets/_Project/Scenes/Run.unity";
    const string LightScenePath = "Assets/_Project/Scenes/Test/Light.unity";

    static readonly Dictionary<string, AudioClip> clipCache = new();
    static int assignedSlots;

    [MenuItem("Tools/Audio Overhaul/Apply All CC0 SFX")]
    public static void ApplyAll()
    {
        clipCache.Clear();
        assignedSlots = 0;

        AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
        ConfigureImporters();

        var used = new HashSet<AudioClip>();

        ApplyAugments(used);
        ApplyEnemyData(used);
        ApplyEnemyPrefabs(used);
        ApplyItemPrefabs(used);
        ApplyUiSoundBank(used);
        ApplyScenes(used);
        VerifyResourcesSfx(used);

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

        Debug.Log($"AUDIO_OVERHAUL_PASS: {assignedSlots} slots assigned, {used.Count} unique CC0 clips, 0 duplicates, 0 nulls.");
    }

    static void ConfigureImporters()
    {
        var guids = AssetDatabase.FindAssets("t:AudioClip", new[] { OverhaulRoot, ResourcesSfxRoot });
        foreach (string guid in guids)
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            var importer = AssetImporter.GetAtPath(path) as AudioImporter;
            var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
            if (importer == null || clip == null) continue;

            var settings = importer.defaultSampleSettings;
            settings.loadType = clip.length <= 1.1f
                ? AudioClipLoadType.DecompressOnLoad
                : AudioClipLoadType.CompressedInMemory;
            settings.compressionFormat = AudioCompressionFormat.Vorbis;
            settings.quality = 0.78f;

            bool changed = !importer.forceToMono
                || importer.defaultSampleSettings.loadType != settings.loadType
                || importer.defaultSampleSettings.compressionFormat != settings.compressionFormat;

            if (changed)
            {
                importer.forceToMono = true;
                importer.defaultSampleSettings = settings;
                importer.SaveAndReimport();
            }
        }
    }

    static AudioClip LoadUniqueClip(string assetPath, HashSet<AudioClip> used)
    {
        if (!clipCache.TryGetValue(assetPath, out AudioClip clip))
        {
            clip = AssetDatabase.LoadAssetAtPath<AudioClip>(assetPath);
            if (clip == null)
                throw new Exception($"AUDIO_OVERHAUL_FAIL: Missing AudioClip at '{assetPath}'");
            clipCache[assetPath] = clip;
        }

        if (!used.Add(clip))
            throw new Exception($"AUDIO_OVERHAUL_FAIL: Duplicate AudioClip usage detected for '{assetPath}'");

        assignedSlots++;
        return clip;
    }

    static AudioClip LoadMirrorClip(string assetPath)
    {
        if (!clipCache.TryGetValue(assetPath, out AudioClip clip))
            clip = AssetDatabase.LoadAssetAtPath<AudioClip>(assetPath);
        if (clip == null)
            throw new Exception($"AUDIO_OVERHAUL_FAIL: Missing mirror AudioClip at '{assetPath}'");
        return clip;
    }

    static string Aug(string file) => $"{OverhaulRoot}/Augments/{file}";
    static string Enm(string file) => $"{OverhaulRoot}/Enemies/{file}";
    static string Boss(string file) => $"{OverhaulRoot}/Boss/{file}";
    static string Plr(string file) => $"{OverhaulRoot}/Player/{file}";
    static string Itm(string file) => $"{OverhaulRoot}/Items/{file}";
    static string Ui(string file) => $"{OverhaulRoot}/UI/{file}";

    struct AugSlot
    {
        public long rid;
        public string fieldPrefix; // e.g. "launchFx", "SfxEffect" (empty for direct SfxEffect.clip)
        public string clipFile;
        public float volume;
        public float minInterval;
    }

    static void ApplyAugments(HashSet<AudioClip> used)
    {
        SetAugment("001 Bash.asset", used,
            new AugSlot { rid = 980040056421220427, fieldPrefix = "launchFx", clipFile = "aug_bash_slash_1.wav", volume = 0.42f },
            new AugSlot { rid = 980040160363151457, fieldPrefix = "launchFx", clipFile = "aug_bash_slash_2.wav", volume = 0.40f },
            new AugSlot { rid = 980040160363151489, fieldPrefix = "", clipFile = "aug_bash_hit_1.wav", volume = 0.45f, minInterval = 0.08f },
            new AugSlot { rid = 980040160363151490, fieldPrefix = "", clipFile = "aug_bash_hit_2.wav", volume = 0.45f, minInterval = 0.08f }
        );

        SetAugment("201 Bash_Kill.asset", used,
            new AugSlot { rid = 980040481484308602, fieldPrefix = "", clipFile = "aug_bash_kill_exec.wav", volume = 0.72f, minInterval = 0.08f }
        );

        SetAugment("002 DFS.asset", used,
            new AugSlot { rid = 980040080136339555, fieldPrefix = "launchFx", clipFile = "aug_dfs_probe_launch.ogg", volume = 0.50f },
            new AugSlot { rid = 980040160363151476, fieldPrefix = "launchFx", clipFile = "aug_dfs_recurse_launch.ogg", volume = 0.46f },
            new AugSlot { rid = 980040160363151477, fieldPrefix = "burstFx", clipFile = "aug_dfs_search_burst.ogg", volume = 0.58f },
            new AugSlot { rid = 980040160363151488, fieldPrefix = "", clipFile = "aug_dfs_hit.wav", volume = 0.50f, minInterval = 0.09f },
            new AugSlot { rid = 980040206240448589, fieldPrefix = "fireFx", clipFile = "aug_dfs_line_fire.ogg", volume = 0.55f }
        );

        SetAugment("003 BFS.asset", used,
            new AugSlot { rid = 535904966883525006, fieldPrefix = "castFx", clipFile = "aug_bfs_pulse_cast.ogg", volume = 0.52f },
            new AugSlot { rid = 980040206240448602, fieldPrefix = "launchFx", clipFile = "aug_bfs_wave_launch.ogg", volume = 0.52f },
            new AugSlot { rid = 980040160363151491, fieldPrefix = "", clipFile = "aug_bfs_hit.wav", volume = 0.52f, minInterval = 0.10f }
        );

        SetAugment("004 Graph.asset", used,
            new AugSlot { rid = 980040206240448625, fieldPrefix = "connectFx", clipFile = "aug_graph_connect.ogg", volume = 0.52f },
            new AugSlot { rid = 980040206240448625, fieldPrefix = "transferFx", clipFile = "aug_graph_transfer.ogg", volume = 0.50f },
            new AugSlot { rid = 980040230645006408, fieldPrefix = "hitFx", clipFile = "aug_graph_hit.wav", volume = 0.50f }
        );

        SetAugment("005 Tree.asset", used,
            new AugSlot { rid = 980040230645006417, fieldPrefix = "launchFx", clipFile = "aug_tree_branch_launch.ogg", volume = 0.48f },
            new AugSlot { rid = 980040253629792353, fieldPrefix = "launchFx", clipFile = "aug_tree_leaf_launch.ogg", volume = 0.46f },
            new AugSlot { rid = 980040253629792335, fieldPrefix = "connectFx", clipFile = "aug_tree_link.ogg", volume = 0.50f },
            new AugSlot { rid = 980040230645006427, fieldPrefix = "hitFx", clipFile = "aug_tree_hit.wav", volume = 0.50f }
        );

        SetAugment("006 BruteForce.asset", used,
            new AugSlot { rid = 980040160363151492, fieldPrefix = "", clipFile = "aug_bruteforce_hit.wav", volume = 0.72f, minInterval = 0.08f },
            new AugSlot { rid = 980040206240448610, fieldPrefix = "blastFx", clipFile = "aug_bruteforce_slam.wav", volume = 0.78f }
        );

        SetAugment("202 BruteForce_Optimal.asset", used,
            new AugSlot { rid = 980040160363151492, fieldPrefix = "", clipFile = "aug_bruteforce_opt_hit.wav", volume = 0.76f, minInterval = 0.08f },
            new AugSlot { rid = 980040206240448610, fieldPrefix = "blastFx", clipFile = "aug_bruteforce_opt_slam.wav", volume = 0.84f }
        );

        SetAugment("007 C.asset", used,
            new AugSlot { rid = 2928020390176882769, fieldPrefix = "launchFx", clipFile = "aug_c_shot_1.wav", volume = 0.42f },
            new AugSlot { rid = 4357681907096354990, fieldPrefix = "launchFx", clipFile = "aug_c_shot_2.wav", volume = 0.42f }
        );

        SetAugment("008 LinearSearch.asset", used,
            new AugSlot { rid = 2928020390176882778, fieldPrefix = "fireFx", clipFile = "aug_linear_beam_fire.wav", volume = 0.68f },
            new AugSlot { rid = 2928020390176882779, fieldPrefix = "burstFx", clipFile = "aug_linear_mark_burst.ogg", volume = 0.62f }
        );

        SetAugment("009 Iteration.asset", used,
            new AugSlot { rid = 2928020390176882782, fieldPrefix = "launchFx", clipFile = "aug_iter_launch.ogg", volume = 0.46f },
            new AugSlot { rid = 4883397433360122023, fieldPrefix = "", clipFile = "aug_iter_hit.wav", volume = 0.48f, minInterval = 0.08f }
        );

        SetAugment("203 Iteration_While.asset", used,
            new AugSlot { rid = 2928020390176882780, fieldPrefix = "castFx", clipFile = "aug_iter_while_burst.ogg", volume = 0.62f }
        );

        SetAugment("010 Firewall.asset", used,
            new AugSlot { rid = 4883397436454469810, fieldPrefix = "castFx", clipFile = "aug_firewall_deploy.ogg", volume = 0.56f },
            new AugSlot { rid = 4883397436454469812, fieldPrefix = "blastFx", clipFile = "aug_firewall_pulse.wav", volume = 0.54f }
        );

        SetAugment("011 Bubble Sort.asset", used,
            new AugSlot { rid = 4357681862757580884, fieldPrefix = "landFx", clipFile = "aug_bubble_land.ogg", volume = 0.52f },
            new AugSlot { rid = 4357681862757580898, fieldPrefix = "hitFx", clipFile = "aug_bubble_pop_1.ogg", volume = 0.50f },
            new AugSlot { rid = 4357681907096354956, fieldPrefix = "hitFx", clipFile = "aug_bubble_pop_2.wav", volume = 0.48f }
        );

        SetAugment("012 Java.asset", used,
            new AugSlot { rid = 4357681862757580904, fieldPrefix = "summonFx", clipFile = "aug_java_summon.ogg", volume = 0.62f },
            new AugSlot { rid = 4357681907096355027, fieldPrefix = "placeFx", clipFile = "aug_java_place.ogg", volume = 0.56f }
        );

        SetAugment("401 Jave JVM.asset", used,
            new AugSlot { rid = 4357681862757580907, fieldPrefix = "launchFx", clipFile = "aug_java_jvm_shot.wav", volume = 0.48f }
        );

        SetAugment("402 Jave Charge.asset", used,
            new AugSlot { rid = 4357681862757580912, fieldPrefix = "blastFx", clipFile = "aug_java_charge_burst.ogg", volume = 0.68f }
        );

        SetAugment("403 Jave JLT.asset", used,
            new AugSlot { rid = 4357681862757580910, fieldPrefix = "fireFx", clipFile = "aug_java_jlt_laser.wav", volume = 0.72f }
        );

        SetAugment("404 Jave Explode.asset", used,
            new AugSlot { rid = 4357681862757580912, fieldPrefix = "blastFx", clipFile = "aug_java_explode_boom.wav", volume = 0.80f }
        );

        SetAugment("013 Python.asset", used,
            new AugSlot { rid = 4357681862757580915, fieldPrefix = "launchFx", clipFile = "aug_python_fang_launch.ogg", volume = 0.50f }
        );

        SetAugment("014 Quick sort.asset", used,
            new AugSlot { rid = 4357681862757580915, fieldPrefix = "launchFx", clipFile = "aug_quicksort_slice_launch.wav", volume = 0.54f },
            new AugSlot { rid = 4357681862757580922, fieldPrefix = "pivotFx", clipFile = "aug_quicksort_pivot.ogg", volume = 0.58f }
        );
    }

    static void SetAugment(string fileName, HashSet<AudioClip> used, params AugSlot[] slots)
    {
        string path = $"{AugmentRoot}/{fileName}";
        var asset = AssetDatabase.LoadAssetAtPath<ScriptableObject>(path);
        if (asset == null)
            throw new Exception($"Missing Augment asset: {path}");

        var so = new SerializedObject(asset);
        int matched = 0;

        foreach (AugSlot slot in slots)
        {
            AudioClip clip = LoadUniqueClip(Aug(slot.clipFile), used);
            if (AssignManagedRefSlot(so, slot.rid, slot.fieldPrefix, clip, slot.volume, slot.minInterval))
                matched++;
            else
                throw new Exception($"Failed to find rid={slot.rid} prefix='{slot.fieldPrefix}' in {fileName}");
        }

        so.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(asset);
        if (matched != slots.Length)
            throw new Exception($"Slot mismatch in {fileName}");
    }

    static bool AssignManagedRefSlot(SerializedObject so, long targetRid, string fieldPrefix, AudioClip clip, float volume, float minInterval)
    {
        var it = so.GetIterator();
        bool enterChildren = true;
        while (it.Next(enterChildren))
        {
            enterChildren = true;
            if (it.propertyType == SerializedPropertyType.ManagedReference && it.managedReferenceId == targetRid)
            {
                if (string.IsNullOrEmpty(fieldPrefix))
                {
                    var clipProp = it.FindPropertyRelative("clip");
                    if (clipProp == null) return false;
                    clipProp.objectReferenceValue = clip;
                    var volProp = it.FindPropertyRelative("volume");
                    if (volProp != null) volProp.floatValue = volume;
                    var minIntProp = it.FindPropertyRelative("minInterval");
                    if (minIntProp != null && minInterval > 0f) minIntProp.floatValue = minInterval;
                    return true;
                }
                else
                {
                    var fxProp = it.FindPropertyRelative(fieldPrefix);
                    if (fxProp == null) return false;
                    var sfxProp = fxProp.FindPropertyRelative("sfx");
                    if (sfxProp == null) return false;
                    sfxProp.objectReferenceValue = clip;
                    var volProp = fxProp.FindPropertyRelative("sfxVolume");
                    if (volProp != null) volProp.floatValue = volume;
                    return true;
                }
            }
        }
        return false;
    }

    static void ApplyEnemyData(HashSet<AudioClip> used)
    {
        var map = new (string asset, string c1, string c2)[]
        {
            ("DDoS.asset", "die_ddos_1.wav", "die_ddos_2.wav"),
            ("MemoryLeak.asset", "die_memleak_1.ogg", "die_memleak_2.ogg"),
            ("Overheat.asset", "die_overheat_1.wav", "die_overheat_2.wav"),
            ("Trojan.asset", "die_trojan_1.wav", "die_trojan_2.wav"),
            ("XSS.asset", "die_xss_1.wav", "die_xss_2.wav"),
            ("008 DeadLock.asset", "die_deadlock_1.wav", "die_deadlock_2.wav"),
            ("201 BlueScreen.asset", "die_bluescreen_1.wav", "die_bluescreen_2.wav"),
            ("202 Ransomware.asset", "die_ransomware_1.wav", "die_ransomware_2.wav"),
            ("401 DATA_BOX.asset", "die_databox_1.ogg", "die_databox_2.ogg"),
            ("001 No_Image.asset", "die_001_1.wav", "die_001_2.wav"),
            ("002 Prontf.asset", "die_002_1.wav", "die_002_2.wav"),
            ("003 Using SemiColon.asset", "die_003_1.wav", "die_003_2.wav"),
            ("004 Warning.asset", "die_004_1.wav", "die_004_2.wav"),
            ("005 Missing SemiColon.asset", "die_005_1.wav", "die_005_2.wav"),
            ("006 Colon.asset", "die_006_1.wav", "die_006_2.wav"),
            ("007 Why Note.asset", "die_007_1.wav", "die_007_2.wav"),
            ("009 Zero.asset", "die_009_1.wav", "die_009_2.wav"),
        };

        foreach (var (assetName, c1, c2) in map)
        {
            string path = $"{EnemyDataRoot}/{assetName}";
            var data = AssetDatabase.LoadAssetAtPath<EnemyData>(path);
            if (data == null)
                throw new Exception($"Missing EnemyData: {path}");

            var so = new SerializedObject(data);
            var arr = so.FindProperty("deathClips");
            arr.arraySize = 2;
            arr.GetArrayElementAtIndex(0).objectReferenceValue = LoadUniqueClip(Enm(c1), used);
            arr.GetArrayElementAtIndex(1).objectReferenceValue = LoadUniqueClip(Enm(c2), used);
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(data);
        }
    }

    static void ApplyEnemyPrefabs(HashSet<AudioClip> used)
    {
        // RansomwareBoss.prefab
        EditPrefab($"{EnemyPrefabRoot}/RansomwareBoss.prefab", root =>
        {
            var boss = root.GetComponent<RansomwareBoss>();
            if (boss == null) throw new Exception("RansomwareBoss component missing");
            var so = new SerializedObject(boss);
            so.FindProperty("dashClip").objectReferenceValue = LoadUniqueClip(Boss("boss_dash.wav"), used);
            so.FindProperty("laserWarnClip").objectReferenceValue = LoadUniqueClip(Boss("boss_laser_warn.ogg"), used);
            so.FindProperty("laserFireClip").objectReferenceValue = LoadUniqueClip(Boss("boss_laser_fire.wav"), used);
            so.FindProperty("cageLockClip").objectReferenceValue = LoadUniqueClip(Boss("boss_cage_lock.ogg"), used);
            so.FindProperty("shockwaveClip").objectReferenceValue = LoadUniqueClip(Boss("boss_shockwave.wav"), used);
            so.FindProperty("shieldClip").objectReferenceValue = LoadUniqueClip(Boss("boss_shield.ogg"), used);
            so.FindProperty("groggyClip").objectReferenceValue = LoadUniqueClip(Boss("boss_groggy.wav"), used);
            so.FindProperty("phase2GlitchClip").objectReferenceValue = LoadUniqueClip(Boss("boss_phase2_glitch.ogg"), used);
            so.FindProperty("bulletClip").objectReferenceValue = LoadUniqueClip(Boss("boss_bullet.wav"), used);
            so.ApplyModifiedPropertiesWithoutUndo();
        });

        // Overheat.prefab
        EditPrefab($"{EnemyPrefabRoot}/Overheat.prefab", root =>
        {
            var comp = root.GetComponent<OverheatBomb>();
            if (comp == null) throw new Exception("OverheatBomb missing");
            var so = new SerializedObject(comp);
            var beeps = so.FindProperty("beepClips");
            beeps.arraySize = 2;
            beeps.GetArrayElementAtIndex(0).objectReferenceValue = LoadUniqueClip(Enm("enemy_overheat_beep_1.ogg"), used);
            beeps.GetArrayElementAtIndex(1).objectReferenceValue = LoadUniqueClip(Enm("enemy_overheat_beep_2.ogg"), used);
            so.FindProperty("blastClip").objectReferenceValue = LoadUniqueClip(Enm("enemy_overheat_blast.wav"), used);
            so.ApplyModifiedPropertiesWithoutUndo();
        });

        // Trojan.prefab
        EditPrefab($"{EnemyPrefabRoot}/Trojan.prefab", root =>
        {
            var comp = root.GetComponent<TrojanMimic>();
            if (comp == null) throw new Exception("TrojanMimic missing");
            var so = new SerializedObject(comp);
            so.FindProperty("revealClip").objectReferenceValue = LoadUniqueClip(Enm("enemy_trojan_reveal.ogg"), used);
            so.FindProperty("dashClip").objectReferenceValue = LoadUniqueClip(Enm("enemy_trojan_dash.wav"), used);
            so.ApplyModifiedPropertiesWithoutUndo();
        });

        // XSS.prefab
        EditPrefab($"{EnemyPrefabRoot}/XSS.prefab", root =>
        {
            var comp = root.GetComponent<RangedCaster>();
            if (comp == null) throw new Exception("RangedCaster missing on XSS.prefab");
            var so = new SerializedObject(comp);
            var shoots = so.FindProperty("shootClips");
            shoots.arraySize = 2;
            shoots.GetArrayElementAtIndex(0).objectReferenceValue = LoadUniqueClip(Enm("enemy_xss_shoot_1.wav"), used);
            shoots.GetArrayElementAtIndex(1).objectReferenceValue = LoadUniqueClip(Enm("enemy_xss_shoot_2.wav"), used);
            so.ApplyModifiedPropertiesWithoutUndo();
        });

        // MemoryLeak.prefab
        EditPrefab($"{EnemyPrefabRoot}/MemoryLeak.prefab", root =>
        {
            var comp = root.GetComponent<MemoryLeakCaster>();
            if (comp == null) throw new Exception("MemoryLeakCaster missing");
            var so = new SerializedObject(comp);
            so.FindProperty("lobClip").objectReferenceValue = LoadUniqueClip(Enm("enemy_memleak_lob.wav"), used);
            so.ApplyModifiedPropertiesWithoutUndo();
        });

        // 008 DeadLock.prefab
        EditPrefab($"{EnemyPrefabRoot}/008 DeadLock.prefab", root =>
        {
            var comp = root.GetComponent<DeadlockCycle>();
            if (comp == null) throw new Exception("DeadlockCycle missing");
            var so = new SerializedObject(comp);
            so.FindProperty("lockClip").objectReferenceValue = LoadUniqueClip(Enm("enemy_deadlock_lock.ogg"), used);
            so.ApplyModifiedPropertiesWithoutUndo();
        });
    }

    static void ApplyItemPrefabs(HashSet<AudioClip> used)
    {
        EditPrefab($"{ItemPrefabRoot}/Exp01.prefab", root =>
        {
            var comp = root.GetComponent<ExpMove>();
            var so = new SerializedObject(comp);
            var fx = so.FindProperty("fxG");
            fx.FindPropertyRelative("sfx").objectReferenceValue = LoadUniqueClip(Itm("item_exp_small.wav"), used);
            fx.FindPropertyRelative("sfxVolume").floatValue = 0.42f;
            so.FindProperty("pickupClips").arraySize = 0;
            so.ApplyModifiedPropertiesWithoutUndo();
        });

        EditPrefab($"{ItemPrefabRoot}/Exp0A.prefab", root =>
        {
            var comp = root.GetComponent<ExpMove>();
            var so = new SerializedObject(comp);
            var fx = so.FindProperty("fxG");
            fx.FindPropertyRelative("sfx").objectReferenceValue = LoadUniqueClip(Itm("item_exp_large.wav"), used);
            fx.FindPropertyRelative("sfxVolume").floatValue = 0.50f;
            so.FindProperty("pickupClips").arraySize = 0;
            so.ApplyModifiedPropertiesWithoutUndo();
        });

        SetItemPickup($"{ItemPrefabRoot}/0xBEEF.prefab", "item_beef_pickup.ogg", 0.65f, used);
        SetItemPickup($"{ItemPrefabRoot}/0xCAFE.prefab", "item_cafe_pickup.ogg", 0.65f, used);
        SetItemPickup($"{ItemPrefabRoot}/GC.prefab", "item_gc_pickup.wav", 0.65f, used);
    }

    static void SetItemPickup(string prefabPath, string clipFile, float vol, HashSet<AudioClip> used)
    {
        EditPrefab(prefabPath, root =>
        {
            var comp = root.GetComponent<ItemPickup>();
            var so = new SerializedObject(comp);
            var fx = so.FindProperty("pickupFx");
            fx.FindPropertyRelative("sfx").objectReferenceValue = null;
            var clips = so.FindProperty("pickupClips");
            clips.arraySize = 1;
            clips.GetArrayElementAtIndex(0).objectReferenceValue = LoadUniqueClip(Itm(clipFile), used);
            so.FindProperty("pickupVolume").floatValue = vol;
            so.ApplyModifiedPropertiesWithoutUndo();
        });
    }

    static void ApplyUiSoundBank(HashSet<AudioClip> used)
    {
        var bank = AssetDatabase.LoadAssetAtPath<UiSoundBank>(UiBankPath);
        if (bank == null) throw new Exception($"Missing UiSoundBank at {UiBankPath}");

        bank.entries.Clear();
        bank.entries.Add(new UiSoundBank.Entry
        {
            cue = UiCue.Hover,
            clips = new[] { LoadUniqueClip(Ui("ui_hover_1.wav"), used), LoadUniqueClip(Ui("ui_hover_2.wav"), used) },
            volume = 0.42f,
            minInterval = 0.05f
        });
        bank.entries.Add(new UiSoundBank.Entry { cue = UiCue.Click, clips = new[] { LoadUniqueClip(Ui("ui_click.wav"), used) }, volume = 0.58f, minInterval = 0.05f });
        bank.entries.Add(new UiSoundBank.Entry { cue = UiCue.Back, clips = new[] { LoadUniqueClip(Ui("ui_back.wav"), used) }, volume = 0.55f, minInterval = 0.05f });
        bank.entries.Add(new UiSoundBank.Entry { cue = UiCue.Open, clips = new[] { LoadUniqueClip(Ui("ui_open.wav"), used) }, volume = 0.55f, minInterval = 0.06f });
        bank.entries.Add(new UiSoundBank.Entry { cue = UiCue.Close, clips = new[] { LoadUniqueClip(Ui("ui_close.wav"), used) }, volume = 0.52f, minInterval = 0.06f });
        bank.entries.Add(new UiSoundBank.Entry { cue = UiCue.Denied, clips = new[] { LoadUniqueClip(Ui("ui_denied.wav"), used) }, volume = 0.62f, minInterval = 0.08f });
        bank.entries.Add(new UiSoundBank.Entry { cue = UiCue.LevelUp, clips = new[] { LoadUniqueClip(Ui("ui_levelup.wav"), used) }, volume = 0.72f, minInterval = 0.15f });
        bank.entries.Add(new UiSoundBank.Entry { cue = UiCue.CardAppear, clips = new[] { LoadUniqueClip(Ui("ui_card_appear.ogg"), used) }, volume = 0.48f, minInterval = 0.06f });
        bank.entries.Add(new UiSoundBank.Entry { cue = UiCue.CardHover, clips = new[] { LoadUniqueClip(Ui("ui_card_hover.wav"), used) }, volume = 0.46f, minInterval = 0.06f });
        bank.entries.Add(new UiSoundBank.Entry { cue = UiCue.CardPick, clips = new[] { LoadUniqueClip(Ui("ui_card_pick.wav"), used) }, volume = 0.68f, minInterval = 0.08f });
        bank.entries.Add(new UiSoundBank.Entry { cue = UiCue.Reroll, clips = new[] { LoadUniqueClip(Ui("ui_reroll.wav"), used) }, volume = 0.60f, minInterval = 0.08f });
        bank.entries.Add(new UiSoundBank.Entry { cue = UiCue.Tick, clips = new[] { LoadUniqueClip(Ui("ui_tick.wav"), used) }, volume = 0.36f, minInterval = 0.04f });

        EditorUtility.SetDirty(bank);
    }

    static void ApplyScenes(HashSet<AudioClip> used)
    {
        AudioClip dash = LoadUniqueClip(Plr("player_dash.wav"), used);
        AudioClip hit1 = LoadUniqueClip(Plr("player_hit_1.wav"), used);
        AudioClip hit2 = LoadUniqueClip(Plr("player_hit_2.wav"), used);
        AudioClip hit3 = LoadUniqueClip(Plr("player_hit_3.wav"), used);
        AudioClip glitch = LoadUniqueClip(Plr("player_reboot_glitch.wav"), used);

        ApplyPlayerClipsToScene(RunScenePath, dash, hit1, hit2, hit3, glitch);
        if (File.Exists(LightScenePath))
            ApplyPlayerClipsToScene(LightScenePath, dash, hit1, hit2, hit3, glitch);
    }

    static void ApplyPlayerClipsToScene(string scenePath, AudioClip dash, AudioClip hit1, AudioClip hit2, AudioClip hit3, AudioClip glitch)
    {
        Scene scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
        bool any = false;

        foreach (var player in UnityEngine.Object.FindObjectsByType<Player>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            var so = new SerializedObject(player);
            so.FindProperty("dashClip").objectReferenceValue = dash;
            so.FindProperty("dashVolume").floatValue = 0.60f;
            so.ApplyModifiedPropertiesWithoutUndo();
            any = true;
        }

        foreach (var fb in UnityEngine.Object.FindObjectsByType<PlayerHitFeedback>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            var so = new SerializedObject(fb);
            var arr = so.FindProperty("hitClips");
            arr.arraySize = 3;
            arr.GetArrayElementAtIndex(0).objectReferenceValue = hit1;
            arr.GetArrayElementAtIndex(1).objectReferenceValue = hit2;
            arr.GetArrayElementAtIndex(2).objectReferenceValue = hit3;
            so.FindProperty("hitVolume").floatValue = 0.72f;
            so.ApplyModifiedPropertiesWithoutUndo();
            any = true;
        }

        foreach (var bsod in UnityEngine.Object.FindObjectsByType<BlueScreenOverlay>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            var so = new SerializedObject(bsod);
            so.FindProperty("glitchClip").objectReferenceValue = glitch;
            so.ApplyModifiedPropertiesWithoutUndo();
            any = true;
        }

        if (!any)
            throw new Exception($"No Player audio components found in {scenePath}");

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
    }

    static void VerifyResourcesSfx(HashSet<AudioClip> used)
    {
        var guids = AssetDatabase.FindAssets("t:AudioClip", new[] { ResourcesSfxRoot });
        if (guids.Length != 22)
            throw new Exception($"Expected 22 Resources/Sfx clips, found {guids.Length}");

        foreach (string guid in guids)
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            LoadUniqueClip(path, used);
        }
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
}
