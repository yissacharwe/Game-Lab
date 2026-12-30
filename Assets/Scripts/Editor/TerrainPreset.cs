using UnityEngine;
using UnityEngine.Tilemaps;

[CreateAssetMenu(
    fileName = "TerrainPreset",
    menuName = "GameLab/Terrain Preset")]
public class TerrainPreset : ScriptableObject
{
    [System.Serializable]
    public struct TileVariant
    {
        public Tile tile;

        [Min(1)]
        public int weight;
    }

    public int defaultSeed = 42;
    public TileVariant[] variants;
}