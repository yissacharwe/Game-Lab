using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Tilemaps;

public class TerrainTileReplacer : EditorWindow
{
    private Tilemap target;
    private TileBase original;
    private TileBase replacement;
    private int seed = 42;

    [MenuItem("Tools/Environment/Replace Terrain Tiles")]
    private static void Open()
    {
        GetWindow<TerrainTileReplacer>("Replace Terrain Tiles");
    }

    private void OnGUI()
    {
        GUILayout.Label("Terrain Replacement", EditorStyles.boldLabel);

        target = (Tilemap)EditorGUILayout.ObjectField(
            "Target Tilemap", target, typeof(Tilemap), true);

        original = (TileBase)EditorGUILayout.ObjectField(
            "Original Tile", original, typeof(TileBase), false);

        replacement = (TileBase)EditorGUILayout.ObjectField(
            "Replacement Tile", replacement, typeof(TileBase), false);

        EditorGUILayout.Space();

        bool valid = target && original && replacement
            && original != replacement
            && !EditorUtility.IsPersistent(target)
            && !EditorApplication.isPlayingOrWillChangePlaymode;

        using (new EditorGUI.DisabledScope(!valid))
        {
            if (GUILayout.Button("Replace All Matching Tiles"))
                ReplaceTiles();
        }

        EditorGUILayout.Space(15);

        GUILayout.Label("Ground Variation", EditorStyles.boldLabel);

        seed = EditorGUILayout.IntField("Seed", seed);

        bool canGenerate = target
            && !EditorUtility.IsPersistent(target)
            && !EditorApplication.isPlayingOrWillChangePlaymode
            && (target.name == "Ground" || target.name == "StyxGround");

        using (new EditorGUI.DisabledScope(!canGenerate))
        {
            if (GUILayout.Button("Generate Ground Variations"))
                GenerateGroundVariations();
        }
    }

    private void ReplaceTiles()
    {
        int count = 0;

        foreach (Vector3Int cell in target.cellBounds.allPositionsWithin)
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

        Undo.RegisterCompleteObjectUndo(target, "Replace Terrain Tiles");

        target.SwapTile(original, replacement);
        target.RefreshAllTiles();

        if (PrefabUtility.IsPartOfPrefabInstance(target))
            PrefabUtility.RecordPrefabInstancePropertyModifications(target);

        EditorSceneManager.MarkSceneDirty(target.gameObject.scene);

        Debug.Log($"Replaced {count} tiles in {target.name}.");
    }

    private void GenerateGroundVariations()
    {
        Tile[] variants = new Tile[4];

        for (int i = 0; i < variants.Length; i++)
        {
            string path =
                $"Assets/Tiles/Terrain/Ground_Stone_{i + 1:00}.asset";

            variants[i] = AssetDatabase.LoadAssetAtPath<Tile>(path);

            if (!variants[i] || !variants[i].sprite ||
                variants[i].colliderType != Tile.ColliderType.Grid)
            {
                Debug.LogError($"Invalid ground tile: {path}");
                return;
            }

            for (int j = 0; j < i; j++)
            {
                if (variants[i].sprite == variants[j].sprite)
                {
                    Debug.LogError("Duplicate ground sprites detected.");
                    return;
                }
            }
        }

        if (!EditorUtility.DisplayDialog(
            "Generate Ground Variations",
            $"Generate variations on {target.name} using seed {seed}?",
            "Generate", "Cancel"))
            return;

        Undo.RegisterCompleteObjectUndo(
            target, "Generate Ground Variations");

        int[] counts = new int[4];

        foreach (Vector3Int cell in target.cellBounds.allPositionsWithin)
        {
            TileBase current = target.GetTile(cell);

            if (System.Array.IndexOf<TileBase>(variants, current) < 0)
                continue;

            int roll = GetCellRoll(cell, seed);

            int index = roll < 30 ? 0
                      : roll < 40 ? 1
                      : roll < 55 ? 2
                      : 3;

            if (current != variants[index])
                target.SetTile(cell, variants[index]);

            counts[index]++;
        }

        target.RefreshAllTiles();

        if (PrefabUtility.IsPartOfPrefabInstance(target))
            PrefabUtility.RecordPrefabInstancePropertyModifications(target);

        EditorSceneManager.MarkSceneDirty(target.gameObject.scene);

        Debug.Log(
            $"Ground variations generated. Seed: {seed}\n" +
            $"G01: {counts[0]}, G02: {counts[1]}, " +
            $"G03: {counts[2]}, G04: {counts[3]}");
    }

    private static int GetCellRoll(Vector3Int cell, int seed)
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

            return (int)(value % 100);
        }
    }
}