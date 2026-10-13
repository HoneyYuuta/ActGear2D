using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Tilemaps;

public class Cellurar : Generator
{
    readonly int DeathLimit, BirthLimit, NumberOfSteps;
    readonly float ChanceToStartAlive = 0.45f;
    readonly bool hasBorder;

    public Cellurar(int mapWidth, int mapHeight, int deathLimit, int birthLimit,
                    int numberOfSteps, float chanceToStartAlive, bool border, Tilemap floorMap, Tilemap wallMap, TileBase floorTile, TileBase wallTile)
    {
        Width = mapWidth;
        Height = mapHeight;
        DeathLimit = deathLimit;
        BirthLimit = birthLimit;
        NumberOfSteps = numberOfSteps;
        ChanceToStartAlive = chanceToStartAlive;
        hasBorder = border;
        FloorTile = floorTile;
        WallTile = wallTile;
        FloorMap = floorMap;
        WallMap = wallMap;
        MapData = new int[Width, Height];
    }

    public Cellurar(int mapWidth, int mapHeight, int deathLimit, int birthLimit,
                    int numberOfSteps, float chanceToStartAlive, bool border)
    {
        Width = mapWidth;
        Height = mapHeight;
        DeathLimit = deathLimit;
        BirthLimit = birthLimit;
        NumberOfSteps = numberOfSteps;
        ChanceToStartAlive = chanceToStartAlive;
        hasBorder = border;
        MapData = new int[Width, Height];
    }

    public override void InitialiseMap()
    {
        for (int x = 0; x < Width; x++)
            for (int y = 0; y < Height; y++)
                if (Random.Range(0f, 1f) < ChanceToStartAlive)
                    MapData[x, y] = 1;
        if (hasBorder) FillBorder();
    }

    public void FillBorder()
    {
        for (int x = 0; x < Width; x++)
        {
            MapData[x, 0] = 1;
            MapData[x, Height - 1] = 1;
        }
        for (int y = 0; y < Height; y++)
        {
            MapData[0, y] = 1;
            MapData[Width - 1, y] = 1;
        }
    }

    int[,] DoSimulationStep(int[,] oldMap)
    {
        int[,] newMap = new int[Width, Height];

        for (int x = 0; x < Width; x++)
            for (int y = 0; y < Height; y++)
            {
                int neigCount = CountAliveNeighbours(oldMap, x, y);
                if (oldMap[x, y] == 1)
                {
                    if (neigCount >= DeathLimit) newMap[x, y] = 1;
                    else newMap[x, y] = 0;
                }
                else
                {
                    if (neigCount >= BirthLimit) newMap[x, y] = 1;
                    else newMap[x, y] = 0;
                }
            }
        return newMap;
    }

    int CountAliveNeighbours(int[,] map, int x, int y)
    {
        var count = 0;

        for (int i = -1; i < 2; i++)
            for (int j = -1; j < 2; j++)
            {
                int neighbourX = x + i;
                int neighbourY = y + j;
                if (i == 0 && j == 0) continue;
                else if (neighbourX < 0 || neighbourY < 0 || neighbourX >= Width || neighbourY >= Height) count += 1;
                else if (map[neighbourX, neighbourY] == 1) count += 1;
            }

        return count;
    }

    public override void GenerateMap()
    {
        for (int i = 0; i < NumberOfSteps; i++)
            MapData = DoSimulationStep(MapData);
    }

    public void BuildMapInsideAnother(int[,] anotherMapData)
    {
        GenerateMap();
        FloorMap.BoxFill(new Vector3Int(Width - 1, Height - 1, 0), FloorTile, 0, 0, Width, Height);
        for (int x = 0; x < Width; x++)
            for (int y = 0; y < Height; y++)
                if (MapData[x, y] == 1 && anotherMapData[x, y] == 0)
                {
                    FloorMap.SetTile(new Vector3Int(x, y, 0), null);
                    WallMap.SetTile(new Vector3Int(x, y, 0), WallTile);
                }
    }
}
