using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Tilemaps;

/// <summary>
/// Manages enemy spawning across the Underworld.
/// Extends the original player-centered, continuous spawning system
/// with regional spawning that generates configurable enemy populations
/// on ground tilemaps, accounting for player distance, enemy separation
/// and physical obstacles. Regional enemies spawn once at scene startup.
/// </summary>
public class EnemySpawner : MonoBehaviour
{
    public enum SpawnMode
    {
        AroundPlayer,
        Regional
    }

    [System.Serializable]
    public class EnemyGroup
    {
        public GameObject prefab;

        [Min(0)]
        public int count = 1;
    }

    [Header("Spawning Mode")]
    [SerializeField] private SpawnMode spawnMode;

    [Header("Regional Spawning")]
    [SerializeField] private Tilemap groundTilemap;
    [SerializeField] private EnemyGroup[] enemyGroups;

    [Min(0f)]
    [SerializeField] private float minPlayerDistance = 4f;

    [Min(0f)]
    [SerializeField] private float minEnemyDistance = 2.5f;

    [Min(0f)]
    [SerializeField] private float obstacleCheckRadius = 0.5f;

    [SerializeField] private LayerMask obstacleLayers = ~0;

    [Header("Around Player Spawning")]
    [SerializeField] private GameObject enemyPrefab;
    [SerializeField] private float spawnInterval = 3f;
    [SerializeField] private int maxAlive = 5;
    [SerializeField] private float minSpawnDistance = 5f;
    [SerializeField] private float maxSpawnDistance = 8f;
    [SerializeField] private Collider2D spawnArea;

    [Header("Shared Settings")]
    [Min(1)]
    [SerializeField] private int spawnAttempts = 30;

    private readonly List<GameObject> alive = new();
    private readonly List<Vector2> groundPositions = new();
    private readonly List<Vector2> spawnedPositions = new();

    private Transform player;
    private Tilemap spawnTilemap;
    private float nextSpawnTime;
    private bool warnedNoSpot;

    private void Start()
    {
        var controller = FindFirstObjectByType<PlayerController>();

        if (controller == null)
        {
            Debug.LogWarning("EnemySpawner: Player not found.", this);
            enabled = false;
            return;
        }

        player = controller.transform;

        if (spawnMode == SpawnMode.Regional)
        {
            SpawnRegionalEnemies();
            enabled = false;
            return;
        }

        if (spawnArea != null)
            spawnTilemap = spawnArea.GetComponent<Tilemap>();

        if (enemyPrefab == null)
            Debug.LogWarning("EnemySpawner: Missing enemy prefab.", this);

        nextSpawnTime = Time.time + 1f;
    }

    // REGIONAL SPAWNING

    private void SpawnRegionalEnemies()
    {
        if (groundTilemap == null)
        {
            Debug.LogWarning("EnemySpawner: Missing ground tilemap.", this);
            return;
        }

        if (enemyGroups == null || enemyGroups.Length == 0)
        {
            Debug.LogWarning("EnemySpawner: No enemy groups assigned.", this);
            return;
        }

        CollectGroundPositions();

        if (groundPositions.Count == 0)
        {
            Debug.LogWarning("EnemySpawner: No ground tiles found.", this);
            return;
        }

        foreach (EnemyGroup group in enemyGroups)
        {
            if (group == null || group.prefab == null)
                continue;

            int spawned = 0;

            for (int i = 0; i < group.count; i++)
            {
                if (!TryGetRegionalPosition(out Vector2 position))
                    continue;

                Instantiate(group.prefab, position, Quaternion.identity);

                spawnedPositions.Add(position);
                spawned++;
            }

            if (spawned < group.count)
            {
                Debug.LogWarning(
                    $"{name}: Spawned {spawned}/{group.count} " +
                    $"{group.prefab.name}. Insufficient valid positions.",
                    this
                );
            }
        }

        Debug.Log(
            $"{name}: Spawned {spawnedPositions.Count} enemies " +
            $"across {groundPositions.Count} ground tiles.",
            this
        );

        groundPositions.Clear();
    }

    private void CollectGroundPositions()
    {
        foreach (Vector3Int cell in groundTilemap.cellBounds.allPositionsWithin)
        {
            if (!groundTilemap.HasTile(cell))
                continue;

            Vector3 position = groundTilemap.GetCellCenterWorld(cell);

            groundPositions.Add(position);
        }
    }

    private bool TryGetRegionalPosition(out Vector2 position)
    {
        for (int i = 0; i < spawnAttempts; i++)
        {
            int index = Random.Range(0, groundPositions.Count);

            Vector2 candidate = groundPositions[index];

            if (!IsValidPosition(candidate))
                continue;

            position = candidate;
            return true;
        }

        position = default;
        return false;
    }

    private bool IsValidPosition(Vector2 position)
    {
        // Keep the player's starting area safe.
        if (Vector2.Distance(position, player.position) < minPlayerDistance)
            return false;

        // Prevent enemies from spawning too close together.
        foreach (Vector2 other in spawnedPositions)
        {
            if (Vector2.Distance(position, other) < minEnemyDistance)
                return false;
        }

        // Reject positions near physical obstacles.
        Collider2D obstacle = Physics2D.OverlapCircle(
            position,
            obstacleCheckRadius,
            obstacleLayers
        );

        if (obstacle != null)
            return false;

        return true;
    }

    // ORIGINAL AROUND-PLAYER SPAWNING

    private void Update()
    {
        if (spawnMode != SpawnMode.AroundPlayer)
            return;

        alive.RemoveAll(enemy => enemy == null);

        if (enemyPrefab == null || player == null)
            return;

        if (Time.time < nextSpawnTime || alive.Count >= maxAlive)
            return;

        nextSpawnTime = Time.time + spawnInterval;

        if (TryGetSpawnPoint(out Vector2 position))
        {
            GameObject enemy = Instantiate(
                enemyPrefab,
                position,
                Quaternion.identity
            );

            alive.Add(enemy);
        }
        else if (!warnedNoSpot)
        {
            warnedNoSpot = true;

            Debug.LogWarning(
                "EnemySpawner: Could not find a valid spawn position.",
                this
            );
        }
    }

    private bool TryGetSpawnPoint(out Vector2 position)
    {
        for (int i = 0; i < spawnAttempts; i++)
        {
            Vector2 direction = Random.insideUnitCircle.normalized;

            Vector2 candidate = (Vector2)player.position +
                direction * Random.Range(minSpawnDistance, maxSpawnDistance);

            if (!IsOnSpawnArea(candidate))
                continue;

            position = candidate;
            return true;
        }

        position = default;
        return false;
    }

    private bool IsOnSpawnArea(Vector2 position)
    {
        if (spawnArea == null)
            return true;

        if (spawnTilemap != null)
            return spawnTilemap.HasTile(
                spawnTilemap.WorldToCell(position)
            );

        return spawnArea.OverlapPoint(position);
    }
}