using System.Collections.Generic;
using System.Linq;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

public static partial class LabyrinthBauen
{
    public class AltesHaus
    {
        public Mesh netz;
        public Material[] stoffe;
        public float radius, hoehe, rundheit;
        public string name;
    }

    static readonly List<AltesHaus> altbestand = new List<AltesHaus>();

    public static List<AltesHaus> AlteBauten(Scene alt)
    {
        var filter = alt.GetRootGameObjects().SelectMany(w => w.GetComponentsInChildren<MeshFilter>(true))
            .Where(m => m.sharedMesh != null && m.name.StartsWith("Viertel_") && !m.name.Contains("Strasse")).ToList();
        var teile = new List<(MeshFilter mf, int sub, List<int> tris, Vector3[] welt, Bounds b)>();
        foreach (var mf in filter)
        {
            var mesh = mf.sharedMesh;
            var welt = mesh.vertices.Select(v => mf.transform.TransformPoint(v)).ToArray();
            var ort = new Dictionary<Vector3Int, int>();
            var eltern = new int[welt.Length];
            int Wurzel(int i)
            {
                while (eltern[i] != i) i = eltern[i] = eltern[eltern[i]];
                return i;
            }
            for (int i = 0; i < welt.Length; i++)
            {
                var k = Vector3Int.RoundToInt(welt[i] * 20f);
                eltern[i] = ort.TryGetValue(k, out int j) ? j : i;
                if (eltern[i] == i) ort[k] = i;
            }
            var subtris = new List<int[]>();
            for (int s = 0; s < mesh.subMeshCount; s++)
            {
                var t = mesh.GetTriangles(s);
                subtris.Add(t);
                for (int i = 0; i < t.Length; i += 3)
                {
                    eltern[Wurzel(t[i + 1])] = Wurzel(t[i]);
                    eltern[Wurzel(t[i + 2])] = Wurzel(t[i]);
                }
            }
            var gruppen = new Dictionary<(int, int), List<int>>();
            for (int s = 0; s < subtris.Count; s++)
            {
                var t = subtris[s];
                for (int i = 0; i < t.Length; i += 3)
                {
                    var key = (Wurzel(t[i]), s);
                    if (!gruppen.TryGetValue(key, out var l)) gruppen[key] = l = new List<int>();
                    l.Add(t[i]); l.Add(t[i + 1]); l.Add(t[i + 2]);
                }
            }
            foreach (var g in gruppen)
            {
                var b = new Bounds(welt[g.Value[0]], Vector3.zero);
                foreach (int i in g.Value) b.Encapsulate(welt[i]);
                teile.Add((mf, g.Key.Item2, g.Value, welt, b));
            }
        }

        var tuerme = teile.Where(t => t.b.size.y > 18f && t.b.size.x > 9f && t.b.size.z > 9f && t.b.size.x < 90f && t.b.size.z < 90f && Mathf.Min(t.b.size.x, t.b.size.z) / Mathf.Max(t.b.size.x, t.b.size.z) > 0.7f)
            .Where(t =>
            {
                float achse = 0f, schraeg = 0f;
                foreach (int i in t.tris)
                {
                    float x = (t.welt[i].x - t.b.center.x) / t.b.extents.x, z = (t.welt[i].z - t.b.center.z) / t.b.extents.z;
                    achse = Mathf.Max(achse, Mathf.Max(Mathf.Abs(x), Mathf.Abs(z)));
                    schraeg = Mathf.Max(schraeg, (Mathf.Abs(x) + Mathf.Abs(z)) * 0.7071f);
                }
                return schraeg / Mathf.Max(achse, 0.01f) < 1.09f;
            })
            .OrderByDescending(t => t.b.size.y * t.b.size.x).ToList();

        var funde = new List<AltesHaus>();
        var belegt = new List<Bounds>();
        var gesehen = new HashSet<(int, int, int)>();
        foreach (var turm in tuerme)
        {
            if (funde.Count >= 14) break;
            var m = turm.b.center;
            float r = Mathf.Max(turm.b.extents.x, turm.b.extents.z);
            if (belegt.Any(o => Vector2.Distance(new Vector2(o.center.x, o.center.z), new Vector2(m.x, m.z)) < o.extents.x + r)) continue;
            var marke = (Mathf.RoundToInt(turm.b.size.x / 3f), Mathf.RoundToInt(turm.b.size.y / 8f), Mathf.RoundToInt(turm.b.size.z / 3f));
            if (!gesehen.Add(marke)) continue;
            belegt.Add(turm.b);

            var dazu = teile.Where(t => Vector2.Distance(new Vector2(t.b.center.x, t.b.center.z), new Vector2(m.x, m.z)) < r && t.b.extents.x < r * 1.35f && t.b.extents.z < r * 1.35f && t.b.min.y > turm.b.min.y - 25f).ToList();
            var alle = dazu[0].b;
            foreach (var t in dazu) alle.Encapsulate(t.b);
            var fuss = new Vector3(m.x, alle.min.y, m.z);

            var punkte = new List<Vector3>();
            var normalen = new List<Vector3>();
            var uvs = new List<Vector2>();
            var dreiecke = new Dictionary<Material, List<int>>();
            foreach (var t in dazu)
            {
                var quelle = t.mf.sharedMesh;
                var n = quelle.normals;
                var uv = quelle.uv;
                var drehung = t.mf.transform.worldToLocalMatrix.transpose;
                bool gespiegelt = t.mf.transform.localToWorldMatrix.determinant < 0f;
                var liste = t.mf.GetComponent<Renderer>().sharedMaterials;
                var stoff = liste[Mathf.Min(t.sub, liste.Length - 1)];
                if (!dreiecke.TryGetValue(stoff, out var ziel)) dreiecke[stoff] = ziel = new List<int>();
                var neu = new Dictionary<int, int>();
                for (int i = 0; i < t.tris.Count; i += 3)
                {
                    var ecken = new int[3];
                    for (int k = 0; k < 3; k++)
                    {
                        int quellindex = t.tris[i + k];
                        if (!neu.TryGetValue(quellindex, out int j))
                        {
                            neu[quellindex] = j = punkte.Count;
                            punkte.Add(t.welt[quellindex] - fuss);
                            normalen.Add(n.Length > 0 ? drehung.MultiplyVector(n[quellindex]).normalized : Vector3.up);
                            uvs.Add(uv.Length > 0 ? uv[quellindex] : Vector2.zero);
                        }
                        ecken[k] = j;
                    }
                    ziel.Add(ecken[0]);
                    ziel.Add(ecken[gespiegelt ? 2 : 1]);
                    ziel.Add(ecken[gespiegelt ? 1 : 2]);
                }
            }
            var fertig = new Mesh { name = "Altbau_" + funde.Count, indexFormat = IndexFormat.UInt32 };
            fertig.SetVertices(punkte);
            fertig.SetNormals(normalen);
            fertig.SetUVs(0, uvs);
            fertig.subMeshCount = dreiecke.Count;
            var stoffe = dreiecke.Keys.ToArray();
            for (int i = 0; i < stoffe.Length; i++) fertig.SetTriangles(dreiecke[stoffe[i]], i);
            fertig.RecalculateBounds();
            funde.Add(new AltesHaus { netz = fertig, stoffe = stoffe, radius = Mathf.Max(alle.extents.x, alle.extents.z), hoehe = alle.size.y, rundheit = 1f, name = turm.mf.name });
        }
        return funde;
    }

    static List<AltesHaus> AlteRunde()
    {
        var wahl = altbestand.Where((h, i) => i != 2 && i != 3 && i != 5 && i != 7).ToList();
        foreach (var h in wahl) alleNetze.Add(h.netz);
        return wahl;
    }

    static void Altbau(AltesHaus haus, Vector2 mitte, float r, float sockel, float hoehe)
    {
        var go = new GameObject("Altbau");
        go.transform.SetParent(sperren.parent, false);
        float hoch = Mathf.Clamp(hoehe * 1.4f / Mathf.Max(haus.hoehe, 1f), 0.25f, 1.1f);
        float breit = Mathf.Min(r / Mathf.Max(haus.radius, 1f), hoch * 2.2f);
        go.transform.position = O(mitte, sockel);
        go.transform.localScale = new Vector3(breit, hoch, breit);
        go.AddComponent<MeshFilter>().sharedMesh = haus.netz;
        go.AddComponent<MeshRenderer>().sharedMaterials = haus.stoffe;
    }
}
