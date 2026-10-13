using UnityEditor;
using UnityEngine;
using UnityEngine.Tilemaps;

[CustomEditor(typeof(BSPPlatformFiller))]
[CanEditMultipleObjects]
public class BSPPlatformFillerUI : Editor
{
    BSPPlatformFiller filler;
    bool showFuncSettings;
    bool showPlatformSettings;

    public override void OnInspectorGUI()
    {
        filler = (BSPPlatformFiller)target;
        filler._tilemap = (Tilemap)EditorGUILayout.ObjectField("BPS tilemap", filler._tilemap, typeof(Tilemap), true);
        filler.platformTile = (TileBase)EditorGUILayout.ObjectField("Tile for platforms", filler.platformTile, typeof(TileBase), false);
        filler.generateLadders = EditorGUILayout.Toggle("Generate ladders", filler.generateLadders);
        if (filler.generateLadders)
        {
            filler.ladderTilemap = (Tilemap)EditorGUILayout.ObjectField("Tilemap for ladders", filler.ladderTilemap, typeof(Tilemap), true);
            filler.ladderTile = (TileBase)EditorGUILayout.ObjectField("Tile for ladders", filler.ladderTile, typeof(TileBase), false);
            filler.chanceOfLadder = EditorGUILayout.FloatField("Chance of ladder", filler.chanceOfLadder);
            if(filler.chanceOfLadder < 0.1f) filler.chanceOfLadder = 0.1f;
            if(filler.chanceOfLadder > 1f) filler.chanceOfLadder = 1f;
        }
        filler.generateSinPlatforms = EditorGUILayout.Toggle("Use SIN function", filler.generateSinPlatforms);
        filler.generateNoisePlatforms = EditorGUILayout.Toggle("Use NOISE function", filler.generateNoisePlatforms);

        showFuncSettings = EditorGUILayout.BeginFoldoutHeaderGroup(showFuncSettings, "Functions setting");
        if (showFuncSettings)
        {
            filler.sinFrequency = EditorGUILayout.FloatField("Frequency of SIN function", filler.sinFrequency);
            filler.amplitudeScale = EditorGUILayout.FloatField("Amplitude scale", filler.amplitudeScale);
            filler.noiseScale = EditorGUILayout.FloatField("Noise scale", filler.noiseScale);
            filler.noiseSeed = EditorGUILayout.FloatField("Noise seed (can leave empty)", filler.noiseSeed);
        }
        EditorGUILayout.EndFoldoutHeaderGroup();

        showPlatformSettings = EditorGUILayout.BeginFoldoutHeaderGroup(showPlatformSettings, "Platform settings");
        if (showPlatformSettings)
        {
            filler.spacingFromWalls = EditorGUILayout.IntField("Wall spacing", filler.spacingFromWalls);
            filler.floorHeight = EditorGUILayout.IntField("Height of each floor", filler.floorHeight);
            filler.minVerticalGap = EditorGUILayout.IntField("Min vertical gap to next platform", filler.minVerticalGap);
            filler.maxSpacingX = EditorGUILayout.IntField("Max spacing between platforms", filler.maxSpacingX);
            if (filler.maxSpacingX < 2) filler.maxSpacingX = 2;
            filler.maxPlatformWidth = EditorGUILayout.IntField("Max platform width", filler.maxPlatformWidth);
        }
        EditorGUILayout.EndFoldoutHeaderGroup();
    }
}
