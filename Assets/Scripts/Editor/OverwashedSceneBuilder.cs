using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class OverwashedSceneBuilder
{
    private const string Art = "Assets/Resources/Art/";
    private const string ScenePath = "Assets/Scene/Overwashed.unity";
    private const float PixelsPerUnit = 16f;
    private static readonly List<LaundryStation> Stations = new();
    private static readonly Color Ink = new Color32(24, 45, 65, 255);
    private static readonly Color Cream = new Color32(255, 238, 200, 255);

    [MenuItem("Overwashed/Open Laundry Scene")]
    public static void Open()
    {
        EditorSceneManager.OpenScene(ScenePath);
        var view = EditorWindow.GetWindow<SceneView>();
        view.in2DMode = true;
        view.drawGizmos = false;
        view.LookAtDirect(Vector3.zero, Quaternion.identity, 19);
        view.Focus();
        Debug.Log("OVERWASHED SCENE OPEN");
    }

    public static void BuildAndOpen()
    {
        Build();
        Open();
    }

    public static void Build()
    {
        foreach (string path in Directory.GetFiles(Art, "*.png"))
        {
            var importer = (TextureImporter)AssetImporter.GetAtPath(path.Replace('\\', '/'));
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spritePixelsPerUnit = PixelsPerUnit;
            importer.filterMode = FilterMode.Point;
            importer.mipmapEnabled = false;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.SaveAndReimport();
        }

        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var map = new GameObject("Environment").transform;
        var stations = new GameObject("Interactive Workstations").transform;
        var ui = new GameObject("Display").transform;
        Stations.Clear();
        var camera = new GameObject("Main Camera", typeof(Camera)).GetComponent<Camera>();
        camera.tag = "MainCamera";
        camera.orthographic = true;
        camera.orthographicSize = 135f / PixelsPerUnit;
        camera.aspect = 16f / 9f;
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = Ink;
        camera.transform.position = new Vector3(0, 0, -10);
        PlaceMapLayers(map);

        Place("Service counter", "Counter", 30, 153, 34, 111, map);
        Add(stations, StationKind.DropOff, "DROP OFF", "basket_full_01", 30, 110, 23, 21);
        Place("Waiting garment", "button_down_blue_01", 29, 137, 16, 16, map, 2);
        Add(stations, StationKind.Pickup, "PICKUP", "basket_light_01", 30, 179, 22, 22);
        Label("ENTRANCE", 50, 240, Ink, map, 6);

        Animated(stations, StationKind.Washer, "WASHER", "washer", 80, 72, 33, 36);
        Animated(stations, StationKind.Washer, "WASHER", "washer", 124, 72, 33, 36);
        Animated(stations, StationKind.Dryer, "DRYER", "dryer", 168, 72, 33, 36);
        Add(stations, StationKind.DryClean, "DRY CLEAN", "DryClean", 212, 72, 32, 34);
        Animated(stations, StationKind.HandWash, "HAND WASH", "washbasin", 261, 76, 37, 29);

        var sort = Add(stations, StationKind.Sort, "SORT", "Table", 128, 131, 92, 25);
        Prop(sort, "Unsorted basket", "basket_half_01", 96, 129, 18, 18);
        Prop(sort, "Red T-shirt", "t_shirt_red_01", 124, 128, 14, 14);
        Prop(sort, "Blue trousers", "trousers_blue_01", 149, 129, 14, 15);
        Add(stations, StationKind.Basket, "BASKET", "basket_empty_01", 180, 129, 17, 16,
            showLabel: false);

        var stain = Add(stations, StationKind.Stain, "STAIN TREAT", "Stain", 293, 111, 39, 25);
        Prop(stain, "Treatment supplies", "Supplies", 293, 107, 31, 15);
        Add(stations, StationKind.Iron, "IRON", "Iron", 289, 179, 38, 31);
        var pack = Add(stations, StationKind.Pack, "FOLD & PACK", "Pack", 215, 208, 59, 25);
        Prop(pack, "Garment for folding", "sweater_green_01", 201, 206, 16, 16);
        Prop(pack, "Packing carton", "Box", 227, 206, 17, 14);
        Add(stations, StationKind.Basket, "BASKET", "basket_empty_01", 168, 205, 21, 19,
            showLabel: false);

        var rack = Add(stations, StationKind.AirDry, "DRYING RACK", "line_long", 405, 104, 83, 30);
        Prop(rack, "Blue shirt on line", "button_down_blue_01", 385, 104, 14, 14);
        Prop(rack, "Red shirt on line", "t_shirt_red_01", 405, 105, 14, 14);
        Prop(rack, "Trousers on line", "trousers_blue_01", 424, 105, 12, 15);
        Add(stations, StationKind.AirDry, "DRYING RACK", "line_long", 405, 188, 83, 30);
        Add(stations, StationKind.Basket, "BASKET", "basket_empty_01", 430, 148, 19, 19, showLabel: false);
        Add(stations, StationKind.Basket, "BASKET", "basket_empty_01", 389, 222, 21, 19, showLabel: false);

        Label("OVERWASHED", 53, 13, new Color32(255, 198, 81, 255), ui, 9);
        Label("LAUNDRY WORKSHOP", 239, 13, Cream, ui, 8);
        Label("OUTDOOR DRYING", 400, 26, Cream, ui, 7);
        var game = new GameObject("Laundry Workflow", typeof(LaundryGame)).GetComponent<LaundryGame>();
        game.SceneCamera = camera;
        game.Stations = Stations.ToArray();
        game.OrderText = Label("NEXT ORDER: DROP OFF", 237, 27, Cream, ui, 7);
        game.DeliveredText = Label("DELIVERED 0", 429, 12, Cream, ui, 8);
        game.StatusText = Label("Click DROP OFF to receive a garment.", 239, 263, Cream, ui, 7);
        game.HeldBasket = Place("Held basket", "basket_empty_01", 115, 22, 13, 13, ui, 2);
        game.HeldBasket.enabled = false;
        Stations[0].ShowReady(true);

        EditorSceneManager.SaveScene(scene, ScenePath);
        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
        Selection.activeObject = stations.gameObject;
        if (SceneView.lastActiveSceneView != null)
        {
            SceneView.lastActiveSceneView.in2DMode = true;
            SceneView.lastActiveSceneView.LookAtDirect(Vector3.zero, Quaternion.identity, 19);
        }
        AssetDatabase.SaveAssets();
        Debug.Log($"OVERWASHED SCENE BUILT: {Stations.Count} interactive objects.");
    }

    internal static Transform PlaceMapLayers(Transform environment)
    {
        var layers = new GameObject("Map Layers").transform;
        AddMapLayer(layers, "Background", "Map_Backdrop", -10, 240, 135);
        AddMapLayer(layers, "Outdoor Ground", "Map_OutdoorGround", -9, 401, 142);
        AddMapLayer(layers, "Indoor Floor", "Map_IndoorFloor", -8, 182.5f, 150.5f);
        var road = AddMapGroup(layers, "Road and Curb");
        AddMapLayer(road, "North Road", "Map_Road_North", -7, 401, 48.5f);
        AddMapLayer(road, "East Road", "Map_Road_East", -7, 461.5f, 154.5f);
        AddMapLayer(layers, "Yard Details", "Map_YardDetails", -6, 394.5f, 158.5f);
        var walls = AddMapGroup(layers, "Walls and Doorway");
        AddMapLayer(walls, "Back Wall", "Map_Walls_North", -5, 168.5f, 44.5f);
        AddMapLayer(walls, "Side Wall Above Door", "Map_Walls_UpperSide", -5, 328.5f, 90.5f);
        AddMapLayer(walls, "Side Wall Below Door", "Map_Walls_LowerSide", -5, 328.5f, 198);
        AddMapLayer(walls, "Front Wall and Entrance", "Map_Walls_Front", -5, 169.5f, 248.5f);
        layers.SetParent(environment, false);
        return layers;
    }

    private static Transform AddMapGroup(Transform layers, string name)
    {
        var group = new GameObject(name).transform;
        group.SetParent(layers, false);
        return group;
    }

    private static void AddMapLayer(Transform layers, string name, string spriteName, int order,
        float centerX, float centerY)
    {
        var importer = (TextureImporter)AssetImporter.GetAtPath(Art + spriteName + ".png");
        if (importer.textureType != TextureImporterType.Sprite ||
            importer.spriteImportMode != SpriteImportMode.Single ||
            importer.spritePixelsPerUnit != PixelsPerUnit ||
            importer.filterMode != FilterMode.Point ||
            importer.mipmapEnabled ||
            importer.textureCompression != TextureImporterCompression.Uncompressed)
        {
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spritePixelsPerUnit = PixelsPerUnit;
            importer.filterMode = FilterMode.Point;
            importer.mipmapEnabled = false;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.SaveAndReimport();
        }
        var renderer = new GameObject(name, typeof(SpriteRenderer)).GetComponent<SpriteRenderer>();
        renderer.sprite = Load(spriteName);
        renderer.sortingOrder = order;
        renderer.transform.SetParent(layers, false);
        renderer.transform.localPosition = World(centerX, centerY);
    }

    private static LaundryStation Add(Transform parent, StationKind kind, string title, string art,
        float x, float y, float width, float height, bool showLabel = true)
    {
        var sprite = Place(title, art, x, y, width, height, parent, 1);
        var station = sprite.gameObject.AddComponent<LaundryStation>();
        station.Kind = kind;
        station.DisplayName = title;
        var hit = station.gameObject.AddComponent<BoxCollider2D>();
        Vector2 natural = sprite.sprite.bounds.size;
        hit.size = natural;
        if (kind == StationKind.Sort)
            hit.size = new Vector2(natural.x * 0.8f, natural.y);
        station.Indicator = Place("Ready marker", "t_shirt_gold_01", x, y - height / 2 - 3,
            8, 8, sprite.transform, 3);
        station.Indicator.enabled = false;
        if (showLabel)
            Label(title, x, y + height / 2 + 5, Ink, sprite.transform, 6);
        Stations.Add(station);
        return station;
    }

    private static void Animated(Transform parent, StationKind kind, string title, string art,
        float x, float y, float width, float height)
    {
        var station = Add(parent, kind, title, art + "_01", x, y, width, height);
        station.WorkingFrames = new Sprite[4];
        for (int index = 0; index < 4; index++)
            station.WorkingFrames[index] = Load(art + "_" + (index + 1).ToString("00"));
    }

    private static void Prop(LaundryStation owner, string title, string art, float x, float y,
        float width, float height) => Place(title, art, x, y, width, height, owner.transform, 2);

    private static Vector3 World(float x, float y) =>
        new Vector3((x - 240f) / PixelsPerUnit, (135f - y) / PixelsPerUnit, 0);

    private static Sprite Load(string art) => AssetDatabase.LoadAssetAtPath<Sprite>(Art + art + ".png")
        ?? throw new InvalidOperationException("Missing sprite: " + art);

    private static SpriteRenderer Place(string title, string art, float x, float y, float width,
        float height, Transform parent, int sortOrder = 0)
    {
        var result = new GameObject(title, typeof(SpriteRenderer)).GetComponent<SpriteRenderer>();
        result.sprite = Load(art);
        result.sortingOrder = sortOrder;
        result.transform.position = World(x, y);
        Vector2 spriteSize = result.sprite.bounds.size * PixelsPerUnit;
        float factor = Mathf.Min(width / spriteSize.x, height / spriteSize.y);
        result.transform.localScale = Vector3.one * factor;
        result.transform.SetParent(parent, true);
        return result;
    }

    private static TextMesh Label(string value, float x, float y, Color color, Transform parent, int size)
    {
        var result = new GameObject(value, typeof(TextMesh)).GetComponent<TextMesh>();
        result.transform.position = World(x, y);
        result.font = Resources.GetBuiltinResource<Font>("Arial.ttf");
        result.GetComponent<MeshRenderer>().sharedMaterial = result.font.material;
        result.GetComponent<MeshRenderer>().sortingOrder = 5;
        result.text = value;
        result.anchor = TextAnchor.MiddleCenter;
        result.alignment = TextAlignment.Center;
        result.color = color;
        result.fontSize = size * 4;
        result.characterSize = 0.1525f;
        result.transform.SetParent(parent, true);
        return result;
    }
}





