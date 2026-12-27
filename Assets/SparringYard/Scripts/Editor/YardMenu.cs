using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

public static class YardMenu
{
    const string Art = "Assets/SparringYard/Art";

    [MenuItem("Sparring Yard/Build Test Scene")]
    public static void Build()
    {
        MakeSprites();

        foreach (var old in Object.FindObjectsOfType<TopDownWalker>())
            Object.DestroyImmediate(old.gameObject);
        foreach (var old in Object.FindObjectsOfType<PracticeDummy>())
            Object.DestroyImmediate(old.gameObject);

        var ground = new GameObject("Yard");
        var groundRenderer = ground.AddComponent<SpriteRenderer>();
        groundRenderer.sprite = Load("ground");
        groundRenderer.drawMode = SpriteDrawMode.Simple;
        ground.transform.localScale = new Vector3(8f, 8f, 1f);
        groundRenderer.sortingOrder = -10;

        var player = new GameObject("Swordsman");
        player.transform.position = new Vector3(-1.4f, -0.2f, 0f);
        var visual = new GameObject("Visual");
        visual.transform.SetParent(player.transform, false);
        var body = visual.AddComponent<SpriteRenderer>();
        body.sortingOrder = 2;
        var walker = player.AddComponent<TopDownWalker>();
        walker.down = Row("down");
        walker.left = Row("left");
        walker.right = Row("right");
        walker.up = Row("up");
        body.sprite = walker.down.Length > 0 ? walker.down[0] : null;
        var swing = player.AddComponent<SwordSwing>();
        swing.slashFrames = Row("slash");

        var dummy = new GameObject("Dummy");
        dummy.transform.position = new Vector3(1.5f, 0.15f, 0f);
        var dummyRenderer = dummy.AddComponent<SpriteRenderer>();
        dummyRenderer.sortingOrder = 1;
        var practice = dummy.AddComponent<PracticeDummy>();
        practice.frames = Row("dummy");
        dummyRenderer.sprite = practice.frames.Length > 0 ? practice.frames[0] : null;
        dummy.AddComponent<CircleCollider2D>().radius = 0.35f;

        Camera cam = Camera.main;
        if (cam == null)
        {
            var camGo = new GameObject("Main Camera");
            cam = camGo.AddComponent<Camera>();
            camGo.tag = "MainCamera";
        }
        cam.orthographic = true;
        cam.orthographicSize = 4.2f;
        cam.transform.position = new Vector3(0f, 0f, -10f);
        cam.backgroundColor = new Color(0.11f, 0.086f, 0.07f);
        cam.clearFlags = CameraClearFlags.SolidColor;

        Selection.activeGameObject = player;
        Debug.Log("Sparring yard is in the scene. Press Play, then walk with WASD and swing with Space or click.");
    }

    static void MakeSprites()
    {
        foreach (string guid in AssetDatabase.FindAssets("t:Texture2D", new[] { Art }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null) continue;
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = false;
            importer.spritePixelsPerUnit = 100;
            importer.SaveAndReimport();
        }
    }

    static Sprite Load(string name)
    {
        return AssetDatabase.LoadAssetAtPath<Sprite>(Art + "/" + name + ".png")
            ?? AssetDatabase.LoadAssetAtPath<Sprite>(Art + "/" + name + ".jpg");
    }

    static Sprite[] Row(string prefix)
    {
        var list = new List<Sprite>();
        for (int i = 1; i <= 4; i++)
        {
            Sprite sprite = Load(prefix + "-" + i);
            if (sprite != null) list.Add(sprite);
        }
        return list.ToArray();
    }
}
