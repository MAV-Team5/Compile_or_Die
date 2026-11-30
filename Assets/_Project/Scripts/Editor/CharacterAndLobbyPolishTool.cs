#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

public static class CharacterAndLobbyPolishTool
{
    [MenuItem("Tools/Compile or Die/Fix Character Sizes & Sprites")]
    public static void ApplyAndVerify()
    {
        SetPpu48("Assets/_Project/Art/Character/Zsh/Zsh_icon.png");
        SetPpu48("Assets/_Project/Art/Character/CMD/CMD_icon.png");
        AssetDatabase.Refresh();

        FixCharacterPrefab(
            "Assets/_Project/Prefabs/Player_Prefabs/Player_Zsh.prefab",
            "Assets/_Project/Art/Character/Zsh/Zsh_idle_0.png",
            "Assets/_Project/Art/Character/Zsh/Zsh_Backgound_0.png",
            "Assets/_Project/Art/Character/Zsh/Zsh_Backgound_Edge.png");

        FixCharacterPrefab(
            "Assets/_Project/Prefabs/Player_Prefabs/Player_CMD.prefab",
            "Assets/_Project/Art/Character/CMD/CMD_idle_0.png",
            "Assets/_Project/Art/Character/CMD/CMD_Background_0.png",
            "Assets/_Project/Art/Character/CMD/CMD_Background_Edge.png");

        AssetDatabase.SaveAssets();
        Debug.Log("CHARACTER_SIZE_AND_SPRITE_FIX_PASS");
    }

    static void SetPpu48(string path)
    {
        if (AssetImporter.GetAtPath(path) is not TextureImporter ti) return;
        if (Mathf.Approximately(ti.spritePixelsPerUnit, 48f) && ti.filterMode == FilterMode.Point) return;
        ti.spritePixelsPerUnit = 48f;
        ti.filterMode = FilterMode.Point;
        ti.textureCompression = TextureImporterCompression.Uncompressed;
        ti.SaveAndReimport();
    }

    static void FixCharacterPrefab(string prefabPath, string idlePath, string bgPath, string edgePath)
    {
        Sprite idle = AssetDatabase.LoadAssetAtPath<Sprite>(idlePath);
        Sprite bg = AssetDatabase.LoadAssetAtPath<Sprite>(bgPath);
        Sprite edge = AssetDatabase.LoadAssetAtPath<Sprite>(edgePath);

        GameObject root = PrefabUtility.LoadPrefabContents(prefabPath);
        if (root == null) return;

        root.transform.localScale = Vector3.one;
        if (root.TryGetComponent(out SpriteRenderer rootSr) && idle != null)
            rootSr.sprite = idle;

        SpriteRenderer[] children = root.GetComponentsInChildren<SpriteRenderer>(true);
        for (int i = 0; i < children.Length; i++)
        {
            SpriteRenderer sr = children[i];
            if (sr == null || sr.transform == root.transform) continue;
            sr.transform.localScale = Vector3.one;

            string n = sr.gameObject.name;
            if (n.Contains("Edge") && edge != null)
                sr.sprite = edge;
            else if ((n.Contains("Backgournd") || n.Contains("Background")) && bg != null)
                sr.sprite = bg;
        }

        PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
        PrefabUtility.UnloadPrefabContents(root);
    }
}
#endif
