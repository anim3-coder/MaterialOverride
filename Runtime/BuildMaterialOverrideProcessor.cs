#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

public class BuildMaterialOverrideProcessor : IProcessSceneWithReport
{
    public int callbackOrder => 0;

    private MaterialOverrideDatabase _db;

    public void OnProcessScene(Scene scene, BuildReport report)
    {
        if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.Android)
            return;

        if (_db == null)
            _db = MaterialOverrideLocator.Database;
        if (_db == null) return;

        foreach (var root in scene.GetRootGameObjects())
        {
            var renderers = root.GetComponentsInChildren<Renderer>(true);
            foreach (var r in renderers)
            {
                var mats = r.sharedMaterials;
                bool changed = false;

                for (int i = 0; i < mats.Length; i++)
                {
                    var mat = mats[i];
                    if (mat == null) continue;

                    var rule = _db.FindRule(mat);
                    if (rule == null) continue;

                    mats[i] = BuildAndroidMaterial(mat, rule);
                    changed = true;
                }

                if (changed)
                    r.sharedMaterials = mats;
            }
        }
    }

    private Material BuildAndroidMaterial(Material source, MaterialOverrideRule rule)
    {
        if (rule.androidOverride != null)
            return rule.androidOverride;

        // Создаём временную копию в памяти
        var mat = new Material(source);
        mat.name = source.name + "_AndroidBuild";

        if (rule.disableNormalMap)
        {
            mat.SetFloat("_NORMALMAP", 0f);
            mat.DisableKeyword("_NORMALMAP");
            mat.SetTexture("_BumpMap", null);
        }

        if (rule.disableMetallicMap)
        {
            // В URP Lit карта металлика/гладкости
            mat.SetFloat("_METALLICSPECGLOSSMAP", 0f);
            mat.DisableKeyword("_METALLICSPECGLOSSMAP");
            mat.SetTexture("_MetallicGlossMap", null);
            // Можно оставить числовые значения
            // mat.SetFloat("_Metallic", 0f);
            // mat.SetFloat("_Smoothness", 0.5f);
        }

        if (rule.disableOcclusionMap)
        {
            mat.SetFloat("_OCCLUSIONMAP", 0f);
            mat.DisableKeyword("_OCCLUSIONMAP");
            mat.SetTexture("_OcclusionMap", null);
        }

        if (rule.disableParallaxMap)
        {
            mat.SetFloat("_PARALLAXMAP", 0f);
            mat.DisableKeyword("_PARALLAXMAP");
            mat.SetTexture("_ParallaxMap", null);
        }

        if (rule.disableDetailMap)
        {
            mat.SetFloat("_DETAIL_MULX2", 0f);
            mat.DisableKeyword("_DETAIL_MULX2");
            mat.SetTexture("_DetailAlbedoMap", null);
            mat.SetTexture("_DetailNormalMap", null);
        }

        // В URP Lit это float-свойства, а не keywords
        if (rule.disableSpecularHighlights)
            mat.SetFloat("_SpecularHighlights", 0f);

        if (rule.disableEnvironmentReflections)
            mat.SetFloat("_EnvironmentReflections", 0f);

        return mat;
    }
}

public static class MaterialOverrideLocator
{
    public static MaterialOverrideDatabase Database =>
        UnityEditor.AssetDatabase.LoadAssetAtPath<MaterialOverrideDatabase>(
            "Assets/Plugins/MaterialOverride/Database.asset");
}
#endif