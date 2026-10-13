using System.Collections;
using System.Collections.Generic;
using UnityEditorInternal;
using UnityEngine;
using UnityEngine.Tilemaps;

public class BSPGenerator : Generator
{
    public static int MaxLeafSize, MinLeafSize, MinHallsWidth, MaxHallsWidth;
    readonly List<Node> leafsList;
    public static bool RandomHallWidth, FillPlatformsSin, FillPlatformsNoise, GenerateCaves;
    public static List<Point> Doors { get; private set; }
    public static List<RectInt> Halls;
    public TileBase doorTile;
    private BSPPlatformFiller filler;

    public BSPGenerator(int mapWidth, int mapHeight, int maxLeafSize, int minLeafSize,
                        int minHallsWidth, int maxHallsWidth, bool randomHallWidth,
                        bool fillWithSin, bool fillWithNoise,
                        Tilemap floorMap, Tilemap wallMap,
                        TileBase floorTile, TileBase wallTile, TileBase doorTile, bool generateCaves)
    {
        Width = mapWidth;
        Height = mapHeight;
        MaxLeafSize = maxLeafSize;
        MinLeafSize = minLeafSize;
        MinHallsWidth = minHallsWidth;
        MaxHallsWidth = maxHallsWidth;
        RandomHallWidth = randomHallWidth;
        FillPlatformsSin = fillWithSin;
        FillPlatformsNoise = fillWithNoise;
        FloorTile = floorTile;
        WallTile = wallTile;
        this.doorTile = doorTile;
        FloorMap = floorMap;
        WallMap = wallMap;
        GenerateCaves = generateCaves;
        MapData = new int[Width, Height];
        leafsList = new List<Node>();
        filler = GameObject.FindAnyObjectByType<BSPPlatformFiller>();
        Doors = new List<Point>();
        Halls = new List<RectInt>();
    }

    public override void GenerateMap()
    {
        var root = new Node(new Point(0, 0), Width, Height);
        leafsList.Add(root);

        bool didSplit = true;

        while (didSplit)
        {
            didSplit = false;
            for (int i = 0; i < leafsList.Count; i++)
            {
                if (leafsList[i].LeftChild == null && leafsList[i].RightChild == null)
                {
                    if (leafsList[i].Width > MaxLeafSize || leafsList[i].Height > MaxLeafSize || Random.Range(0f, 1f) > 0.25)
                    {
                        if (leafsList[i].Split())
                        {
                            leafsList.Add(leafsList[i].LeftChild);
                            leafsList.Add(leafsList[i].RightChild);
                            didSplit = true;
                        }
                    }
                }
            }
        }
        root.CreateRooms();

        SetDoorsAndHalls();
        ConvertNodesToArray();
        SetDoorsTile();

        if (filler != null && filler.enabled)
            filler.FillRoomWithPlatforms(leafsList, MapData);
    }

    public override void BuildMap()
    {
        GenerateMap();
        FloorMap.BoxFill(new Vector3Int(Width - 1, Height - 1, 0), FloorTile, 0, 0, Width, Height);
        for (int x = 0; x < Width; x++)
            for (int y = 0; y < Height; y++)
            {
                if (MapData[x, y] == 1)
                {
                    FloorMap.SetTile(new Vector3Int(x, y, 0), null);
                    WallMap.SetTile(new Vector3Int(x, y, 0), WallTile);
                }
                if (MapData[x, y] == 3 && doorTile != null)
                    FloorMap.SetTile(new Vector3Int(x, y, 0), doorTile);
            }
    }

    void ConvertNodesToArray()
    {
        foreach (var leaf in leafsList)
        {
            for (int i = leaf.Room.xMin; i <= leaf.Room.xMax; i++)
                for (int j = leaf.Room.yMin; j <= leaf.Room.yMax; j++)
                {
                    if (i == 0 && j == 0) continue;
                    MapData[i, j] = 0;
                }

            foreach (var hall in Halls)
            {
                for (int i = hall.xMin; i <= hall.xMax; i++)
                    for (int j = hall.yMin; j <= hall.yMax; j++)
                        if (i < MapData.GetLength(0) - 1 && j < MapData.GetLength(1) - 1) //check if tunnel is out of bounds
                            MapData[i, j] = 0;
            }
        }
        if (GenerateCaves) CaveGeneration();
    }

    void CaveGeneration()
    {
        Cellurar caves = new Cellurar(Width, Height, 4, 5, 6, 0.4f, false);
        caves.InitialiseMap();

        for (int i = 0; i < Width; i++)
            for (int j = 0; j < Height; j++)
            {
                if (MapData[i, j] == 1 && caves.MapData[i, j] == 0)
                    caves.MapData[i, j] = 1;
            }

        caves.GenerateMap();
        for (int i = 0; i < Width; i++)
            for (int j = 0; j < Height; j++)
            {
                if (MapData[i, j] == 0 && caves.MapData[i, j] == 1 && !HitDoors(i, j) && !CheckHalls(new Vector2Int(i, j)))
                    MapData[i, j] = caves.MapData[i, j];
            }
    }

    bool HitDoors(int x, int y)
    {
        var point = new Point(x, y);
        foreach (var door in Doors)
        {
            if (Mathf.Abs(point.X - door.X) < 3 && Mathf.Abs(point.Y - door.Y) < 3)
                return true;
        }
        return false;
    }

    void SetDoorsTile()
    {
        foreach (var d in Doors)
            MapData[d.X, d.Y] = 3;
    }

    void SetDoorsAndHalls()
    {
        foreach (var leaf in leafsList)
        {
            if (leaf.Halls != null)
                foreach (var h in leaf.Halls)
                    Halls.Add(h);
        }

        foreach (var r in leafsList)
            foreach (var h in Halls)
            {
                var points = RectIntersectionFinder.GetIntersectionPoints(r.Room, h);
                foreach (var p in points)
                    Doors.Add(p);
            }
    }

    bool CheckHalls(Vector2Int p)
    {
        foreach(var h in Halls)
            if (h.Contains(p)) return true;
        return false;
    }
}