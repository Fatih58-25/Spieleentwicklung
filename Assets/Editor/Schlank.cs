#if UNITY_EDITOR
using System.Linq;
using UnityEditor;
using UnityEngine;

public static class Schlank
{
    [MenuItem("Spiel/16 Texturen fuer schwaechere PCs verkleinern")]
    public static void Texturen()
    {
        var szenen = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
        int geaendert = 0;
        var pfade = AssetDatabase.GetDependencies(szenen, true);
        try
        {
            AssetDatabase.StartAssetEditing();
            foreach (var pfad in pfade)
            {
                if (!pfad.StartsWith("Assets/") || !(AssetImporter.GetAtPath(pfad) is TextureImporter imp)) continue;
                if (imp.textureShape != TextureImporterShape.Texture2D) continue;
                int grenze = pfad.StartsWith("Assets/Adventure_Character/") ? 2048 : 1024;
                bool roh = imp.textureCompression == TextureImporterCompression.Uncompressed;
                imp.GetSourceTextureWidthAndHeight(out int breite, out int hoehe);
                bool zuGross = Mathf.Min(imp.maxTextureSize, Mathf.Max(breite, hoehe)) > grenze;
                if (!zuGross && !roh) continue;
                if (zuGross) imp.maxTextureSize = grenze;
                if (roh) imp.textureCompression = TextureImporterCompression.Compressed;
                imp.SaveAndReimport();
                geaendert++;
            }
        }
        finally
        {
            AssetDatabase.StopAssetEditing();
        }
        AssetDatabase.SaveAssets();
        Debug.Log("Spiel: " + geaendert + " Bilddateien verkleinert.");
    }
}
#endif
