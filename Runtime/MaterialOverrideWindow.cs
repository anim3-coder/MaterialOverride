#if UNITY_EDITOR
using System.Collections.Generic;
using System.Linq;
using TriInspector;
using UnityEditor;
using UnityEngine;

public class MaterialOverrideWindow : EditorWindow
{
    private const string DefaultDbPath = "Assets/PlatformTools/MaterialOverrideDatabase.asset";

    private MaterialOverrideDatabase _database;
    private Editor _dbEditor;

    private Vector2 _scroll;
    private string _search = "";
    private FilterMode _filter = FilterMode.All;
    private bool _showTriInspector = true;

    private enum FilterMode
    {
        All,
        UrpLitOnly,
        HasAndroidOverride,
        AutoProfileOnly,
        MissingSource
    }

    [MenuItem("Tools/Platform Materials/Material Override Manager")]
    public static void Open()
    {
        var window = GetWindow<MaterialOverrideWindow>("Material Override Manager");
        window.minSize = new Vector2(640, 420);
        window.Show();
    }

    private void OnEnable()
    {
        _database = FindDatabase();
        RecreateEditor();
    }

    private void OnDisable()
    {
        DestroyImmediate(_dbEditor);
        _dbEditor = null;
    }

    private static MaterialOverrideDatabase FindDatabase()
    {
        var db = AssetDatabase.LoadAssetAtPath<MaterialOverrideDatabase>(DefaultDbPath);
        if (db != null) return db;

        var guids = AssetDatabase.FindAssets("t:MaterialOverrideDatabase");
        if (guids.Length > 0)
        {
            var path = AssetDatabase.GUIDToAssetPath(guids[0]);
            return AssetDatabase.LoadAssetAtPath<MaterialOverrideDatabase>(path);
        }

        return null;
    }

    private void RecreateEditor()
    {
        DestroyImmediate(_dbEditor);
        _dbEditor = _database != null
            ? Editor.CreateEditor(_database)
            : null;
    }

    private void OnGUI()
    {
        DrawTopBar();

        if (_database == null)
        {
            EditorGUILayout.HelpBox(
                "База правил не найдена. Создайте её или выберите существующую.",
                MessageType.Info);

            if (GUILayout.Button("Создать базу в Assets/PlatformTools", GUILayout.Height(30)))
                CreateDatabase();

            return;
        }

        if (_dbEditor == null || _dbEditor.target != _database)
            RecreateEditor();

        DrawActionButtons();
        DrawDropZone();
        DrawFilterBar();
        DrawStats();
        DrawRulesList();
        DrawTriInspectorSection();
    }

    private void DrawTopBar()
    {
        EditorGUILayout.BeginHorizontal(EditorStyles.toolbar);

        GUILayout.Label("База правил:", GUILayout.Width(90));

        var newDb = (MaterialOverrideDatabase)EditorGUILayout.ObjectField(
            _database, typeof(MaterialOverrideDatabase), false, GUILayout.Width(260));

        if (newDb != _database)
        {
            _database = newDb;
            RecreateEditor();
        }

        if (GUILayout.Button("Найти в проекте", EditorStyles.toolbarButton, GUILayout.Width(120)))
        {
            _database = FindDatabase();
            RecreateEditor();
        }

        if (GUILayout.Button("Создать базу", EditorStyles.toolbarButton, GUILayout.Width(90)))
            CreateDatabase();

        GUILayout.FlexibleSpace();
        EditorGUILayout.EndHorizontal();
    }

    private void DrawActionButtons()
    {
        EditorGUILayout.BeginHorizontal();

        using (new EditorGUI.DisabledScope(Selection.objects.Length == 0))
        {
            if (GUILayout.Button("Добавить из выделения", GUILayout.Height(26)))
            {
                AddMaterialsFromObjects(Selection.objects);
            }
        }

        if (GUILayout.Button("Сканировать URP Lit", GUILayout.Height(26)))
        {
            Undo.RecordObject(_database, "Scan URP Lit");
            _database.ScanUrpLit();
            EditorUtility.SetDirty(_database);
        }

        if (GUILayout.Button("Сгенерировать Android .mat", GUILayout.Height(26)))
        {
            Undo.RecordObject(_database, "Generate Android Overrides");
            _database.GenerateAllAndroidOverrides();
            EditorUtility.SetDirty(_database);
        }

        if (GUILayout.Button("Очистить битые", GUILayout.Height(26)))
        {
            _database.RemoveBrokenRules();
        }

        EditorGUILayout.EndHorizontal();
    }

    private void DrawDropZone()
    {
        Rect dropRect = GUILayoutUtility.GetRect(0, 44, GUILayout.ExpandWidth(true));
        GUI.Box(dropRect, "Перетащите сюда материалы или папки с материалами");

        Event evt = Event.current;
        if (!dropRect.Contains(evt.mousePosition)) return;

        if (evt.type == EventType.DragUpdated || evt.type == EventType.DragPerform)
        {
            DragAndDrop.visualMode = DragAndDropVisualMode.Copy;

            if (evt.type == EventType.DragPerform)
            {
                DragAndDrop.AcceptDrag();
                AddMaterialsFromObjects(DragAndDrop.objectReferences);
            }

            evt.Use();
        }
    }

    private void DrawFilterBar()
    {
        EditorGUILayout.BeginHorizontal();

        GUILayout.Label("Поиск:", GUILayout.Width(50));
        _search = EditorGUILayout.TextField(_search, GUILayout.Width(220));

        GUILayout.Space(12);
        GUILayout.Label("Фильтр:", GUILayout.Width(50));
        _filter = (FilterMode)EditorGUILayout.EnumPopup(_filter, GUILayout.Width(180));

        GUILayout.FlexibleSpace();
        EditorGUILayout.EndHorizontal();
    }

    private void DrawStats()
    {
        int total = _database.rules.Count;
        int withOverride = _database.rules.Count(r => r != null && r.androidOverride != null);
        int onlyProfile = _database.rules.Count(r =>
            r != null && r.source != null && r.androidOverride == null && r.useProfile);
        int broken = _database.rules.Count(r => r == null || r.source == null);

        EditorGUILayout.HelpBox(
            $"Всего правил: {total} | Android override: {withOverride} | " +
            $"Только авто-профиль: {onlyProfile} | Битых: {broken}",
            MessageType.None);
    }

    private void DrawRulesList()
    {
        _scroll = EditorGUILayout.BeginScrollView(_scroll);

        bool any = false;

        for (int i = 0; i < _database.rules.Count; i++)
        {
            var rule = _database.rules[i];
            if (!MatchesFilter(rule)) continue;

            any = true;
            DrawRuleCard(rule, i);
        }

        if (!any)
        {
            EditorGUILayout.HelpBox(
                "Нет правил, подходящих под фильтр. Добавьте материалы через кнопку выше или drag-and-drop.",
                MessageType.Info);
        }

        EditorGUILayout.EndScrollView();
    }

    private void DrawRuleCard(MaterialOverrideRule rule, int index)
    {
        EditorGUILayout.BeginVertical("box");

        if (rule == null)
        {
            EditorGUILayout.HelpBox("Пустое правило", MessageType.Warning);
            EditorGUILayout.EndVertical();
            return;
        }

        if (rule.source == null)
            EditorGUILayout.HelpBox("Исходный материал не назначен", MessageType.Warning);

        EditorGUILayout.BeginHorizontal();

        // Исходный материал
        DrawMaterialPreview(rule.source, 56);

        EditorGUILayout.BeginVertical(GUILayout.MinWidth(200));
        EditorGUILayout.LabelField("Исходный (Desktop)", EditorStyles.miniLabel);

        EditorGUILayout.BeginHorizontal();
        var newSource = (Material)EditorGUILayout.ObjectField(
            rule.source, typeof(Material), false);

        if (newSource != rule.source)
        {
            Undo.RecordObject(_database, "Change Source Material");
            rule.source = newSource;
            EditorUtility.SetDirty(_database);
        }

        if (GUILayout.Button("Ping", GUILayout.Width(44)) && rule.source != null)
            EditorGUIUtility.PingObject(rule.source);

        EditorGUILayout.EndHorizontal();
        EditorGUILayout.EndVertical();

        GUILayout.Label("→", GUILayout.Width(20), GUILayout.Height(56));

        // Android Override
        DrawMaterialPreview(rule.androidOverride, 56);

        EditorGUILayout.BeginVertical(GUILayout.MinWidth(200));
        EditorGUILayout.LabelField("Android Override", EditorStyles.miniLabel);

        EditorGUILayout.BeginHorizontal();
        var newAndroid = (Material)EditorGUILayout.ObjectField(
            rule.androidOverride, typeof(Material), false);

        if (newAndroid != rule.androidOverride)
        {
            Undo.RecordObject(_database, "Change Android Material");
            rule.androidOverride = newAndroid;
            EditorUtility.SetDirty(_database);
        }

        if (GUILayout.Button("Ping", GUILayout.Width(44)) && rule.androidOverride != null)
            EditorGUIUtility.PingObject(rule.androidOverride);

        EditorGUILayout.EndHorizontal();
        EditorGUILayout.EndVertical();

        EditorGUILayout.EndHorizontal();

        // Статус + кнопки
        EditorGUILayout.BeginHorizontal();

        string status = rule.androidOverride != null
            ? "✔ Используется Android override"
            : rule.useProfile
                ? "⚙ Будет применён авто-профиль (без нового .mat)"
                : "⚠ Override не задан и профиль выключен — подмена не произойдёт";

        EditorGUILayout.LabelField(status, GUILayout.ExpandWidth(true));

        if (GUILayout.Button("Сгенерировать .mat", GUILayout.Width(150)))
        {
            Undo.RecordObject(_database, "Create Android Override");
            rule.CreateAndroidOverride();
            EditorUtility.SetDirty(_database);
        }

        if (rule.androidOverride != null &&
            GUILayout.Button("Сбросить override", GUILayout.Width(130)))
        {
            Undo.RecordObject(_database, "Reset Android Override");
            rule.androidOverride = null;
            EditorUtility.SetDirty(_database);
        }

        if (GUILayout.Button("Удалить", GUILayout.Width(80)))
        {
            Undo.RecordObject(_database, "Remove Rule");
            _database.rules.RemoveAt(index);
            EditorUtility.SetDirty(_database);
            EditorGUILayout.EndHorizontal();
            EditorGUILayout.EndVertical();
            GUIUtility.ExitGUI();
        }

        EditorGUILayout.EndHorizontal();

        // Быстрые переключатели профиля
        if (rule.androidOverride == null && rule.useProfile)
        {
            EditorGUILayout.BeginHorizontal();
            GUILayout.Label("Профиль:", GUILayout.Width(60));

            rule.disableNormalMap = GUILayout.Toggle(rule.disableNormalMap, "Normal", GUILayout.Width(75));
            rule.disableMetallicMap = GUILayout.Toggle(rule.disableMetallicMap, "Metallic", GUILayout.Width(80));
            rule.disableOcclusionMap = GUILayout.Toggle(rule.disableOcclusionMap, "Occlusion", GUILayout.Width(85));
            rule.disableDetailMap = GUILayout.Toggle(rule.disableDetailMap, "Detail", GUILayout.Width(70));

            EditorGUILayout.EndHorizontal();

            EditorGUILayout.BeginHorizontal();
            GUILayout.Label("", GUILayout.Width(60));

            rule.disableParallaxMap = GUILayout.Toggle(rule.disableParallaxMap, "Parallax", GUILayout.Width(80));
            rule.disableSpecularHighlights = GUILayout.Toggle(rule.disableSpecularHighlights, "Specular", GUILayout.Width(80));
            rule.disableEnvironmentReflections = GUILayout.Toggle(rule.disableEnvironmentReflections, "EnvRefl", GUILayout.Width(80));

            EditorGUILayout.EndHorizontal();
        }
        else if (rule.androidOverride == null && !rule.useProfile)
        {
            rule.useProfile = EditorGUILayout.ToggleLeft(
                "Включить авто-профиль (иначе подмена не сработает)",
                rule.useProfile);
        }

        EditorGUILayout.EndVertical();
    }

    private void DrawMaterialPreview(Material mat, float size)
    {
        Texture2D preview = null;

        if (mat != null)
        {
            preview = AssetPreview.GetAssetPreview(mat);
            if (preview == null)
                preview = AssetPreview.GetMiniThumbnail(mat);

            if (AssetPreview.IsLoadingAssetPreview(mat.GetEntityId()))
                Repaint();
        }

        if (preview == null)
        {
            GUIContent empty = EditorGUIUtility.IconContent("Material Icon");
            GUILayout.Label(empty, GUILayout.Width(size), GUILayout.Height(size));
        }
        else
        {
            GUILayout.Label(preview, GUILayout.Width(size), GUILayout.Height(size));
        }
    }

    private void DrawTriInspectorSection()
    {
        GUILayout.Space(8);
        _showTriInspector = EditorGUILayout.BeginFoldoutHeaderGroup(
            _showTriInspector, "Инспектор базы (TriInspector)");

        if (_showTriInspector && _dbEditor != null)
        {
            EditorGUILayout.BeginVertical("box");
            _dbEditor.OnInspectorGUI();
            EditorGUILayout.EndVertical();
        }

        EditorGUILayout.EndFoldoutHeaderGroup();
    }

    private bool MatchesFilter(MaterialOverrideRule rule)
    {
        if (rule == null) return _filter == FilterMode.All;

        if (!string.IsNullOrEmpty(_search))
        {
            string srcName = rule.source != null ? rule.source.name : "";
            string andName = rule.androidOverride != null ? rule.androidOverride.name : "";
            if (!srcName.Contains(_search, System.StringComparison.OrdinalIgnoreCase) &&
                !andName.Contains(_search, System.StringComparison.OrdinalIgnoreCase))
                return false;
        }

        switch (_filter)
        {
            case FilterMode.UrpLitOnly:
                return rule.source != null &&
                       rule.source.shader.name.Contains("Universal Render Pipeline/Lit");

            case FilterMode.HasAndroidOverride:
                return rule.androidOverride != null;

            case FilterMode.AutoProfileOnly:
                return rule.source != null &&
                       rule.androidOverride == null &&
                       rule.useProfile;

            case FilterMode.MissingSource:
                return rule.source == null;

            default:
                return true;
        }
    }

    private void AddMaterialsFromObjects(IEnumerable<Object> objects)
    {
        int added = 0;

        foreach (var obj in objects)
        {
            if (obj is Material mat)
            {
                if (_database.AddRule(mat)) added++;
            }
            else if (obj is DefaultAsset)
            {
                string path = AssetDatabase.GetAssetPath(obj);
                if (!AssetDatabase.IsValidFolder(path)) continue;

                var guids = AssetDatabase.FindAssets("t:Material", new[] { path });
                foreach (var guid in guids)
                {
                    var matPath = AssetDatabase.GUIDToAssetPath(guid);
                    var folderMat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
                    if (folderMat != null && _database.AddRule(folderMat))
                        added++;
                }
            }
        }

        if (added > 0)
        {
            EditorUtility.SetDirty(_database);
            AssetDatabase.SaveAssets();
        }

        Debug.Log($"[MaterialOverride] Добавлено правил: {added}");
    }

    private void CreateDatabase()
    {
        if (!AssetDatabase.IsValidFolder("Assets/PlatformTools"))
            AssetDatabase.CreateFolder("Assets", "PlatformTools");

        var db = CreateInstance<MaterialOverrideDatabase>();
        AssetDatabase.CreateAsset(db, DefaultDbPath);
        AssetDatabase.SaveAssets();

        _database = db;
        RecreateEditor();
        Selection.activeObject = db;
    }
}
#endif