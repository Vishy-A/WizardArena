using System.IO;
using UnityEditor;
using UnityEngine;

public static class CrosshairRingGenerator
{
    [MenuItem("Tools/WizardArena/Generate Crosshair Ring Sprite")]
    public static void GenerateRingSprite()
    {
        int size = 64;
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.filterMode = FilterMode.Bilinear;

        float center = (size - 1) * 0.5f;
        float outerRadius = size * 0.44f;
        float innerRadius = size * 0.30f;

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dist = Vector2.Distance(new Vector2(x, y), new Vector2(center, center));
                bool inRing = dist <= outerRadius && dist >= innerRadius;
                tex.SetPixel(x, y, inRing ? Color.white : new Color(1f, 1f, 1f, 0f));
            }
        }

        tex.Apply();

        string dirPath = "Assets/UI";
        if (!Directory.Exists(dirPath))
        {
            Directory.CreateDirectory(dirPath);
        }

        string filePath = Path.Combine(dirPath, "CrosshairRing.png");
        File.WriteAllBytes(filePath, tex.EncodeToPNG());
        AssetDatabase.Refresh();

        TextureImporter importer = AssetImporter.GetAtPath(filePath) as TextureImporter;
        if (importer != null)
        {
            importer.textureType = TextureImporterType.Sprite;
            importer.alphaIsTransparency = true;
            importer.SaveAndReimport();
        }

        Debug.Log("Generated Assets/UI/CrosshairRing.png");
    }
}