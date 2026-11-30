using System;
using System.Collections.Generic;
using System.IO;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TextCore.LowLevel;

public static class ComprehensiveFixTool
{
    const string GalmuriTtfPath = "Assets/_Project/Art/Fonts/Galmuri11.ttf";
    const string GalmuriSdfPath = "Assets/_Project/Art/Fonts/Galmuri11 SDF.asset";
    const string D2CodingSdfPath = "Assets/_Project/Art/Fonts/D2Coding-Ver1.3.2-20180524 SDF.asset";
    const string UiThemePath = "Assets/_Project/Resources/UiTheme.asset";

    static readonly Dictionary<string, string> AugmentIconMap = new()
    {
        { "001 Bash", "Assets/_Project/Art/Augment/Neon/Neon_BASH.png" },
        { "201 Bash_Kill", "Assets/_Project/Art/Augment/Neon/Neon_BASH_KILL.png" },
        { "002 DFS", "Assets/_Project/Art/Augment/Neon/Neon_DFS.png" },
        { "003 BFS", "Assets/_Project/Art/Augment/Neon/Neon_BFS.png" },
        { "004 Graph", "Assets/_Project/Art/Augment/Neon/Neon_GRAPH.png" },
        { "005 Tree", "Assets/_Project/Art/Augment/Neon/Neon_TREE.png" },
        { "006 BruteForce", "Assets/_Project/Art/Augment/Neon/Neon_BRUTE_FORCE.png" },
        { "202 BruteForce_Optimal", "Assets/_Project/Art/Augment/Neon/Neon_BRUTE_FORCE_OPTIAML.png" },
        { "007 C", "Assets/_Project/Art/Augment/Neon/Neon_C_LAN.png" },
        { "008 LinearSearch", "Assets/_Project/Art/Augment/Neon/Neon_LINEAR_SEARCH.png" },
        { "009 Iteration", "Assets/_Project/Art/Augment/Neon/Neon_ITERATION.png" },
        { "203 Iteration_While", "Assets/_Project/Art/Augment/Neon/Neon_ITERATION_WHILE.png" },
        { "010 Firewall", "Assets/_Project/Art/Augment/Neon/Neon_FIREWALL.png" },
        { "011 Bubble Sort", "Assets/_Project/Art/Augment/Neon/Neon_BUBBLE_SORT.png" },
        { "012 Java", "Assets/_Project/Art/Augment/Neon/Neon_JAVA.png" },
        { "401 Jave JVM", "Assets/_Project/Art/Augment/Neon/Neon_JAVA.png" },
        { "402 Jave Charge", "Assets/_Project/Art/Augment/Neon/Neon_JAVA.png" },
        { "403 Jave JLT", "Assets/_Project/Art/Augment/Neon/Neon_JAVA.png" },
        { "404 Jave Explode", "Assets/_Project/Art/Augment/Neon/Neon_JAVA.png" },
        { "013 Python", "Assets/_Project/Art/Augment/Neon/Neon_PYTHON.png" },
        { "014 Quick sort", "Assets/_Project/Art/Augment/Neon/Neon_QUICK_SORT.png" },
        { "0xBEEF", "Assets/_Project/Art/Augment/Neon/Neon_ITEM_0XBEEF.png" },
        { "0xCAFE", "Assets/_Project/Art/Augment/Neon/Neon_ITEM_0XCAFE.png" },
        { "GC", "Assets/_Project/Art/Augment/Neon/Neon_ITEM_GC.png" },
    };

    [MenuItem("Compile or Die/Fix All Playtest Bugs & Verify")]
    public static void ApplyAndVerifyAll()
    {
        TMP_FontAsset galmuri = BuildOrLoadGalmuriFont();
        WireFontToThemeAndScenes(galmuri);
        FixOobSpritesAndRewireIcons();
        FixCharacterPrefabs();
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
        VerifyAll();
    }

    static TMP_FontAsset BuildOrLoadGalmuriFont()
    {
        AssetDatabase.ImportAsset(GalmuriTtfPath, ImportAssetOptions.ForceSynchronousImport);
        Font ttf = AssetDatabase.LoadAssetAtPath<Font>(GalmuriTtfPath);
        if (ttf == null)
            throw new Exception($"Galmuri11.ttf could not be loaded at {GalmuriTtfPath}");

        if (AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(GalmuriSdfPath) != null)
            AssetDatabase.DeleteAsset(GalmuriSdfPath);

        TMP_FontAsset fontAsset = TMP_FontAsset.CreateFontAsset(
            ttf,
            36,
            4,
            GlyphRenderMode.SDFAA,
            1024,
            1024,
            AtlasPopulationMode.Dynamic,
            true);

        if (fontAsset == null)
            throw new Exception("TMP_FontAsset.CreateFontAsset returned null for Galmuri11.ttf");

        fontAsset.name = "Galmuri11 SDF";
        if (fontAsset.atlasTexture != null)
        {
            fontAsset.atlasTexture.name = "Galmuri11 SDF Atlas";
            fontAsset.atlasTexture.filterMode = FilterMode.Point;
        }
        if (fontAsset.material != null)
            fontAsset.material.name = "Galmuri11 SDF Material";

        TMP_FontAsset d2Fallback = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(D2CodingSdfPath);
        if (d2Fallback != null)
        {
            fontAsset.fallbackFontAssetTable ??= new List<TMP_FontAsset>();
            if (!fontAsset.fallbackFontAssetTable.Contains(d2Fallback))
                fontAsset.fallbackFontAssetTable.Add(d2Fallback);
        }

        AssetDatabase.CreateAsset(fontAsset, GalmuriSdfPath);
        if (fontAsset.atlasTexture != null)
            AssetDatabase.AddObjectToAsset(fontAsset.atlasTexture, fontAsset);
        if (fontAsset.material != null)
            AssetDatabase.AddObjectToAsset(fontAsset.material, fontAsset);

        EditorUtility.SetDirty(fontAsset);
        AssetDatabase.SaveAssets();
        Debug.Log($"[ComprehensiveFixTool] Created {GalmuriSdfPath}");
        return AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(GalmuriSdfPath);
    }

    static void WireFontToThemeAndScenes(TMP_FontAsset galmuri)
    {
        UiTheme theme = AssetDatabase.LoadAssetAtPath<UiTheme>(UiThemePath);
        if (theme == null)
            throw new Exception($"UiTheme.asset missing at {UiThemePath}");

        var so = new SerializedObject(theme);
        so.FindProperty("mono").objectReferenceValue = galmuri;
        so.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(theme);

        // MainB.unity 의 CharacterSelectPanel.fontOverride 가 D2Coding 이면 Galmuri11 로 교체
        string mainBPath = "Assets/_Project/Scenes/MainB.unity";
        Scene scene = EditorSceneManager.OpenScene(mainBPath, OpenSceneMode.Single);
        bool dirty = false;
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            foreach (CharacterSelectPanel panel in root.GetComponentsInChildren<CharacterSelectPanel>(true))
            {
                var pso = new SerializedObject(panel);
                SerializedProperty fontProp = pso.FindProperty("fontOverride");
                if (fontProp != null && fontProp.objectReferenceValue != galmuri)
                {
                    fontProp.objectReferenceValue = galmuri;
                    pso.ApplyModifiedPropertiesWithoutUndo();
                    EditorUtility.SetDirty(panel);
                    dirty = true;
                }
            }
        }
        if (dirty) EditorSceneManager.SaveScene(scene);
    }

    static void FixOobSpritesAndRewireIcons()
    {
        var pathsToSingle = new List<string>();
        foreach (string guid in AssetDatabase.FindAssets("t:Texture2D", new[] { "Assets/_Project/Art/Augment/Neon" }))
        {
            string p = AssetDatabase.GUIDToAssetPath(guid);
            if (p.EndsWith(".png", StringComparison.OrdinalIgnoreCase))
                pathsToSingle.Add(p);
        }
        pathsToSingle.Add("Assets/_Project/Art/_Legacy/Sprite/melee (2).png");
        pathsToSingle.Add("Assets/_Project/Art/_Legacy/Sprite/pulse_01_yellow.png");

        foreach (string path in pathsToSingle)
            ForceSinglePointSprite(path, 32f);

        // AugmentData 아이콘 전부 재연결
        foreach (string guid in AssetDatabase.FindAssets("t:AugmentData", new[] { "Assets/_Project/Data/Augment_Data" }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            AugmentData data = AssetDatabase.LoadAssetAtPath<AugmentData>(path);
            if (data == null) continue;

            string key = Path.GetFileNameWithoutExtension(path);
            if (!AugmentIconMap.TryGetValue(key, out string iconPath))
                throw new Exception($"No icon mapping configured for AugmentData '{path}'");

            Sprite spr = AssetDatabase.LoadAssetAtPath<Sprite>(iconPath);
            if (spr == null)
                throw new Exception($"Failed to load sprite '{iconPath}' for '{path}'");

            var so = new SerializedObject(data);
            so.FindProperty("icon").objectReferenceValue = spr;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(data);
        }

        // VFX 프리팹 재연결
        RewirePrefabSprite("Assets/_Project/Prefabs/Augment_Prefabs/melee_attack.prefab", "Assets/_Project/Art/_Legacy/Sprite/melee (2).png");
        RewirePrefabSprite("Assets/_Project/Prefabs/Augment_Prefabs/Graph_effect.prefab", "Assets/_Project/Art/_Legacy/Sprite/pulse_01_yellow.png");
    }

    static void RewirePrefabSprite(string prefabPath, string spritePath)
    {
        Sprite spr = AssetDatabase.LoadAssetAtPath<Sprite>(spritePath);
        if (spr == null)
            throw new Exception($"Sprite not found: {spritePath}");

        GameObject root = PrefabUtility.LoadPrefabContents(prefabPath);
        try
        {
            SpriteRenderer sr = root.GetComponentInChildren<SpriteRenderer>(true);
            if (sr != null)
            {
                sr.sprite = spr;
                EditorUtility.SetDirty(sr);
            }
            PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    static void FixCharacterPrefabs()
    {
        string zshIcon = "Assets/_Project/Art/Character/Zsh/Zsh_icon.png";
        string cmdIcon = "Assets/_Project/Art/Character/CMD/CMD_icon.png";
        ForceSinglePointSprite(zshIcon, 32f);
        ForceSinglePointSprite(cmdIcon, 32f);

        FixCharacterPrefab(
            "Assets/_Project/Prefabs/Player_Prefabs/Player_Zsh.prefab",
            zshIcon,
            new Color(0.133f, 0.941f, 1f, 1f));

        FixCharacterPrefab(
            "Assets/_Project/Prefabs/Player_Prefabs/Player_CMD.prefab",
            cmdIcon,
            new Color(1f, 0.561f, 0.122f, 1f));
    }

    static void FixCharacterPrefab(string prefabPath, string spritePath, Color edgeTint)
    {
        Sprite spr = AssetDatabase.LoadAssetAtPath<Sprite>(spritePath);
        if (spr == null)
            throw new Exception($"Character sprite missing at {spritePath}");

        GameObject root = PrefabUtility.LoadPrefabContents(prefabPath);
        try
        {
            foreach (Animator anim in root.GetComponentsInChildren<Animator>(true))
                UnityEngine.Object.DestroyImmediate(anim, true);

            if (root.GetComponent<CharacterIdlePulse>() == null)
                root.AddComponent<CharacterIdlePulse>();

            SpriteRenderer rootSr = root.GetComponent<SpriteRenderer>();
            if (rootSr != null)
            {
                rootSr.sprite = spr;
                EditorUtility.SetDirty(rootSr);
            }

            foreach (SpriteRenderer sr in root.GetComponentsInChildren<SpriteRenderer>(true))
            {
                if (sr == rootSr) continue;
                if (sr.gameObject.name.Contains("Edge") || sr.gameObject.name.Contains("Backgournd"))
                {
                    sr.color = edgeTint;
                    EditorUtility.SetDirty(sr);
                }
            }

            PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    static void ForceSinglePointSprite(string path, float ppu)
    {
        TextureImporter imp = AssetImporter.GetAtPath(path) as TextureImporter;
        if (imp == null)
            throw new Exception($"TextureImporter not found for {path}");

        bool changed = false;
        if (imp.textureType != TextureImporterType.Sprite) { imp.textureType = TextureImporterType.Sprite; changed = true; }
        if (imp.spriteImportMode != SpriteImportMode.Single) { imp.spriteImportMode = SpriteImportMode.Single; changed = true; }
        if (imp.filterMode != FilterMode.Point) { imp.filterMode = FilterMode.Point; changed = true; }
        if (imp.textureCompression != TextureImporterCompression.Uncompressed) { imp.textureCompression = TextureImporterCompression.Uncompressed; changed = true; }
        if (imp.mipmapEnabled) { imp.mipmapEnabled = false; changed = true; }
        if (!Mathf.Approximately(imp.spritePixelsPerUnit, ppu)) { imp.spritePixelsPerUnit = ppu; changed = true; }

        if (changed)
            imp.SaveAndReimport();
    }

    public static void VerifyAll()
    {
        // 1. UiTheme & Galmuri11
        UiTheme theme = AssetDatabase.LoadAssetAtPath<UiTheme>(UiThemePath);
        if (theme == null || theme.mono == null)
            throw new Exception("AUDIT FAIL: UiTheme or UiTheme.mono is null");
        if (theme.mono.name != "Galmuri11 SDF")
            throw new Exception($"AUDIT FAIL: UiTheme.mono is '{theme.mono.name}', expected 'Galmuri11 SDF'");
        if (theme.mono.atlasPopulationMode != AtlasPopulationMode.Dynamic)
            throw new Exception("AUDIT FAIL: Galmuri11 SDF is not Dynamic");
        if (theme.mono.material == null || theme.mono.atlasTexture == null)
            throw new Exception("AUDIT FAIL: Galmuri11 SDF material or atlasTexture is null");

        // 2. AugmentData icons & bounds
        int augCount = 0;
        foreach (string guid in AssetDatabase.FindAssets("t:AugmentData", new[] { "Assets/_Project/Data/Augment_Data" }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            AugmentData aug = AssetDatabase.LoadAssetAtPath<AugmentData>(path);
            if (aug == null || aug.icon == null)
                throw new Exception($"AUDIT FAIL: AugmentData icon is null at {path}");
            Rect r = aug.icon.rect;
            Texture2D tex = aug.icon.texture;
            if (tex == null || r.xMax > tex.width + 0.01f || r.yMax > tex.height + 0.01f)
                throw new Exception($"AUDIT FAIL: AugmentData icon OOB slice at {path} (rect={r}, tex={tex?.width}x{tex?.height})");
            augCount++;
        }

        // 3. Characters distinct & no Bash Animator on Zsh/CMD
        var charSprites = new HashSet<Sprite>();
        var charPrefabs = new HashSet<GameObject>();
        foreach (string guid in AssetDatabase.FindAssets("t:CharacterData", new[] { "Assets/_Project/Data/Character_Data" }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            CharacterData cd = AssetDatabase.LoadAssetAtPath<CharacterData>(path);
            if (cd == null || cd.visualPrefab == null)
                throw new Exception($"AUDIT FAIL: CharacterData or visualPrefab null at {path}");
            charPrefabs.Add(cd.visualPrefab);

            SpriteRenderer sr = cd.visualPrefab.GetComponent<SpriteRenderer>();
            if (sr == null || sr.sprite == null)
                throw new Exception($"AUDIT FAIL: Character prefab missing root SpriteRenderer.sprite at {path}");
            charSprites.Add(sr.sprite);

            if (cd.characterId != 1)
            {
                if (cd.visualPrefab.GetComponentInChildren<Animator>(true) != null)
                    throw new Exception($"AUDIT FAIL: {cd.visualPrefab.name} still has an Animator overriding its sprite!");
                if (cd.visualPrefab.GetComponent<CharacterIdlePulse>() == null)
                    throw new Exception($"AUDIT FAIL: {cd.visualPrefab.name} missing CharacterIdlePulse!");
            }
        }
        if (charPrefabs.Count != 3 || charSprites.Count != 3)
            throw new Exception($"AUDIT FAIL: Expected 3 distinct character prefabs & sprites, got prefabs={charPrefabs.Count}, sprites={charSprites.Count}");

        // 4. RansomwareBoss Phase 2 integrity
        GameObject bossPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Enemy_Prefabs/RansomwareBoss.prefab");
        if (bossPrefab == null) throw new Exception("AUDIT FAIL: RansomwareBoss.prefab missing");
        RansomwareBoss boss = bossPrefab.GetComponent<RansomwareBoss>();
        if (boss == null) throw new Exception("AUDIT FAIL: RansomwareBoss component missing");
        var bso = new SerializedObject(boss);
        if (bso.FindProperty("phase2Sprite").objectReferenceValue == null)
            throw new Exception("AUDIT FAIL: RansomwareBoss.phase2Sprite is null");
        if (bso.FindProperty("phase2Frames").arraySize == 0)
            throw new Exception("AUDIT FAIL: RansomwareBoss.phase2Frames is empty");
        if (bso.FindProperty("phase2Ratio").floatValue <= 0.05f)
            throw new Exception("AUDIT FAIL: RansomwareBoss.phase2Ratio invalid");

        // 5. Missing script scan across all prefabs & build scenes
        int missingScripts = 0;
        foreach (string guid in AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/_Project/Prefabs" }))
        {
            string p = AssetDatabase.GUIDToAssetPath(guid);
            GameObject go = AssetDatabase.LoadAssetAtPath<GameObject>(p);
            if (go == null) continue;
            foreach (Component c in go.GetComponentsInChildren<Component>(true))
            {
                if (c == null)
                {
                    Debug.LogError($"AUDIT FAIL: Missing script in prefab {p}");
                    missingScripts++;
                }
            }
        }
        foreach (EditorBuildSettingsScene bs in EditorBuildSettings.scenes)
        {
            if (!bs.enabled) continue;
            Scene sc = EditorSceneManager.OpenScene(bs.path, OpenSceneMode.Single);
            foreach (GameObject root in sc.GetRootGameObjects())
            {
                foreach (Component c in root.GetComponentsInChildren<Component>(true))
                {
                    if (c == null)
                    {
                        Debug.LogError($"AUDIT FAIL: Missing script in scene {bs.path} under {root.name}");
                        missingScripts++;
                    }
                }
            }
        }
        if (missingScripts > 0)
            throw new Exception($"AUDIT FAIL: Found {missingScripts} missing script(s)!");

        Debug.Log($"COMPREHENSIVE_FIX_AND_AUDIT_PASS: Font={theme.mono.name}, Augments={augCount}, Characters=3 distinct, BossPhase2=OK, MissingScripts=0");
    }
}
