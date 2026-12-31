using UnityEngine;
using UnityEngine.Tilemaps;
using UnityEditor;
using UnityEditor.SceneManagement;

public class ElevatedTerrainGenerator : EditorWindow
{
    private Tilemap ground;
    private SpriteRenderer template;
    private Transform outputParent;

    private const string GeneratedName = "GeneratedElevatedEdges";

    [MenuItem("Tools/Environment/Generate Elevated Edges")]
    private static void Open()
    {
        GetWindow<ElevatedTerrainGenerator>("Elevated Edges");
    }

    private void OnGUI()
    {
        GUILayout.Label("Elevated Terrain", EditorStyles.boldLabel);

        ground = (Tilemap)EditorGUILayout.ObjectField(
            "Ground Tilemap", ground, typeof(Tilemap), true);

        template = (SpriteRenderer)EditorGUILayout.ObjectField(
            "Wall Template", template, typeof(SpriteRenderer), true);

        outputParent = (Transform)EditorGUILayout.ObjectField(
            "Output Parent", outputParent, typeof(Transform), true);

        EditorGUILayout.Space();

        bool ready = ground && template && template.sprite
            && outputParent && !EditorApplication.isPlaying
            && !EditorUtility.IsPersistent(outputParent);

        using (new EditorGUI.DisabledScope(!ready))
        {
            if (GUILayout.Button("Generate Elevated Edges"))
                Generate();
        }
    }

    private void Generate()
    {
        if (ground.gameObject.scene != outputParent.gameObject.scene ||
            template.gameObject.scene != outputParent.gameObject.scene)
        {
            Debug.LogError("All objects must belong to the same scene.");
            return;
        }

        Transform existing = outputParent.Find(GeneratedName);

        if (existing && !EditorUtility.DisplayDialog(
            "Regenerate Elevated Edges",
            "Replace the previously generated edge group?",
            "Replace", "Cancel"))
            return;

        Undo.IncrementCurrentGroup();
        int group = Undo.GetCurrentGroup();

        Undo.SetCurrentGroupName("Generate Elevated Edges");

        if (existing)
            Undo.DestroyObjectImmediate(existing.gameObject);

        GameObject root = new GameObject(GeneratedName);

        Undo.RegisterCreatedObjectUndo(root, "Create edge group");
        root.transform.SetParent(outputParent, false);

        int count = 0;

        foreach (Vector3Int cell in ground.cellBounds.allPositionsWithin)
        {
            if (!ground.HasTile(cell))
                continue;

            // Entrance terrace through the approach to Stone Bridge.
            if (cell.x < 7 || cell.x > 46 ||
                cell.y < -3 || cell.y >= 17)
                continue;

            Vector3 center = ground.GetCellCenterWorld(cell);

            // Northeast-running exposed edge.
            if (!ground.HasTile(cell + Vector3Int.down))
            {
                CreateEdge(
                    root.transform,
                    center + new Vector3(0.25f, -0.375f, 0f),
                    true,
                    $"NE_{cell.x}_{cell.y}");

                count++;
            }

            // Southeast-running exposed edge.
            // The staircase front is already constructed manually.
            if (cell.x != 7 &&
                !ground.HasTile(cell + Vector3Int.left))
            {
                CreateEdge(
                    root.transform,
                    center + new Vector3(-0.25f, -0.375f, 0f),
                    false,
                    $"SE_{cell.x}_{cell.y}");

                count++;
            }
        }

        EditorSceneManager.MarkSceneDirty(root.scene);
        Undo.CollapseUndoOperations(group);

        Debug.Log($"Generated {count} elevated edge segments.");
    }

    private void CreateEdge(
        Transform parent,
        Vector3 position,
        bool flipX,
        string objectName)
    {
        GameObject edge = new GameObject(objectName);

        Undo.RegisterCreatedObjectUndo(edge, "Create edge");

        edge.transform.SetParent(parent, false);
        edge.transform.position = position;

        SpriteRenderer renderer = edge.AddComponent<SpriteRenderer>();

        renderer.sprite = template.sprite;
        renderer.sharedMaterial = template.sharedMaterial;
        renderer.color = template.color;
        renderer.sortingLayerID = template.sortingLayerID;
        renderer.sortingOrder = objectName == "NE_7_-3" ? -9 : -19;
        renderer.flipX = flipX;

        edge.layer = template.gameObject.layer;
    }
}