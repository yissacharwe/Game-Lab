using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Tilemaps;

public static class ArrivalRuinsGenerator
{
    private const string TilePath =
        "Assets/Tiles/Terrain/ModularPaving/";

    // X, minimum Y, maximum Y
    private static readonly (int x, int min, int max)[] Shape =
    {
    // Narrow arrival passage
    (-14,  0, 2),
    (-13,  0, 2),
    (-12,  0, 2),
    (-11,  0, 2),
    (-10,  0, 2),
    ( -9,  0, 2),
    ( -8,  0, 2),
    ( -7,  0, 2),
    ( -6,  0, 2),

    // Gradual opening
    ( -5, -1, 3),
    ( -4, -1, 3),

    // Fractured courtyard entrance
    ( -3, -2, 5),
    ( -2, -4, 5),
    ( -1, -4, 6),

    // Main courtyard
    (  0, -5, 7),
    (  1, -5, 6),
    (  2, -5, 7),
    (  3, -4, 7),

    // Staircase approach
    (  4, -4, 7),
    (  5, -3, 7),
    (  6, -3, 7)
};

    [MenuItem("Tools/Environment/Generate Arrival Ruins")]
    private static void Generate()
    {
        var stage = PrefabStageUtility.GetCurrentPrefabStage();

        if (stage == null ||
            stage.prefabContentsRoot.name != "01_UnderworldEntrance")
        {
            EditorUtility.DisplayDialog(
                "Arrival Ruins",
                "Open 01_UnderworldEntrance in Prefab Mode first.",
                "OK");
            return;
        }

        Transform grid = stage.prefabContentsRoot.transform
            .Find("Terrain/Grid");

        if (!grid)
        {
            Debug.LogError("Terrain/Grid was not found.");
            return;
        }

        Tilemap ground = grid.Find("Ground")?.GetComponent<Tilemap>();
        Tilemap cliffs = grid.Find("CliffFaces")?.GetComponent<Tilemap>();

        if (!ground || !cliffs)
        {
            Debug.LogError("Required tilemaps were not found.");
            return;
        }

        TileBase smallA = AssetDatabase.LoadAssetAtPath<TileBase>(
            TilePath + "Paving_Small_A_X0_Y0.asset");

        TileBase smallB = AssetDatabase.LoadAssetAtPath<TileBase>(
            TilePath + "Paving_Small_B_X0_Y0.asset");

        TileBase cliff = AssetDatabase.LoadAssetAtPath<TileBase>(
            "Assets/Tiles/Terrain/Cliff_Stone_Extruded_01.asset");

        if (!smallA || !smallB || !cliff)
        {
            Debug.LogError("Required terrain tiles are missing.");
            return;
        }

        var desired = new HashSet<Vector3Int>();
        var removed = new HashSet<Vector3Int>();

        foreach (var row in Shape)
        {
            for (int y = row.min; y <= row.max; y++)
                desired.Add(new Vector3Int(row.x, y, 0));
        }

        int additions = 0;

        for (int x = -14; x <= 6; x++)
        {
            for (int y = -7; y <= 7; y++)
            {
                Vector3Int cell = new(x, y, 0);

                if (ground.HasTile(cell) && !desired.Contains(cell))
                    removed.Add(cell);

                if (!ground.HasTile(cell) && desired.Contains(cell))
                    additions++;
            }
        }

        var repairs = FindCutStones(ground, removed, desired);

        if (!EditorUtility.DisplayDialog(
            "Generate Arrival Ruins",
            $"Target footprint: {desired.Count} cells\n" +
            $"Remove: {removed.Count} ground tiles\n" +
            $"Add: {additions} ground tiles\n" +
            $"Repair: {repairs.Count} paving pieces\n\n" +
            "Apply changes to Ground and CliffFaces?",
            "Generate", "Cancel"))
            return;

        Undo.IncrementCurrentGroup();
        int group = Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName("Reshape Arrival Ruins");

        Undo.RegisterCompleteObjectUndo(
            new Object[] { ground, cliffs },
            "Reshape Arrival Ruins");

        for (int x = -14; x <= 6; x++)
        {
            for (int y = -7; y <= 7; y++)
            {
                Vector3Int cell = new(x, y, 0);

                if (!desired.Contains(cell))
                {
                    ground.SetTile(cell, null);
                    cliffs.SetTile(cell, null);
                    continue;
                }

                if (!ground.HasTile(cell) || repairs.Contains(cell))
                {
                    int hash = Mathf.Abs(x * 31 + y * 17);

                    ground.SetTile(cell,
                        hash % 3 == 0 ? smallB : smallA);
                }

                if (!cliffs.HasTile(cell))
                    cliffs.SetTile(cell, cliff);
            }
        }

        ground.RefreshAllTiles();
        cliffs.RefreshAllTiles();

        EditorUtility.SetDirty(ground);
        EditorUtility.SetDirty(cliffs);

        EditorSceneManager.MarkSceneDirty(stage.scene);
        Undo.CollapseUndoOperations(group);

        Debug.Log(
            $"Arrival Ruins generated. " +
            $"{desired.Count} cells, {repairs.Count} paving repairs.");
    }

    private static HashSet<Vector3Int> FindCutStones(
        Tilemap ground,
        HashSet<Vector3Int> removed,
        HashSet<Vector3Int> desired)
    {
        var repairs = new HashSet<Vector3Int>();

        foreach (Vector3Int cell in removed)
        {
            TileBase tile = ground.GetTile(cell);

            if (!tile)
                continue;

            string name = tile.name;

            if (!name.StartsWith("Paving_"))
                continue;

            int index = name.LastIndexOf("_X",
                System.StringComparison.Ordinal);

            if (index < 0)
                continue;

            string module = name.Substring(0, index);
            string[] parts = name.Substring(index + 1).Split('_');

            if (parts.Length != 2 ||
                !int.TryParse(parts[0].Substring(1), out int dx) ||
                !int.TryParse(parts[1].Substring(1), out int dy))
                continue;

            Vector3Int origin = cell - new Vector3Int(dx, dy, 0);

            // Current paving modules occupy at most 2x2 cells.
            for (int x = 0; x < 2; x++)
            {
                for (int y = 0; y < 2; y++)
                {
                    Vector3Int position =
                        origin + new Vector3Int(x, y, 0);

                    if (!desired.Contains(position))
                        continue;

                    TileBase neighbour = ground.GetTile(position);

                    if (neighbour &&
                        neighbour.name == $"{module}_X{x}_Y{y}")
                    {
                        repairs.Add(position);
                    }
                }
            }
        }

        return repairs;
    }
}