using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;

public static class SpriteDisplayGenerator
{
    private const string SpritePath =
        "Assets/Sprites/Environment/Architecture/Variants/";

    private const string PrefabPath =
        "Assets/Prefabs/Architecture/";

    private const string GroupName = "Variants";

    private struct DisplayItem
    {
        public string sprite;
        public string prefab;
        public Vector2 pivot;
        public Vector2 position;

        public DisplayItem(string sprite, string prefab,
            float px, float py, float x, float y)
        {
            this.sprite = sprite;
            this.prefab = prefab;
            pivot = new Vector2(px, py);
            position = new Vector2(x, y);
        }
    }

    private const string Pillar = "Pillars/MarblePillar_01";
    private const string Wall = "Walls/MarbleWall_Thick_01";
    private const string WallEnd = "Walls/MarbleWall_Thick_End_01";

    private static readonly DisplayItem[] Items =
    {
        // Intact pillars
        new("Pillars/Pillar_Stone_Small_01",
            Pillar, 0.5f, 0.111111f, 12.5f, 7.75f),

        new("Pillars/Pillar_Stone_01",
            Pillar, 0.5f, 0.096154f, 14f, 7.75f),

        new("Pillars/Pillar_Stone_Large_01",
            Pillar, 0.5f, 0.104167f, 15.5f, 7.75f),

        // Broken pillars
        new("Pillars/Pillar_Stone_Small_Broken_01",
            Pillar, 0.5f, 0.166667f, 14.5f, 10f),

        new("Pillars/Pillar_Stone_Broken_02",
            Pillar, 0.5f, 0.25f, 16f, 10f),

        new("Pillars/Pillar_Stone_Broken_01",
            Pillar, 0.5f, 0.178571f, 17.5f, 10f),

        new("Pillars/Pillar_Stone_Large_Broken_01",
            Pillar, 0.5f, 0.163043f, 19f, 10f),

        // Connected wall demonstration
        new("Walls/Wall_Marble_Thick_01",
            Wall, 0.4f, 0.117647f, 16.5f, 8.5f),

        new("Walls/Wall_Marble_Thick_01",
            Wall, 0.4f, 0.117647f, 17f, 8.25f),

        new("Walls/Wall_Marble_Thick_01",
            Wall, 0.4f, 0.117647f, 17.5f, 8f),

        new("Walls/Wall_Marble_Thick_End_01",
            WallEnd, 0.4f, 0.117647f, 18f, 7.75f)
    };

    [MenuItem("Tools/Environment/Generate Sprite Display")]
    private static void Generate()
    {
        var stage = PrefabStageUtility.GetCurrentPrefabStage();

        if (stage == null ||
            stage.prefabContentsRoot.name != "01_UnderworldEntrance")
        {
            EditorUtility.DisplayDialog(
                "Sprite Display",
                "Open 01_UnderworldEntrance in Prefab Mode first.",
                "OK");
            return;
        }

        Transform collection = stage.prefabContentsRoot.transform
            .Find("Architecture/SpriteCollection");

        if (!collection)
        {
            Debug.LogError("SpriteCollection was not found.");
            return;
        }

        // Validate assets before modifying anything.
        foreach (var item in Items)
        {
            string path = SpritePath + item.sprite + ".png";

            var importer =
                AssetImporter.GetAtPath(path) as TextureImporter;

            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(
                PrefabPath + item.prefab + ".prefab");

            if (!importer || !prefab ||
                !prefab.GetComponentInChildren<SpriteRenderer>(true))
            {
                Debug.LogError(
                    $"Missing asset or renderer: {path} / {item.prefab}");
                return;
            }
        }

        Transform existing = collection.Find(GroupName);

        if (existing && !EditorUtility.DisplayDialog(
            "Regenerate Sprite Display",
            "Replace the existing Variants group and its contents?",
            "Replace", "Cancel"))
            return;

        // Configure each unique texture once.
        var processed = new System.Collections.Generic.HashSet<string>();

        foreach (var item in Items)
        {
            string path = SpritePath + item.sprite + ".png";

            if (processed.Add(path))
                ConfigureSprite(path, item.pivot);
        }

        foreach (var item in Items)
        {
            string path = SpritePath + item.sprite + ".png";

            if (!AssetDatabase.LoadAssetAtPath<Sprite>(path))
            {
                Debug.LogError($"Unable to load sprite: {path}");
                return;
            }
        }

        Undo.IncrementCurrentGroup();
        int group = Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName("Generate Sprite Display");

        if (existing)
            Undo.DestroyObjectImmediate(existing.gameObject);

        GameObject root = new GameObject(GroupName);

        UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(
            root, stage.scene);

        root.transform.SetParent(collection, false);

        Undo.RegisterCreatedObjectUndo(root, "Create Variants");

        foreach (var item in Items)
            CreateDisplayItem(item, root.transform);

        EditorSceneManager.MarkSceneDirty(stage.scene);
        Undo.CollapseUndoOperations(group);

        Selection.activeGameObject = root;

        Debug.Log(
            $"Sprite display generated successfully. " +
            $"{processed.Count} sprites, {Items.Length} objects.");
    }

    private static void ConfigureSprite(string path, Vector2 pivot)
    {
        var importer =
            AssetImporter.GetAtPath(path) as TextureImporter;

        var settings = new TextureImporterSettings();
        importer.ReadTextureSettings(settings);

        settings.textureType = TextureImporterType.Sprite;
        settings.spriteMode = (int)SpriteImportMode.Single;
        settings.spriteMeshType = SpriteMeshType.FullRect;
        settings.spritePixelsPerUnit = 64;
        settings.spriteAlignment = (int)SpriteAlignment.Custom;
        settings.spritePivot = pivot;
        settings.filterMode = FilterMode.Point;
        settings.mipmapEnabled = false;

        importer.SetTextureSettings(settings);
        importer.textureCompression =
            TextureImporterCompression.Uncompressed;

        importer.SaveAndReimport();
    }

    private static void CreateDisplayItem(
        DisplayItem item, Transform parent)
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(
            PrefabPath + item.prefab + ".prefab");

        var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(
            SpritePath + item.sprite + ".png");

        GameObject instance = (GameObject)
            PrefabUtility.InstantiatePrefab(prefab, parent);

        instance.name = sprite.name;
        instance.transform.localPosition =
            new Vector3(item.position.x, item.position.y, 0f);

        instance.transform.localRotation = Quaternion.identity;
        instance.transform.localScale = Vector3.one;

        var renderer =
            instance.GetComponentInChildren<SpriteRenderer>(true);

        renderer.sprite = sprite;
        renderer.color = new Color32(240, 238, 255, 255);
        renderer.spriteSortPoint = SpriteSortPoint.Pivot;

        PrefabUtility.RecordPrefabInstancePropertyModifications(renderer);
        PrefabUtility.RecordPrefabInstancePropertyModifications(
            instance.transform);
        PrefabUtility.RecordPrefabInstancePropertyModifications(instance);

        Undo.RegisterCreatedObjectUndo(instance, "Create Display Item");
    }
}