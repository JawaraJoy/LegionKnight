#if UNITY_EDITOR
using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Rush.Editor
{
    public sealed class MinionPlatformSpriteExporter
    {
        private const int c_Size = 1024;
        private const int c_Left = 92;
        private const int c_Bottom = 365;
        private const int c_Width = 840;
        private const int c_Height = 269;
        private const int c_Bevel = 36;

        public void Export(string source, string destination)
        {
            var input = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            ImageConversion.LoadImage(input, File.ReadAllBytes(source));
            Color32[] pixels = input.GetPixels32();
            int width = input.width, height = input.height;
            int left = width, right = -1, bottom = height, top = -1;
            for (int y = 0; y < height; y++)
                for (int x = 0; x < width; x++)
                    if (pixels[y * width + x].a >= 128)
                    {
                        left = Math.Min(left, x); right = Math.Max(right, x);
                        bottom = Math.Min(bottom, y); top = Math.Max(top, y);
                    }
            if (right <= left || top <= bottom || pixels[0].a != 0)
                throw new InvalidOperationException("Expected a transparent isolated platform: " + source);
            double sumX = 0, sumWeight = 0;
            int crystalBottom = top - (top - bottom) / 5;
            for (int y = crystalBottom; y <= top; y++)
                for (int x = left; x <= right; x++)
                {
                    Color32 p = pixels[y * width + x];
                    if (p.a < 128 || p.g < p.r * 1.15f || p.b < p.r * 1.15f || p.g < 115) continue;
                    double weight = Math.Min(p.g, p.b) - p.r;
                    sumX += x * weight; sumWeight += weight;
                }
            if (sumWeight == 0) throw new InvalidOperationException("Missing Perfect crystal: " + source);
            float center = (float)(sumX / sumWeight);
            var output = new Texture2D(c_Size, c_Size, TextureFormat.RGBA32, false);
            var result = new Color32[c_Size * c_Size];
            for (int x = 0; x < c_Width; x++)
            {
                float u = x / (float)(c_Width - 1);
                float sx = u <= .5f ? Mathf.Lerp(left, center, u * 2f) : Mathf.Lerp(center, right, (u - .5f) * 2f);
                int ix = Mathf.Clamp(Mathf.RoundToInt(sx), left, right);
                int low = bottom, high = top;
                bool flat = x >= c_Bevel && x < c_Width - c_Bevel;
                if (flat)
                {
                    while (low < top && pixels[low * width + ix].a < 128) low++;
                    while (high > bottom && pixels[high * width + ix].a < 128) high--;
                }
                for (int y = 0; y < c_Height; y++)
                {
                    float sy = Mathf.Lerp(low, high, y / (float)(c_Height - 1));
                    Color32 color = input.GetPixelBilinear((sx + .5f) / width, (sy + .5f) / height);
                    if (flat && (y == 0 || y == c_Height - 1)) color.a = 255;
                    if ((x == 0 || x == c_Width - 1) && color.a >= 64) color.a = Math.Max(color.a, (byte)128);
                    result[(c_Bottom + y) * c_Size + c_Left + x] = color;
                }
            }
            output.SetPixels32(result); output.Apply();
            Directory.CreateDirectory(Path.GetDirectoryName(destination));
            File.WriteAllBytes(destination, ImageConversion.EncodeToPNG(output));
            UnityEngine.Object.DestroyImmediate(input);
            UnityEngine.Object.DestroyImmediate(output);
        }

        public void Import(string path, TextureImporter reference)
        {
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            var settings = new TextureImporterSettings();
            reference.ReadTextureSettings(settings); importer.SetTextureSettings(settings);
            importer.maxTextureSize = reference.maxTextureSize;
            importer.textureCompression = reference.textureCompression;
            importer.compressionQuality = reference.compressionQuality;
            importer.crunchedCompression = reference.crunchedCompression;
            foreach (string platform in new[] { "Android", "Standalone" })
                importer.SetPlatformTextureSettings(reference.GetPlatformTextureSettings(platform));
            importer.spritePixelsPerUnit = 100f;
            importer.spritePivot = new Vector2(.5f, .5f);
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.SaveAndReimport();
        }
    }
}
#endif
