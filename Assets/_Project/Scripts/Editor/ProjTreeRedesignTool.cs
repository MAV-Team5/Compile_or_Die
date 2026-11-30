#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

public static class ProjTreeRedesignTool
{
    const string PixelPath = "Assets/_Project/Art/Augment/Proj_Tree_Pixel.png";
    const string RingPath = "Assets/_Project/Art/Augment/Proj_Tree_Ring.png";
    const string PrefabPath = "Assets/_Project/Prefabs/Augment_Prefabs/Proj_Tree.prefab";

    [MenuItem("Tools/Compile or Die/Redesign Proj_Tree Prefab")]
    public static void ApplyAndVerify()
    {
        ConfigureSprite(PixelPath, 32f);
        ConfigureSprite(RingPath, 64f);
        AssetDatabase.Refresh();

        Sprite coreSprite = AssetDatabase.LoadAssetAtPath<Sprite>(PixelPath);
        Sprite ringSprite = AssetDatabase.LoadAssetAtPath<Sprite>(RingPath);

        GameObject root = PrefabUtility.LoadPrefabContents(PrefabPath);
        if (root != null)
        {
            if (root.TryGetComponent(out SpriteRenderer rootSr) && coreSprite != null)
            {
                rootSr.sprite = coreSprite;
                rootSr.color = Color.white;
                rootSr.sortingLayerName = "Effect";
                rootSr.sortingOrder = 6;
            }

            Transform bg = root.transform.Find("background");
            if (bg != null)
            {
                bg.localScale = new Vector3(4.6f, 4.6f, 1f);
                if (bg.TryGetComponent(out SpriteRenderer bgSr) && ringSprite != null)
                {
                    bgSr.sprite = ringSprite;
                    bgSr.color = new Color(0.26f, 0.96f, 0.68f, 0.42f);
                    bgSr.sortingLayerName = "Effect";
                    bgSr.sortingOrder = 4;
                }
            }

            PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            PrefabUtility.UnloadPrefabContents(root);
        }

        AssetDatabase.SaveAssets();
        Debug.Log($"PROJ_TREE_REDESIGN_PASS: core={(coreSprite != null)}, ring={(ringSprite != null)}");
    }

    static void ConfigureSprite(string path, float ppu)
    {
        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
        if (AssetImporter.GetAtPath(path) is not TextureImporter ti) return;

        ti.textureType = TextureImporterType.Sprite;
        ti.spriteImportMode = SpriteImportMode.Single;
        ti.spritePixelsPerUnit = ppu;
        ti.filterMode = FilterMode.Point;
        ti.textureCompression = TextureImporterCompression.Uncompressed;
        ti.mipmapEnabled = false;
        ti.alphaIsTransparency = true;
        ti.SaveAndReimport();
    }
}
#endif
