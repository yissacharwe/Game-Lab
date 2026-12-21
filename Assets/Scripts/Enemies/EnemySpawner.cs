using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Tilemaps;

/// <summary>
/// Spawns enemies in a ring around the player every few seconds, up to maxAlive at once.
/// Put on an empty GameObject in the scene.
/// </summary>
public class EnemySpawner : MonoBehaviour
{
    [SerializeField] private GameObject enemyPrefab;
    [SerializeField] private float spawnInterval = 3f;
    [SerializeField] private int maxAlive = 5;
    [Tooltip("Enemies appear between these distances from the player (keep min outside the camera view).")]
    [SerializeField] private float minSpawnDistance = 5f;
    [SerializeField] private float maxSpawnDistance = 8f;
    [Tooltip("Optional: only spawn on this floor. Accepts the ground's Tilemap Collider (checks for tiles) or any other collider. Leave empty to spawn anywhere.")]
    [SerializeField] private Collider2D spawnArea;
    [Tooltip("How many random spots to try per spawn before giving up until next interval.")]
    [SerializeField] private int spawnAttempts = 30;

    private readonly List<GameObject> alive = new();
    private Transform player;
    private float nextSpawnTime;
    private Tilemap spawnTilemap;
    private bool warnedNoSpot;

    private void Start()
    {
        var pc = FindFirstObjectByType<PlayerController>();
        if (pc != null) player = pc.transform;
        nextSpawnTime = Time.time + 1f;

        // A tilemap collider merged into a Composite Collider has no shape of its own,
        // so for tilemaps check the tiles directly instead of the collider.
        if (spawnArea != null) spawnTilemap = spawnArea.GetComponent<Tilemap>();

        if (enemyPrefab == null) Debug.LogWarning("EnemySpawner: no Enemy Prefab assigned.", this);
        if (player == null) Debug.LogWarning("EnemySpawner: no PlayerController found in the scene.", this);
    }

    private void Update()
    {
        alive.RemoveAll(e => e == null); // destroyed enemies
        if (enemyPrefab == null || player == null) return;
        if (Time.time < nextSpawnTime || alive.Count >= maxAlive) return;

        nextSpawnTime = Time.time + spawnInterval;
        if (TryGetSpawnPoint(out Vector2 pos))
        {
            alive.Add(Instantiate(enemyPrefab, pos, Quaternion.identity));
        }
        else if (!warnedNoSpot)
        {
            warnedNoSpot = true;
            Debug.LogWarning($"EnemySpawner: couldn't find a spawn spot on '{spawnArea.name}' between {minSpawnDistance} and {maxSpawnDistance} units from the player. Try lowering the spawn distances.", this);
        }
    }

    private bool TryGetSpawnPoint(out Vector2 pos)
    {
        for (int i = 0; i < spawnAttempts; i++)
        {
            Vector2 dir = Random.insideUnitCircle.normalized;
            pos = (Vector2)player.position + dir * Random.Range(minSpawnDistance, maxSpawnDistance);
            if (IsOnSpawnArea(pos)) return true;
        }
        pos = default;
        return false;
    }

    private bool IsOnSpawnArea(Vector2 pos)
    {
        if (spawnArea == null) return true;
        if (spawnTilemap != null) return spawnTilemap.HasTile(spawnTilemap.WorldToCell(pos));
        return spawnArea.OverlapPoint(pos);
    }
}
