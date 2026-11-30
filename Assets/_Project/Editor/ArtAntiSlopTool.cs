using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

public static class ArtAntiSlopTool
{
    const string BashPrefabPath = "Assets/_Project/Prefabs/Player_Prefabs/Player_Bash.prefab";
    const string ZshPrefabPath = "Assets/_Project/Prefabs/Player_Prefabs/Player_Zsh.prefab";
    const string CmdPrefabPath = "Assets/_Project/Prefabs/Player_Prefabs/Player_CMD.prefab";

    const string ZshDataPath = "Assets/_Project/Data/Character_Data/02 Zsh.asset";
    const string CmdDataPath = "Assets/_Project/Data/Character_Data/03 CMD.asset";

    const string ZshSpritePath = "Assets/_Project/Art/Character/Zsh/Zsh_icon.png";
    const string CmdSpritePath = "Assets/_Project/Art/Character/CMD/CMD_icon.png";

    [MenuItem("Tools/Anti-Slop/Apply Pixel Art & Character Prefabs")]
    public static void ApplyAll()
    {
        AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

        int updatedImporters = 0;

        // 1. Hardware icons (already pixel art, fix Bilinear + Normal compression)
        updatedImporters += EnforceFolder("Assets/_Project/Art/UI/Hardware", ppuOverride: -1f);

        // 2. 20 Augment & Item Neon icons (96x96 crisp pixel)
        foreach (string guid in AssetDatabase.FindAssets("t:Texture2D", new[] { "Assets/_Project/Art/Augment/Neon" }))
        {
            string p = AssetDatabase.GUIDToAssetPath(guid);
            if (p.EndsWith("NeonBeam.png", StringComparison.OrdinalIgnoreCase))
                updatedImporters += EnforceSingle(p, 64f);
            else
                updatedImporters += EnforceSingle(p, 48f);
        }

        // 3. Replaced Legacy VFX & Projectiles (preserving exact in-world size)
        var legacyPpus = new Dictionary<string, float>(StringComparer.OrdinalIgnoreCase)
        {
            { "Assets/_Project/Art/_Legacy/Sprite/Melee.png", 64f },
            { "Assets/_Project/Art/_Legacy/Sprite/melee (2).png", 25f },
            { "Assets/_Project/Art/_Legacy/Sprite/Near.png", 128f },
            { "Assets/_Project/Art/_Legacy/Sprite/Circle256.png", 64f },
            { "Assets/_Project/Art/_Legacy/Sprite/Cirecle512Dot32Line16.png", 128f },
            { "Assets/_Project/Art/_Legacy/Sprite/pulse_01_yellow.png", 37.5f },
            { "Assets/_Project/Art/_Legacy/Sprite/pulse_01 0.png", 48f },
            { "Assets/_Project/Art/_Legacy/Sprite/pulse_02.png", 48f },
            { "Assets/_Project/Art/_Legacy/Sprite/Bullet.png", 96f },
            { "Assets/_Project/Art/_Legacy/Sprite/Star 1.png", 68.5f },
            { "Assets/_Project/Art/_Legacy/Sprite/rhombus512Line16.png", 128f },
            { "Assets/_Project/Art/_Legacy/Sprite/square512Dot256Line16.png", 128f },
            { "Assets/_Project/Art/_Legacy/Sprite/square512Line16.png", 128f },
            { "Assets/_Project/Art/_Legacy/Enemy/State=Walk, Frame=0.png", 18f },
        };

        foreach (var kv in legacyPpus)
            updatedImporters += EnforceSingle(kv.Key, kv.Value);

        updatedImporters += EnforceFolder("Assets/_Project/Art/_Legacy/Enemy/003s", ppuOverride: -1f);

        // 4. Character icons (Zsh & CMD matching Bash_icon.png ppu=48)
        updatedImporters += EnforceSingle(ZshSpritePath, 48f);
        updatedImporters += EnforceSingle(CmdSpritePath, 48f);

        AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

        // 5. Create distinct Player_Zsh & Player_CMD prefabs and wire CharacterData
        BuildCharacterVariant(ZshPrefabPath, ZshDataPath, ZshSpritePath, new Color(0.133f, 0.941f, 1.000f, 1f));
        BuildCharacterVariant(CmdPrefabPath, CmdDataPath, CmdSpritePath, new Color(1.000f, 0.561f, 0.122f, 1f));

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

        Debug.Log($"ART_ANTISLOP_PASS: {updatedImporters} texture importers updated to Point/Uncompressed, Player_Zsh & Player_CMD wired.");
    }

    static int EnforceFolder(string folder, float ppuOverride)
    {
        int count = 0;
        foreach (string guid in AssetDatabase.FindAssets("t:Texture2D", new[] { folder }))
            count += EnforceSingle(AssetDatabase.GUIDToAssetPath(guid), ppuOverride);
        return count;
    }

    static int EnforceSingle(string path, float ppuOverride)
    {
        var imp = AssetImporter.GetAtPath(path) as TextureImporter;
        if (imp == null)
        {
            Debug.LogWarning($"[ArtAntiSlopTool] Missing TextureImporter at {path}");
            return 0;
        }

        bool changed = false;
        if (imp.textureType != TextureImporterType.Sprite)
        {
            imp.textureType = TextureImporterType.Sprite;
            changed = true;
        }
        if (imp.filterMode != FilterMode.Point)
        {
            imp.filterMode = FilterMode.Point;
            changed = true;
        }
        if (imp.textureCompression != TextureImporterCompression.Uncompressed)
        {
            imp.textureCompression = TextureImporterCompression.Uncompressed;
            changed = true;
        }
        if (imp.mipmapEnabled)
        {
            imp.mipmapEnabled = false;
            changed = true;
        }
        if (ppuOverride > 0f && !Mathf.Approximately(imp.spritePixelsToUnits, ppuOverride))
        {
            imp.spritePixelsToUnits = ppuOverride;
            changed = true;
        }

        if (changed)
        {
            imp.SaveAndReimport();
            return 1;
        }
        return 0;
    }

    static void BuildCharacterVariant(string prefabPath, string dataPath, string spritePath, Color edgeTint)
    {
        Sprite sprite = AssetDatabase.LoadAssetAtPath<Sprite>(spritePath);
        if (sprite == null)
            throw new Exception($"Missing character sprite at {spritePath}");

        if (!AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath))
        {
            if (!AssetDatabase.CopyAsset(BashPrefabPath, prefabPath))
                throw new Exception($"Failed to copy {BashPrefabPath} to {prefabPath}");
        }

        GameObject root = PrefabUtility.LoadPrefabContents(prefabPath);
        try
        {
            var mainSr = root.GetComponent<SpriteRenderer>();
            if (mainSr != null) mainSr.sprite = sprite;

            foreach (var sr in root.GetComponentsInChildren<SpriteRenderer>(true))
            {
                if (sr.gameObject.name.Contains("Edge"))
                    sr.color = edgeTint;
            }

            PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }

        var charData = AssetDatabase.LoadAssetAtPath<CharacterData>(dataPath);
        var prefabObj = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
        if (charData == null || prefabObj == null)
            throw new Exception($"Missing CharacterData or prefab: {dataPath} / {prefabPath}");

        var so = new SerializedObject(charData);
        so.FindProperty("visualPrefab").objectReferenceValue = prefabObj;
        so.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(charData);
    }
}
