using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

public static class PlanErzeugen
{
    const float Zelle = 0.4f;
    const float Radius = 0.46f;
    const float Stufe = 0.3f;
    const string Ordner = "Assets/Spiel/Anlage/Resources";

    static bool Boden(Vector3 von, float tief, out float y)
    {
        float best = float.MinValue;
        foreach (var d in new[] { Vector3.zero, new Vector3(0.14f, 0f, 0f), new Vector3(-0.14f, 0f, 0f), new Vector3(0f, 0f, 0.14f), new Vector3(0f, 0f, -0.14f) })
            if (Physics.Raycast(von + d, Vector3.down, out var h, tief, ~(1 << 2), QueryTriggerInteraction.Ignore) && h.normal.y > 0.6f && !(h.collider is CharacterController)) best = Mathf.Max(best, h.point.y);
        y = best;
        return best > float.MinValue;
    }

    static bool Frei(Vector3 fuss)
    {
        var unten = fuss + Vector3.up * (Stufe + Radius + 0.02f);
        var oben = fuss + Vector3.up * (2f - Radius);
        return !Physics.OverlapCapsule(unten, oben, Radius, ~(1 << 2), QueryTriggerInteraction.Ignore).Any(c => !(c is CharacterController));
    }

    static List<Vector3> Begehbar(Vector3 start, float tiefste)
    {
        var orte = new List<Vector3>();
        if (!Boden(start + Vector3.up, 4f, out var y0)) throw new Exception("Kein Boden an der Ankunft der Zentrale.");
        orte.Add(new Vector3(start.x, y0, start.z));
        var da = new HashSet<Vector3Int> { new Vector3Int(0, Mathf.RoundToInt(y0 / 1.2f), 0) };
        var zellen = new List<Vector2Int> { Vector2Int.zero };
        for (int i = 0; i < orte.Count && orte.Count < 400000; i++)
        {
            var p = orte[i];
            foreach (var d in new[] { new Vector2Int(1, 0), new Vector2Int(-1, 0), new Vector2Int(0, 1), new Vector2Int(0, -1) })
            {
                var n = zellen[i] + d;
                if (n.magnitude * Zelle > 320f) continue;
                var oben = new Vector3(start.x + n.x * Zelle, p.y + Stufe + 0.06f, start.z + n.y * Zelle);
                if (!Boden(oben, Stufe + 1.3f, out var ny) || ny < tiefste) continue;
                var k = new Vector3Int(n.x, Mathf.RoundToInt(ny / 1.2f), n.y);
                if (da.Contains(k)) continue;
                var q = new Vector3(oben.x, ny, oben.z);
                if (!Frei(q)) continue;
                da.Add(k);
                orte.Add(q);
                zellen.Add(n);
            }
        }
        return orte;
    }

    [MenuItem("Spiel/Plan der Zentrale zeichnen")]
    public static void Zeichnen()
    {
        EditorSceneManager.OpenScene("Assets/Scenes/Labyrinth.unity", OpenSceneMode.Single);
        var anlage = Object.FindFirstObjectByType<Anlage>(FindObjectsInactive.Include);
        if (anlage == null) throw new Exception("Zentrale nicht gefunden.");
        anlage.raum.gameObject.SetActive(true);
        var teile = anlage.raum.GetComponentsInChildren<Transform>(true);
        Transform M(string n) => teile.FirstOrDefault(t => t.name == n);
        foreach (var t in anlage.raum.GetComponentsInChildren<AnlageTuer>(true))
        {
            if (t.blatt != null) t.blatt.position += Vector3.up * t.hub;
            if (t.riegel != null) t.riegel.enabled = false;
        }
        Physics.SyncTransforms();

        var start = M("Anlage_Ankunft").position;
        var orte = Begehbar(start, M("Modell").position.y - 1.5f);
        float minX = orte.Min(p => p.x) - 4f, maxX = orte.Max(p => p.x) + 4f;
        float minZ = orte.Min(p => p.z) - 4f, maxZ = orte.Max(p => p.z) + 4f;
        int breit = Mathf.CeilToInt((maxX - minX) / Zelle), hoch = Mathf.CeilToInt((maxZ - minZ) / Zelle);
        var feld = new bool[breit, hoch];
        foreach (var p in orte)
        {
            int cx = Mathf.FloorToInt((p.x - minX) / Zelle), cz = Mathf.FloorToInt((p.z - minZ) / Zelle);
            for (int dx = -1; dx <= 1; dx++)
                for (int dz = -1; dz <= 1; dz++)
                    if (cx + dx >= 0 && cx + dx < breit && cz + dz >= 0 && cz + dz < hoch) feld[cx + dx, cz + dz] = true;
        }

        const int Pixel = 2;
        var bild = new Texture2D(breit * Pixel, hoch * Pixel, TextureFormat.RGBA32, false);
        var farben = new Color32[bild.width * bild.height];
        var leer = new Color32(10, 16, 28, 255);
        var flur = new Color32(58, 92, 122, 255);
        var rand = new Color32(150, 215, 255, 255);
        for (int x = 0; x < breit; x++)
            for (int z = 0; z < hoch; z++)
            {
                var farbe = leer;
                if (feld[x, z]) farbe = x == 0 || z == 0 || x == breit - 1 || z == hoch - 1 || !feld[x - 1, z] || !feld[x + 1, z] || !feld[x, z - 1] || !feld[x, z + 1] ? rand : flur;
                for (int i = 0; i < Pixel; i++)
                    for (int k = 0; k < Pixel; k++) farben[(z * Pixel + k) * bild.width + x * Pixel + i] = farbe;
            }
        bild.SetPixels32(farben);
        Directory.CreateDirectory(Ordner);
        string pfad = Ordner + "/ZentralePlanBild.png";
        File.WriteAllBytes(pfad, bild.EncodeToPNG());
        AssetDatabase.ImportAsset(pfad);
        var einlesen = (TextureImporter)AssetImporter.GetAtPath(pfad);
        einlesen.mipmapEnabled = false;
        einlesen.wrapMode = TextureWrapMode.Clamp;
        einlesen.npotScale = TextureImporterNPOTScale.None;
        einlesen.maxTextureSize = 2048;
        einlesen.textureCompression = TextureImporterCompression.CompressedHQ;
        einlesen.SaveAndReimport();

        var liste = new List<ZentralePlan.Ort>();
        void Marke(string name, string marke, int rechner = 0)
        {
            var t = M(marke);
            if (t == null) { Debug.Log("Spiel: Marke fehlt " + marke); return; }
            float naechste = orte.Min(p => new Vector2(p.x - t.position.x, p.z - t.position.z).magnitude);
            liste.Add(new ZentralePlan.Ort { name = name, ort = t.position, rechner = rechner });
            Debug.Log("Spiel: Plan " + name + " bei " + t.position.ToString("F1") + " erreichbar bis " + naechste.ToString("F1") + " m");
        }
        Marke("Eingang", "Anlage_Ankunft");
        Marke("Rechner 1", "M_Computer1", 1);
        Marke("Rechner 2", "M_Computer2", 2);
        Marke("Zentralrechner", "M_Meister", 3);
        Marke("Wächter", "M_Boss");
        Marke("Leitstand", "M_Leitstand");
        Marke("Labor", "M_Labor");
        Marke("Kern", "M_KernRaum1");
        Marke("Kern", "M_KernRaum2");

        var meiden = new List<KeyValuePair<Vector3, float>>();
        void Meiden(string marke, float weite)
        {
            var t = M(marke);
            if (t != null) meiden.Add(new KeyValuePair<Vector3, float>(t.position, weite));
        }
        Meiden("Anlage_Ankunft", 32f);
        Meiden("M_Computer1", 9f);
        Meiden("M_Computer2", 9f);
        Meiden("M_Boss", 34f);
        Meiden("M_Meister", 34f);
        Meiden("M_KernRaum1", 8f);
        Meiden("M_KernRaum2", 8f);
        foreach (var t in anlage.raum.GetComponentsInChildren<AnlageTuer>(true)) meiden.Add(new KeyValuePair<Vector3, float>(t.transform.position, 5f));
        foreach (var p in anlage.wachPlaetze) meiden.Add(new KeyValuePair<Vector3, float>(p.position, 12f));

        int Lauf(int x, int z, int dx, int dz)
        {
            int n = 0;
            while (n < 40)
            {
                x += dx;
                z += dz;
                if (x < 0 || z < 0 || x >= breit || z >= hoch || !feld[x, z]) break;
                n++;
            }
            return n;
        }
        float Flach(Vector3 a, Vector3 b) => new Vector2(a.x - b.x, a.z - b.z).magnitude;
        var gang = orte.Where(p =>
        {
            int x = Mathf.FloorToInt((p.x - minX) / Zelle), z = Mathf.FloorToInt((p.z - minZ) / Zelle);
            int l = Lauf(x, z, -1, 0), r = Lauf(x, z, 1, 0), u = Lauf(x, z, 0, -1), o = Lauf(x, z, 0, 1);
            bool quer = l + r >= 6 && l + r <= 18 && Mathf.Abs(l - r) <= 1 && u + o >= 14;
            bool laengs = u + o >= 6 && u + o <= 18 && Mathf.Abs(u - o) <= 1 && l + r >= 14;
            return (quer || laengs) && !meiden.Any(m => Flach(m.Key, p) < m.Value);
        }).ToList();
        var wachen = new List<Vector3>();
        var abstand = gang.Select(p => 1000f).ToArray();
        while (wachen.Count < 18 && gang.Count > 0)
        {
            int beste = 0;
            for (int i = 1; i < gang.Count; i++)
                if (abstand[i] > abstand[beste]) beste = i;
            if (abstand[beste] < 14f) break;
            wachen.Add(gang[beste]);
            for (int i = 0; i < gang.Count; i++) abstand[i] = Mathf.Min(abstand[i], Flach(gang[i], gang[beste]));
        }
        Debug.Log("Spiel: Gangwachen " + wachen.Count + " aus " + gang.Count + " Gangfeldern");

        var plan = AssetDatabase.LoadAssetAtPath<ZentralePlan>(Ordner + "/ZentralePlan.asset");
        if (plan == null)
        {
            plan = ScriptableObject.CreateInstance<ZentralePlan>();
            AssetDatabase.CreateAsset(plan, Ordner + "/ZentralePlan.asset");
        }
        plan.bild = AssetDatabase.LoadAssetAtPath<Texture2D>(pfad);
        plan.ecke = new Vector2(minX, minZ);
        plan.groesse = new Vector2(breit * Zelle, hoch * Zelle);
        plan.orte = liste.ToArray();
        plan.wachen = wachen.ToArray();
        EditorUtility.SetDirty(plan);
        AssetDatabase.SaveAssets();
        Debug.Log("Spiel: Plan der Zentrale " + bild.width + "x" + bild.height + ", Felder " + orte.Count);
        Object.DestroyImmediate(bild);
    }
}
