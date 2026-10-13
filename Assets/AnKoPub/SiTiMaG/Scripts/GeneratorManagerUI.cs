using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEditor;
using UnityEngine.Tilemaps;

[ExecuteInEditMode]
[CustomEditor(typeof(GeneratorManager))]
[CanEditMultipleObjects]
public class GeneratorManagerUI : Editor
{
    bool buildMap;
    bool clearMap;
    GeneratorManager manager;

    public override void OnInspectorGUI()
    {
        manager = (GeneratorManager)target;
        manager.generatorIndex = EditorGUILayout.Popup("Generator type", manager.generatorIndex, manager.mapGenerators);
        manager.width = EditorGUILayout.IntField("Map width", manager.width);
        manager.height = EditorGUILayout.IntField("Map height", manager.height);
        manager.floor = (Tilemap)EditorGUILayout.ObjectField("Tilemap for floor", manager.floor, typeof(Tilemap), true);
        manager.wall = (Tilemap)EditorGUILayout.ObjectField("Tilemap for walls", manager.wall, typeof(Tilemap), true);
        manager.floorTile = (TileBase)EditorGUILayout.ObjectField("Tile for floor", manager.floorTile, typeof(TileBase), false);
        manager.wallTile = (TileBase)EditorGUILayout.ObjectField("Tile for walls", manager.wallTile, typeof(TileBase), false);
        
        switch (manager.generatorIndex)
        {
            case 0:
                TunnelingUI();
                break;
            case 1:
                CellularUI();
                break;
            case 2:
                BSPGenUI();
                break;
            case 3:
                MazeUI();
                break;
        }

        manager.placeDecor = EditorGUILayout.Toggle("Place decorations", manager.placeDecor);
        if (manager.placeDecor)
        {
            manager.chanceOfDecorate = EditorGUILayout.FloatField("Chance of decorate", manager.chanceOfDecorate);
            EditorGUILayout.PropertyField(serializedObject.FindProperty("decorationsList"), true);
            serializedObject.ApplyModifiedProperties();
        }

        manager.placeEnvironment = EditorGUILayout.Toggle("Place additional environment", manager.placeEnvironment);
        if (manager.placeEnvironment)
        {
            manager.envDeathLimit = EditorGUILayout.IntField("Environment cells count to stay dead", manager.envDeathLimit);
            manager.envBirthLimit = EditorGUILayout.IntField("Environment cells count to stay alive", manager.envBirthLimit);
            manager.envNumberOfSteps = EditorGUILayout.IntField("Environment number of steps", manager.envNumberOfSteps);
            manager.envChanceToStartAlive = EditorGUILayout.FloatField("Environment cell chance to start alive", manager.envChanceToStartAlive);
            EditorGUILayout.PropertyField(serializedObject.FindProperty("environmentsList"), true);
            serializedObject.ApplyModifiedProperties();
        }

        if (clearMap) manager.ClearAllMaps();

        GUILayout.BeginHorizontal();
        buildMap = GUILayout.Button("Generate new map");
        clearMap = GUILayout.Button("Clear map");
        GUILayout.EndHorizontal();
    }

    void TunnelingUI()
    {
        manager.maxTunnels = EditorGUILayout.IntField("Max tunnels count", manager.maxTunnels);
        MinMaxValueField("Tunnels length", ref manager.minTunnelLength, ref manager.maxTunnelLength, true);
        manager.randomTunnelWidth = EditorGUILayout.Toggle("Randomize tunnel width", manager.randomTunnelWidth);
        MinMaxValueField("Tunnel width", ref manager.minTunnelWidth, ref manager.maxTunnelWidth, manager.randomTunnelWidth);
        manager.buildRectRoom = EditorGUILayout.Toggle("Build rectangle rooms", manager.buildRectRoom);
        if (manager.buildRectRoom)
            MinMaxValueField("Rectangle room size", ref manager.minRRoomSize, ref manager.maxRRoomSize, true);
        manager.buildCircleRoom = EditorGUILayout.Toggle("Build circle rooms", manager.buildCircleRoom);
        if (manager.buildCircleRoom)
            MinMaxValueField("Circle room size", ref manager.minCRoomRadius, ref manager.maxCRoomRadius, true);

        if (buildMap)
        {
            manager.ClearAllMaps();
            manager.GenerateNewMap("Tunneling");
        }
    }

    void CellularUI()
    {
        manager.deathLimit = EditorGUILayout.IntField("Neighbour cells count to stay dead", manager.deathLimit);
        manager.birthLimit = EditorGUILayout.IntField("Neighbour cells count to stay alive", manager.birthLimit);
        manager.numberOfSteps = EditorGUILayout.IntField("Number of building steps", manager.numberOfSteps);
        manager.chanceToStartAlive = EditorGUILayout.FloatField("Cell chance to start alive", manager.chanceToStartAlive);
        manager.fillBorder = EditorGUILayout.Toggle("Fill border with tiles", manager.fillBorder);

        if (buildMap)
        {
            manager.ClearAllMaps();
            manager.GenerateNewMap("CellularAutomata");
        }
    }

    void BSPGenUI()
    {
        manager.door = (TileBase)EditorGUILayout.ObjectField("Tile for door", manager.door, typeof(TileBase), false);
        MinMaxValueField("Room size", ref manager.minLeafSize, ref manager.maxLeafSize, true);
        manager.randomHallWidth = EditorGUILayout.Toggle("Randomize hall width", manager.randomHallWidth);
        MinMaxValueField("Halls width", ref manager.minHallsWidth, ref manager.maxHallsWidth, manager.randomHallWidth);
        manager.generateCaves = EditorGUILayout.Toggle("Generate caves", manager.generateCaves);

        if (buildMap)
        {
            manager.ClearAllMaps();
            manager.GenerateNewMap("BSP");
        }
    }

    void MazeUI()
    {
        manager.chanceOfEmptySpace = EditorGUILayout.FloatField("Chance of empty space", manager.chanceOfEmptySpace);
        if (buildMap)
        {
            manager.ClearAllMaps();
            manager.GenerateNewMap("Maze");
        }
    }

    void MinMaxValueField(string fieldName, ref int minValue, ref int maxValue, bool enableMin)
    {
        EditorGUILayout.LabelField(fieldName, EditorStyles.boldLabel);
        var labelWidth = EditorGUIUtility.labelWidth;
        GUILayout.BeginHorizontal();
        EditorGUIUtility.labelWidth = 30;
        EditorGUI.BeginDisabledGroup(!enableMin);
        minValue = EditorGUILayout.IntField("Min", minValue);
        EditorGUI.EndDisabledGroup();
        maxValue = EditorGUILayout.IntField("Max", maxValue);
        GUILayout.EndHorizontal();
        EditorGUIUtility.labelWidth = labelWidth;
    }
}
