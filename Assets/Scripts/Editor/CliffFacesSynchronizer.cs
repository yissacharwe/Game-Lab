using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.Tilemaps;

public static class CliffFacesSynchronizer
{
    [MenuItem("Tools/Environment/Synchronize Cliff Faces")]
    private static void Synchronize()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            Debug.LogWarning("Exit Play Mode before synchronizing.");
            return;
        }

        var prefabStage = PrefabStageUtility.GetCurrentPrefabStage();

        if (prefabStage == null)
        {
            Debug.LogWarning("Open the environment in Prefab Mode first.");
            return;
        }

        GameObject environment = prefabStage.prefabContentsRoot;

        Transform groundTransform = environment.transform.Find("Grid/Ground");
        Transform cliffFacesTransform = environment.transform.Find("Grid/CliffFaces");

        if (groundTransform == null || cliffFacesTransform == null)
        {
            Debug.LogWarning("Ground or CliffFaces GameObject is missing.");
            return;
        }

        Tilemap ground = groundTransform.GetComponent<Tilemap>();
        Tilemap cliffFaces = cliffFacesTransform.GetComponent<Tilemap>();

        if (ground == null || cliffFaces == null)
        {
            Debug.LogWarning("Required Tilemap components are missing.");
            return;
        }

        // Retrieve all ground tiles.
        BoundsInt bounds = ground.cellBounds;
        TileBase[] tiles = ground.GetTilesBlock(bounds);

        int occupiedCells = 0;

        foreach (TileBase tile in tiles)
        {
            if (tile != null)
                occupiedCells++;
        }

        // Prevent accidental clearing from an empty source.
        if (occupiedCells == 0)
        {
            Debug.LogWarning("Ground is empty. Synchronization cancelled.");
            return;
        }

        // Allow the operation to be undone.
        Undo.RegisterCompleteObjectUndo(
            cliffFaces, "Synchronize Cliff Faces"
        );

        // Replace the destination tiles.
        cliffFaces.ClearAllTiles();
        cliffFaces.SetTilesBlock(bounds, tiles);
        cliffFaces.RefreshAllTiles();

        // Mark the prefab as modified.
        EditorSceneManager.MarkSceneDirty(prefabStage.scene);

        Debug.Log(
            $"CliffFaces synchronized successfully. " +
            $"Copied {occupiedCells} tiles."
        );
    }
}