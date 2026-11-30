using UnityEditor;
using UnityEngine;

public static class ProjectHealthTool
{
    const string Proj005Path = "Assets/_Project/Prefabs/Augment_Prefabs/Proj_005.prefab";
    const string ExplosionPath = "Assets/_Project/Prefabs/VFX_Prefabs/explosion.prefab";

    [MenuItem("Tools/Project Health/Fix Broken Prefab Refs")]
    public static void FixBrokenRefs()
    {
        int fixedCount = 0;

        fixedCount += EditPrefab(Proj005Path, root =>
        {
            int removed = 0;
            foreach (var anim in root.GetComponentsInChildren<Animation>(true))
            {
                if (anim.clip == null)
                {
                    Object.DestroyImmediate(anim, allowDestroyingAssets: false);
                    removed++;
                }
            }
            return removed > 0;
        });

        fixedCount += EditPrefab(ExplosionPath, root =>
        {
            int removed = 0;
            foreach (var animator in root.GetComponentsInChildren<Animator>(true))
            {
                if (animator.runtimeAnimatorController == null)
                {
                    Object.DestroyImmediate(animator, allowDestroyingAssets: false);
                    removed++;
                }
            }
            return removed > 0;
        });

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
        Debug.Log($"PROJECT_HEALTH_PASS: Cleaned {fixedCount} prefab(s) with broken Animation/Animator references.");
    }

    static int EditPrefab(string path, System.Func<GameObject, bool> edit)
    {
        GameObject root = PrefabUtility.LoadPrefabContents(path);
        if (root == null) return 0;
        try
        {
            if (!edit(root)) return 0;
            PrefabUtility.SaveAsPrefabAsset(root, path);
            return 1;
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }
}
