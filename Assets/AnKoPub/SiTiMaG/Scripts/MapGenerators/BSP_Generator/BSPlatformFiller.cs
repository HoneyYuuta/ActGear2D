using UnityEngine;
using UnityEngine.Tilemaps;
using System.Collections.Generic;
using UnityEngine.Categorization;

public class BSPPlatformFiller : MonoBehaviour
{
    public Tilemap _tilemap;
    public Tilemap ladderTilemap;
    public TileBase platformTile;
    public TileBase ladderTile;
    public bool generateSinPlatforms;
    public bool generateNoisePlatforms;
    public bool generateLadders;
    public float chanceOfLadder;
    public int spacingFromWalls;

    [Header("Sin settings")]
    [Range(0.1f, 2.0f)] public float sinFrequency = 0.5f;
    [Range(0.1f, 0.5f)] public float amplitudeScale = 0.5f;

    [Header("Noise settings")]
    public float noiseScale = 0.3f;
    public float noiseSeed = 0f;

    [Header("Floors settings")]
    public int floorHeight = 4;
    public int minVerticalGap = 4;
    public int maxPlatformWidth = 6;
    public int maxSpacingX = 6;

    private List<RectInt> occupiedSpaces = new List<RectInt>();
    int[,] map;

    public BSPPlatformFiller() { }

    public void FillRoomWithPlatforms(List<Node> rooms, int[,] mapData)
    {
        noiseSeed = Random.Range(0f, 100000f);
        map = mapData;
        foreach (Node room in rooms)
            GeneatePlatforms(room.Room);
    }

    public void GeneatePlatforms(RectInt room)
    {
        int startX = room.xMin + spacingFromWalls;
        int endX = room.xMax - spacingFromWalls;

        if (noiseSeed == 0) noiseSeed = Random.Range(0f, 100000f);
        occupiedSpaces.Clear();

        int numFloors = Mathf.Max(1, (room.height - 4) / floorHeight);
        List<Vector3Int> prevFloorPlatforms = new List<Vector3Int>();

        for (int f = 0; f < numFloors; f++)
        {
            int baseY = room.yMin + 2 + (f * floorHeight);
            int yOffset = 0;
            List<Vector3Int> currentFloorPlatforms = new List<Vector3Int>();

            for (int x = startX; x < endX; x += Random.Range(0, maxSpacingX))
            {
                if (generateNoisePlatforms)
                    yOffset = PerlinNoiseResult(x, baseY);
                if (generateSinPlatforms)
                    yOffset = SinFuntcionResult(room, x, baseY);

                Vector3Int pos = new Vector3Int(x, baseY + yOffset, 0);

                int width = Random.Range(2, maxPlatformWidth);

                bool withinBounds = pos.y > room.yMin + 1 && pos.y < room.yMax - 1;

                if (IsSpaceFree(pos, width, minVerticalGap) && !CheckDoorCollision(pos, BSPGenerator.Doors) && withinBounds)
                {
                    PlacePlatform(pos, width);
                    currentFloorPlatforms.Add(pos);

                    occupiedSpaces.Add(new RectInt(pos.x, pos.y, width, minVerticalGap));

                    if (generateLadders)
                        if (prevFloorPlatforms.Count > 0 && Random.Range(0f, 1f) < chanceOfLadder)
                            ConnectWithLadder(pos, prevFloorPlatforms);
                }
            }
            prevFloorPlatforms = new List<Vector3Int>(currentFloorPlatforms);
        }
    }

    bool IsSpaceFree(Vector3Int pos, int width, int gap)
    {
        RectInt newRect = new RectInt(pos.x, pos.y, width, gap);

        foreach (RectInt occupied in occupiedSpaces)
            if (newRect.Overlaps(occupied)) return false;
        return true;
    }

    void ConnectWithLadder(Vector3Int currentPos, List<Vector3Int> prevFloor)
    {
        foreach (Vector3Int prevPos in prevFloor)
        {
            if (currentPos.x >= prevPos.x && currentPos.x < prevPos.x + 2)
            {
                for (int y = prevPos.y + 1; y <= currentPos.y; y++)
                    if (map[currentPos.x, y] != 1)
                        ladderTilemap.SetTile(new Vector3Int(currentPos.x, y, 0), ladderTile);
                break;
            }
        }
    }

    bool CheckDoorCollision(Vector3Int pos, List<Point> doors)
    {
        foreach (Point door in doors)
            if (Mathf.Abs(pos.y - door.Y) < 3 && Mathf.Abs(pos.x - door.X) < 3)
                return true;
        return false;
    }

    void PlacePlatform(Vector3Int pos, int width)
    {
        for (int i = 0; i < width; i++)
            if (pos.x + i < map.GetLength(0) && map[pos.x + i, pos.y] != 1)
            {
                map[pos.x + i, pos.y] = 2;
                _tilemap.SetTile(pos + new Vector3Int(i, 0, 0), platformTile);
            }
    }

    int SinFuntcionResult(RectInt room, int currentX, int startX)
    {
        float maxAmplitude = (room.height / 2f) * amplitudeScale;
        float localX = currentX - startX;
        float sinValue = Mathf.Sin(localX * sinFrequency);
        int yOffset = Mathf.RoundToInt(sinValue * maxAmplitude);
        return yOffset;
    }

    int PerlinNoiseResult(int currentX, int currentY)
    {
        float maxAmplitude = floorHeight * amplitudeScale;
        float rawNoise = Mathf.PerlinNoise(currentX * noiseScale + noiseSeed, currentY * noiseScale + noiseSeed);
        float normalizedNoise = (rawNoise - 0.5f) * 2f;

        int yOffset = Mathf.RoundToInt(normalizedNoise * maxAmplitude);
        return yOffset;
    }
}
