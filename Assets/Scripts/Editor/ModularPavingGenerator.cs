using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Tilemaps;

public class ModularPavingGenerator : EditorWindow
{
    private const string SpriteFolder =
        "Assets/Sprites/Environment/Terrain/ModularPaving";

    private const string TileFolder =
        "Assets/Tiles/Terrain/ModularPaving";

    private const string ManifestPath =
        "Assets/Tiles/Terrain/Editor/Manifests/Paving_Manifest.json";

    private Tilemap target;
    private TerrainPreset sourcePreset;

    private int seed = 42;

    private int smallWeight = 10;
    private int longWeight = 25;
    private int wideWeight = 25;
    private int largeWeight = 40;

    [Serializable]
    private class Manifest
    {
        public Module[] modules;
    }

    [Serializable]
    private class Module
    {
        public string name;
        public int width;
        public int height;
        public Piece[] tiles;
    }

    [Serializable]
    private class Piece
    {
        public string file;
        public int x;
        public int y;

        [NonSerialized]
        public Tile tile;

        public Vector3Int Offset =>
            new Vector3Int(-y, -x, 0);
    }

    [MenuItem("Tools/Environment/Modular Paving Generator")]
    private static void Open()
    {
        GetWindow<ModularPavingGenerator>("Modular Paving");
    }

    private void OnGUI()
    {
        GUILayout.Label(
            "Asset Preparation",
            EditorStyles.boldLabel);

        using (new EditorGUI.DisabledScope(
            EditorApplication.isPlayingOrWillChangePlaymode))
        {
            if (GUILayout.Button("Create Missing Tile Assets"))
                CreateTileAssets();
        }

        EditorGUILayout.Space(15);

        GUILayout.Label(
            "Terrain Generation",
            EditorStyles.boldLabel);

        target = (Tilemap)EditorGUILayout.ObjectField(
            "Target Tilemap", target, typeof(Tilemap), true);

        sourcePreset = (TerrainPreset)EditorGUILayout.ObjectField(
            "Source Preset", sourcePreset,
            typeof(TerrainPreset), false);

        seed = EditorGUILayout.IntField("Seed", seed);

        EditorGUILayout.Space(10);

        GUILayout.Label(
            "Module Weights",
            EditorStyles.boldLabel);

        smallWeight = EditorGUILayout.IntSlider(
            "Small", smallWeight, 1, 100);

        longWeight = EditorGUILayout.IntSlider(
            "Long", longWeight, 0, 100);

        wideWeight = EditorGUILayout.IntSlider(
            "Wide", wideWeight, 0, 100);

        largeWeight = EditorGUILayout.IntSlider(
            "Large", largeWeight, 0, 100);

        EditorGUILayout.Space(10);

        EditorGUILayout.HelpBox(
            "Replaces source preset tiles and previously " +
            "generated modular paving. Empty cells and " +
            "unrelated tiles are preserved.",
            MessageType.Info);

        bool valid = target
            && sourcePreset
            && !EditorUtility.IsPersistent(target)
            && !EditorApplication.isPlayingOrWillChangePlaymode;

        using (new EditorGUI.DisabledScope(!valid))
        {
            if (GUILayout.Button("Generate Modular Paving"))
                Generate();
        }
    }

    private Manifest LoadManifest()
    {
        TextAsset json =
            AssetDatabase.LoadAssetAtPath<TextAsset>(ManifestPath);

        if (!json)
        {
            Debug.LogError("Paving manifest not found.");
            return null;
        }

        Manifest manifest;

        try
        {
            manifest = JsonUtility.FromJson<Manifest>(json.text);
        }
        catch (Exception exception)
        {
            Debug.LogError(exception.Message);
            return null;
        }

        if (manifest == null || manifest.modules == null ||
            manifest.modules.Length == 0)
        {
            Debug.LogError("Invalid paving manifest.");
            return null;
        }

        bool hasSmallModule = false;

        foreach (Module module in manifest.modules)
        {
            if (module == null || module.tiles == null ||
                module.width < 1 || module.width > 2 ||
                module.height < 1 || module.height > 2 ||
                module.tiles.Length != module.width * module.height)
            {
                Debug.LogError("Invalid module dimensions.");
                return null;
            }

            HashSet<Vector3Int> offsets = new HashSet<Vector3Int>();

            foreach (Piece piece in module.tiles)
            {
                if (piece == null ||
                    string.IsNullOrEmpty(piece.file) ||
                    piece.x < 0 || piece.x >= module.width ||
                    piece.y < 0 || piece.y >= module.height ||
                    !offsets.Add(piece.Offset))
                {
                    Debug.LogError(
                        $"Invalid piece in {module.name}.");
                    return null;
                }
            }

            if (module.tiles.Length == 1)
                hasSmallModule = true;
        }

        if (!hasSmallModule)
        {
            Debug.LogError("A single-cell module is required.");
            return null;
        }

        return manifest;
    }

    private string GetTilePath(Piece piece)
    {
        string name = Path.GetFileNameWithoutExtension(piece.file);
        return $"{TileFolder}/{name}.asset";
    }

    private void CreateTileAssets()
    {
        Manifest manifest = LoadManifest();

        if (manifest == null)
            return;

        if (!AssetDatabase.IsValidFolder(TileFolder))
        {
            Debug.LogError($"Missing folder: {TileFolder}");
            return;
        }

        int created = 0;
        int existing = 0;

        foreach (Module module in manifest.modules)
        {
            foreach (Piece piece in module.tiles)
            {
                string tilePath = GetTilePath(piece);

                if (AssetDatabase.LoadMainAssetAtPath(tilePath))
                {
                    existing++;
                    continue;
                }

                Sprite sprite =
                    AssetDatabase.LoadAssetAtPath<Sprite>(
                        $"{SpriteFolder}/{piece.file}");

                if (!sprite)
                {
                    Debug.LogError($"Missing sprite: {piece.file}");
                    return;
                }

                Tile tile = CreateInstance<Tile>();

                tile.sprite = sprite;
                tile.color = Color.white;
                tile.colliderType = Tile.ColliderType.Grid;
                tile.flags = TileFlags.LockColor;

                AssetDatabase.CreateAsset(tile, tilePath);
                created++;
            }
        }

        Debug.Log(
            $"Paving tiles created: {created}. " +
            $"Already existing: {existing}.");
    }

    private int GetWeight(Module module)
    {
        if (module.width == 2 && module.height == 2)
            return largeWeight;

        if (module.width == 2)
            return longWeight;

        if (module.height == 2)
            return wideWeight;

        return smallWeight;
    }

    private bool Fits(
        Module module,
        Vector3Int origin,
        HashSet<Vector3Int> available)
    {
        foreach (Piece piece in module.tiles)
        {
            if (!available.Contains(origin + piece.Offset))
                return false;
        }

        return true;
    }

    private Module ChooseModule(
        Module[] modules,
        Vector3Int origin,
        HashSet<Vector3Int> available,
        System.Random random)
    {
        int totalWeight = 0;

        foreach (Module module in modules)
        {
            if (Fits(module, origin, available))
                totalWeight += GetWeight(module);
        }

        if (totalWeight == 0)
            return null;

        int roll = random.Next(totalWeight);

        foreach (Module module in modules)
        {
            if (!Fits(module, origin, available))
                continue;

            roll -= GetWeight(module);

            if (roll < 0)
                return module;
        }

        return null;
    }

    private void Generate()
    {
        Manifest manifest = LoadManifest();

        if (manifest == null)
            return;

        if (sourcePreset.variants == null ||
            sourcePreset.variants.Length == 0)
        {
            Debug.LogError("Source preset is empty.");
            return;
        }

        HashSet<TileBase> eligibleTiles = new HashSet<TileBase>();

        foreach (var variant in sourcePreset.variants)
        {
            if (!variant.tile ||
                variant.tile.colliderType != Tile.ColliderType.Grid)
            {
                Debug.LogError("Invalid source tile.");
                return;
            }

            eligibleTiles.Add(variant.tile);
        }

        foreach (Module module in manifest.modules)
        {
            foreach (Piece piece in module.tiles)
            {
                piece.tile = AssetDatabase.LoadAssetAtPath<Tile>(
                    GetTilePath(piece));

                Sprite expected =
                    AssetDatabase.LoadAssetAtPath<Sprite>(
                        $"{SpriteFolder}/{piece.file}");

                if (!piece.tile || !expected ||
                    piece.tile.sprite != expected ||
                    piece.tile.colliderType != Tile.ColliderType.Grid)
                {
                    Debug.LogError(
                        $"Missing or invalid tile: {piece.file}");
                    return;
                }

                eligibleTiles.Add(piece.tile);
            }
        }

        HashSet<Vector3Int> available =
            new HashSet<Vector3Int>();

        List<Vector3Int> cells = new List<Vector3Int>();

        foreach (Vector3Int cell in
                 target.cellBounds.allPositionsWithin)
        {
            if (eligibleTiles.Contains(target.GetTile(cell)))
            {
                available.Add(cell);
                cells.Add(cell);
            }
        }

        if (cells.Count == 0)
        {
            Debug.LogWarning("No eligible ground cells found.");
            return;
        }

        System.Random random = new System.Random(seed);

        // Fisher-Yates shuffle.
        for (int i = cells.Count - 1; i > 0; i--)
        {
            int j = random.Next(i + 1);

            Vector3Int temp = cells[i];
            cells[i] = cells[j];
            cells[j] = temp;
        }

        List<Vector3Int> positions = new List<Vector3Int>();
        List<TileBase> tiles = new List<TileBase>();

        int small = 0;
        int longSlabs = 0;
        int wide = 0;
        int large = 0;

        foreach (Vector3Int origin in cells)
        {
            if (!available.Contains(origin))
                continue;

            Module module = ChooseModule(
                manifest.modules, origin, available, random);

            if (module == null)
            {
                Debug.LogError("Unable to complete paving.");
                return;
            }

            foreach (Piece piece in module.tiles)
            {
                Vector3Int position = origin + piece.Offset;

                available.Remove(position);

                positions.Add(position);
                tiles.Add(piece.tile);
            }

            if (module.width == 2 && module.height == 2)
                large++;
            else if (module.width == 2)
                longSlabs++;
            else if (module.height == 2)
                wide++;
            else
                small++;
        }

        if (available.Count != 0 || positions.Count != cells.Count)
        {
            Debug.LogError("Incomplete paving. Generation cancelled.");
            return;
        }

        string report =
            $"Target: {target.name}\n" +
            $"Seed: {seed}\n" +
            $"Ground cells: {cells.Count}\n\n" +
            $"Small slabs: {small}\n" +
            $"Long slabs: {longSlabs}\n" +
            $"Wide slabs: {wide}\n" +
            $"Large slabs: {large}\n\n" +
            $"Total slabs: {small + longSlabs + wide + large}";

        if (!EditorUtility.DisplayDialog(
            "Generate Modular Paving",
            report,
            "Apply", "Cancel"))
            return;

        Undo.RegisterCompleteObjectUndo(
            target, "Generate Modular Paving");

        target.SetTiles(positions.ToArray(), tiles.ToArray());
        target.RefreshAllTiles();

        if (PrefabUtility.IsPartOfPrefabInstance(target))
            PrefabUtility.RecordPrefabInstancePropertyModifications(
                target);

        EditorSceneManager.MarkSceneDirty(target.gameObject.scene);

        Debug.Log(report);
    }
}