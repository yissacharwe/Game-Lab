using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Tilemaps;

public class TerrainTileReplacer : EditorWindow
{
    private Tilemap target;

    private TileBase original;
    private TileBase replacement;

    private TerrainPreset sourcePreset;
    private TerrainPreset destinationPreset;

    private int seed = 42;

    [MenuItem("Tools/Environment/Replace Terrain Tiles")]
    private static void Open()
    {
        GetWindow<TerrainTileReplacer>("Terrain Tools");
    }

    private void OnGUI()
    {
        GUILayout.Label("Target", EditorStyles.boldLabel);

        target = (Tilemap)EditorGUILayout.ObjectField(
            "Target Tilemap", target, typeof(Tilemap), true);

        bool validTarget = target
            && !EditorUtility.IsPersistent(target)
            && !EditorApplication.isPlayingOrWillChangePlaymode;

        EditorGUILayout.Space(12);

        GUILayout.Label(
            "Single Tile Replacement",
            EditorStyles.boldLabel);

        original = (TileBase)EditorGUILayout.ObjectField(
            "Original Tile", original, typeof(TileBase), false);

        replacement = (TileBase)EditorGUILayout.ObjectField(
            "Replacement Tile", replacement,
            typeof(TileBase), false);

        bool canReplace = validTarget
            && original
            && replacement
            && original != replacement;

        using (new EditorGUI.DisabledScope(!canReplace))
        {
            if (GUILayout.Button("Replace All Matching Tiles"))
                ReplaceTiles();
        }

        EditorGUILayout.Space(18);

        GUILayout.Label(
            "Procedural Terrain Generation",
            EditorStyles.boldLabel);

        sourcePreset = (TerrainPreset)EditorGUILayout.ObjectField(
            "Source Preset", sourcePreset,
            typeof(TerrainPreset), false);

        EditorGUI.BeginChangeCheck();

        destinationPreset =
            (TerrainPreset)EditorGUILayout.ObjectField(
                "Destination Preset", destinationPreset,
                typeof(TerrainPreset), false);

        if (EditorGUI.EndChangeCheck() && destinationPreset)
            seed = destinationPreset.defaultSeed;

        seed = EditorGUILayout.IntField("Seed", seed);

        EditorGUILayout.HelpBox(
            "Only tiles belonging to the source preset " +
            "will be replaced. Empty cells and unrelated " +
            "tiles are preserved.",
            MessageType.Info);

        bool canGenerate = validTarget
            && sourcePreset
            && destinationPreset;

        using (new EditorGUI.DisabledScope(!canGenerate))
        {
            if (GUILayout.Button("Generate Terrain"))
                GenerateTerrain();
        }
    }

    private void ReplaceTiles()
    {
        int count = 0;

        foreach (Vector3Int cell in
                 target.cellBounds.allPositionsWithin)
        {
            if (target.GetTile(cell) == original)
                count++;
        }

        if (count == 0)
        {
            Debug.LogWarning("No matching tiles found.");
            return;
        }

        if (!EditorUtility.DisplayDialog(
            "Replace Terrain Tiles",
            $"Replace {count} tiles in {target.name}?",
            "Replace", "Cancel"))
            return;

        Undo.RegisterCompleteObjectUndo(
            target, "Replace Terrain Tiles");

        target.SwapTile(original, replacement);

        RecordTerrainChanges();

        Debug.Log($"Replaced {count} tiles in {target.name}.");
    }

    private void GenerateTerrain()
    {
        if (!ValidatePreset(sourcePreset) ||
            !ValidatePreset(destinationPreset))
            return;

        HashSet<TileBase> sourceTiles = new HashSet<TileBase>();

        foreach (var variant in sourcePreset.variants)
            sourceTiles.Add(variant.tile);

        int totalWeight = 0;

        foreach (var variant in destinationPreset.variants)
            totalWeight += variant.weight;

        int[] counts = new int[destinationPreset.variants.Length];

        List<Vector3Int> positions = new List<Vector3Int>();
        List<TileBase> tiles = new List<TileBase>();

        int matched = 0;

        foreach (Vector3Int cell in
                 target.cellBounds.allPositionsWithin)
        {
            TileBase current = target.GetTile(cell);

            if (!current || !sourceTiles.Contains(current))
                continue;

            matched++;

            int roll = GetCellRoll(cell, seed, totalWeight);
            int index = SelectVariant(roll);

            Tile selected = destinationPreset.variants[index].tile;

            counts[index]++;

            if (current == selected)
                continue;

            positions.Add(cell);
            tiles.Add(selected);
        }

        if (matched == 0)
        {
            Debug.LogWarning(
                $"No tiles from {sourcePreset.name} found " +
                $"in {target.name}.");
            return;
        }

        if (positions.Count == 0)
        {
            Debug.Log("Terrain already matches this generation.");
            return;
        }

        if (!EditorUtility.DisplayDialog(
            "Generate Terrain",
            $"Tilemap: {target.name}\n" +
            $"Source: {sourcePreset.name}\n" +
            $"Destination: {destinationPreset.name}\n" +
            $"Seed: {seed}\n\n" +
            $"Matching cells: {matched}\n" +
            $"Tiles to change: {positions.Count}",
            "Generate", "Cancel"))
            return;

        Undo.RegisterCompleteObjectUndo(
            target, "Generate Terrain");

        target.SetTiles(positions.ToArray(), tiles.ToArray());

        RecordTerrainChanges();

        string report =
            $"Generated {destinationPreset.name} " +
            $"on {target.name}\nSeed: {seed}\n";

        for (int i = 0; i < counts.Length; i++)
        {
            float percentage = 100f * counts[i] / matched;

            report +=
                $"{destinationPreset.variants[i].tile.name}: " +
                $"{counts[i]} ({percentage:F1}%)\n";
        }

        Debug.Log(report);
    }

    private bool ValidatePreset(TerrainPreset preset)
    {
        if (preset.variants == null ||
            preset.variants.Length == 0)
        {
            Debug.LogError($"{preset.name} has no variants.");
            return false;
        }

        HashSet<Sprite> sprites = new HashSet<Sprite>();
        long totalWeight = 0;

        foreach (var variant in preset.variants)
        {
            if (!variant.tile || !variant.tile.sprite)
            {
                Debug.LogError(
                    $"Missing tile or sprite in {preset.name}.");
                return false;
            }

            if (variant.weight <= 0)
            {
                Debug.LogError(
                    $"Invalid weight in {preset.name}.");
                return false;
            }

            totalWeight += variant.weight;

            if (totalWeight > int.MaxValue)
            {
                Debug.LogError("Total weight is too large.");
                return false;
            }

            if (variant.tile.colliderType != Tile.ColliderType.Grid)
            {
                Debug.LogError(
                    $"{variant.tile.name} requires Grid collision.");
                return false;
            }

            if (!sprites.Add(variant.tile.sprite))
            {
                Debug.LogError(
                    $"Duplicate sprite in {preset.name}.");
                return false;
            }
        }

        return true;
    }

    private int SelectVariant(int roll)
    {
        for (int i = 0; i < destinationPreset.variants.Length; i++)
        {
            roll -= destinationPreset.variants[i].weight;

            if (roll < 0)
                return i;
        }

        return destinationPreset.variants.Length - 1;
    }

    private void RecordTerrainChanges()
    {
        target.RefreshAllTiles();

        if (PrefabUtility.IsPartOfPrefabInstance(target))
            PrefabUtility.RecordPrefabInstancePropertyModifications(
                target);

        EditorSceneManager.MarkSceneDirty(target.gameObject.scene);
    }

    private static int GetCellRoll(
        Vector3Int cell, int seed, int totalWeight)
    {
        unchecked
        {
            uint value = (uint)seed;

            value ^= (uint)cell.x * 73856093u;
            value ^= (uint)cell.y * 19349663u;
            value ^= (uint)cell.z * 83492791u;

            value ^= value >> 16;
            value *= 0x7feb352du;
            value ^= value >> 15;
            value *= 0x846ca68bu;
            value ^= value >> 16;

            return (int)(value % (uint)totalWeight);
        }
    }
}