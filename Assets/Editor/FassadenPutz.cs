using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

public static class FassadenPutz
{
    const string Ordner = "Assets/Spiel/Slum";
    static readonly string[] Orte = { "Hochhaeuser/", "Gruenguertel/", "Kulisse/", "Haeuserzeilen/", "Vida/Building01" };
    static readonly string[] Ohne = { "apartment_plan", "subway_car", "Schrott", "oldcar", "truck", "wagen", "Fahrzeug", "plant", "Plant", "moss", "Moss", "rock", "Rock", "ground", "Ground" };
    static readonly string[] OhneMaterial = { "light", "glass", "window", "glow", "led", "lamp", "neon", "fire", "water", "sky", "leaf", "wire", "glas", "emis" };

    static string Pfad(Transform t)
    {
        var s = t.name;
        while (t.parent != null) { t = t.parent; s = t.name + "/" + s; }
        return s;
    }

    static Color Farbe(Material m, out bool gefunden)
    {
        var sh = m.shader;
        gefunden = false;
        for (int i = 0; i < sh.GetPropertyCount(); i++)
        {
            var n = sh.GetPropertyName(i);
            if (sh.GetPropertyType(i) == ShaderPropertyType.Color && (n.ToLower().Contains("base") || n == "_Color"))
            {
                gefunden = true;
                return m.GetColor(n);
            }
        }
        return Color.white;
    }

    static Material Putz(Color orig, Dictionary<string, Material> zwischen)
    {
        var c = new Color(Mathf.Round(orig.r * 16f) / 16f, Mathf.Round(orig.g * 16f) / 16f, Mathf.Round(orig.b * 16f) / 16f);
        string schluessel = ColorUtility.ToHtmlStringRGB(c);
        if (zwischen.TryGetValue(schluessel, out var vorhanden)) return vorhanden;
        string pfad = Ordner + "/Putz_" + schluessel + ".mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(pfad);
        if (m == null)
        {
            m = new Material(Shader.Find("Spiel/WeltPutz"));
            AssetDatabase.CreateAsset(m, pfad);
        }
        bool warm = c.r > c.b + 0.05f;
        m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(Ordner + (warm ? "/Mauer_Sand.png" : "/Mauer_Grau.png")));
        m.SetColor("_BaseColor", new Color(Mathf.Min(1f, c.r * 1.7f), Mathf.Min(1f, c.g * 1.7f), Mathf.Min(1f, c.b * 1.7f)) * 0.82f);
        m.SetFloat("_Meter", 5f);
        m.SetFloat("_Smoothness", 0.1f);
        EditorUtility.SetDirty(m);
        zwischen[schluessel] = m;
        return m;
    }

    [MenuItem("Spiel/Fassaden verputzen (Gebaeude ohne Textur)")]
    public static void Verputzen()
    {
        foreach (var szene in new[] { "Slum", "TEST SCENE" })
        {
            var s = EditorSceneManager.OpenScene("Assets/Scenes/" + szene + ".unity", OpenSceneMode.Single);
            var zwischen = new Dictionary<string, Material>();
            var zaehler = new Dictionary<string, int>();
            int geaendert = 0;
            foreach (var r in Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                string pfad = Pfad(r.transform);
                if (!Orte.Any(o => pfad.Contains(o))) continue;
                if (Ohne.Any(o => pfad.Contains(o))) continue;
                var b = r.bounds;
                if (b.size.y < 2.5f && Mathf.Max(b.size.x, b.size.z) < 4f) continue;
                var ms = r.sharedMaterials;
                bool neu = false;
                for (int i = 0; i < ms.Length; i++)
                {
                    var m = ms[i];
                    if (m == null || m.mainTexture != null) continue;
                    string sn = m.shader.name;
                    if (!(sn.StartsWith("Shader Graphs/glTF-pbr") || sn == "Universal Render Pipeline/Lit")) continue;
                    string ln = m.name.ToLower();
                    if (OhneMaterial.Any(w => ln.Contains(w))) continue;
                    var farbe = Farbe(m, out bool da);
                    if (!da || Mathf.Min(farbe.r, farbe.g, farbe.b) < 0.3f) continue;
                    ms[i] = Putz(farbe, zwischen);
                    neu = true;
                    string k = m.name + " @ " + pfad.Split('/').Skip(1).Take(2).Aggregate((a, c) => a + "/" + c);
                    zaehler.TryGetValue(k, out int n);
                    zaehler[k] = n + 1;
                }
                if (neu)
                {
                    r.sharedMaterials = ms;
                    geaendert++;
                }
            }
            foreach (var kv in zaehler.OrderByDescending(x => x.Value)) Debug.Log("Spiel: Putz " + szene + " " + kv.Key + " x" + kv.Value);
            if (geaendert > 0)
            {
                EditorSceneManager.MarkSceneDirty(s);
                EditorSceneManager.SaveScene(s);
            }
            Debug.Log("Spiel: " + szene + ": " + geaendert + " Bauteile verputzt.");
        }
        AssetDatabase.SaveAssets();
    }
}
