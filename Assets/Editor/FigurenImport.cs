using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

public static class FigurenImport
{
    public const string Ordner = "Assets/Spiel/Figuren";

    public static readonly string[] Modelle =
    {
        Ordner + "/Frau/Frau.fbx",
        Ordner + "/Terrorist/Terrorist.fbx",
        Ordner + "/Nonne/Nonne_rig.fbx"
    };

    [MenuItem("Spiel/Figuren importieren")]
    public static void Los()
    {
        AssetDatabase.Refresh();
        var bericht = new StringBuilder();
        foreach (var pfad in Modelle)
        {
            var imp = AssetImporter.GetAtPath(pfad) as ModelImporter;
            if (imp == null)
            {
                bericht.AppendLine("FEHLT " + pfad);
                continue;
            }
            imp.animationType = ModelImporterAnimationType.Human;
            imp.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            imp.importAnimation = false;
            if (pfad.Contains("Terrorist")) imp.globalScale = 0.0219f;
            imp.isReadable = false;
            imp.meshCompression = ModelImporterMeshCompression.Off;
            imp.optimizeMeshPolygons = true;
            imp.optimizeMeshVertices = true;
            imp.SaveAndReimport();
            Berichten(pfad, bericht);
        }
        Debug.Log("Spiel: Figurenimport\n" + bericht);
    }

    public static void Sonstige()
    {
        var b = new StringBuilder();
        foreach (var pfad in new[] { "Assets/neu/r.e.p.o_realistic_character_free_download.glb", "Assets/neu/the-noble-craftsman/source/522c4a354ac04bef977b09b11f785f9b.fbx.fbx" })
        {
            var modell = AssetDatabase.LoadAssetAtPath<GameObject>(pfad);
            b.AppendLine(pfad + " " + (modell != null));
            if (modell == null) continue;
            foreach (var c in AssetDatabase.LoadAllAssetsAtPath(pfad).OfType<AnimationClip>()) b.AppendLine("  Clip " + c.name + " " + c.length.ToString("F2") + " loop=" + c.isLooping);
            var a = modell.GetComponentInChildren<Animator>(true);
            b.AppendLine("  Animator " + (a != null) + " Anim " + (modell.GetComponentInChildren<Animation>(true) != null) + " Controller " + (a != null && a.runtimeAnimatorController != null ? a.runtimeAnimatorController.name : "keiner"));
            var grenzen = new Bounds(); bool erste = true;
            foreach (var r in modell.GetComponentsInChildren<Renderer>(true))
            {
                if (erste) { grenzen = r.bounds; erste = false; } else grenzen.Encapsulate(r.bounds);
                foreach (var m in r.sharedMaterials) b.AppendLine("  Stoff " + r.name + " " + (m != null ? m.name + " " + m.shader.name + " " + (m.HasProperty("_BaseMap") && m.GetTexture("_BaseMap") != null ? m.GetTexture("_BaseMap").name : "keine") : "null"));
            }
            b.AppendLine("  Grenzen " + grenzen.center.ToString("F2") + " " + grenzen.size.ToString("F2"));
        }
        Debug.Log("Spiel: Sonstige\n" + b);
    }

    static void Berichten(string pfad, StringBuilder b)
    {
        var modell = AssetDatabase.LoadAssetAtPath<GameObject>(pfad);
        var avatar = AssetDatabase.LoadAllAssetsAtPath(pfad).OfType<Avatar>().FirstOrDefault();
        b.AppendLine(pfad + " Avatar " + (avatar != null ? "gueltig=" + avatar.isValid + " human=" + avatar.isHuman : "keiner"));
        if (modell == null) return;
        var haut = modell.GetComponentsInChildren<SkinnedMeshRenderer>(true);
        var grenzen = new Bounds();
        bool erste = true;
        int dreiecke = 0;
        foreach (var r in haut)
        {
            if (erste) { grenzen = r.bounds; erste = false; } else grenzen.Encapsulate(r.bounds);
            if (r.sharedMesh != null) { dreiecke += r.sharedMesh.triangles.Length / 3; b.AppendLine("    Netz " + r.name + " " + r.sharedMesh.bounds.size.ToString("F2")); }
        }
        b.AppendLine("  Haut " + haut.Length + " Dreiecke " + dreiecke + " Grenzen " + grenzen.center.ToString("F2") + " " + grenzen.size.ToString("F2") + " Skalierung " + modell.transform.localScale);
        foreach (var r in haut)
            foreach (var m in r.sharedMaterials)
            {
                var tex = m != null && m.HasProperty("_BaseMap") ? m.GetTexture("_BaseMap") : null;
                b.AppendLine("  Stoff " + (m != null ? m.name + " " + m.shader.name : "null") + " Textur " + (tex != null ? tex.name : "keine"));
            }
    }
}
