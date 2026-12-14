#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

public static class Leicht
{
    const string Ordner = "Assets/Leicht/";
    const string Dorf = "Assets/Scenes/Vida.prefab";
    static readonly Dictionary<Mesh, Mesh> ersatz = new Dictionary<Mesh, Mesh>();
    static readonly Dictionary<string, Mesh[]> vorrat = new Dictionary<string, Mesh[]>();
    static readonly Dictionary<Mesh, Material[]> stoffe = new Dictionary<Mesh, Material[]>();
    static readonly Dictionary<string, Dictionary<string, Material>> nachName = new Dictionary<string, Dictionary<string, Material>>();
    static bool originale;

    public static void Vergessen()
    {
        ersatz.Clear();
        vorrat.Clear();
        stoffe.Clear();
        nachName.Clear();
    }

    public static Mesh Fuer(Mesh alt)
    {
        if (alt == null) return null;
        if (!ersatz.TryGetValue(alt, out var neu)) ersatz[alt] = neu = Suchen(alt);
        return neu;
    }

    static Mesh Suchen(Mesh alt)
    {
        string pfad = AssetDatabase.GetAssetPath(alt);
        if (string.IsNullOrEmpty(pfad) || pfad.StartsWith(Ordner) || !pfad.EndsWith(".glb") && !pfad.EndsWith(".obj")) return alt;
        if (originale && Dreiecke(alt) < 20000) return alt;
        string datei = Kopie(pfad);
        if (!vorrat.TryGetValue(datei, out var liste)) vorrat[datei] = liste = Laden(datei);
        var passend = liste.Where(m => !originale && stoffe.ContainsKey(m) || m.subMeshCount == alt.subMeshCount)
            .OrderBy(m => Abweichung(alt.bounds, m.bounds) - (m.name == alt.name ? 0.01f : 0f)).FirstOrDefault();
        if (passend == null || Abweichung(alt.bounds, passend.bounds) >= 0.12f) return alt;
        return Dreiecke(passend) < Dreiecke(alt) || stoffe.ContainsKey(passend) && Dreiecke(passend) <= Dreiecke(alt) * 1.05f ? passend : alt;
    }

    static string Kopie(string pfad)
    {
        string stamm = Ordner + Path.GetFileNameWithoutExtension(pfad);
        return File.Exists(stamm + ".gltf") ? stamm + ".gltf" : stamm + ".glb";
    }

    static Dictionary<string, Material> Namen(Mesh alt)
    {
        string pfad = alt == null ? null : AssetDatabase.GetAssetPath(alt);
        if (string.IsNullOrEmpty(pfad) || pfad.StartsWith(Ordner) || !pfad.EndsWith(".glb")) return null;
        string datei = Kopie(pfad);
        if (nachName.TryGetValue(datei, out var liste)) return liste;
        nachName[datei] = liste = new Dictionary<string, Material>();
        var vorlage = datei.EndsWith(".gltf") ? AssetDatabase.LoadAssetAtPath<GameObject>(datei) : null;
        if (vorlage != null)
            foreach (var m in vorlage.GetComponentsInChildren<MeshRenderer>(true).SelectMany(r => r.sharedMaterials))
                if (m != null) liste[m.name] = m;
        return liste;
    }

    static Mesh[] Laden(string datei)
    {
        var vorlage = AssetDatabase.LoadAssetAtPath<GameObject>(datei);
        if (vorlage != null)
            foreach (var f in vorlage.GetComponentsInChildren<MeshFilter>(true))
            {
                var r = f.GetComponent<MeshRenderer>();
                if (f.sharedMesh == null || r == null) continue;
                if (r.sharedMaterials.Any(m => m != null && m.GetTexturePropertyNames().Any(n => m.GetTexture(n) != null))) stoffe[f.sharedMesh] = r.sharedMaterials;
            }
        return AssetDatabase.LoadAllAssetsAtPath(datei).OfType<Mesh>().ToArray();
    }

    static float Abweichung(Bounds a, Bounds b) => (Vector3.Distance(a.center, b.center) + Vector3.Distance(a.size, b.size)) / Mathf.Max(a.size.magnitude, 1e-5f);

    static long Dreiecke(Mesh m)
    {
        long n = 0;
        for (int i = 0; i < m.subMeshCount; i++) n += m.GetIndexCount(i) / 3;
        return n;
    }

    public static long Zaehlen(GameObject go)
    {
        return go.GetComponentsInChildren<MeshFilter>(true).Where(f => f.sharedMesh != null).Sum(f => Dreiecke(f.sharedMesh));
    }

    public static void Ersetzen(GameObject go)
    {
        foreach (var f in go.GetComponentsInChildren<MeshFilter>(true))
        {
            var neu = Fuer(f.sharedMesh);
            var namen = originale ? null : Namen(f.sharedMesh);
            if (neu == f.sharedMesh)
            {
                var alter = f.GetComponent<MeshRenderer>();
                if (alter == null || namen == null || namen.Count == 0) continue;
                alter.sharedMaterials = alter.sharedMaterials.Select(m => m != null && namen.TryGetValue(m.name, out var k) ? k : m).ToArray();
                if (PrefabUtility.IsPartOfPrefabInstance(alter)) PrefabUtility.RecordPrefabInstancePropertyModifications(alter);
                continue;
            }
            f.sharedMesh = neu;
            if (PrefabUtility.IsPartOfPrefabInstance(f)) PrefabUtility.RecordPrefabInstancePropertyModifications(f);
            var r = f.GetComponent<MeshRenderer>();
            if (r == null || !stoffe.TryGetValue(neu, out var neue)) continue;
            if (originale)
            {
                var alte = r.sharedMaterials;
                neue = neue.Select(k => alte.FirstOrDefault(m => m != null && k != null && m.name == k.name)).ToArray();
                if (neue.Any(m => m == null) || neue.Length != alte.Length) continue;
            }
            r.sharedMaterials = neue;
            if (PrefabUtility.IsPartOfPrefabInstance(r)) PrefabUtility.RecordPrefabInstancePropertyModifications(r);
        }
        foreach (var k in go.GetComponentsInChildren<MeshCollider>(true))
        {
            var neu = Fuer(k.sharedMesh);
            if (neu == k.sharedMesh) continue;
            k.sharedMesh = neu;
            if (PrefabUtility.IsPartOfPrefabInstance(k)) PrefabUtility.RecordPrefabInstancePropertyModifications(k);
        }
    }

    [MenuItem("Spiel/15 Startdorf leichter machen")]
    public static void Startdorf()
    {
        Vergessen();
        originale = true;
        var inhalt = PrefabUtility.LoadPrefabContents(Dorf);
        long vorher = Zaehlen(inhalt);
        Ersetzen(inhalt);
        long nachher = Zaehlen(inhalt);
        PrefabUtility.SaveAsPrefabAsset(inhalt, Dorf);
        foreach (var gruppe in inhalt.GetComponentsInChildren<MeshFilter>(true).Where(f => f.sharedMesh != null)
                     .GroupBy(f => AssetDatabase.GetAssetPath(f.sharedMesh)).OrderByDescending(g => g.Sum(f => Dreiecke(f.sharedMesh))).Take(8))
            Debug.Log("Spiel: Dorf Rest " + gruppe.Sum(f => Dreiecke(f.sharedMesh)) + " " + gruppe.Key);
        PrefabUtility.UnloadPrefabContents(inhalt);
        AssetDatabase.SaveAssets();
        originale = false;
        Vergessen();
        Debug.Log("Spiel: Startdorf von " + vorher + " auf " + nachher + " Dreiecke.");
    }
}
#endif
