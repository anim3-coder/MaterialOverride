#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using TriInspector;
using UnityEditor;
using UnityEngine;

[CreateAssetMenu(menuName = "Platform Tools/Material Override Database")]
public class MaterialOverrideDatabase : ScriptableObject
{
    [ListDrawerSettings(Draggable = true)]
    public List<MaterialOverrideRule> rules = new();

    [ShowInInspector, ReadOnly]
    public int TotalRules => rules.Count;

    [ShowInInspector, ReadOnly]
    public int RulesWithOverride
    {
        get
        {
            int c = 0;
            foreach (var r in rules)
                if (r != null && r.androidOverride != null) c++;
            return c;
        }
    }

    public MaterialOverrideRule FindRule(Material source)
    {
        if (source == null) return null;
        foreach (var r in rules)
            if (r != null && r.source == source)
                return r;
        return null;
    }

    public bool AddRule(Material source)
    {
        if (source == null) return false;
        if (FindRule(source) != null) return false;

        Undo.RecordObject(this, "Add Material Rule");
        rules.Add(new MaterialOverrideRule { source = source });
        EditorUtility.SetDirty(this);
        return true;
    }

    [Button("Сканировать URP Lit материалы")]
    public void ScanUrpLit()
    {
        var guids = AssetDatabase.FindAssets("t:Material");
        int added = 0;

        foreach (var guid in guids)
        {
            var path = AssetDatabase.GUIDToAssetPath(guid);
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null) continue;
            if (!mat.shader.name.Contains("Universal Render Pipeline/Lit")) continue;

            if (AddRule(mat)) added++;
        }

        AssetDatabase.SaveAssets();
        Debug.Log($"[MaterialOverride] Добавлено URP Lit материалов: {added}");
    }

    [Button("Сгенерировать все недостающие Android override")]
    public void GenerateAllAndroidOverrides()
    {
        int created = 0;
        foreach (var r in rules)
        {
            if (r == null || r.source == null || r.androidOverride != null)
                continue;
            if (r.CreateAndroidOverride())
                created++;
        }

        AssetDatabase.SaveAssets();
        Debug.Log($"[MaterialOverride] Создано Android-вариантов: {created}");
    }

    [Button("Очистить битые правила")]
    public void RemoveBrokenRules()
    {
        Undo.RecordObject(this, "Remove Broken Rules");
        int removed = rules.RemoveAll(r => r == null || r.source == null);
        EditorUtility.SetDirty(this);
        AssetDatabase.SaveAssets();
        Debug.Log($"[MaterialOverride] Удалено битых правил: {removed}");
    }
}

[Serializable]
public class MaterialOverrideRule
{
    [Required]
    public Material source;

    [Group("Overrides")]
    public Material androidOverride;

    [Group("Overrides")]
    public Material iosOverride;

    [Group("Overrides")]
    public Material otherOverride;

    [Group("Auto Profile")]
    public bool useProfile = true;

    // Показываем флаги профиля только когда override не задан и профиль включён
    public bool UseAutoProfile => useProfile && androidOverride == null;

    [Group("Auto Profile"), ShowIf(nameof(UseAutoProfile))]
    public bool disableNormalMap = true;

    [Group("Auto Profile"), ShowIf(nameof(UseAutoProfile))]
    public bool disableMetallicMap = true;

    [Group("Auto Profile"), ShowIf(nameof(UseAutoProfile))]
    public bool disableOcclusionMap = true;

    [Group("Auto Profile"), ShowIf(nameof(UseAutoProfile))]
    public bool disableParallaxMap = true;

    [Group("Auto Profile"), ShowIf(nameof(UseAutoProfile))]
    public bool disableDetailMap = true;

    [Group("Auto Profile"), ShowIf(nameof(UseAutoProfile))]
    public bool disableSpecularHighlights = true;

    [Group("Auto Profile"), ShowIf(nameof(UseAutoProfile))]
    public bool disableEnvironmentReflections = true;

    public bool HasAndroidOverride => androidOverride != null;

    [Button("Создать Android Override (.mat)")]
    public bool CreateAndroidOverride()
    {
        if (source == null)
        {
            EditorUtility.DisplayDialog("Material Override", "Исходный материал не задан.", "OK");
            return false;
        }

        string sourcePath = AssetDatabase.GetAssetPath(source);
        if (string.IsNullOrEmpty(sourcePath))
        {
            EditorUtility.DisplayDialog("Material Override",
                "Исходный материал не является ассетом проекта.", "OK");
            return false;
        }

        string dir = Path.GetDirectoryName(sourcePath)?.Replace("\\", "/");
        string targetPath = $"{dir}/{source.name}_Android.mat";

        var existing = AssetDatabase.LoadAssetAtPath<Material>(targetPath);
        if (existing != null)
        {
            androidOverride = existing;
            return false;
        }

        var copy = new Material(source)
        {
            name = source.name + "_Android"
        };

        ApplyProfile(copy);

        AssetDatabase.CreateAsset(copy, targetPath);
        androidOverride = copy;

        return true;
    }

    public void ApplyProfile(Material mat)
    {
        if (mat == null) return;

        if (disableNormalMap)
        {
            mat.SetFloat("_NORMALMAP", 0f);
            mat.DisableKeyword("_NORMALMAP");
            mat.SetTexture("_BumpMap", null);
        }

        if (disableMetallicMap)
        {
            mat.SetFloat("_METALLICSPECGLOSSMAP", 0f);
            mat.DisableKeyword("_METALLICSPECGLOSSMAP");
            mat.SetTexture("_MetallicGlossMap", null);
        }

        if (disableOcclusionMap)
        {
            mat.SetFloat("_OCCLUSIONMAP", 0f);
            mat.DisableKeyword("_OCCLUSIONMAP");
            mat.SetTexture("_OcclusionMap", null);
        }

        if (disableParallaxMap)
        {
            mat.SetFloat("_PARALLAXMAP", 0f);
            mat.DisableKeyword("_PARALLAXMAP");
            mat.SetTexture("_ParallaxMap", null);
        }

        if (disableDetailMap)
        {
            mat.SetFloat("_DETAIL_MULX2", 0f);
            mat.DisableKeyword("_DETAIL_MULX2");
            mat.SetTexture("_DetailAlbedoMap", null);
            mat.SetTexture("_DetailNormalMap", null);
        }

        if (disableSpecularHighlights)
        {
            mat.SetFloat("_SpecularHighlights", 0f);
            mat.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");
        }

        if (disableEnvironmentReflections)
        {
            mat.SetFloat("_EnvironmentReflections", 0f);
            mat.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
        }
    }
}
#endif