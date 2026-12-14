#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static partial class SlumBauen
{
    const string SzenenPfad = "Assets/Scenes/Slum.unity";
    const string Ordner = "Assets/Spiel/Slum";
    const string Modelle = "Assets/Slum/";
    public static readonly Vector3 Mitte = new Vector3(-165f, 0f, -1261f);
    const float Innen = 929f;
    const float Aussen = 1560f;
    const float GruenVon = 1585f;
    const float GruenBis = 1830f;
    const float BodenHoehe = 0.05f;
    const float BahnWinkel = 135f;
    const float BahnHoehe = 10f;
    const float BahnStadt = 975f;
    const float BahnWerk = 1330f;
    const float WerkVon = 108f;
    const float WerkBis = 162f;
    const float WerkInnen = 1262f;
    const float WerkAussen = 1815f;
    const float TorWinkel = 127f;

    static bool ImWerk(Vector2 p, float rand)
    {
        var d = p - new Vector2(Mitte.x, Mitte.z);
        float r = d.magnitude;
        if (r < WerkInnen - rand || r > WerkAussen + rand) return false;
        float grad = Mathf.Repeat(Mathf.Atan2(d.x, d.y) * Mathf.Rad2Deg, 360f);
        float spiel = rand / Mathf.Max(r, 1f) * Mathf.Rad2Deg;
        return grad > WerkVon - spiel && grad < WerkBis + spiel;
    }

    static System.Random zufall;
    static readonly Dictionary<GameObject, float> bodenAnteil = new Dictionary<GameObject, float>();
    static Material atlas, weg, rost, stoffAlt;

    class Netzbau
    {
        public readonly List<Vector3> punkte = new List<Vector3>();
        readonly List<Vector3> normalen = new List<Vector3>();
        readonly List<Vector2> uvs = new List<Vector2>();
        readonly List<int> tris = new List<int>();

        void Flaeche(Vector3 a, Vector3 b, Vector3 c, Vector3 d, int kachel, float breit, float hoch)
        {
            var n = Vector3.Cross(d - a, b - a);
            if (n.sqrMagnitude < 1e-8f) n = Vector3.Cross(c - a, b - a);
            n.Normalize();
            int i = punkte.Count;
            punkte.Add(a); punkte.Add(b); punkte.Add(c); punkte.Add(d);
            for (int k = 0; k < 4; k++) normalen.Add(n);
            var o = new Vector2(kachel % 4, kachel / 4) * 0.25f + Vector2.one * 0.006f;
            const float s = 0.238f;
            uvs.Add(o);
            uvs.Add(o + new Vector2(breit * s, 0f));
            uvs.Add(o + new Vector2(breit * s, hoch * s));
            uvs.Add(o + new Vector2(0f, hoch * s));
            tris.Add(i); tris.Add(i + 3); tris.Add(i + 2);
            tris.Add(i); tris.Add(i + 2); tris.Add(i + 1);
        }

        public void Viereck(Vector3 a, Vector3 b, Vector3 c, Vector3 d, int kachel, bool beidseitig = false)
        {
            int teile = Mathf.Max(1, Mathf.CeilToInt((b - a).magnitude / 2.8f));
            float hoch = Mathf.Clamp01((d - a).magnitude / 2.8f);
            for (int i = 0; i < teile; i++)
            {
                float s0 = i / (float)teile, s1 = (i + 1) / (float)teile;
                Vector3 p0 = Vector3.Lerp(a, b, s0), p1 = Vector3.Lerp(a, b, s1), p2 = Vector3.Lerp(d, c, s1), p3 = Vector3.Lerp(d, c, s0);
                float breit = Mathf.Clamp01((p1 - p0).magnitude / 2.8f);
                Flaeche(p0, p1, p2, p3, kachel, breit, hoch);
                if (beidseitig) Flaeche(p1, p0, p3, p2, kachel, breit, hoch);
            }
        }

        public void Kasten(Vector3[] unten, Vector3[] oben, int kachel, bool deckel)
        {
            for (int i = 0; i < 4; i++) Viereck(unten[i], unten[(i + 1) % 4], oben[(i + 1) % 4], oben[i], kachel);
            if (deckel) Viereck(oben[0], oben[1], oben[2], oben[3], kachel);
        }

        public void Klotz(Vector3 fuss, Vector3 g, Quaternion dreh, int kachel)
        {
            var u = Ecken(fuss, g.x, g.z, dreh);
            var o = u.Select(p => p + dreh * Vector3.up * g.y).ToArray();
            Kasten(u, o, kachel, true);
        }

        public void Platte(Vector3 mitte, float b, float t, Quaternion dreh, int kachel, bool beidseitig)
        {
            var e = Ecken(mitte, b, t, dreh);
            Viereck(e[0], e[1], e[2], e[3], kachel, beidseitig);
        }

        public void Prisma(Vector3 fuss, float r, float h, int seiten, int kachel)
        {
            var oben = fuss + Vector3.up * h;
            for (int i = 0; i < seiten; i++)
            {
                float a = i * Mathf.PI * 2f / seiten, b = (i + 1) * Mathf.PI * 2f / seiten;
                var p = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * r;
                var q = new Vector3(Mathf.Cos(b), 0f, Mathf.Sin(b)) * r;
                Viereck(fuss + p, fuss + q, oben + q, oben + p, kachel);
                Viereck(oben + p, oben + q, oben, oben, kachel);
            }
        }

        public void Rohr(Vector3 von, Vector3 nach, float r, int seiten, int kachel)
        {
            var achse = (nach - von).normalized;
            var x = Vector3.Cross(Vector3.up, achse).normalized;
            var y = Vector3.Cross(achse, x);
            for (int i = 0; i < seiten; i++)
            {
                float a = i * Mathf.PI * 2f / seiten, b = (i + 1) * Mathf.PI * 2f / seiten;
                var p = (x * Mathf.Cos(a) + y * Mathf.Sin(a)) * r;
                var q = (x * Mathf.Cos(b) + y * Mathf.Sin(b)) * r;
                var mitte = von + (p + q) * 0.5f;
                if (Vector3.Dot(Vector3.Cross(nach - von, q - p), mitte - von) >= 0f) Viereck(von + p, von + q, nach + q, nach + p, kachel);
                else Viereck(von + q, von + p, nach + p, nach + q, kachel);
            }
        }

        public void Stab(Vector3 a, Vector3 b, float dicke, int kachel)
        {
            var d = b - a;
            var s = Vector3.Cross(d, Mathf.Abs(d.normalized.y) > 0.9f ? Vector3.right : Vector3.up).normalized * dicke;
            var s2 = Vector3.Cross(d, s).normalized * dicke;
            Viereck(a - s, a + s, b + s, b - s, kachel, true);
            Viereck(a - s2, a + s2, b + s2, b - s2, kachel, true);
        }

        public Mesh Fertig(string name)
        {
            var m = new Mesh { name = name, indexFormat = punkte.Count > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16 };
            m.SetVertices(punkte);
            m.SetNormals(normalen);
            m.SetUVs(0, uvs);
            m.SetTriangles(tris, 0);
            m.RecalculateTangents();
            m.RecalculateBounds();
            string pfad = Ordner + "/" + name + ".asset";
            AssetDatabase.DeleteAsset(pfad);
            AssetDatabase.CreateAsset(m, pfad);
            return m;
        }
    }

    static Vector3[] Ecken(Vector3 m, float b, float t, Quaternion dreh)
    {
        return new[]
        {
            m + dreh * new Vector3(-b / 2f, 0f, -t / 2f),
            m + dreh * new Vector3(b / 2f, 0f, -t / 2f),
            m + dreh * new Vector3(b / 2f, 0f, t / 2f),
            m + dreh * new Vector3(-b / 2f, 0f, t / 2f)
        };
    }

    struct Feld
    {
        public Vector2 mitte;
        public float ex, ez, cos, sin;
        public Feld(Vector2 m, float ex, float ez, float grad)
        {
            mitte = m; this.ex = ex; this.ez = ez;
            cos = Mathf.Cos(grad * Mathf.Deg2Rad); sin = Mathf.Sin(grad * Mathf.Deg2Rad);
        }
        public float Abstand(Vector2 p)
        {
            var d = p - mitte;
            float x = d.x * cos - d.y * sin, z = d.x * sin + d.y * cos;
            float ax = Mathf.Max(Mathf.Abs(x) - ex, 0f), az = Mathf.Max(Mathf.Abs(z) - ez, 0f);
            return Mathf.Sqrt(ax * ax + az * az);
        }
    }

    struct Strecke
    {
        public Vector2 a, b;
        public float halb;
        public float Abstand(Vector2 p)
        {
            var d = b - a;
            float s = Mathf.Clamp01(Vector2.Dot(p - a, d) / Mathf.Max(d.sqrMagnitude, 0.001f));
            return Vector2.Distance(p, a + d * s) - halb;
        }
    }

    const float Zelle = 48f;

    class Raster<T>
    {
        readonly Dictionary<long, List<T>> zellen = new Dictionary<long, List<T>>();
        static long Schluessel(int x, int z) => (long)(x + 100000) * 1000000L + (z + 100000);
        public void Rein(T wert, Vector2 min, Vector2 max)
        {
            for (int x = Mathf.FloorToInt(min.x / Zelle); x <= Mathf.FloorToInt(max.x / Zelle); x++)
                for (int z = Mathf.FloorToInt(min.y / Zelle); z <= Mathf.FloorToInt(max.y / Zelle); z++)
                {
                    long k = Schluessel(x, z);
                    if (!zellen.TryGetValue(k, out var l)) zellen[k] = l = new List<T>();
                    l.Add(wert);
                }
        }
        public bool Irgendeins(Vector2 p, float weite, System.Func<T, bool> trifft)
        {
            for (int x = Mathf.FloorToInt((p.x - weite) / Zelle); x <= Mathf.FloorToInt((p.x + weite) / Zelle); x++)
                for (int z = Mathf.FloorToInt((p.y - weite) / Zelle); z <= Mathf.FloorToInt((p.y + weite) / Zelle); z++)
                    if (zellen.TryGetValue(Schluessel(x, z), out var l))
                        for (int i = 0; i < l.Count; i++)
                            if (trifft(l[i])) return true;
            return false;
        }
    }

    static Raster<Feld> felder;
    static Raster<Strecke> strassen;
    static Raster<(Vector2 p, float r)> kreise;

    static void FeldRein(Feld f)
    {
        float g = Mathf.Sqrt(f.ex * f.ex + f.ez * f.ez);
        felder.Rein(f, f.mitte - Vector2.one * g, f.mitte + Vector2.one * g);
    }

    static void KreisRein(Vector2 p, float r) => kreise.Rein((p, r), p, p);

    static void StreckeRein(Vector2 a, Vector2 b, float halb)
    {
        var s = new Strecke { a = a, b = b, halb = halb };
        strassen.Rein(s, Vector2.Min(a, b) - Vector2.one * halb, Vector2.Max(a, b) + Vector2.one * halb);
    }

    static bool Frei(Vector2 p, float r, float engeKreise = 0.86f)
    {
        if (ImWerk(p, r + 5f)) return false;
        if ((p - new Vector2(Mitte.x, Mitte.z)).magnitude - r * 0.85f < Innen) return false;
        if (felder.Irgendeins(p, r, f => f.Abstand(p) < r * 0.8f)) return false;
        if (strassen.Irgendeins(p, r + 2f, s => s.Abstand(p) < r * 0.93f + 0.3f)) return false;
        return !kreise.Irgendeins(p, r + 26f, k => Vector2.Distance(p, k.p) < (r + k.r) * engeKreise);
    }

    static float Zahl(float a, float b) => a + (float)zufall.NextDouble() * (b - a);
    static bool Chance(float p) => zufall.NextDouble() < p;

    static Vector2 Polar(float winkel, float r) => new Vector2(Mitte.x + Mathf.Sin(winkel) * r, Mitte.z + Mathf.Cos(winkel) * r);

    [MenuItem("Spiel/11 Slum um die Hauptstadt bauen")]
    public static void Bauen()
    {
        if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        zufall = new System.Random(7);
        bodenAnteil.Clear();
        daecher.Clear();
        Leicht.Vergessen();
        felder = new Raster<Feld>();
        strassen = new Raster<Strecke>();
        kreise = new Raster<(Vector2, float)>();

        var szene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var andere = Hindernisse();
        SceneManager.SetActiveScene(szene);
        OrdnerSicherstellen(Ordner);
        AlteDateienEntfernen();
        Stoffe();

        var wurzel = new GameObject("Slum").transform;
        Untergrund(wurzel);
        foreach (var s in andere) EditorSceneManager.CloseScene(s, true);
        Strassen(wurzel);
        Leitungen(wurzel);
        Bahn(wurzel);
        Kulisse(wurzel);
        Werkzaun(wurzel);
        Untergrundbahn(wurzel);
        Wahrzeichen(wurzel);
        Tankstellen(wurzel);
        var bloecke = Bloecke();
        Haeuserzeilen(wurzel, bloecke, true, 2600);
        Grossbauten(wurzel);
        Haeuserzeilen(wurzel, bloecke, false, 900);
        int haufen = Huettenmeer(wurzel);
        Gruenguertel(wurzel);
        Schutt(wurzel);
        Kram(wurzel);
        Leicht.Ersetzen(wurzel.gameObject);
        KolliderPruefen(szene);
        Besiedeln(wurzel, Wege(wurzel));
        EditorSceneManager.SaveScene(szene, SzenenPfad);
        AssetDatabase.SaveAssets();
        Debug.Log("Spiel: Slum gebaut mit " + haufen + " Huettenhaufen.");
    }

    static List<Scene> Hindernisse()
    {
        int anzahl = 0;
        var offen = new List<Scene>();
        foreach (var pfad in new[] { "Assets/Scenes/TEST SCENE.unity", "Assets/Scenes/Samo.unity", "Assets/Scenes/Stadt.unity" })
        {
            if (!File.Exists(pfad)) continue;
            var s = EditorSceneManager.OpenScene(pfad, OpenSceneMode.Additive);
            foreach (var go in s.GetRootGameObjects())
            {
                foreach (var r in go.GetComponentsInChildren<Renderer>())
                {
                    var b = r.bounds;
                    if (b.size.x > 250f || b.size.z > 250f || b.min.y > 30f || b.max.y < 1.2f) continue;
                    var m = new Vector2(b.center.x, b.center.z);
                    if ((m - new Vector2(Mitte.x, Mitte.z)).magnitude < 880f) continue;
                    FeldRein(new Feld(m, b.extents.x + 1f, b.extents.z + 1f, 0f));
                    anzahl++;
                    if (b.size.x > 60f || b.size.z > 60f) Debug.Log("Spiel: grosses Hindernis " + r.name + " " + b.size.ToString("F0") + " bei " + b.center.ToString("F0"));
                }
                foreach (var t in go.GetComponentsInChildren<Transform>())
                {
                    if (t.CompareTag("Player")) FeldRein(new Feld(new Vector2(t.position.x, t.position.z), 14f, 14f, 0f));
                    if (t.name == "Chest" || t.name == "RuestungsStaender") FeldRein(new Feld(new Vector2(t.position.x, t.position.z), 4f, 4f, 0f));
                }
            }
            offen.Add(s);
        }
        Debug.Log("Spiel: " + anzahl + " Hindernisse aus den anderen Gebieten.");
        return offen;
    }

    public static void OrdnerSicherstellen(string pfad)
    {
        if (AssetDatabase.IsValidFolder(pfad)) return;
        int i = pfad.LastIndexOf('/');
        OrdnerSicherstellen(pfad.Substring(0, i));
        AssetDatabase.CreateFolder(pfad.Substring(0, i), pfad.Substring(i + 1));
    }

    static void AlteDateienEntfernen()
    {
        var namen = new List<string>();
        foreach (var n in new[] { "Blech_Grau", "Blech_Blau", "Blech_Gruen", "Blech_Rost", "Kiste", "Erde", "Beton" })
        {
            namen.Add(n + ".mat");
            namen.Add(n + ".png");
        }
        for (int i = 0; i < 6; i++) namen.Add("Zeile_" + i + ".asset");
        for (int i = 0; i < 4; i++) namen.Add("Huette_" + i + ".asset");
        for (int i = 0; i < 3; i++) { namen.Add("Muell_" + i + ".asset"); namen.Add("Schutt_" + i + ".asset"); }
        namen.Add("Kistenstapel.asset");
        foreach (var n in namen) AssetDatabase.DeleteAsset(Ordner + "/" + n);
    }

    static float Rauschen(float x, float y, int periode, int saat)
    {
        int x0 = Mathf.FloorToInt(x), y0 = Mathf.FloorToInt(y);
        float fx = x - x0, fy = y - y0;
        float W(int a, int b)
        {
            unchecked
            {
                int h = (a % periode) * 374761393 + (b % periode) * 668265263 + saat * 69069;
                h = (h ^ (h >> 13)) * 1274126177;
                return ((h ^ (h >> 16)) & 1023) / 1023f;
            }
        }
        fx = fx * fx * (3f - 2f * fx);
        fy = fy * fy * (3f - 2f * fy);
        return Mathf.Lerp(Mathf.Lerp(W(x0, y0), W(x0 + 1, y0), fx), Mathf.Lerp(W(x0, y0 + 1), W(x0 + 1, y0 + 1), fx), fy);
    }

    static Material Stoff(string name, int groesse, System.Func<float, float, Color> farbe)
    {
        string png = Ordner + "/" + name + ".png";
        var tex = new Texture2D(groesse, groesse, TextureFormat.RGB24, false);
        var bild = new Color[groesse * groesse];
        for (int y = 0; y < groesse; y++)
            for (int x = 0; x < groesse; x++) bild[y * groesse + x] = farbe(x / (float)groesse, y / (float)groesse);
        tex.SetPixels(bild);
        File.WriteAllBytes(png, ImageConversion.EncodeToPNG(tex));
        Object.DestroyImmediate(tex);
        AssetDatabase.ImportAsset(png);
        string pfad = Ordner + "/" + name + ".mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(pfad);
        if (mat == null)
        {
            mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            AssetDatabase.CreateAsset(mat, pfad);
        }
        mat.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(png));
        mat.SetFloat("_Smoothness", 0.08f);
        mat.enableInstancing = true;
        EditorUtility.SetDirty(mat);
        return mat;
    }

    static Color Blech(float u, float v, Color lack, int saat)
    {
        float rille = 0.8f + 0.2f * Mathf.Sin(u * Mathf.PI * 28f);
        float r = Mathf.Clamp01((Rauschen(u * 6f, v * 6f, 6, saat) * 0.65f + Rauschen(u * 24f, v * 24f, 24, saat + 1) * 0.35f - 0.4f) * 4f);
        var c = Color.Lerp(lack, new Color(0.36f, 0.17f, 0.08f), r);
        float naht = Mathf.Abs(v - 0.5f) < 0.012f || Mathf.Abs(u - 0.33f) < 0.008f ? 0.65f : 1f;
        return c * (rille * naht * (0.85f + 0.3f * Rauschen(u * 64f, v * 64f, 64, saat + 2)));
    }

    static Color Putz(float u, float v, Color grund, int saat)
    {
        float fleck = Rauschen(u * 5f, v * 5f, 5, saat) * 0.7f + Rauschen(u * 20f, v * 20f, 20, saat + 1) * 0.3f;
        if (fleck > 0.68f) return Ziegel(u, v, saat);
        var c = grund * (0.7f + 0.45f * Rauschen(u * 40f, v * 40f, 40, saat + 2));
        return c * (1f - 0.35f * Mathf.Clamp01(Rauschen(u * 24f, v * 3f, 24, saat + 3) - 0.45f) * 2f);
    }

    static Color Ziegel(float u, float v, int saat)
    {
        float reihe = v * 18f;
        float x = u * 8f + (Mathf.FloorToInt(reihe) % 2) * 0.5f;
        if (reihe % 1f < 0.12f || x % 1f < 0.06f) return new Color(0.45f, 0.42f, 0.38f);
        return new Color(0.5f, 0.24f, 0.16f) * (0.7f + 0.6f * Rauschen(x, reihe, 64, saat + 4));
    }

    static Color Plane(float u, float v, Color c, int saat)
    {
        float falte = 0.85f + 0.15f * Mathf.Sin((u * 3f + Rauschen(u * 4f, v * 4f, 4, saat) * 2f) * Mathf.PI * 4f);
        return c * (falte * (0.8f + 0.35f * Rauschen(u * 16f, v * 16f, 16, saat + 1)));
    }

    static Color Kachel(int k, float u, float v)
    {
        switch (k)
        {
            case 0: return Blech(u, v, new Color(0.5f, 0.52f, 0.52f), 3);
            case 1: return Blech(u, v, new Color(0.27f, 0.36f, 0.45f), 11);
            case 2: return Blech(u, v, new Color(0.34f, 0.4f, 0.31f), 23);
            case 3: return Blech(u, v, new Color(0.45f, 0.24f, 0.13f), 31);
            case 4: return Blech(u, v, new Color(0.48f, 0.26f, 0.22f), 41);
            case 5: return Putz(u, v, new Color(0.68f, 0.52f, 0.28f), 51);
            case 6: return Putz(u, v, new Color(0.38f, 0.56f, 0.55f), 61);
            case 7: return Ziegel(u, v, 71);
            case 8: return new Color(0.5f, 0.48f, 0.45f) * (0.6f + 0.5f * Rauschen(u * 8f, v * 8f, 8, 81) + 0.2f * Rauschen(u * 48f, v * 48f, 48, 82));
            case 9:
                float brett = u * 9f;
                var holz = new Color(0.4f, 0.29f, 0.17f) * (0.6f + 0.5f * Rauschen(Mathf.Floor(brett), v * 3f, 64, 91) + 0.25f * Rauschen(u * 72f, v * 6f, 72, 92));
                return brett % 1f < 0.07f ? holz * 0.4f : holz;
            case 10: return Plane(u, v, new Color(0.2f, 0.32f, 0.52f), 101);
            case 11: return Plane(u, v, new Color(0.66f, 0.44f, 0.24f), 111);
            case 12:
                bool rahmen = u < 0.09f || u > 0.91f || v < 0.06f || v > 0.94f || Mathf.Abs(u - 0.5f) < 0.03f;
                return rahmen ? new Color(0.28f, 0.2f, 0.13f) : new Color(0.04f, 0.045f, 0.055f) * (0.6f + Rauschen(u * 6f, v * 6f, 6, 121));
            case 13:
                int streifen = Mathf.FloorToInt(u * 5f);
                var farben = new[] { new Color(0.8f, 0.78f, 0.72f), new Color(0.7f, 0.15f, 0.14f), new Color(0.85f, 0.7f, 0.15f), new Color(0.16f, 0.5f, 0.4f), new Color(0.6f, 0.3f, 0.55f) };
                return farben[streifen % 5] * (0.8f + 0.3f * Rauschen(u * 24f, v * 24f, 24, 131));
            case 14: return Blech(u, v, new Color(0.75f, 0.74f, 0.7f), 141);
            default:
                float n = Rauschen(u * 5f, v * 5f, 5, 151) * 0.6f + Rauschen(u * 32f, v * 32f, 32, 152) * 0.4f;
                return Color.Lerp(new Color(0.13f, 0.11f, 0.09f), new Color(0.36f, 0.3f, 0.23f), n);
        }
    }

    static void Stoffe()
    {
        atlas = Stoff("Atlas", 1024, (u, v) =>
        {
            int x = Mathf.Min(3, (int)(u * 4f)), y = Mathf.Min(3, (int)(v * 4f));
            return Kachel(y * 4 + x, u * 4f - x, v * 4f - y);
        });
        weg = Stoff("Weg", 512, (u, v) =>
        {
            float n = Rauschen(u * 4f, v * 4f, 4, 161) * 0.5f + Rauschen(u * 24f, v * 24f, 24, 162) * 0.3f + Rauschen(u * 128f, v * 128f, 128, 163) * 0.2f;
            var c = Color.Lerp(new Color(0.055f, 0.055f, 0.058f), new Color(0.2f, 0.19f, 0.18f), n);
            return Rauschen(u * 160f, v * 160f, 160, 164) > 0.85f ? c * 1.5f : c;
        });
        rost = Stoff("Rost", 256, (u, v) => Blech(u * 0.5f, v * 0.5f, new Color(0.34f, 0.2f, 0.13f), 171));
        stoffAlt = Stoff("Polster", 256, (u, v) => new Color(0.36f, 0.27f, 0.2f) * (0.55f + 0.7f * Rauschen(u * 8f, v * 8f, 8, 181)));
    }

    static void Haus(Netzbau nah, Netzbau fern, Vector3 ort, float yaw, float b, float t, int stock)
    {
        var wandWahl = new[] { 0, 0, 0, 1, 2, 3, 3, 4, 5, 5, 6, 7, 7, 8, 8, 8, 9, 9 };
        int stoff = wandWahl[zufall.Next(wandWahl.Length)];
        float y = 0f;
        var dreh = Quaternion.Euler(0f, yaw, 0f);
        var fuss = ort;
        for (int s = 0; s < stock; s++)
        {
            float h = Zahl(2.3f, 3.1f);
            if (s > 0)
            {
                dreh = Quaternion.Euler(0f, yaw + Zahl(-14f, 14f), 0f);
                fuss = ort + dreh * new Vector3(Zahl(-0.6f, 0.6f), 0f, Zahl(-0.6f, 0.6f));
                b *= Zahl(0.78f, 1.06f);
                t *= Zahl(0.78f, 1.06f);
                if (Chance(0.6f)) stoff = wandWahl[zufall.Next(wandWahl.Length)];
            }
            float tief = s == 0 ? 0.8f : 0f;
            var unten = Ecken(fuss + Vector3.up * (y - tief), b, t, dreh);
            var oben = Ecken(fuss + Vector3.up * (y + h), b, t, dreh);
            for (int i = 0; i < 4; i++) oben[i] += new Vector3(Zahl(-0.14f, 0.14f), Zahl(-0.1f, 0.1f), Zahl(-0.14f, 0.14f));
            nah.Kasten(unten, oben, stoff, true);
            fern.Kasten(unten, oben, stoff, false);

            int oeffnungen = zufall.Next(1, 4);
            int tuer = zufall.Next(4);
            for (int o = 0; o < oeffnungen + (s == 0 ? 1 : 0); o++)
            {
                bool istTuer = s == 0 && o == 0;
                int seite = istTuer ? tuer : zufall.Next(4);
                float lang = seite % 2 == 0 ? b : t, weit = (seite % 2 == 0 ? t : b) / 2f + 0.17f;
                float breit = istTuer ? 1f : Zahl(0.6f, 1.1f), hoch = istTuer ? 2f : Zahl(0.6f, 1f);
                float quer = Zahl(-(lang - breit) * 0.4f, (lang - breit) * 0.4f);
                var rot = dreh * Quaternion.Euler(0f, -90f * seite, 0f);
                var m = fuss + Vector3.up * (y + (istTuer ? 0f : 0.9f)) + rot * new Vector3(quer, 0f, -weit);
                var r = rot * Vector3.right * breit / 2f;
                nah.Viereck(m - r, m + r, m + r + Vector3.up * hoch, m - r + Vector3.up * hoch, istTuer && Chance(0.4f) ? 9 : 12);
            }
            y += h;
        }

        var dachWahl = new[] { 0, 0, 0, 0, 0, 3, 3, 3, 8, 8, 1, 2, 4, 9, 10, 14 };
        int dach = dachWahl[zufall.Next(dachWahl.Length)];
        var neigung = dreh * Quaternion.Euler(Zahl(-9f, 9f), 0f, Zahl(-6f, 6f));
        var dachMitte = fuss + Vector3.up * (y + 0.24f);
        float db = b + Zahl(0.3f, 1f), dt = t + Zahl(0.5f, 1.2f);
        nah.Platte(dachMitte, db, dt, neigung, dach, true);
        fern.Platte(dachMitte, db, dt, neigung, dach, false);
        for (int i = zufall.Next(3); i > 0; i--)
            nah.Platte(dachMitte + neigung * new Vector3(Zahl(-b, b) * 0.3f, 0.07f * i, Zahl(-t, t) * 0.3f), Zahl(0.8f, 2.2f), Zahl(0.8f, 2.4f),
                neigung * Quaternion.Euler(0f, Zahl(-25f, 25f), 0f), dachWahl[zufall.Next(dachWahl.Length)], false);
        for (int i = zufall.Next(4); i > 0; i--)
            nah.Klotz(dachMitte + neigung * new Vector3(Zahl(-b, b) * 0.4f, 0.03f, Zahl(-t, t) * 0.4f), new Vector3(Zahl(0.2f, 0.45f), Zahl(0.12f, 0.25f), Zahl(0.2f, 0.45f)), Quaternion.Euler(0f, Zahl(0f, 360f), 0f), 8);

        if (Chance(0.17f))
        {
            var p = dachMitte + dreh * new Vector3(Zahl(-b, b) * 0.25f, 0.1f, Zahl(-t, t) * 0.25f);
            for (int i = 0; i < 4; i++) nah.Stab(p + Quaternion.Euler(0f, 45f + 90f * i, 0f) * Vector3.forward * 0.5f, p + Quaternion.Euler(0f, 45f + 90f * i, 0f) * Vector3.forward * 0.5f + Vector3.up * 0.6f, 0.04f, 12);
            int farbe = Chance(0.5f) ? 14 : 1;
            nah.Prisma(p + Vector3.up * 0.6f, 0.65f, 1.1f, 8, farbe);
            fern.Prisma(p + Vector3.up * 0.6f, 0.65f, 1.1f, 6, farbe);
        }
        if (Chance(0.14f))
        {
            var p = dachMitte + dreh * new Vector3(Zahl(-b, b) * 0.3f, 0f, Zahl(-t, t) * 0.3f);
            nah.Stab(p, p + new Vector3(Zahl(-0.15f, 0.15f), Zahl(1f, 2.2f), Zahl(-0.15f, 0.15f)), 0.09f, 3);
        }
        if (Chance(0.18f))
        {
            var p = dachMitte + dreh * new Vector3(Zahl(-b, b) * 0.35f, 0f, Zahl(-t, t) * 0.35f);
            nah.Stab(p, p + Vector3.up * 0.8f, 0.03f, 12);
            nah.Platte(p + Vector3.up * 0.9f, 0.8f, 0.8f, Quaternion.Euler(Zahl(40f, 65f), Zahl(0f, 360f), 0f), 14, true);
        }

        if (Chance(0.3f))
        {
            var rot = dreh * Quaternion.Euler(0f, 90f * zufall.Next(4), 0f);
            var wand = ort + rot * Vector3.back * (t / 2f + 0.1f);
            var vor = rot * Vector3.back * Zahl(1.4f, 2.2f);
            var seite = rot * Vector3.right * Zahl(1f, b / 2f + 0.3f);
            Vector3 h1 = wand - seite + Vector3.up * 2.4f, h2 = wand + seite + Vector3.up * 2.4f;
            Vector3 v1 = wand - seite + vor + Vector3.up * 1.9f, v2 = wand + seite + vor + Vector3.up * 1.9f;
            nah.Viereck(v1, v2, h2, h1, Chance(0.6f) ? (Chance(0.6f) ? 10 : 11) : 3, true);
            nah.Stab(v1, v1 + Vector3.down * 1.9f, 0.05f, 9);
            nah.Stab(v2, v2 + Vector3.down * 1.9f, 0.05f, 9);
        }
        if (stock > 1 && Chance(0.3f))
        {
            var rot = dreh * Quaternion.Euler(0f, 90f * zufall.Next(4), 0f);
            var unten = ort + rot * new Vector3(Zahl(-1f, 1f), 0f, -(t / 2f + 0.9f));
            var oben = unten + rot * new Vector3(0f, 2.9f, 0.8f);
            var halb = rot * Vector3.right * 0.28f;
            nah.Stab(unten - halb, oben - halb, 0.04f, 9);
            nah.Stab(unten + halb, oben + halb, 0.04f, 9);
            for (int i = 1; i < 8; i++) nah.Stab(Vector3.Lerp(unten, oben, i / 8f) - halb, Vector3.Lerp(unten, oben, i / 8f) + halb, 0.03f, 9);
        }
    }

    static void Leine(Netzbau n, Vector3 a, Vector3 b)
    {
        Vector3 Ort(float s) => Vector3.Lerp(a, b, s) + Vector3.down * (Mathf.Sin(s * Mathf.PI) * 0.35f);
        for (int i = 0; i < 4; i++) n.Stab(Ort(i / 4f), Ort((i + 1) / 4f), 0.015f, 12);
        var tuecher = new[] { 13, 13, 14, 10, 11, 6, 5 };
        for (float s = 0.12f; s < 0.86f; s += Zahl(0.12f, 0.24f))
        {
            float breit = Zahl(0.4f, 0.9f) / Mathf.Max(1f, Vector3.Distance(a, b));
            var p = Ort(s);
            var q = Ort(Mathf.Min(0.95f, s + breit));
            float h = Zahl(0.5f, 1.2f);
            n.Viereck(p + Vector3.down * h, q + Vector3.down * h, q, p, tuecher[zufall.Next(tuecher.Length)], true);
        }
    }

    static (GameObject vorlage, float radius) Haufen(string name, float radius, int minStock, int maxStock)
    {
        var nah = new Netzbau();
        var fern = new Netzbau();

        float gassenWinkel = Zahl(0f, Mathf.PI);
        var quer = new Vector2(Mathf.Cos(gassenWinkel), Mathf.Sin(gassenWinkel));
        float gasse = Zahl(-radius, radius) * 0.35f, grund = Zahl(0f, 90f);
        var haeuser = new List<(Vector2 p, float r, float hoehe)>();
        for (int versuch = 0; versuch < 700; versuch++)
        {
            float b = Zahl(2.4f, 5.6f), t = Zahl(2.4f, 4.8f);
            float rb = Mathf.Sqrt(b * b + t * t) * 0.41f;
            float a = Zahl(0f, Mathf.PI * 2f), d = Mathf.Sqrt(Zahl(0f, 1f)) * Mathf.Max(0f, radius - rb * 0.7f);
            var p = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * d;
            if (radius > 9f && Mathf.Abs(Vector2.Dot(p, quer) - gasse) < rb + 0.7f) continue;
            if (haeuser.Any(o => Vector2.Distance(p, o.p) < (rb + o.r) * 0.9f)) continue;
            float yaw = Chance(0.2f) ? Zahl(0f, 360f) : grund + 90f * zufall.Next(4) + Zahl(-28f, 28f);
            float w = (float)zufall.NextDouble();
            int stock = minStock + Mathf.FloorToInt(w * w * (maxStock - minStock + 0.999f));
            Haus(nah, fern, new Vector3(p.x, 0f, p.y), yaw, b, t, stock);
            haeuser.Add((p, rb, stock * 2.7f));
        }

        for (int i = 0; i < haeuser.Count / 5; i++)
        {
            var x = haeuser[zufall.Next(haeuser.Count)];
            var y = haeuser.OrderBy(o => Mathf.Abs(Vector2.Distance(o.p, x.p) - 6f)).First();
            float h = Mathf.Min(x.hoehe, y.hoehe) * Zahl(0.75f, 1f);
            if (Vector2.Distance(x.p, y.p) > 2.5f) Leine(nah, new Vector3(x.p.x, h, x.p.y), new Vector3(y.p.x, h + Zahl(-0.4f, 0.4f), y.p.y));
        }

        for (int i = Mathf.CeilToInt(radius / 6f); i > 0; i--)
        {
            float a = Zahl(0f, Mathf.PI * 2f), d = Zahl(0.2f, 0.95f) * radius;
            var fussP = new Vector3(Mathf.Cos(a) * d, 0f, Mathf.Sin(a) * d);
            var kopf = fussP + new Vector3(Zahl(-0.7f, 0.7f), Zahl(6f, 9.5f), Zahl(-0.7f, 0.7f));
            nah.Stab(fussP, kopf, 0.11f, 9);
            nah.Stab(kopf + Vector3.left * 0.8f + Vector3.down * 0.3f, kopf + Vector3.right * 0.8f + Vector3.down * 0.3f, 0.05f, 9);
            for (int k = 0; k < 4 && haeuser.Count > 0; k++)
            {
                var ziel = haeuser[zufall.Next(haeuser.Count)];
                var e = new Vector3(ziel.p.x, ziel.hoehe + 0.4f, ziel.p.y);
                var mitte = (kopf + e) * 0.5f + Vector3.down * Zahl(0.4f, 1.4f);
                nah.Stab(kopf, mitte, 0.018f, 12);
                nah.Stab(mitte, e, 0.018f, 12);
            }
        }

        for (int i = Mathf.CeilToInt(radius * 0.8f); i > 0; i--)
        {
            float a = Zahl(0f, Mathf.PI * 2f), d = Zahl(0.1f, 1.05f) * radius;
            var m = new Vector3(Mathf.Cos(a) * d, 0f, Mathf.Sin(a) * d);
            if (haeuser.Any(o => Vector2.Distance(new Vector2(m.x, m.z), o.p) < o.r + 0.5f)) continue;
            int art = zufall.Next(4);
            if (art == 0)
                for (int k = zufall.Next(5, 12); k > 0; k--)
                    nah.Klotz(m + new Vector3(Zahl(-1.1f, 1.1f), Zahl(0f, 0.25f), Zahl(-1.1f, 1.1f)), new Vector3(Zahl(0.2f, 0.9f), Zahl(0.06f, 0.35f), Zahl(0.2f, 0.7f)),
                        Quaternion.Euler(Zahl(-25f, 25f), Zahl(0f, 360f), Zahl(-25f, 25f)), zufall.Next(16));
            else if (art == 1)
                for (int k = zufall.Next(1, 5); k > 0; k--) nah.Prisma(m + new Vector3(Zahl(-0.9f, 0.9f), 0f, Zahl(-0.9f, 0.9f)), 0.34f, 0.95f, 7, Chance(0.5f) ? 1 : 3);
            else if (art == 2)
                for (int k = zufall.Next(2, 6); k > 0; k--)
                    nah.Klotz(m + new Vector3(Zahl(-0.3f, 0.3f), (k - 1) * 0.28f, Zahl(-0.3f, 0.3f)), new Vector3(0.8f, 0.26f, 0.8f), Quaternion.Euler(0f, Zahl(0f, 90f), 0f), 12);
            else
                for (int k = zufall.Next(1, 4); k > 0; k--)
                    nah.Klotz(m + new Vector3(Zahl(-0.8f, 0.8f), 0f, Zahl(-0.8f, 0.8f)), Vector3.one * Zahl(0.6f, 1.1f), Quaternion.Euler(0f, Zahl(0f, 90f), 0f), 9);
        }

        var muster = new GameObject(name);
        Teil(muster.transform, "Nah", nah.Fertig(name + "_nah"), false);
        Teil(muster.transform, "Fern", fern.Fertig(name + "_fern"), true);
        var gruppe = muster.AddComponent<LODGroup>();
        gruppe.SetLODs(new[]
        {
            new LOD(Mathf.Clamp(radius * 2f / 260f, 0.05f, 0.3f), new[] { muster.transform.GetChild(0).GetComponent<Renderer>() }),
            new LOD(radius * 2f / 2200f, new[] { muster.transform.GetChild(1).GetComponent<Renderer>() })
        });
        gruppe.RecalculateBounds();
        var vorlage = PrefabUtility.SaveAsPrefabAsset(muster, Ordner + "/" + name + ".prefab");
        Object.DestroyImmediate(muster);
        return (vorlage, radius);
    }

    static void Teil(Transform eltern, string name, Mesh netz, bool fest)
    {
        var go = new GameObject(name);
        go.transform.SetParent(eltern, false);
        go.AddComponent<MeshFilter>().sharedMesh = netz;
        go.AddComponent<MeshRenderer>().sharedMaterial = atlas;
        if (fest) go.AddComponent<MeshCollider>().sharedMesh = netz;
    }

    static int Huettenmeer(Transform wurzel)
    {
        var hoch = new List<(GameObject, float)>();
        var breit = new List<(GameObject, float)>();
        var flach = new List<(GameObject, float)>();
        var mittel = new List<(GameObject, float)>();
        var klein = new List<(GameObject, float)>();
        for (int i = 0; i < 6; i++) hoch.Add(Haufen("Turm_" + i, 18f, 2, 5));
        for (int i = 0; i < 6; i++) breit.Add(Haufen("Viertel_" + i, 18f, 1, 3));
        for (int i = 0; i < 6; i++) flach.Add(Haufen("Flach_" + i, 18f, 1, 2));
        for (int i = 0; i < 10; i++) mittel.Add(Haufen("Ecke_" + i, 11f, 1, 3));
        for (int i = 0; i < 8; i++) klein.Add(Haufen("Winkel_" + i, 6.5f, 1, 3));

        var einzel = new List<(GameObject, float)>();
        for (int i = 0; i < 8; i++) einzel.Add(Haufen("Einzel_" + i, 3.6f, 1, 3));

        var sektoren = new Transform[24];
        for (int i = 0; i < sektoren.Length; i++)
        {
            sektoren[i] = new GameObject("Bezirk_" + (i + 1)).transform;
            sektoren[i].SetParent(wurzel, false);
        }

        int anzahl = 0;
        void Werfen(int versuche, float eng, System.Func<float, (GameObject vorlage, float radius)> wahl)
        {
            for (int v = 0; v < versuche; v++)
            {
                float winkel = Zahl(0f, Mathf.PI * 2f);
                float d = Mathf.Sqrt(Zahl(Innen * Innen, Aussen * Aussen));
                float ende = 1400f + 220f * (Rauschen(winkel / (Mathf.PI * 2f) * 22f, 0.5f, 22, 7) - 0.25f);
                if (Rauschen(winkel / (Mathf.PI * 2f) * 40f, d / 130f, 40, 61) < 0.68f) continue;
                if (d > ende || (d > ende - 90f && Chance((d - ende + 90f) / 110f))) continue;
                var a = wahl(d);
                float mass = Zahl(0.85f, 1.12f);
                var p = Polar(winkel, d);
                if (!Frei(p, a.radius * mass, eng)) continue;
                KreisRein(p, a.radius * mass);

                var sektor = sektoren[(int)(winkel / (Mathf.PI * 2f) * sektoren.Length) % sektoren.Length];
                var go = (GameObject)PrefabUtility.InstantiatePrefab(a.vorlage, sektor);
                go.transform.position = new Vector3(p.x, Zahl(-0.02f, 0.02f), p.y);
                go.transform.rotation = Quaternion.Euler(0f, Zahl(0f, 360f), 0f);
                go.transform.localScale = new Vector3(mass, mass * Zahl(0.9f, 1.15f), mass);
                anzahl++;
            }
        }

        (GameObject, float) Gross(float d)
        {
            var liste = Chance(d < 1040f ? 0.65f : d < 1180f ? 0.2f : 0.04f) ? hoch : Chance(d < 1300f ? 0.65f : 0.25f) ? breit : flach;
            return liste[zufall.Next(liste.Count)];
        }

        Werfen(2500, 0.82f, Gross);
        Werfen(5000, 0.78f, d => mittel[zufall.Next(mittel.Count)]);
        Werfen(12000, 0.74f, d => klein[zufall.Next(klein.Count)]);
        Werfen(20000, 0.8f, d => einzel[zufall.Next(einzel.Count)]);
        return anzahl;
    }

    static void Untergrund(Transform wurzel)
    {
        var erde = Stoff("Boden", 1024, (u, v) =>
        {
            float n = Rauschen(u * 3f, v * 3f, 3, 41) * 0.4f + Rauschen(u * 11f, v * 11f, 11, 43) * 0.25f + Rauschen(u * 47f, v * 47f, 47, 45) * 0.15f + Rauschen(u * 256f, v * 256f, 256, 47) * 0.2f;
            var c = Color.Lerp(new Color(0.13f, 0.12f, 0.11f), new Color(0.36f, 0.34f, 0.31f), n);
            float stein = Rauschen(u * 200f, v * 200f, 200, 53);
            return stein > 0.84f ? c * 1.45f : stein < 0.12f ? c * 0.65f : c;
        });

        Gelaende(wurzel, erde);
    }

    const float Grob = 10f;
    const float Fein = 2.5f;
    static readonly Dictionary<long, float> hoehen = new Dictionary<long, float>();
    static readonly HashSet<long> feinZellen = new HashSet<long>();

    static long Ecke(int x, int z) => (long)(x + 100000) * 1000000L + (z + 100000);

    static bool Bodentreffer(Vector3 p, out float hoehe)
    {
        hoehe = float.MinValue;
        foreach (var h in Physics.RaycastAll(new Vector3(p.x, 60f, p.z), Vector3.down, 80f, ~0, QueryTriggerInteraction.Ignore))
        {
            if (h.normal.y < 0.7f || h.point.y > 0.8f || h.point.y < -1f) continue;
            var b = h.collider.bounds;
            string n = h.collider.name;
            if (n.Contains("Strasse") && h.point.y < 0.1f) continue;
            if (!(n.Contains("Ground") || n.Contains("ground") || n.Contains("Road") || n.Contains("Strasse") || (b.size.x >= 8f && b.size.z >= 8f && b.size.y < 3f))) continue;
            hoehe = Mathf.Max(hoehe, h.point.y);
        }
        return hoehe > float.MinValue;
    }

    static float Messhoehe(float x, float z)
    {
        float tief = float.MaxValue;
        for (int i = -1; i <= 1; i++)
            for (int k = -1; k <= 1; k++)
                if (Bodentreffer(new Vector3(x + i * 1.25f, 0f, z + k * 1.25f), out float h)) tief = Mathf.Min(tief, h);
        if (tief < float.MaxValue) return tief - 0.035f;
        float best = BodenHoehe;
        foreach (float r in new[] { 2.5f, 5f, 7.5f })
            for (int i = 0; i < 8; i++)
            {
                float a = i * Mathf.PI / 4f;
                if (Bodentreffer(new Vector3(x + Mathf.Cos(a) * r, 0f, z + Mathf.Sin(a) * r), out float h)) best = Mathf.Max(best, h - 0.035f - r * 0.03f);
            }
        return best;
    }

    static float Hoehe(Vector2 p)
    {
        float lx = p.x - Mitte.x, lz = p.y - Mitte.z;
        int gx = Mathf.FloorToInt(lx / Grob), gz = Mathf.FloorToInt(lz / Grob);
        float zelle = feinZellen.Contains(Ecke(gx, gz)) ? Fein : Grob;
        int x = Mathf.FloorToInt(lx / zelle), z = Mathf.FloorToInt(lz / zelle);
        float fx = lx / zelle - x, fz = lz / zelle - z;
        float W(int a, int b) => hoehen.TryGetValue(Ecke(Mathf.RoundToInt(a * zelle / Fein), Mathf.RoundToInt(b * zelle / Fein)), out float h) ? h : BodenHoehe;
        return Mathf.Lerp(Mathf.Lerp(W(x, z), W(x + 1, z), fx), Mathf.Lerp(W(x, z + 1), W(x + 1, z + 1), fx), fz);
    }

    static void Gelaende(Transform wurzel, Material erde)
    {
        const float innen = 930f, aussen = 1850f;
        int n = Mathf.CeilToInt(aussen / Grob);
        int teile = Mathf.RoundToInt(Grob / Fein);
        hoehen.Clear();
        feinZellen.Clear();
        Physics.SyncTransforms();

        var zellen = new List<Vector2Int>();
        for (int x = -n; x < n; x++)
            for (int z = -n; z < n; z++)
            {
                float mx = (x + 0.5f) * Grob, mz = (z + 0.5f) * Grob;
                float r = Mathf.Sqrt(mx * mx + mz * mz);
                if (r < innen - 8f || r > aussen) continue;
                zellen.Add(new Vector2Int(x, z));
                if (r > 1300f) continue;
                bool belegt = false;
                for (int i = 0; i <= 4 && !belegt; i++)
                    for (int k = 0; k <= 4 && !belegt; k++)
                        belegt = Bodentreffer(Mitte + new Vector3((x + i / 4f) * Grob, 0f, (z + k / 4f) * Grob), out _);
                if (belegt) feinZellen.Add(Ecke(x, z));
            }

        void Grobecke(int x, int z)
        {
            long key = Ecke(x * teile, z * teile);
            if (!hoehen.ContainsKey(key)) hoehen[key] = Messhoehe(Mitte.x + x * Grob, Mitte.z + z * Grob);
        }
        foreach (var c in zellen)
        {
            Grobecke(c.x, c.y); Grobecke(c.x + 1, c.y); Grobecke(c.x, c.y + 1); Grobecke(c.x + 1, c.y + 1);
        }

        var fest = new HashSet<long>();
        foreach (var c in zellen)
        {
            if (!feinZellen.Contains(Ecke(c.x, c.y))) continue;
            foreach (var (dx, dz) in new[] { (-1, 0), (1, 0), (0, -1), (0, 1) })
            {
                if (feinZellen.Contains(Ecke(c.x + dx, c.y + dz))) continue;
                for (int i = 0; i <= teile; i++)
                {
                    int fx = c.x * teile + (dx == 0 ? i : dx > 0 ? teile : 0);
                    int fz = c.y * teile + (dz == 0 ? i : dz > 0 ? teile : 0);
                    int ax = dx == 0 ? c.x : c.x + (dx > 0 ? 1 : 0), az = dz == 0 ? c.y : c.y + (dz > 0 ? 1 : 0);
                    float a = hoehen[Ecke(ax * teile, az * teile)];
                    float b = hoehen[Ecke((ax + (dx == 0 ? 1 : 0)) * teile, (az + (dz == 0 ? 1 : 0)) * teile)];
                    hoehen[Ecke(fx, fz)] = Mathf.Lerp(a, b, i / (float)teile);
                    fest.Add(Ecke(fx, fz));
                }
            }
        }

        var index = new Dictionary<long, int>();
        var punkte = new List<Vector3>();
        var uv = new List<Vector2>();
        var tris = new List<int>();
        int Punkt(int fx, int fz)
        {
            long key = Ecke(fx, fz);
            if (index.TryGetValue(key, out int i)) return i;
            var welt = Mitte + new Vector3(fx * Fein, 0f, fz * Fein);
            if (!hoehen.TryGetValue(key, out float h)) hoehen[key] = h = Messhoehe(welt.x, welt.z);
            welt.y = h;
            punkte.Add(welt);
            uv.Add(new Vector2(welt.x, welt.z) / 31f);
            index[key] = punkte.Count - 1;
            return punkte.Count - 1;
        }
        foreach (var c in zellen)
        {
            int schritt = feinZellen.Contains(Ecke(c.x, c.y)) ? 1 : teile;
            for (int x = c.x * teile; x < (c.x + 1) * teile; x += schritt)
                for (int z = c.y * teile; z < (c.y + 1) * teile; z += schritt)
                {
                    int a = Punkt(x, z), b = Punkt(x, z + schritt), d = Punkt(x + schritt, z + schritt), e = Punkt(x + schritt, z);
                    tris.AddRange(new[] { a, b, d, a, d, e });
                }
        }
        Debug.Log("Spiel: Gelaende mit " + zellen.Count + " Zellen, davon " + feinZellen.Count + " fein.");
        var gras = Stoff("Wiese", 1024, (u, v) =>
        {
            float n = Rauschen(u * 3f, v * 3f, 3, 71) * 0.45f + Rauschen(u * 13f, v * 13f, 13, 73) * 0.3f + Rauschen(u * 128f, v * 128f, 128, 75) * 0.25f;
            var c = Color.Lerp(new Color(0.09f, 0.14f, 0.05f), new Color(0.3f, 0.4f, 0.14f), n);
            return Rauschen(u * 9f, v * 9f, 9, 79) > 0.7f ? Color.Lerp(c, new Color(0.3f, 0.24f, 0.16f), 0.6f) : c * (0.8f + 0.4f * Rauschen(u * 300f, v * 300f, 300, 81));
        });
        var erdig = new List<int>();
        var gruen = new List<int>();
        for (int i = 0; i < tris.Count; i += 3)
        {
            var m = (punkte[tris[i]] + punkte[tris[i + 1]] + punkte[tris[i + 2]]) / 3f;
            var p = new Vector2(m.x, m.z);
            float r = Vector2.Distance(p, new Vector2(Mitte.x, Mitte.z));
            bool wiese = r > 1540f + 70f * Rauschen(m.x / 90f, m.z / 90f, 512, 77) && !ImWerk(p, 6f);
            var ziel = wiese ? gruen : erdig;
            ziel.Add(tris[i]); ziel.Add(tris[i + 1]); ziel.Add(tris[i + 2]);
        }
        Flach(wurzel, "Boden", "Slumboden", punkte, uv, erdig, erde, true);
        Flach(wurzel, "Wiese", "Slumwiese", punkte, uv, gruen, gras, true);
    }

    static void Flach(Transform wurzel, string name, string datei, List<Vector3> punkte, List<Vector2> uv, List<int> tris, Material stoff, bool fest)
    {
        var netz = new Mesh { name = datei, indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
        netz.SetVertices(punkte);
        netz.SetUVs(0, uv);
        netz.SetTriangles(tris, 0);
        netz.RecalculateNormals();
        netz.RecalculateTangents();
        netz.RecalculateBounds();
        string pfad = Ordner + "/" + datei + ".asset";
        AssetDatabase.DeleteAsset(pfad);
        AssetDatabase.CreateAsset(netz, pfad);
        var go = new GameObject(name);
        go.transform.SetParent(wurzel, false);
        go.AddComponent<MeshFilter>().sharedMesh = netz;
        go.AddComponent<MeshRenderer>().sharedMaterial = stoff;
        if (fest) go.AddComponent<MeshCollider>().sharedMesh = netz;
    }

    static readonly List<(Vector2 p, Vector2 richtung, float halb)> raender = new List<(Vector2, Vector2, float)>();

    static void Strassen(Transform wurzel)
    {
        raender.Clear();
        linien.Clear();
        var punkte = new List<Vector3>();
        var uv = new List<Vector2>();
        var tris = new List<int>();
        float hoehe = 0f;
        int linienNummer = 0;

        void Zeichnen(List<Vector2> linie, float halb, bool imWerk = false)
        {
            hoehe = 0.022f + (linienNummer++ % 9) * 0.0022f;
            int anfang = punkte.Count;
            if (!imWerk) linien.Add((linie, halb));
            for (int i = 0; i < linie.Count; i++)
            {
                var richtung = (linie[Mathf.Min(i + 1, linie.Count - 1)] - linie[Mathf.Max(i - 1, 0)]).normalized;
                var seite = new Vector2(-richtung.y, richtung.x);
                float w = halb * Zahl(0.75f, 1.25f);
                foreach (var s in new[] { 1f, -1f })
                {
                    var p = linie[i] + seite * (w * s);
                    punkte.Add(new Vector3(p.x, Hoehe(p) + hoehe, p.y));
                    uv.Add(p / 9f);
                }
                if (imWerk || !ImWerk(linie[i], 4f)) raender.Add((linie[i], richtung, halb));
                if (i == 0) continue;
                if (!imWerk && (ImWerk(linie[i], 4f) || ImWerk(linie[i - 1], 4f))) continue;
                int a = anfang + (i - 1) * 2;
                tris.AddRange(new[] { a, a + 2, a + 1, a + 1, a + 2, a + 3 });
                StreckeRein(linie[i - 1], linie[i], halb);
            }
        }

        List<Vector2> Strahl(float winkel, float von, float bis, float schwanken)
        {
            var l = new List<Vector2>();
            float w = winkel, drift = 0f;
            for (float r = von; r <= bis; r += 18f)
            {
                l.Add(Polar(w, r));
                drift = drift * 0.7f + Zahl(-schwanken, schwanken);
                w += drift * 18f / r;
            }
            return l;
        }

        for (int i = 0; i < 4; i++)
        {
            float w = i * Mathf.PI / 2f;
            StreckeRein(Polar(w, Innen - 20f), Polar(w, 1112f), 13f);
            Zeichnen(Strahl(w, 1108f, 1690f, 0.22f), 6.5f);
        }
        for (int i = 0; i < 26; i++)
        {
            float w = (i + Zahl(0.2f, 0.8f)) * Mathf.PI * 2f / 26f;
            Zeichnen(Strahl(w, i % 2 == 0 ? Innen + 3f : Zahl(1010f, 1180f), Zahl(1430f, 1600f), 0.5f), Zahl(2.6f, 3.8f));
        }
        for (int i = 0; i < 150; i++)
        {
            float w = Zahl(0f, Mathf.PI * 2f), r = Zahl(960f, 1520f);
            var l = new List<Vector2>();
            var p = Polar(w, r);
            float kurs = Zahl(0f, Mathf.PI * 2f);
            for (int k = zufall.Next(5, 14); k > 0; k--)
            {
                if ((p - new Vector2(Mitte.x, Mitte.z)).magnitude < Innen + 4f) break;
                l.Add(p);
                kurs += Zahl(-0.6f, 0.6f);
                p += new Vector2(Mathf.Cos(kurs), Mathf.Sin(kurs)) * 16f;
            }
            if (l.Count > 2) Zeichnen(l, Zahl(1.6f, 2.6f));
        }
        foreach (var basis in new[] { 1000f, 1085f, 1175f, 1265f, 1355f, 1450f, 1545f })
        {
            var l = new List<Vector2>();
            int n = Mathf.RoundToInt(basis * Mathf.PI * 2f / 20f);
            float versatz = Zahl(0f, 10f);
            for (int i = 0; i <= n; i++)
            {
                float f = (i % n) / (float)n;
                l.Add(Polar(f * Mathf.PI * 2f, basis + 110f * (Rauschen(f * 22f + versatz, 0.3f, 4096, 91) - 0.5f) + 24f * (Rauschen(f * 90f, 0.7f, 90, 92) - 0.5f)));
            }
            Zeichnen(l, 3f);
        }
        Zeichnen(new List<Vector2> { new Vector2(-193f, -187f), new Vector2(-188f, -178f), new Vector2(-179f, -172f), new Vector2(-170f, -168f), new Vector2(Mitte.x, -160f) }, 2.5f);

        float tor = TorWinkel * Mathf.Deg2Rad;
        Zeichnen(Strahl(tor, 1085f, WerkInnen + 4f, 0f), 5f, true);
        Zeichnen(new List<Vector2> { Polar(tor, WerkInnen), Polar(tor, 1330f), Polar(130f * Mathf.Deg2Rad, 1400f), Polar(134f * Mathf.Deg2Rad, 1430f) }, 4f, true);

        Flach(wurzel, "Wege", "Slumwege", punkte, uv, tris, weg, true);
    }

    static void Leitungen(Transform wurzel)
    {
        var n = new Netzbau();
        foreach (var (grad, ende) in new[] { (113f, 1330f) })
        {
            float w = grad * Mathf.Deg2Rad;
            var a = Polar(w, Innen - 2f);
            var b = Polar(w, ende);
            var aussen = new Vector3(b.x - a.x, 0f, b.y - a.y).normalized;
            var quer = Vector3.Cross(Vector3.up, aussen);
            var von = new Vector3(a.x, 17f, a.y);
            var nach = new Vector3(b.x, 17f, b.y);
            float laenge = Vector3.Distance(von, nach);
            for (float s = 0f; s < laenge; s += 14f)
            {
                var p = von + aussen * s;
                var q = von + aussen * Mathf.Min(laenge, s + 14f);
                n.Rohr(p + quer * 2.2f, q + quer * 2.2f, 1.25f, 8, 14);
                n.Rohr(p - quer * 2.2f, q - quer * 2.2f, 1.25f, 8, 3);
                n.Rohr(p + quer * 2.2f, p + quer * 2.2f + aussen * 0.5f, 1.55f, 8, 8);
                n.Rohr(p - quer * 2.2f, p - quer * 2.2f + aussen * 0.5f, 1.55f, 8, 8);
            }
            for (float s = 12f; s < laenge; s += 34f)
            {
                var p = von + aussen * s;
                var drehung = Quaternion.LookRotation(aussen);
                foreach (var seite in new[] { -1f, 1f })
                    n.Klotz(new Vector3(p.x, -0.5f, p.z) + quer * (seite * 3.8f), new Vector3(0.9f, 16.5f, 0.9f), drehung, 8);
                n.Klotz(new Vector3(p.x, 14.8f, p.z), new Vector3(9f, 0.9f, 0.9f), drehung, 8);
            }
            StreckeRein(a, b, 6f);
        }
        var netz = n.Fertig("Leitungen");
        var go = new GameObject("Leitungen");
        go.transform.SetParent(wurzel, false);
        go.AddComponent<MeshFilter>().sharedMesh = netz;
        go.AddComponent<MeshRenderer>().sharedMaterial = atlas;
        go.AddComponent<MeshCollider>().sharedMesh = netz;
    }

    static void Bahn(Transform wurzel)
    {
        var n = new Netzbau();
        float w = BahnWinkel * Mathf.Deg2Rad;
        var aus = new Vector3(Mathf.Sin(w), 0f, Mathf.Cos(w));
        var quer = new Vector3(aus.z, 0f, -aus.x);
        float Schwung(float r)
        {
            float t = Mathf.InverseLerp(1016f, 1250f, r);
            return 45f * Mathf.Sin(t * 2f * Mathf.PI) * Mathf.Sin(t * Mathf.PI);
        }
        Vector3 Ort(float r, float seite, float y) => new Vector3(Mitte.x, y, Mitte.z) + aus * r + quer * (seite + Schwung(r));
        Quaternion Dreh(float r) => Quaternion.LookRotation(Ort(r + 1f, 0f, 0f) - Ort(r - 1f, 0f, 0f));
        var dreh = Quaternion.LookRotation(aus);
        void Balken(float r0, float r1, float seite, float breite, float unten, float dick, int kachel)
        {
            for (float r = r0; r < r1 - 0.01f; r += 6f)
            {
                float l = Mathf.Min(6f, r1 - r);
                Vector3 a = Ort(r, 0f, unten), b = Ort(r + l, 0f, unten);
                var d = Quaternion.LookRotation(b - a);
                n.Klotz((a + b) * 0.5f + d * new Vector3(seite, 0f, 0f), new Vector3(breite, dick, Vector3.Distance(a, b) + 0.15f), d, kachel);
            }
        }
        float anfang = BahnStadt - 38f, schluss = BahnWerk + 38f;
        float rampe = BahnHoehe + 1.15f;

        Balken(anfang, schluss, 0f, 6.4f, BahnHoehe - 0.9f, 0.82f, 8);
        foreach (var s in new[] { -1.4f, 1.4f }) Balken(anfang, schluss, s, 0.3f, BahnHoehe - 0.08f, 0.14f, 3);
        for (float r = anfang + 2f; r < schluss; r += 25f)
        {
            n.Klotz(Ort(r, 0f, -0.6f), new Vector3(2f, BahnHoehe - 0.9f, 2f), Dreh(r), 8);
            n.Klotz(Ort(r, 0f, BahnHoehe - 2f), new Vector3(7.6f, 1.1f, 2.6f), Dreh(r), 8);
        }

        foreach (float mitte in new[] { BahnStadt, BahnWerk })
        {
            Balken(mitte - 36f, mitte + 36f, 5.9f, 5.8f, rampe - 0.55f, 0.55f, 8);
            for (float r = mitte - 33f; r <= mitte + 33f; r += 13.2f)
                n.Klotz(Ort(r, 8.2f, -0.6f), new Vector3(0.6f, rampe + 0.1f, 0.6f), dreh, 8);
            for (int i = 0; i < 16; i++)
            {
                var m = Ort(mitte + Zahl(-32f, 32f), Zahl(5.2f, 7.4f), rampe);
                int farbe = new[] { 0, 1, 2, 3, 4, 11 }[zufall.Next(6)];
                n.Klotz(m, new Vector3(2.4f, 2.4f, 5.6f), dreh, farbe);
                if (i % 3 == 0) n.Klotz(m + Vector3.up * 2.4f, new Vector3(2.4f, 2.4f, 5.6f), dreh * Quaternion.Euler(0f, Zahl(-6f, 6f), 0f), farbe);
            }
            foreach (float s in new[] { -22f, 22f })
            {
                foreach (float seite in new[] { -4.4f, 9.4f })
                    n.Klotz(Ort(mitte + s, seite, -0.6f), new Vector3(0.8f, BahnHoehe + 9.1f, 0.8f), dreh, 10);
                n.Klotz(Ort(mitte + s, 2.5f, BahnHoehe + 8.5f), new Vector3(15f, 0.9f, 0.9f), dreh, 11);
                n.Klotz(Ort(mitte + s, 5.5f, BahnHoehe + 7.6f), new Vector3(1.2f, 0.9f, 1.6f), dreh, 12);
                n.Stab(Ort(mitte + s, 5.5f, BahnHoehe + 7.6f), Ort(mitte + s, 5.5f, BahnHoehe + 5f), 0.05f, 12);
            }
        }

        var netz = n.Fertig("Bahn");
        var go = new GameObject("Bahn");
        go.transform.SetParent(wurzel, false);
        go.AddComponent<MeshFilter>().sharedMesh = netz;
        go.AddComponent<MeshRenderer>().sharedMaterial = atlas;
        go.AddComponent<MeshCollider>().sharedMesh = netz;

        var zug = new GameObject("FabrikBahn").AddComponent<FabrikBahn>();
        zug.transform.SetParent(wurzel, false);
        zug.zugVorlage = Gueterzug();
        zug.halteStadt = Ort(BahnStadt, 0f, BahnHoehe);
        zug.halteWerk = Ort(BahnWerk, 0f, BahnHoehe);
        var bogen = new List<Vector3>();
        for (float r = 1250f; r >= 1016f; r -= 9f) bogen.Add(Ort(r, 0f, BahnHoehe));
        zug.punkte = Gueterstrecke(Ort(BahnWerk + 40f, 0f, BahnHoehe), zug.halteWerk, bogen, BahnHoehe);

        for (float r = Innen - 2f; r < BahnWerk + 40f; r += 16f)
        {
            Vector3 a = Ort(r, 0f, 0f), b = Ort(Mathf.Min(r + 16f, BahnWerk + 40f), 0f, 0f);
            StreckeRein(new Vector2(a.x, a.z), new Vector2(b.x, b.z), 6f);
        }
        var q2 = new Vector2(quer.x, quer.z);
        foreach (float mitte in new[] { BahnStadt, BahnWerk })
            StreckeRein(Polar(w, mitte - 38f) + q2 * 6f, Polar(w, mitte + 38f) + q2 * 6f, 9f);
    }

    [System.Serializable]
    class Halle { public float x, y, dx, dy; }

    [System.Serializable]
    class Stadtplan { public float[] gueter; public Halle halle; }

    static Vector3[] Gueterstrecke(Vector3 anfang, Vector3 werk, List<Vector3> bogen, float hoehe)
    {
        var plan = JsonUtility.FromJson<Stadtplan>(File.ReadAllText("Assets/Spiel/Labyrinth/Plan.json"));
        var punkte = new List<Vector3> { anfang, werk };
        punkte.AddRange(bogen);
        for (int i = 0; i < plan.gueter.Length; i += 2)
            punkte.Add(new Vector3(Mitte.x + plan.gueter[i], hoehe, Mitte.z + plan.gueter[i + 1]));
        punkte.Add(punkte[punkte.Count - 1] + new Vector3(plan.halle.dx, 0f, plan.halle.dy) * 40f);
        return punkte.ToArray();
    }

    static GameObject Gueterzug()
    {
        var n = new Netzbau();
        var gerade = Quaternion.identity;
        var muster = new GameObject("Gueterzug");
        int nummer = 0;
        void Wagen(float z, System.Action bauen)
        {
            n = new Netzbau();
            bauen();
            string name = "Gueterwagen_" + nummer++;
            Teil(muster.transform, name, n.Fertig(name), false);
            muster.transform.GetChild(muster.transform.childCount - 1).localPosition = new Vector3(0f, 0f, z);
        }
        void Kiste(float x, float y, float z, float b, float h, float t, int kachel) => n.Klotz(new Vector3(x, y, z), new Vector3(b, h, t), gerade, kachel);
        void Gestell(float z)
        {
            Kiste(0f, 0.45f, z, 3.2f, 0.45f, 3.4f, 12);
            foreach (float dz in new[] { -1f, 1f })
                foreach (float x in new[] { -1.4f, 1.4f })
                    n.Rohr(new Vector3(x - 0.18f, 0.55f, z + dz), new Vector3(x + 0.18f, 0.55f, z + dz), 0.55f, 10, 12);
        }
        void Rahmen(float z, float lang)
        {
            Gestell(z - lang / 2f + 2.4f);
            Gestell(z + lang / 2f - 2.4f);
            Kiste(0f, 1f, z, 3.8f, 0.45f, lang, 3);
            Kiste(0f, 1.05f, z + lang / 2f + 0.25f, 0.5f, 0.3f, 0.5f, 12);
        }
        void Lok(float z, float richtung)
        {
            Rahmen(z, 13.6f);
            Kiste(0f, 1.45f, z - richtung * 1.6f, 3.4f, 2.9f, 9.6f, 4);
            Kiste(0f, 1.45f, z + richtung * 4.6f, 3.9f, 3.5f, 2.8f, 11);
            Kiste(0f, 3.5f, z + richtung * 6.02f, 3.4f, 1.1f, 0.1f, 12);
            Kiste(0f, 4.95f, z + richtung * 4.4f, 3.4f, 0.25f, 3f, 12);
            foreach (float x in new[] { -1.4f, 1.4f }) Kiste(x, 1.9f, z + richtung * 6.05f, 0.45f, 0.35f, 0.12f, 14);
            for (float d = -5.6f; d <= 2.2f; d += 1.3f)
                foreach (float x in new[] { -1.72f, 1.72f }) Kiste(x, 2f, z + richtung * d, 0.08f, 1.8f, 0.9f, 12);
            for (int i = 0; i < 3; i++) Kiste(0f, 4.35f, z - richtung * (4.8f - i * 2.8f), 2.2f, 0.45f, 2f, 0);
            n.Prisma(new Vector3(0f, 4.8f, z - richtung * 4.8f), 0.5f, 0.6f, 8, 12);
        }
        void Container(float z, float lang, int unten, int oben)
        {
            Rahmen(z, 12f);
            Kiste(0f, 1.45f, z, 3.4f, 2.7f, lang, unten);
            if (oben >= 0) Kiste(0f, 4.15f, z, 3.4f, 1.5f, lang * 0.55f, oben);
            for (float d = -lang / 2f + 0.3f; d <= lang / 2f - 0.2f; d += 1.4f)
                foreach (float x in new[] { -1.73f, 1.73f }) Kiste(x, 1.5f, z + d, 0.08f, 2.6f, 0.12f, 12);
        }
        void Kessel(float z)
        {
            Rahmen(z, 12f);
            n.Rohr(new Vector3(0f, 3.1f, z - 5.2f), new Vector3(0f, 3.1f, z + 5.2f), 1.65f, 14, 14);
            foreach (float d in new[] { -5.3f, -2f, 2f, 5.3f }) n.Rohr(new Vector3(0f, 3.1f, z + d - 0.12f), new Vector3(0f, 3.1f, z + d + 0.12f), 1.75f, 14, 3);
            foreach (float d in new[] { -5.2f, 5.2f }) Kiste(0f, 2.1f, z + d, 2.3f, 2f, 0.1f, 14);
            foreach (float d in new[] { -3f, 3f }) Kiste(0f, 1.45f, z + d, 2.8f, 0.5f, 0.8f, 12);
            n.Prisma(new Vector3(0f, 4.6f, z), 0.55f, 0.5f, 10, 3);
        }
        void Erz(float z)
        {
            Rahmen(z, 12f);
            foreach (float x in new[] { -1.8f, 1.8f }) Kiste(x, 1.45f, z, 0.25f, 2.2f, 11.4f, 1);
            foreach (float d in new[] { -5.6f, 5.6f }) Kiste(0f, 1.45f, z + d, 3.6f, 2.2f, 0.25f, 1);
            for (int i = 0; i < 70; i++)
                n.Klotz(new Vector3(Zahl(-1.3f, 1.3f), 2.6f + Zahl(0f, 0.9f), z + Zahl(-4.8f, 4.8f)), Vector3.one * Zahl(0.5f, 1.2f), Quaternion.Euler(Zahl(-30f, 30f), Zahl(0f, 360f), Zahl(-30f, 30f)), 15);
        }
        Wagen(26.6f, () => Lok(0f, 1f));
        Wagen(13f, () => Container(0f, 11.2f, 1, 2));
        Wagen(0f, () => Kessel(0f));
        Wagen(-13f, () => Erz(0f));
        Wagen(-26.6f, () => Lok(0f, -1f));

        var vorlage = PrefabUtility.SaveAsPrefabAsset(muster, Ordner + "/Gueterzug.prefab");
        Object.DestroyImmediate(muster);
        return vorlage;
    }

    static Material Waechterstoff(string teil)
    {
        string anfang = "Assets/combat-robot/textures/2022_10_31_Robot_LP4_" + teil + "_";
        Texture2D Bild(string art) => AssetDatabase.LoadAssetAtPath<Texture2D>(anfang + art + ".png");
        string pfad = Ordner + "/Waechter_" + teil + ".mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(pfad);
        if (mat == null)
        {
            mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            AssetDatabase.CreateAsset(mat, pfad);
        }
        mat.SetTexture("_BaseMap", Bild("BaseColor"));
        var licht = Bild(teil == "Torse" ? "Emissive3" : "Emissive");
        if (licht != null)
        {
            mat.SetTexture("_EmissionMap", licht);
            mat.SetColor("_EmissionColor", Color.white * 2f);
            mat.EnableKeyword("_EMISSION");
        }
        mat.SetFloat("_Metallic", 0.55f);
        mat.SetFloat("_Smoothness", 0.4f);
        EditorUtility.SetDirty(mat);
        return mat;
    }

    static void Werkzaun(Transform wurzel)
    {
        var halter = new GameObject("Werkzaun").transform;
        halter.SetParent(wurzel, false);
        var sperre = new GameObject("Sperre").transform;
        sperre.SetParent(halter, false);
        var vorlage = Vorlage("damaged_roadblock_01.glb");
        float tor = TorWinkel * Mathf.Deg2Rad;
        var torPunkt = Polar(tor, WerkInnen);
        const float stueck = 6.2f;
        int anzahl = 0;

        void Glied(Vector2 a, Vector2 b)
        {
            var m = (a + b) * 0.5f;
            if (Vector2.Distance(m, torPunkt) < 11f) return;
            var d = b - a;
            var dreh = Quaternion.LookRotation(new Vector3(d.x, 0f, d.y));
            var platz = new GameObject("Zaun").transform;
            var go = (GameObject)PrefabUtility.InstantiatePrefab(vorlage, platz.gameObject.scene);
            go.transform.SetParent(platz, false);
            Leicht.Ersetzen(go);
            go.transform.localScale *= stueck / 3.54f;
            var gr = Grenzen(go);
            go.transform.position += new Vector3(-gr.center.x, -gr.min.y, -gr.center.z);
            var gruppe = platz.gameObject.AddComponent<LODGroup>();
            gruppe.SetLODs(new[] { new LOD(0.012f, platz.GetComponentsInChildren<Renderer>()) });
            gruppe.RecalculateBounds();
            platz.SetParent(halter, false);
            platz.SetPositionAndRotation(new Vector3(m.x, BodenHoehe - 0.05f, m.y), dreh);
            var wand = new GameObject("Wand");
            wand.transform.SetParent(sperre, false);
            wand.transform.SetPositionAndRotation(new Vector3(m.x, 7f, m.y), dreh);
            wand.AddComponent<BoxCollider>().size = new Vector3(1.3f, 14f, d.magnitude + 0.3f);
            anzahl++;
        }
        void Linie(System.Func<float, Vector2> ort, float laenge)
        {
            int k = Mathf.CeilToInt(laenge / stueck);
            for (int i = 0; i < k; i++) Glied(ort(i / (float)k), ort((i + 1) / (float)k));
            for (float s = 0f; s <= laenge; s += 12f) StreckeRein(ort(Mathf.Clamp01(s / laenge)), ort(Mathf.Clamp01((s + 12f) / laenge)), 7f);
        }
        float von = WerkVon * Mathf.Deg2Rad, bis = WerkBis * Mathf.Deg2Rad;
        Linie(t => Polar(Mathf.Lerp(von, bis, t), WerkInnen), WerkInnen * (bis - von));
        Linie(t => Polar(Mathf.Lerp(von, bis, t), WerkAussen), WerkAussen * (bis - von));
        Linie(t => Polar(von, Mathf.Lerp(WerkInnen, WerkAussen, t)), WerkAussen - WerkInnen);
        Linie(t => Polar(bis, Mathf.Lerp(WerkInnen, WerkAussen, t)), WerkAussen - WerkInnen);
        foreach (var (grad, r) in new[] { (109.5f, WerkInnen + 9f), (118f, WerkInnen + 9f), (123.5f, WerkInnen + 9f), (131f, WerkInnen + 9f), (142f, WerkInnen + 9f), (152f, WerkInnen + 9f), (160.5f, WerkInnen + 9f),
                     (109.5f, WerkAussen - 9f), (135f, WerkAussen - 9f), (160.5f, WerkAussen - 9f) })
        {
            var p = Polar(grad * Mathf.Deg2Rad, r);
            var platz = new GameObject("Wachturm").transform;
            var turm = Stell("gta_6_prison_tower__guard_tower__watchtower.glb", platz, 1f, 60f, 60f, true, false, 1f);
            turm.transform.localScale *= 15f / Grenzen(turm).size.y;
            var gt = Grenzen(turm);
            turm.transform.position += new Vector3(-gt.center.x, -gt.min.y, -gt.center.z);
            FeldRein(new Feld(p, gt.extents.x, gt.extents.z, grad));
            Setzen(platz, halter, p, grad + 180f, 0.02f);
        }
        StreckeRein(Polar(tor, 1150f), Polar(tor, WerkInnen), 8f);

        var aus = new Vector3(Mathf.Sin(tor), 0f, Mathf.Cos(tor));
        var quer = new Vector3(aus.z, 0f, -aus.x);
        var mitte = new Vector3(torPunkt.x, 0f, torPunkt.y);
        var n = new Netzbau();
        foreach (float seite in new[] { -11f, 11f })
        {
            n.Klotz(mitte + quer * seite, new Vector3(2.4f, 7.5f, 2.4f), Quaternion.LookRotation(aus), 8);
            n.Klotz(mitte + quer * seite + Vector3.up * 7.5f, new Vector3(1.2f, 0.7f, 1.2f), Quaternion.LookRotation(aus), 4);
        }
        n.Klotz(mitte + Vector3.up * 7f, new Vector3(22f, 0.8f, 0.8f), Quaternion.LookRotation(aus), 11);
        var netz = n.Fertig("Werktor");
        var rahmen = new GameObject("Werktor");
        rahmen.transform.SetParent(halter, false);
        rahmen.AddComponent<MeshFilter>().sharedMesh = netz;
        rahmen.AddComponent<MeshRenderer>().sharedMaterial = atlas;
        rahmen.AddComponent<MeshCollider>().sharedMesh = netz;

        var roboter = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/combat-robot/source/2022_11_11_Robot3.fbx");
        var waechter = new GameObject("Waechter").transform;
        var mech = (GameObject)PrefabUtility.InstantiatePrefab(roboter, waechter.gameObject.scene);
        PrefabUtility.UnpackPrefabInstance(mech, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
        mech.transform.SetParent(waechter, false);
        var stoffe = new Dictionary<string, Material>();
        foreach (var r in mech.GetComponentsInChildren<Renderer>())
        {
            if (r.name.StartsWith("Floor")) { Object.DestroyImmediate(r.gameObject); continue; }
            r.sharedMaterials = r.sharedMaterials.Select(m =>
            {
                string name = m != null ? m.name : "";
                string teil = name.Contains("Hand") ? "Hands" : name.Contains("Leg") ? "Legs" : "Torse";
                if (!stoffe.TryGetValue(teil, out var neu)) stoffe[teil] = neu = Waechterstoff(teil);
                return neu;
            }).ToArray();
        }
        var g = Grenzen(mech);
        mech.transform.position += new Vector3(-g.center.x, -g.min.y, -g.center.z);
        var kasten = waechter.gameObject.AddComponent<BoxCollider>();
        kasten.center = new Vector3(0f, g.size.y / 2f, 0f);
        kasten.size = new Vector3(3.6f, g.size.y, 3.2f);
        waechter.SetParent(halter, false);
        var ort = mitte + quer * 7f - aus * 3.5f;
        waechter.SetPositionAndRotation(new Vector3(ort.x, BodenHoehe, ort.z), Quaternion.LookRotation(-aus));
        Debug.Log("Spiel: Werkzaun mit " + anzahl + " Zaunfeldern, Waechter " + g.size.ToString("F1"));
        Polizeiwache(halter);
    }

    static void Polizeiwache(Transform halter)
    {
        float tor = TorWinkel * Mathf.Deg2Rad;
        var torPunkt = Polar(tor, WerkInnen);
        var aus = new Vector3(Mathf.Sin(tor), 0f, Mathf.Cos(tor));
        var quer = new Vector3(aus.z, 0f, -aus.x);
        var mitte = new Vector3(torPunkt.x, 0f, torPunkt.y);

        var alt = halter.Find("Polizeiwache");
        if (alt != null) Object.DestroyImmediate(alt.gameObject);
        var wache = new GameObject("Polizeiwache").transform;
        wache.SetParent(halter, false);
        var vorlage = Vorlage("Assets/mech_robotic_police_3d_model_w_scifi_gun.glb");
        var mech = (GameObject)PrefabUtility.InstantiatePrefab(vorlage, halter.gameObject.scene);
        mech.transform.SetParent(wache, false);
        mech.transform.localScale *= 3.2f / Grenzen(mech).size.y;
        var g = Grenzen(mech);
        mech.transform.position += new Vector3(-g.center.x, -g.min.y, -g.center.z);
        var kasten = wache.gameObject.AddComponent<BoxCollider>();
        kasten.center = new Vector3(0f, 1.6f, 0f);
        kasten.size = new Vector3(1.8f, 3.2f, 1.2f);
        var ort = mitte - quer * 7f - aus * 3.5f;
        wache.SetPositionAndRotation(new Vector3(ort.x, BodenHoehe, ort.z), Quaternion.LookRotation(-aus));
        Debug.Log("Spiel: Polizeiwache am Werkstor bei " + wache.position.ToString("F0"));
    }

    public static void PolizeiwacheNachruesten()
    {
        var szene = EditorSceneManager.OpenScene(SzenenPfad, OpenSceneMode.Single);
        var halter = szene.GetRootGameObjects().SelectMany(w => w.GetComponentsInChildren<Transform>()).First(t => t.name == "Werkzaun");
        Polizeiwache(halter);
        KolliderPruefen(szene);
        EditorSceneManager.SaveScene(szene);
    }

    public static bool Brauchbar(Mesh mesh)
    {
        if (mesh == null) return false;
        for (int s = 0; s < mesh.subMeshCount; s++)
        {
            if (mesh.GetTopology(s) != MeshTopology.Triangles) return false;
        }
        var v = mesh.vertices;
        var t = mesh.triangles;
        for (int i = 0; i + 2 < t.Length; i += 3)
        {
            if (Vector3.Cross(v[t[i + 1]] - v[t[i]], v[t[i + 2]] - v[t[i]]).sqrMagnitude > 1e-12f) return true;
        }
        return false;
    }

    static void KolliderPruefen(UnityEngine.SceneManagement.Scene szene)
    {
        var ergebnis = new Dictionary<Mesh, bool>();
        int weg = 0;
        foreach (var k in szene.GetRootGameObjects().SelectMany(w => w.GetComponentsInChildren<MeshCollider>(true)).ToList())
        {
            var mesh = k.sharedMesh;
            if (mesh != null && !ergebnis.TryGetValue(mesh, out var gut)) ergebnis[mesh] = Brauchbar(mesh);
            if (mesh != null && ergebnis[mesh]) continue;
            Object.DestroyImmediate(k);
            weg++;
        }
        Debug.Log("Spiel: unbrauchbare Mesh-Kollider entfernt: " + weg);
    }

    static GameObject Vorlage(string pfad)
    {
        string voll = pfad.StartsWith("Assets/") ? pfad : Modelle + pfad;
        var go = AssetDatabase.LoadAssetAtPath<GameObject>(voll);
        if (go == null) throw new System.Exception("Modell fehlt: " + voll);
        return go;
    }

    static Bounds Grenzen(GameObject go)
    {
        var rs = go.GetComponentsInChildren<Renderer>();
        var b = rs[0].bounds;
        foreach (var r in rs) b.Encapsulate(r.bounds);
        return b;
    }

    static float Boden(GameObject vorlage, GameObject go, Bounds b)
    {
        if (!bodenAnteil.TryGetValue(vorlage, out float anteil))
        {
            const int N = 200;
            var flaeche = new float[N];
            foreach (var mf in go.GetComponentsInChildren<MeshFilter>())
            {
                var v = mf.sharedMesh.vertices;
                for (int i = 0; i < v.Length; i++) v[i] = mf.transform.TransformPoint(v[i]);
                var d = mf.sharedMesh.triangles;
                for (int i = 0; i < d.Length; i += 3)
                {
                    var n = Vector3.Cross(v[d[i + 1]] - v[d[i]], v[d[i + 2]] - v[d[i]]);
                    float g = n.magnitude;
                    if (g <= 0f || n.y / g < 0.85f) continue;
                    float h = ((v[d[i]].y + v[d[i + 1]].y + v[d[i + 2]].y) / 3f - b.min.y) / b.size.y;
                    if (h < 0f || h > 0.4f) continue;
                    flaeche[Mathf.Min(N - 1, (int)(h * N))] += g;
                }
            }
            int beste = 0;
            for (int i = 1; i < N; i++) if (flaeche[i] > flaeche[beste]) beste = i;
            anteil = flaeche[beste] > 0f ? (beste + 0.5f) / N : 0f;
            bodenAnteil[vorlage] = anteil;
        }
        return b.min.y + anteil * b.size.y;
    }

    static GameObject Stell(string pfad, Transform eltern, float mass, float maxX, float maxZ, bool fest, bool scan, float hoehenMass, System.Func<Renderer, bool> behalten = null)
    {
        var vorlage = Vorlage(pfad);
        var go = (GameObject)PrefabUtility.InstantiatePrefab(vorlage, eltern.gameObject.scene);
        if (behalten != null)
        {
            PrefabUtility.UnpackPrefabInstance(go, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            foreach (var r in go.GetComponentsInChildren<Renderer>())
            {
                if (behalten(r)) continue;
                var filter = r.GetComponent<MeshFilter>();
                Object.DestroyImmediate(r);
                if (filter != null) Object.DestroyImmediate(filter);
            }
        }
        Leicht.Ersetzen(go);
        go.transform.SetParent(eltern, false);
        Deckel(go, pfad);
        go.transform.localScale *= mass;
        var b = Grenzen(go);
        float f = Mathf.Min(1f, maxX / b.size.x, maxZ / b.size.z);
        if (f < 1f) go.transform.localScale *= f;
        if (hoehenMass != 1f)
        {
            var oben = go.transform.InverseTransformDirection(Vector3.up);
            var s = go.transform.localScale;
            int achse = Mathf.Abs(oben.x) > 0.7f ? 0 : Mathf.Abs(oben.y) > 0.7f ? 1 : 2;
            s[achse] *= hoehenMass;
            go.transform.localScale = s;
        }
        b = Grenzen(go);
        float boden = scan ? Boden(vorlage, go, b) : b.min.y;
        go.transform.position += new Vector3(-b.center.x, -boden, -b.center.z);
        if (fest)
            foreach (var mf in go.GetComponentsInChildren<MeshFilter>())
                if (mf.sharedMesh != null && mf.GetComponent<Collider>() == null)
                    mf.gameObject.AddComponent<MeshCollider>().sharedMesh = mf.sharedMesh;
        return go;
    }

    static (Transform platz, Vector2 halb) Vorbereitet(string pfad, float mass, float max, bool fest, bool scan, float hoehenMass, System.Func<Renderer, bool> behalten = null)
    {
        var platz = new GameObject(Path.GetFileNameWithoutExtension(pfad)).transform;
        Stell(pfad, platz, mass, max, max, fest, scan, hoehenMass, behalten);
        var b = Grenzen(platz.gameObject);
        return (platz, new Vector2(b.extents.x, b.extents.z));
    }

    static void Setzen(Transform platz, Transform eltern, Vector2 p, float grad, float ausblenden)
    {
        var gruppe = platz.gameObject.AddComponent<LODGroup>();
        gruppe.SetLODs(new[] { new LOD(ausblenden, platz.GetComponentsInChildren<Renderer>()) });
        gruppe.RecalculateBounds();
        platz.SetParent(eltern, false);
        platz.SetPositionAndRotation(new Vector3(p.x, BodenHoehe, p.y), Quaternion.Euler(0f, grad, 0f));
    }

    static void Kulisse(Transform wurzel)
    {
        var halter = new GameObject("Kulisse").transform;
        halter.SetParent(wurzel, false);
        var teile = new (string pfad, float winkel, float radius, float mass, float max, bool fest, bool scan, string weg)[]
        {
            ("steel_mill_steel_plant_factory_chimney.glb", 137f, 1545f, 1f, 600f, true, true, null),
            ("thermal_power_plant__cooling_tower.glb", 113f, 1670f, 1f, 600f, true, true, null),
            ("thermal_power_plant__cooling_tower.glb", 157f, 1630f, 1f, 600f, true, true, null),
            ("abandoned_chemical_plant_rudersdorf__-rawscan.glb", 122f, 1700f, 13f, 600f, true, true, null),
            ("abandoned_warehouse.glb", 151f, 1370f, 1f, 80f, true, true, "Background"),
            ("abandoned_warehouse.glb", 144f, 1755f, 1f, 80f, true, true, "Background"),
            ("construction_site_building_site_architecture.glb", 200f, 1700f, 1f, 600f, false, true, null),
            ("construction_site_building_site_architecture.glb", 338f, 1700f, 1f, 600f, false, true, null),
            ("postwar_city_-_exterior_scene.glb", 250f, 1700f, 1f, 600f, true, true, "Sphere"),
            ("the_abandoned_ahvenisto_ski_jump_tower.glb", 62f, 1690f, 1f, 600f, true, true, null),
            ("abandoned_hospital_part_three.glb", 292f, 1430f, 1f, 110f, true, false, null),
            ("abandoned_pool.glb", 36f, 1650f, 1.6f, 600f, true, true, null)
        };
        foreach (var t in teile)
        {
            System.Func<Renderer, bool> behalten = null;
            if (t.weg != null) { string weg = t.weg; behalten = r => !r.name.StartsWith(weg); }
            var (platz, halb) = Vorbereitet(t.pfad, t.mass, t.max, t.fest, t.scan, 1f, behalten);
            var p = Polar(t.winkel * Mathf.Deg2Rad, t.radius);
            float grad = t.winkel + (ImWerk(p, 0f) ? 0f : Zahl(-30f, 30f));
            FeldRein(new Feld(p, halb.x * 0.9f, halb.y * 0.9f, grad));
            Setzen(platz, halter, p, grad, 0.04f);
            Debug.Log("Spiel: Kulisse " + t.pfad + " halb " + halb.ToString("F0"));
        }
    }

    static void Grossbauten(Transform wurzel)
    {
        var halter = new GameObject("Hochhaeuser").transform;
        halter.SetParent(wurzel, false);

        var viertel = new List<(Vector2 mitte, float grad)>();
        for (int i = 0; i < 34; i++)
        {
            float winkel = (i + Zahl(0.15f, 0.85f)) * 360f / 34f;
            float d = i % 3 == 0 ? Zahl(1180f, 1390f) : Zahl(990f, 1130f);
            viertel.Add((Polar(winkel * Mathf.Deg2Rad, d), winkel));
        }
        var gross = new List<Feld>();

        bool Passt(Feld f)
        {
            var ax = new Vector2(f.cos, -f.sin);
            var az = new Vector2(f.sin, f.cos);
            int nx = Mathf.Max(1, Mathf.CeilToInt(f.ex * 2f / 4f)), nz = Mathf.Max(1, Mathf.CeilToInt(f.ez * 2f / 4f));
            for (int i = 0; i <= nx; i++)
                for (int k = 0; k <= nz; k++)
                {
                    var p = f.mitte + ax * (-f.ex + 2f * f.ex * i / nx) + az * (-f.ez + 2f * f.ez * k / nz);
                    if ((p - new Vector2(Mitte.x, Mitte.z)).magnitude < Innen + 5f) return false;
                    if (ImWerk(p, 5f)) return false;
                    if (strassen.Irgendeins(p, 9f, s => s.Abstand(p) < 2.5f)) return false;
                    if (felder.Irgendeins(p, 2f, o => o.Abstand(p) < 1.5f)) return false;
                }
            foreach (var o in gross)
            {
                if (Vector2.Distance(o.mitte, f.mitte) > 120f) continue;
                if (Ueberlappt(f, o, 1.6f)) return false;
            }
            return true;
        }

        void Verteilen(int menge, float von, float bis, System.Func<(Transform platz, Vector2 halb)> baue, float ausblenden)
        {
            int gesetzt = 0;
            for (int versuch = 0; versuch < menge * 4 && gesetzt < menge; versuch++)
            {
                var ding = baue();
                bool ok = false;
                for (int probe = 0; probe < 30 && !ok; probe++)
                {
                    Vector2 p;
                    float grad;
                    if (Chance(0.75f))
                    {
                        var v = viertel[zufall.Next(viertel.Count)];
                        float a = Zahl(0f, Mathf.PI * 2f), d = Mathf.Sqrt(Zahl(0f, 1f)) * 75f;
                        p = v.mitte + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * d;
                        grad = v.grad + 90f * zufall.Next(4) + Zahl(-5f, 5f);
                    }
                    else
                    {
                        float winkel = Zahl(0f, 360f);
                        p = Polar(winkel * Mathf.Deg2Rad, Zahl(von, bis));
                        grad = winkel + 90f * zufall.Next(4) + Zahl(-12f, 12f);
                    }
                    var f = new Feld(p, ding.halb.x, ding.halb.y, grad);
                    if (!Passt(f)) continue;
                    gross.Add(f);
                    Setzen(ding.platz, halter, p, grad, ausblenden);
                    ok = true;
                }
                if (ok) gesetzt++;
                else Object.DestroyImmediate(ding.platz.gameObject);
            }
            Debug.Log("Spiel: " + gesetzt + " von " + menge + " Grossbauten gesetzt.");
        }

        const string vida = "Assets/Vida/";
        for (int i = 0; i < 12; i++)
        {
            string haus = "Building #" + (i % 6 + 1) + " ";
            Verteilen(1, 1100f, 1550f, () => Vorbereitet("post-apocalyptic_buildings.glb", 4f, 600f, true, false, 1f, r => r.name.StartsWith(haus)), 0.03f);
        }
        Verteilen(34, 950f, 1300f, () => Vorbereitet("abandoned_building_gameready.glb", 1000f, Zahl(17f, 24f), true, false, Zahl(0.8f, 1.15f)), 0.02f);
        Verteilen(60, 960f, 1500f, () => Vorbereitet("game-ready_an_abandoned_shop.glb", 1000f, Zahl(14f, 19f), true, false, 1f), 0.025f);
        Verteilen(10, 1150f, 1550f, () => Vorbereitet("abandoned_house__hunt_showdown_style_fan_art.glb", 1000f, Zahl(22f, 27f), true, true, 1f), 0.035f);
        Verteilen(40, 1200f, 1620f, () => Vorbereitet("abandoned_house.glb", 1000f, Zahl(10f, 13f), true, false, 1f), 0.025f);
        Verteilen(3, 1050f, 1400f, () => Vorbereitet("silent_hill_3-toilet.glb", 1000f, 13f, true, false, 1f), 0.03f);
        void Neu(string datei, int menge, float min, float max, float von, float bis, bool scan = false, float ausblenden = 0.022f) =>
            Verteilen(menge, von, bis, () => Vorbereitet(datei, 1000f, Zahl(min, max), true, scan, 1f), ausblenden);
        Neu("futuristic_dystopian_city_gameready.glb", 5, 38f, 46f, 950f, 1100f);
        Neu("asian_buildings_set.glb", 8, 34f, 44f, 960f, 1350f);
        Neu("city2.glb", 6, 46f, 56f, 1000f, 1400f);
        Neu("building_pack.glb", 8, 40f, 50f, 1000f, 1400f);
        Neu("destroyed_buildings.glb", 5, 42f, 52f, 1150f, 1450f);
        Neu("old_waverly_town_hall_v2.glb", 3, 34f, 38f, 1000f, 1300f, true, 0.035f);
        Neu("groombridge_station_building.glb", 3, 28f, 34f, 1050f, 1350f, true, 0.035f);
        Neu("building_set.glb", 12, 28f, 34f, 970f, 1350f);
        Neu("intimes_kino__wall_of_fame_in_friedrichshain.glb", 5, 24f, 28f, 960f, 1300f, true);
        Neu("downtown_mars_by_sebastien_mr._d_boileau.glb", 8, 20f, 26f, 960f, 1400f, true);
        Neu("asia_building.glb", 34, 15f, 22f, 950f, 1300f);
        Neu("destroyed_building_variation.glb", 22, 13f, 18f, 1100f, 1500f);
        Neu("post_apocalyptic_building_-_lowpoly.glb", 24, 11f, 15f, 970f, 1500f);
        Neu("favela.glb", 6, 14f, 21f, 960f, 1500f, true);
        Neu("post-apocalyptic__house__dirty__old__wooden.glb", 14, 8f, 12f, 1150f, 1520f, true, 0.02f);
        Neu("graffiti_railway_tank.glb", 5, 11f, 12.5f, 1180f, 1500f);
        Neu("subway_car.glb", 3, 16f, 19f, 1150f, 1500f);
        Neu("post_apocalyptic_shipping_container.glb", 10, 8.5f, 9.5f, 960f, 1520f);
        Neu("Assets/Vida/Ruin_Building/ruined_building.glb", 12, 18f, 26f, 1100f, 1500f, true);
        Neu("Assets/Vida/Wall/wall_of_cars_free_raw_scan.glb", 6, 24f, 30f, 1150f, 1520f, true, 0.03f);
        Verteilen(2, 1050f, 1300f, () => Vorbereitet("old_stairs.glb", 2f, 12f, true, false, 1f), 0.03f);
        Verteilen(16, 960f, 1400f, () => Vorbereitet(vida + "abandoned_city_street_for_games-2.glb", 1000f, Zahl(58f, 78f), true, false, Zahl(1f, 1.5f)), 0.02f);
        Verteilen(4, 1000f, 1400f, () => Vorbereitet(vida + "brutalist_building.glb", 1000f, Zahl(28f, 36f), true, false, 1f), 0.03f);
        var fassade = FassadenKern();
        Verteilen(40, 950f, 1150f, () => fassade(), 0.02f);
        Verteilen(36, 950f, 1200f, () => Vorbereitet(vida + "korean-apartment/source/Korean_Apartment.glb", 1000f, Zahl(16f, 22f), true, false, 1f), 0.02f);
        Verteilen(50, 960f, 1450f, () => Vorbereitet(vida + "Ruin_Building/construction_site_building.glb", 1000f, Zahl(17f, 25f), true, false, Zahl(0.9f, 1.4f)), 0.025f);
        Verteilen(55, 950f, 1400f, () => Vorbereitet(vida + "Ruin_Building/old_concrete_building_pack__lowpoly.glb", 1000f, Zahl(26f, 34f), true, false, Zahl(1f, 1.6f)), 0.025f);
        Verteilen(10, 1000f, 1500f, () => Vorbereitet("ruined_donetsk_airport_metro_store_winter.glb", 0.3f, 36f, true, true, 1f), 0.03f);
        Verteilen(45, 950f, 1400f, () => Vorbereitet("old-concete-building-pack-lowpoly/source/old concete building/old concete building.fbx", Zahl(0.9f, 1.2f), 36f, true, false, Zahl(0.9f, 1.8f)), 0.02f);
        Verteilen(45, 950f, 1400f, () => Vorbereitet("old-building-pack-lowpoly/source/Buildings/Buildings.fbx", Zahl(1.05f, 1.35f), 30f, true, false, Zahl(0.9f, 1.5f)), 0.025f);
        Verteilen(110, 945f, 1520f, () => Vorbereitet("old-building-lowpoly/source/concrete building/concrete building.fbx", Zahl(0.9f, 1.35f), 13f, true, false, Zahl(0.8f, 2.1f)), 0.02f);
        foreach (var f in gross) FeldRein(f);
    }

    static bool Ueberlappt(Feld a, Feld b, float rand)
    {
        var d = b.mitte - a.mitte;
        Vector2 ax = new Vector2(a.cos, -a.sin), az = new Vector2(a.sin, a.cos), bx = new Vector2(b.cos, -b.sin), bz = new Vector2(b.sin, b.cos);
        foreach (var achse in new[] { ax, az, bx, bz })
        {
            float ra = a.ex * Mathf.Abs(Vector2.Dot(ax, achse)) + a.ez * Mathf.Abs(Vector2.Dot(az, achse));
            float rb = b.ex * Mathf.Abs(Vector2.Dot(bx, achse)) + b.ez * Mathf.Abs(Vector2.Dot(bz, achse));
            if (Mathf.Abs(Vector2.Dot(d, achse)) > ra + rb + rand) return false;
        }
        return true;
    }

    static readonly Dictionary<string, Mesh> daecher = new Dictionary<string, Mesh>();

    static void Deckel(GameObject go, string pfad)
    {
        bool hof = pfad.EndsWith("concrete building.fbx"), pack = pfad.EndsWith("Buildings.fbx");
        if (!hof && !pack) return;
        if (!daecher.TryGetValue(pfad, out var netz))
        {
            var bau = new Netzbau();
            var gruppen = go.GetComponentsInChildren<Renderer>().GroupBy(r => pack ? r.name.Split('.')[0] : "alle");
            foreach (var g in gruppen)
            {
                var b = g.First().bounds;
                foreach (var r in g) b.Encapsulate(r.bounds);
                float y = b.max.y - 0.55f;
                bau.Klotz(new Vector3(b.center.x, y, b.center.z), new Vector3(b.size.x - 0.3f, 0.28f, b.size.z - 0.3f), Quaternion.identity, 8);
                for (int i = 0; i < 7; i++)
                {
                    var p = new Vector3(b.center.x + Zahl(-0.35f, 0.35f) * b.size.x, y + 0.28f, b.center.z + Zahl(-0.35f, 0.35f) * b.size.z);
                    if (i == 0)
                    {
                        bau.Prisma(p + Vector3.up * 0.4f, 0.7f, 1.2f, 8, 1);
                        bau.Klotz(p, new Vector3(0.9f, 0.4f, 0.9f), Quaternion.identity, 3);
                    }
                    else bau.Klotz(p, new Vector3(Zahl(0.4f, 1.4f), Zahl(0.2f, 0.9f), Zahl(0.4f, 1.4f)), Quaternion.Euler(0f, Zahl(0f, 90f), 0f), zufall.Next(10));
                }
            }
            netz = bau.Fertig("Dach_" + (hof ? "Block" : "Zeile"));
            daecher[pfad] = netz;
        }
        var dach = new GameObject("Dach");
        dach.AddComponent<MeshFilter>().sharedMesh = netz;
        dach.AddComponent<MeshRenderer>().sharedMaterial = atlas;
        dach.AddComponent<MeshCollider>().sharedMesh = netz;
        SceneManager.MoveGameObjectToScene(dach, go.scene);
        dach.transform.SetParent(go.transform, true);
    }

    static System.Func<(Transform, Vector2)> FassadenKern()
    {
        const string pfad = "hong_kong_monster_building_2.glb";
        var probe = new GameObject("Probe").transform;
        Stell(pfad, probe, 0.09f, 100f, 100f, false, false, 1f);
        var b = Grenzen(probe.gameObject);
        Object.DestroyImmediate(probe.gameObject);
        bool laengsX = b.size.x > b.size.z;
        float lang = laengsX ? b.size.x : b.size.z, hoch = b.size.y;
        var bau = new Netzbau();
        bau.Klotz(new Vector3(0f, -0.5f, 0f), new Vector3(lang * 0.98f, hoch * 0.98f + 0.5f, 9f), Quaternion.identity, 8);
        for (int i = 0; i < 40; i++)
            bau.Klotz(new Vector3(Zahl(-lang, lang) * 0.45f, hoch * 0.98f, Zahl(-3.5f, 3.5f)), new Vector3(Zahl(0.8f, 3f), Zahl(0.5f, 2.6f), Zahl(0.8f, 3f)), Quaternion.Euler(0f, Zahl(0f, 90f), 0f), zufall.Next(10));
        var kern = bau.Fertig("Hochhauskern");

        return () =>
        {
            var platz = new GameObject("Wohnblock").transform;
            Teil(platz, "Kern", kern, true);
            foreach (var seite in new[] { -1f, 1f })
            {
                var halter = new GameObject("Fassade").transform;
                halter.SetParent(platz, false);
                var go = Stell(pfad, halter, 0.09f, 100f, 100f, false, false, 1f);
                float drehung = laengsX ? 0f : 90f;
                halter.localRotation = Quaternion.Euler(0f, drehung + (seite > 0f ? 180f : 0f), 0f);
                halter.localPosition = new Vector3(0f, 0f, seite * 4.8f);
            }
            return (platz, new Vector2(lang / 2f, 6f));
        };
    }

    static void Gruenguertel(Transform wurzel)
    {
        var halter = new GameObject("Gruenguertel").transform;
        halter.SetParent(wurzel, false);
        var belegt = new List<(Vector2 p, float r)>();

        void Pflanzen(string datei, int menge, float min, float max, bool fest, bool scan, float ausblenden, float eng, float heben = 0f, System.Func<Renderer, bool> behalten = null)
        {
            int gesetzt = 0;
            for (int versuch = 0; versuch < menge * 40 && gesetzt < menge; versuch++)
            {
                float groesse = Zahl(min, max), r = groesse * 0.5f;
                float grad = Zahl(0f, 360f), d = Zahl(GruenVon + r * 0.6f, GruenBis - r * 0.6f);
                var p = Polar(grad * Mathf.Deg2Rad, d);
                if (ImWerk(p, r + 4f)) continue;
                if (eng > 0f)
                {
                    if (felder.Irgendeins(p, r, f => f.Abstand(p) < r * eng)) continue;
                    if (belegt.Any(o => Vector2.Distance(o.p, p) < (o.r + r) * eng)) continue;
                }
                var (platz, halb) = Vorbereitet(datei, 1000f, groesse, fest, scan, 1f, behalten);
                if (eng > 0f) belegt.Add((p, r));
                Setzen(platz, halter, p, Zahl(0f, 360f), ausblenden);
                platz.position += Vector3.up * heben;
                gesetzt++;
            }
            Debug.Log("Spiel: Gruenguertel " + datei + " " + gesetzt + " von " + menge);
        }

        const string moos = "Assets/Vida/Stone & Moss/";
        Pflanzen("residential_buildings_villages_country_house.glb", 3, 80f, 95f, true, true, 0.03f, 0.75f);
        Pflanzen("post-apocalyptic_city.glb", 2, 55f, 65f, true, true, 0.03f, 0.75f);
        Pflanzen("baltimore_traction_co..glb", 4, 50f, 60f, true, true, 0.03f, 0.8f);
        Pflanzen("douro_house_2.glb", 2, 36f, 42f, true, true, 0.03f, 0.8f);
        Pflanzen("worlds_end_inn.glb", 3, 34f, 40f, true, true, 0.035f, 0.8f);
        Pflanzen("abandoned_pool.glb", 2, 32f, 40f, true, true, 0.03f, 0.8f);
        Pflanzen("wells_fireworks_factory_building_1.glb", 5, 28f, 36f, true, true, 0.03f, 0.8f);
        Pflanzen("forest_house_ruin.glb", 10, 26f, 34f, true, true, 0.028f, 0.8f);
        Pflanzen("house_with_zebras_mural_half.glb", 5, 28f, 34f, true, true, 0.028f, 0.8f);
        Pflanzen("restro_old.glb", 4, 28f, 32f, true, true, 0.028f, 0.8f);
        Pflanzen("realistic_scene_3d.glb", 5, 26f, 34f, false, true, 0.03f, 0.8f);
        Pflanzen("rowhouses_on_29th_st._baltimore.glb", 4, 26f, 32f, true, true, 0.03f, 0.8f);
        Pflanzen("jaaninoja_bridge_in_turku_kurala_finland.glb", 3, 28f, 34f, true, true, 0.028f, 0.8f);
        Pflanzen("08153667e21a44a2bf1086ad76a7b315.glb", 5, 18f, 24f, true, true, 0.025f, 0.8f);
        Pflanzen("post-apocalyptic_junk_in_the_woods_-_mtsu.glb", 10, 14f, 18f, true, true, 0.022f, 0.8f);
        Pflanzen("stairs_to_the_water_3d_scan.glb", 5, 14f, 18f, true, true, 0.022f, 0.8f);
        Pflanzen("car-house.glb", 10, 8f, 10f, true, true, 0.02f, 0.8f);
        Pflanzen("rusty_gate_with_graffiti_in_philippines.glb", 6, 7f, 9f, true, false, 0.02f, 0.8f);
        Pflanzen(moos + "moss_ground_at_hino_toshimotos_tomb.glb", 110, 24f, 40f, false, true, 0.02f, 0f, 0.05f);
        Pflanzen(moos + "2__moss_ground_at_hino_toshimotos_tomb.glb", 90, 18f, 30f, false, true, 0.02f, 0f, 0.08f);
        Pflanzen(moos + "ground_moss_forest_square_8k.glb", 90, 16f, 26f, false, true, 0.02f, 0f, 0.11f);
        Pflanzen(moos + "ground_02.glb", 60, 18f, 28f, false, true, 0.02f, 0f, 0.14f);
        Pflanzen(moos + "moss_clump.glb", 320, 2.5f, 6f, false, false, 0.02f, 0.5f);
        Pflanzen(moos + "moss_covered_rock_pile.glb", 60, 6f, 11f, true, false, 0.02f, 0.7f);
        Pflanzen(moos + "Rock002_LOD0.glb", 40, 3f, 7f, true, false, 0.02f, 0.7f);
        foreach (var zone in new[] { "Pyrrosia_Lingua_Zone", "Pyrrosia_Lingua_Zone02", "Pyrrosia_Lingua_Zone03" })
        {
            string name = zone;
            Pflanzen(moos + "New_Plant_High_detail_Pyrrosia_Lingua02+obj/New_Plant_High_detail_Pyrrosia_Lingua02.obj", 18, 8f, 16f, false, false, 0.025f, 0.45f, 0f, r => r.name == name);
        }
    }

    static void Kleinkram(Transform halter, string pfad, int menge, float groesse, bool nachHoehe, bool einzeln)
    {
        int gesetzt = 0;
        for (int versuch = 0; versuch < menge * 12 && gesetzt < menge; versuch++)
        {
            var rand = raender[zufall.Next(raender.Count)];
            float breit = nachHoehe ? 1f : groesse;
            if (breit > 2.5f && rand.halb < 2.6f) continue;
            var seite = new Vector2(-rand.richtung.y, rand.richtung.x) * (Chance(0.5f) ? 1f : -1f);
            var p = rand.p + seite * (rand.halb * 0.9f + breit * 0.2f);
            float d = (p - new Vector2(Mitte.x, Mitte.z)).magnitude;
            if (d < Innen + 12f || d > Aussen + 40f) continue;
            if (ImWerk(p, 8f)) continue;
            if (felder.Irgendeins(p, 3f, f => f.Abstand(p) < 1.5f)) continue;

            var platz = new GameObject("Kleinkram").transform;
            var go = (GameObject)PrefabUtility.InstantiatePrefab(Vorlage(pfad), platz.gameObject.scene);
            go.transform.SetParent(platz, false);
            if (einzeln)
            {
                PrefabUtility.UnpackPrefabInstance(go, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
                var teile = go.GetComponentsInChildren<MeshRenderer>();
                var wahl = teile[zufall.Next(teile.Length)].bounds;
                for (int i = 0; i < teile.Length; i++)
                {
                    var t = teile[i].bounds;
                    if (Mathf.Abs(t.center.x - wahl.center.x) <= t.extents.x + wahl.extents.x && Mathf.Abs(t.center.z - wahl.center.z) <= t.extents.z + wahl.extents.z) continue;
                    var filter = teile[i].GetComponent<MeshFilter>();
                    Object.DestroyImmediate(teile[i]);
                    if (filter != null) Object.DestroyImmediate(filter);
                }
            }
            Leicht.Ersetzen(go);
            var rs = go.GetComponentsInChildren<Renderer>();
            var b = Grenzen(go);
            go.transform.localScale *= groesse / Mathf.Max(0.0001f, nachHoehe ? b.size.y : Mathf.Max(b.size.x, b.size.z));
            b = Grenzen(go);
            go.transform.position += new Vector3(-b.center.x, -b.min.y, -b.center.z);
            foreach (var r in rs)
                if (r.GetComponent<MeshFilter>() != null && r.GetComponent<Collider>() == null) r.gameObject.AddComponent<BoxCollider>();
            var gruppe = platz.gameObject.AddComponent<LODGroup>();
            gruppe.SetLODs(new[] { new LOD(0.03f, rs) });
            gruppe.RecalculateBounds();
            platz.SetParent(halter, false);
            platz.SetPositionAndRotation(new Vector3(p.x, BodenHoehe + 0.04f, p.y),
                Quaternion.Euler(0f, Mathf.Atan2(rand.richtung.x, rand.richtung.y) * Mathf.Rad2Deg + Zahl(-20f, 20f), 0f));
            gesetzt++;
        }
        Debug.Log("Spiel: Kleinkram " + pfad + " " + gesetzt + " von " + menge);
    }

    static void Kram(Transform wurzel)
    {
        var halter = new GameObject("Schrott").transform;
        halter.SetParent(wurzel, false);

        void Streuen(string pfad, int menge, float breite, Material stoff)
        {
            int gesetzt = 0;
            for (int versuch = 0; versuch < menge * 8 && gesetzt < menge; versuch++)
            {
                var rand = raender[zufall.Next(raender.Count)];
                var seite = new Vector2(-rand.richtung.y, rand.richtung.x) * (Chance(0.5f) ? 1f : -1f);
                if (breite > 2.5f && rand.halb < 2.6f) continue;
                var p = rand.p + seite * (rand.halb * Zahl(0.85f, 1.15f) + (breite > 2.5f ? 0.8f : 0f));
                float d = (p - new Vector2(Mitte.x, Mitte.z)).magnitude;
                if (d < 1000f && versuch % 2 == 0) continue;
                if (felder.Irgendeins(p, 4f, f => f.Abstand(p) < 3f)) continue;
                if (ImWerk(p, 8f)) continue;

                var platz = new GameObject("Schrott").transform;
                var go = (GameObject)PrefabUtility.InstantiatePrefab(Vorlage(pfad), platz.gameObject.scene);
                go.transform.SetParent(platz, false);
                Leicht.Ersetzen(go);
                foreach (var r in go.GetComponentsInChildren<Renderer>())
                {
                    if (r.bounds.size.y < Mathf.Max(r.bounds.size.x, r.bounds.size.z) * 0.02f) { r.enabled = false; continue; }
                    if (stoff != null) r.sharedMaterials = Enumerable.Repeat(stoff, r.sharedMaterials.Length).ToArray();
                }
                var rs = go.GetComponentsInChildren<Renderer>().Where(r => r.enabled).ToArray();
                var b = rs[0].bounds;
                foreach (var r in rs) b.Encapsulate(r.bounds);
                go.transform.localScale *= breite / Mathf.Max(b.size.x, b.size.z);
                b = rs[0].bounds;
                foreach (var r in rs) b.Encapsulate(r.bounds);
                go.transform.position += new Vector3(-b.center.x, -b.min.y, -b.center.z);
                foreach (var r in rs)
                {
                    var mf = r.GetComponent<MeshFilter>();
                    if (mf != null && r.GetComponent<Collider>() == null) r.gameObject.AddComponent<BoxCollider>();
                }
                var gruppe = platz.gameObject.AddComponent<LODGroup>();
                gruppe.SetLODs(new[] { new LOD(0.035f, rs) });
                gruppe.RecalculateBounds();
                platz.SetParent(halter, false);
                platz.SetPositionAndRotation(new Vector3(p.x, BodenHoehe + 0.04f, p.y),
                    Quaternion.Euler(Zahl(-3f, 3f), Mathf.Atan2(rand.richtung.x, rand.richtung.y) * Mathf.Rad2Deg + Zahl(-40f, 40f), Zahl(-4f, 4f)));
                gesetzt++;
            }
        }

        Streuen("old-rusty-car/source/rusty.rar/oldcar.FBX", 260, 4.6f, rost);
        Streuen("trashy-backyard-sofa/source/Sofa3D/Sofa.fbx", 16, 2.6f, stoffAlt);
        Streuen("Assets/Vida/Ruin_Building/destroyed_car_03__backrooms_car_gameready_ver.glb", 70, 4.8f, null);
        Streuen("Assets/Vida/Stone & Moss/Rocks/Rock+LD.fbx", 120, 4.5f, null);
        Streuen("abandoned_car_-_bmw_e30_sedan.glb", 45, 4.5f, null);
        Streuen("crashed_abandoned_truck_-_game_ready.glb", 35, 6.5f, null);
        Streuen("abandoned_retro_refrigerator_-_post-apocalyptic.glb", 60, 1.3f, null);
        Kleinkram(halter, "old_car_post-apocaluptic.glb", 50, 4.8f, false, false);
        Kleinkram(halter, "wrecked_vb_commodore.glb", 40, 4.8f, false, false);
        Kleinkram(halter, "Assets/Vida/Ruin_Building/MO_13_car2450/car2450.FBX", 10, 5f, false, false);
        Kleinkram(halter, "tires_trash_heap_-_low_poly_from_scan.glb", 70, 3.4f, false, false);
        Kleinkram(halter, "street_garbage_bin_and_junk_items.glb", 80, 4f, false, false);
        Kleinkram(halter, "pbr_debris_trash_wood_planks__pile_factory_scan.glb", 90, 2.4f, false, false);
        Kleinkram(halter, "a_pile_of_clay.glb", 40, 3f, false, false);
        Kleinkram(halter, "post-apocalypse_mattress_pack.glb", 60, 2f, false, true);
        Kleinkram(halter, "vending_machine2k_retro-futuristic.glb", 50, 1.9f, true, false);
        Kleinkram(halter, "post_apocalyptic_phone_booth.glb", 30, 2.8f, true, false);
        Kleinkram(halter, "regulation_signs_set.glb", 60, 2.6f, true, true);
        Kleinkram(halter, "warning_signs_set.glb", 60, 2.6f, true, true);
        Kleinkram(halter, "abandoned_childrens_slide.glb", 10, 3f, true, false);
        Kleinkram(halter, "destroyed_pillar.glb", 35, 5.5f, true, false);
    }
}
#endif
