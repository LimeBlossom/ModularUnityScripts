using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEditor;
using UnityEngine;

public class MapStringify : MonoBehaviour
{
    [SerializeField] private GameObject map;
    [SerializeField] private TextAsset mapFile;
    [SerializeField] private StringVariable mapSO;
    [SerializeField] private LevelDataRef levelSO;
    [SerializeField] private GameObject[] prefabs;

    [SerializeField] private bool debug;

    public bool loadedMap = false;

    public GameObject GetMap()
    {
        return map;
    }

    public LevelDataVariable getLevelData()
    {
        return levelSO != null ? levelSO.value : null;
    }

    // Map text can come straight from a player's clipboard, and errors are forwarded
    // to telemetry, so a chunk is logged by its character classes, never verbatim.
    // The p/n sign letters stay literal because they are the format's structure.
    public static string Shape(string text)
    {
        const int maxLength = 64;
        var shape = new System.Text.StringBuilder();
        foreach (char c in text)
        {
            if (shape.Length == maxLength)
            {
                shape.Append($"...({text.Length} chars)");
                break;
            }
            if (c == 'p' || c == 'n')
                shape.Append(c);
            else if (char.IsDigit(c))
                shape.Append('9');
            else if (char.IsLetter(c))
                shape.Append(char.IsUpper(c) ? 'A' : 'a');
            else
                shape.Append(c);
        }
        return shape.ToString();
    }

    private static bool LooksLikeMap(string text)
    {
        return text.Length > 0 && char.IsDigit(text[0]) && text.IndexOfAny(new[] { 'p', 'n' }, 0, System.Math.Min(text.Length, 12)) > 0;
    }

    private void Start()
    {
        UnitTests();
    }

    public void SaveMapFile()
    {
#if UNITY_EDITOR
        Debug.Log(StringifyObjects());
        File.WriteAllText(AssetDatabase.GetAssetPath(mapFile), StringifyObjects());
        EditorUtility.SetDirty(mapFile);
#endif
    }

    public void SaveToStringReference()
    {
        mapSO.value = StringifyObjects();
    }

    public void InstantiateObjects()
    {
        if(mapSO != null && mapSO.value != "")
        {
            InstantiateObjectsFromSO();
            return;
        }
        if (levelSO != null && levelSO.value.mapData != null && levelSO.value.mapData.value != "")
        {
            InstantiateObjectsFromLevelData();
            return;
        }
        if(mapFile.text != "")
        {
            InstantiateObjectsFromFile();
            return;
        }
        Debug.LogError("MapStringify:InstantiateObjects could not load map from any data type.");
    }

    public void InstantiateObjectsFromLevelData()
    {
        InstantiateObjectsFromString(levelSO.value.mapData.value);
    }

    public void InstantiateObjectsFromFile()
    {
        InstantiateObjectsFromString(mapFile.text);
    }

    public void InstantiateObjectsFromSO()
    {
        InstantiateObjectsFromString(mapSO.value);
    }

    public void InstantiateObjectsFromString(string mapText)
    {
        if(mapText != "")
        {
            while(map.transform.childCount > 0)
            {
                DestroyImmediate(map.transform.GetChild(0).gameObject);
            }
        }
        string[] mapChunks = mapText.Split('/');
        int chunkCount = 0;
        int failedCount = 0;
        string firstFailure = null;
        foreach (string chunk in mapChunks)
        {
            if (chunk.Length == 0)
                continue;
            chunkCount++;
            try
            {
                // ReadMapChunk returns null for these without saying so.
                if (chunk.Length < 25)
                    throw new System.FormatException("chunk shorter than 25 characters");
                GameObject toSpawn = ReadMapChunk(chunk, out Vector3 spawnPosition, out Quaternion spawnRotation);
                if(toSpawn != null)
                {
                    GameObject spawned = Instantiate(toSpawn, spawnPosition, spawnRotation);
                    spawned.transform.SetParent(map.transform);
                }
            }
            catch (System.Exception e)
            {
                failedCount++;
                if (firstFailure == null)
                    firstFailure = $"{e.GetType().Name}, shape {Shape(chunk)}";
            }
        }
        // Kept free of counts so one broken format raises one alert signature.
        if (failedCount > 0)
        {
            if (failedCount == chunkCount && !LooksLikeMap(mapText))
                Debug.LogError("MapStringify: loaded text is not a map");
            else
                Debug.LogError($"MapStringify could not spawn map chunks ({firstFailure})");
        }
        loadedMap = true;
}

    public string StringifyObjects(bool snapped = false)
    {
        return StringifyObjects(map, snapped);
    }

    public string StringifyObjects(GameObject toStringify, bool snapped = false)
    {
        string toWrite = "";
        foreach (Transform child in toStringify.transform)
        {
            string objectName = ParseObjectName(child.name);
            // FutureGoldfish is a child indicator of IceBlock/PresentBox/Penguin that reparents to Map at runtime;
            // ReadMapChunk cannot spawn it standalone, so omit it from serialized map strings.
            if (objectName == "FutureGoldfish")
            {
                continue;
            }
            toWrite += GetPositionString(child, snapped);
            toWrite += GetRotationString(child, snapped);
            toWrite += objectName;
            toWrite += "/";
        }
        if (debug)
        {
            print($"{toWrite}");
        }
        return toWrite;
    }

    private string GetPositionString(Transform t, bool snapped = false)
    {
        Vector3 pos = t.position;
        if(snapped)
        {
            pos = GridMovementController.SnappedPosition(pos);
        }

        string toWrite = "";
        toWrite += Mathf.Abs(pos.x).ToString("F1");
        toWrite += pos.x >= 0 ? "p" : "n";
        toWrite += Mathf.Abs(pos.y).ToString("F1");
        toWrite += pos.y >= 0 ? "p" : "n";
        toWrite += Mathf.Abs(pos.z).ToString("F1");
        toWrite += pos.z >= 0 ? "p" : "n";
        toWrite.Replace(',', '.');

        return toWrite;
    }

    private string GetRotationString(Transform t, bool snapped = false)
    {
        Vector3 eulers = t.eulerAngles;
        if(snapped)
        {
            eulers = GridMovementController.SnappedRotation(eulers);
        }

        int rx = Mathf.RoundToInt(Mathf.Abs(eulers.x)) % 360;
        int ry = Mathf.RoundToInt(Mathf.Abs(eulers.y)) % 360;
        int rz = Mathf.RoundToInt(Mathf.Abs(eulers.z)) % 360;

        string toWrite = "";
        toWrite += rx.ToString("D3");
        toWrite += eulers.x >= 0 ? "p" : "n";
        toWrite += ry.ToString("D3");
        toWrite += eulers.y >= 0 ? "p" : "n";
        toWrite += rz.ToString("D3");
        toWrite += eulers.z >= 0 ? "p" : "n";

        return toWrite;
    }

    private string ParseObjectName(string name)
    {
        int parenthPos = name.IndexOf("(");
        if(parenthPos >= 0)
        {
            name = name.Substring(0, parenthPos);
            name = name.Replace(" ", "");
        }
        return name;
    }

    private GameObject ReadMapChunk(string mapChunk, out Vector3 position, out Quaternion rotation)
    {
        position = Vector3.zero;
        rotation = Quaternion.identity;
        if (mapChunk.Length < 25)
        {
            return null;
        }

        Vector3 spawnPosition;
        Vector3 spawnRotation;
        int i = 0;

        char[] separators = new char[] { 'p', 'n' };
        double parsed;

        string[] substring = mapChunk[i..].Split(separators, 2);
        double.TryParse(substring[0], NumberStyles.Any, CultureInfo.InvariantCulture, out parsed);
        spawnPosition.x = (float)parsed;
        spawnPosition.x *= (mapChunk.Substring(i + substring[0].Length, 1) == "p") ? 1 : -1;
        i += substring[0].Length + 1;

        substring = mapChunk[i..].Split(separators, 2);
        double.TryParse(substring[0], NumberStyles.Any, CultureInfo.InvariantCulture, out parsed);
        spawnPosition.y = (float)parsed;
        spawnPosition.y *= (mapChunk.Substring(i + substring[0].Length, 1) == "p") ? 1 : -1;
        i += substring[0].Length + 1;

        substring = mapChunk[i..].Split(separators, 2);
        double.TryParse(substring[0], NumberStyles.Any, CultureInfo.InvariantCulture, out parsed);
        spawnPosition.z = (float)parsed;
        spawnPosition.z *= (mapChunk.Substring(i + substring[0].Length, 1) == "p") ? 1 : -1;
        i += substring[0].Length + 1;

        spawnRotation.x = int.Parse(mapChunk.Substring(i, 3));
        spawnRotation.x *= (mapChunk.Substring(i + 3, 1) == "p") ? 1 : -1;
        i += 4;

        spawnRotation.y = int.Parse(mapChunk.Substring(i, 3));
        spawnRotation.y *= (mapChunk.Substring(i + 3, 1) == "p") ? 1 : -1;
        i += 4;

        spawnRotation.z = int.Parse(mapChunk.Substring(i, 3));
        spawnRotation.z *= (mapChunk.Substring(i + 3, 1) == "p") ? 1 : -1;
        i += 4;

        GameObject toSpawn = FindSpawnableByName(mapChunk.Substring(i));
        //Debug.Log(mapChunk.Substring(i));
        if(toSpawn != null)
        {
            position = spawnPosition;
            rotation = Quaternion.Euler(spawnRotation);
        }
        else
        {
            if(mapChunk.Substring(i) != "CreativeModeBlock" && mapChunk.Substring(i) != "Falling" && mapChunk.Substring(i) != "FutureGoldfish")
            {
                string prefabName = mapChunk.Substring(i);
                bool looksLikeName = prefabName.Length <= 64 && System.Text.RegularExpressions.Regex.IsMatch(prefabName, @"^[A-Za-z][A-Za-z0-9_ ()\-]*$");
                Debug.LogError("MapStringify::ReadMapChunk could not find a prefab named " + (looksLikeName ? prefabName : Shape(prefabName)));
            }
        }

        return toSpawn;
    } // End ReadMapChunk

    private GameObject FindSpawnableByName(string name)
    {
        foreach(GameObject go in prefabs)
        {
            if(go.name == name)
            {
                return go;
            }
        }

        return null;
    }

    private void UnitTests()
    {
        string objectName = "Player(clone)";
        if(ParseObjectName(objectName) != "Player")
        {
            Debug.LogError("ParseObjectName::UnitTest error: Expected Player but got " + ParseObjectName(objectName));
        }
    }
}

#if UNITY_EDITOR
[CustomEditor(typeof(MapStringify))]
public class MapStringifyEditor : Editor
{
    public override void OnInspectorGUI()
    {
        DrawDefaultInspector();

        MapStringify mapStringify = (MapStringify)target;
        if (GUILayout.Button("Spawn Level"))
        {
            mapStringify.InstantiateObjectsFromFile();
        }
        if (GUILayout.Button("Save To File"))
        {
            mapStringify.SaveMapFile();
        }
    }
}
#endif
