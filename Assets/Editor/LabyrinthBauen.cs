using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

public static partial class LabyrinthBauen
{
    const string Szene = "Assets/Scenes/Labyrinth.unity";
    const string Ordner = "Assets/Spiel/Labyrinth";
    static readonly Vector3 Mitte = new Vector3(-165f, 0f, -1261f);
    const float StadtRadius = 915f;
    const float Zentrumsradius = 215f;
    const float Strassenhoehe = 19f;
    const float Gleishoehe = 28f;

    [Serializable]
    class Zug
    {
        public string name;
        public float[] punkte;
        public float[] unten0;
        public float[] unten1;
    }

    [Serializable]
    class Haeuserblock
    {
        public float[] p;
        public bool rund;
    }

    [Serializable]
    class Weg
    {
        public int art;
        public float[] a;
        public float[] b;
    }

    [Serializable]
    class Stelle
    {
        public float x, y, dx, dy;
    }

    [Serializable]
    class Plan
    {
        public Haeuserblock[] bloecke;
        public Weg[] strassen;
        public Zug[] zuege;
        public Stelle[] eingaenge;
        public Stelle sackgasse;
        public float[] gueter;
        public Stelle halle;
    }

    static Plan plan;
    static Material wand, kante, licht, frei, blatt, warm, boden, dach, neonPink, neonGold;
    static Material[] fassaden;
    static readonly Color[] Linienfarben = { new Color(0.65f, 0.35f, 1f), new Color(0.1f, 0.9f, 0.85f), new Color(1f, 0.6f, 0.2f) };
    static Material[] linien;

    class Netz
    {
        public readonly List<Vector3> punkte = new List<Vector3>();
        public readonly List<Vector2> uv = new List<Vector2>();
        public readonly List<int> tris = new List<int>();

        public void Kasten(Vector3 mitte, Vector3 groesse, Quaternion dreh, float kachelU = 4f, float kachelV = 4f)
        {
            var h = groesse * 0.5f;
            foreach (var n in new[] { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back })
            {
                if (n == Vector3.down && mitte.y - h.y < 0.1f) continue;
                var t = Mathf.Abs(n.y) > 0.5f ? Vector3.forward : Vector3.up;
                var s = Vector3.Cross(t, n);
                int i = punkte.Count;
                var c = Vector3.Scale(n, h);
                var a = Vector3.Scale(s, h);
                var b = Vector3.Scale(t, h);
                foreach (var (x, y) in new[] { (-1f, -1f), (-1f, 1f), (1f, 1f), (1f, -1f) })
                {
                    var p = mitte + dreh * (c + a * x + b * y);
                    punkte.Add(p);
                    var welt = dreh * (a * x);
                    float u = Mathf.Abs(n.y) > 0.5f ? p.x : Mathf.Abs(welt.x) > Mathf.Abs(welt.z) ? p.x : p.z;
                    float v = Mathf.Abs(n.y) > 0.5f ? p.z : p.y;
                    uv.Add(new Vector2(u / kachelU, v / kachelV));
                }
                tris.AddRange(new[] { i, i + 2, i + 1, i, i + 3, i + 2 });
            }
        }
    }

    static readonly Dictionary<(int, Material), Netz> netze = new Dictionary<(int, Material), Netz>();
    static Transform sperren;
    static readonly List<(Vector3 a, Vector3 b, float breite, float hoehe)> schneisen = new List<(Vector3, Vector3, float, float)>();

    static Netz N(Vector3 ort, Material m)
    {
        int gruppe = Mathf.FloorToInt((ort.x - Mitte.x + 1100f) / 264f) * 16 + Mathf.FloorToInt((ort.z - Mitte.z + 1100f) / 264f);
        if (!netze.TryGetValue((gruppe, m), out var n)) netze[(gruppe, m)] = n = new Netz();
        return n;
    }

    static Vector3 Ort(float x, float y, float hoehe = 0f) => new Vector3(Mitte.x + x, hoehe, Mitte.z + y);
    static Vector3 Richtung(float x, float y) => new Vector3(x, 0f, y).normalized;

    static Material Stoff(string name, Color farbe, float metall, float glatt, Color leuchten, Texture2D bild = null, Texture2D schein = null)
    {
        string pfad = Ordner + "/" + name + ".mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(pfad);
        if (m == null)
        {
            m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            AssetDatabase.CreateAsset(m, pfad);
        }
        m.SetColor("_BaseColor", farbe);
        m.SetFloat("_Metallic", metall);
        m.SetFloat("_Smoothness", glatt);
        m.SetTexture("_BaseMap", bild);
        m.SetTexture("_EmissionMap", schein);
        if (leuchten.maxColorComponent > 0f)
        {
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", leuchten);
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
        }
        m.enableInstancing = true;
        EditorUtility.SetDirty(m);
        return m;
    }

    static Texture2D Bildspeichern(string name, Color32[] punkte, int seite)
    {
        string pfad = Ordner + "/" + name + ".png";
        var t = new Texture2D(seite, seite, TextureFormat.RGB24, false);
        t.SetPixels32(punkte);
        File.WriteAllBytes(pfad, ImageConversion.EncodeToPNG(t));
        Object.DestroyImmediate(t);
        AssetDatabase.ImportAsset(pfad);
        var i = (TextureImporter)AssetImporter.GetAtPath(pfad);
        i.wrapMode = TextureWrapMode.Repeat;
        i.anisoLevel = 8;
        i.mipmapEnabled = true;
        i.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Texture2D>(pfad);
    }

    static Material Fassade(int nummer, Color grund, Color glas, Color schein, int spalten, int reihen, float fuge, float anteil)
    {
        const int s = 256;
        var bild = new Color32[s * s];
        var leucht = new Color32[s * s];
        var zufall = new System.Random(100 + nummer);
        var an = new float[spalten * reihen];
        for (int i = 0; i < an.Length; i++) an[i] = zufall.NextDouble() < anteil ? 0.5f + (float)zufall.NextDouble() * 0.5f : 0f;
        for (int y = 0; y < s; y++)
            for (int x = 0; x < s; x++)
            {
                float fx = x * spalten / (float)s, fy = y * reihen / (float)s;
                float ix = fx - Mathf.Floor(fx), iy = fy - Mathf.Floor(fy);
                bool fenster = ix > fuge && ix < 1f - fuge && iy > 0.22f && iy < 0.86f;
                float l = an[(int)fy * spalten + (int)fx];
                bild[y * s + x] = fenster ? glas : grund * (iy < 0.08f ? 0.7f : 1f);
                leucht[y * s + x] = fenster && l > 0f ? (Color32)(schein * l) : new Color32(0, 0, 0, 255);
            }
        return Stoff("Fassade_" + nummer, Color.white, 0.35f, 0.6f, Color.white * 1.3f, Bildspeichern("Fassade_" + nummer, bild, s), Bildspeichern("Fassade_" + nummer + "_Licht", leucht, s));
    }

    static void Stoffe()
    {
        wand = Stoff("Wand", new Color(0.2f, 0.23f, 0.29f), 0.6f, 0.45f, Color.black);
        kante = Stoff("Kante", new Color(0.82f, 0.85f, 0.9f), 0.3f, 0.6f, Color.black);
        licht = Stoff("Licht", new Color(0.2f, 0.9f, 1f), 0f, 0.5f, new Color(0.3f, 1.8f, 2.4f));
        neonPink = Stoff("Neon_Pink", new Color(1f, 0.25f, 0.6f), 0f, 0.5f, new Color(2.4f, 0.3f, 1.1f));
        neonGold = Stoff("Neon_Gold", new Color(1f, 0.75f, 0.25f), 0f, 0.5f, new Color(2.2f, 1.3f, 0.25f));
        frei = Stoff("Durchgang", new Color(0.3f, 1f, 0.55f), 0f, 0.5f, new Color(0.3f, 2f, 0.8f));
        blatt = Stoff("Tuerblatt", new Color(0.07f, 0.08f, 0.1f), 0.7f, 0.55f, Color.black);
        warm = Stoff("Warmlicht", new Color(1f, 0.75f, 0.4f), 0f, 0.5f, new Color(2.6f, 1.6f, 0.6f));
        boden = Stoff("Gehweg", new Color(0.36f, 0.38f, 0.42f), 0.1f, 0.35f, Color.black);
        dach = Stoff("Dach", new Color(0.13f, 0.15f, 0.19f), 0.5f, 0.4f, Color.black);
        asphalt = Stoff("Asphalt", new Color(0.09f, 0.1f, 0.12f), 0f, 0.25f, Color.black);
        pflaster = Stoff("Pflaster", new Color(0.23f, 0.2f, 0.18f), 0f, 0.2f, Color.black);
        markierung = Stoff("Markierung", new Color(0.85f, 0.85f, 0.8f), 0f, 0.3f, new Color(0.25f, 0.25f, 0.22f));
        fassaden = new[]
        {
            Fassade(0, new Color(0.34f, 0.38f, 0.46f), new Color(0.06f, 0.1f, 0.17f), new Color(0.55f, 0.85f, 1f), 8, 8, 0.12f, 0.3f),
            Fassade(1, new Color(0.72f, 0.74f, 0.78f), new Color(0.1f, 0.2f, 0.3f), new Color(1f, 0.82f, 0.55f), 6, 8, 0.2f, 0.25f),
            Fassade(2, new Color(0.17f, 0.18f, 0.22f), new Color(0.03f, 0.05f, 0.09f), new Color(1f, 0.45f, 0.75f), 10, 9, 0.08f, 0.2f),
            Fassade(3, new Color(0.45f, 0.34f, 0.24f), new Color(0.08f, 0.1f, 0.12f), new Color(1f, 0.75f, 0.35f), 8, 8, 0.16f, 0.35f),
            Fassade(4, new Color(0.2f, 0.34f, 0.4f), new Color(0.12f, 0.34f, 0.44f), new Color(0.5f, 1f, 0.9f), 12, 8, 0.05f, 0.18f)
        };
        linien = new Material[Linienfarben.Length];
        for (int i = 0; i < linien.Length; i++) linien[i] = Stoff("Linie_" + (char)('A' + i), Linienfarben[i], 0f, 0.5f, Linienfarben[i] * 2f);
    }

    static float Abstand(Vector3 p, Vector3 a, Vector3 b)
    {
        var ab = b - a;
        float t = Mathf.Clamp01(Vector3.Dot(p - a, ab) / Mathf.Max(0.001f, ab.sqrMagnitude));
        return Vector3.Distance(p, a + ab * t);
    }

    static float Zufall(System.Random z, float von, float bis) => von + (float)z.NextDouble() * (bis - von);

    static List<Vector3> Ring(float radius, float hub, float wellen, float phase, float hoehe)
    {
        var p = new List<Vector3>();
        for (int i = 0; i <= 720; i++)
        {
            float t = i / 720f * Mathf.PI * 2f;
            float r = radius + hub * Mathf.Sin(wellen * t + phase);
            p.Add(Ort(Mathf.Cos(t) * r, Mathf.Sin(t) * r, hoehe));
        }
        return p;
    }

    static void Band(List<Vector3> p, float breite, Material deck, Material rand, int stuetzen, int schritt)
    {
        for (int i = 0; i + schritt < p.Count; i += schritt)
        {
            var a = p[i];
            var b = p[i + schritt];
            var d = b - a;
            var dreh = Quaternion.LookRotation(d);
            var m = (a + b) * 0.5f;
            float l = d.magnitude + 0.4f;
            N(m, deck).Kasten(m - Vector3.up * 0.5f, new Vector3(breite, 0.8f, l), dreh);
            foreach (float s in new[] { -1f, 1f })
                N(m, rand).Kasten(m + dreh * new Vector3(s * breite / 2f, 0.1f, 0f), new Vector3(0.3f, 0.45f, l), dreh);
        }
        for (int i = 0; i < p.Count; i += stuetzen)
        {
            var a = p[i];
            var lokal = new Vector2(a.x - Mitte.x, a.z - Mitte.z);
            if (!lose.Any(poly => Innen(poly, lokal))) continue;
            float hoch = a.y - 0.9f - 14f;
            N(a, dach).Kasten(new Vector3(a.x, 14f + hoch / 2f, a.z), new Vector3(2.2f, hoch, 2.2f), Quaternion.identity);
        }
    }

    static Transform Punkt(string name, Transform eltern, Vector3 ort, Quaternion dreh)
    {
        var go = new GameObject(name);
        go.transform.SetParent(eltern, false);
        go.transform.SetPositionAndRotation(ort, dreh);
        return go.transform;
    }

    static void Block(Transform eltern, Vector3 lokal, Vector3 groesse, Material m, bool fest)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = m.name;
        go.transform.SetParent(eltern, false);
        go.transform.localPosition = lokal;
        go.transform.localScale = groesse;
        go.GetComponent<MeshRenderer>().sharedMaterial = m;
        if (!fest) Object.DestroyImmediate(go.GetComponent<Collider>());
    }

    static Bounds Grenzen(GameObject go)
    {
        var rs = go.GetComponentsInChildren<Renderer>();
        var summe = rs[0].bounds;
        foreach (var r in rs) summe.Encapsulate(r.bounds);
        return summe;
    }

    static GameObject Modell(string datei, Transform eltern, float groesse, Vector3 mitte, Quaternion dreh, string name)
    {
        var halter = new GameObject(name).transform;
        halter.SetParent(eltern, false);
        var vorlage = AssetDatabase.LoadAssetAtPath<GameObject>(datei);
        var go = (GameObject)PrefabUtility.InstantiatePrefab(vorlage, eltern.gameObject.scene);
        go.transform.SetParent(halter, false);
        foreach (var a in go.GetComponentsInChildren<Animator>()) a.enabled = false;
        var b = Grenzen(go);
        go.transform.localScale *= groesse / Mathf.Max(b.size.x, Mathf.Max(b.size.y, b.size.z));
        go.transform.position -= Grenzen(go).center;
        halter.SetPositionAndRotation(mitte, dreh);
        return halter.gameObject;
    }

    static (Tuer tuer, Transform davor) Tuerstock(string name, Transform eltern, Vector3 ort, Vector3 aussen, float breite, float hoehe, float tiefe, Material leuchte)
    {
        var t = Punkt(name, eltern, ort, Quaternion.LookRotation(aussen));
        float b = breite / 2f;
        Block(t, new Vector3(0f, (hoehe + 0.7f) / 2f - 0.15f, -tiefe / 2f + 0.05f), new Vector3(breite + 1.2f, hoehe + 0.7f, tiefe), wand, true);
        Block(t, new Vector3(0f, hoehe / 2f, 0.1f), new Vector3(breite, hoehe, 0.12f), blatt, false);
        Block(t, new Vector3(0f, hoehe / 2f, 0.17f), new Vector3(0.05f, hoehe, 0.03f), leuchte, false);
        foreach (float x in new[] { -b - 0.15f, b + 0.15f }) Block(t, new Vector3(x, hoehe / 2f + 0.15f, 0.18f), new Vector3(0.3f, hoehe + 0.3f, 0.3f), kante, false);
        Block(t, new Vector3(0f, hoehe + 0.15f, 0.18f), new Vector3(breite + 0.6f, 0.3f, 0.3f), kante, false);
        Block(t, new Vector3(0f, hoehe + 0.45f, 0.2f), new Vector3(breite, 0.16f, 0.08f), leuchte, false);
        Block(t, new Vector3(b + 0.5f, 1.3f, 0.12f), new Vector3(0.22f, 0.3f, 0.1f), leuchte, false);
        var lampe = Punkt("Lampe", t, t.TransformPoint(new Vector3(0f, hoehe + 0.3f, 1.1f)), Quaternion.identity).gameObject.AddComponent<Light>();
        lampe.type = LightType.Point;
        lampe.range = 8f;
        lampe.intensity = 5f;
        lampe.color = leuchte.GetColor("_BaseColor");

        var zone = Punkt("Zone", t, t.TransformPoint(new Vector3(0f, 1f, 1.2f)), t.rotation).gameObject;
        var kugel = zone.AddComponent<SphereCollider>();
        kugel.isTrigger = true;
        kugel.radius = Mathf.Max(1.8f, b + 0.6f);
        var tuer = zone.AddComponent<Tuer>();
        var davor = Punkt("Davor", t, t.TransformPoint(new Vector3(0f, 0.1f, 1.8f)), t.rotation);
        return (tuer, davor);
    }

    static (Tuer tuer, Transform davor, GameObject raum) Innenraum(Transform eltern, int nummer, string datei, float mass, Vector2 start, float bodenHoehe, float blick)
    {
        var raum = new GameObject("Raum_" + nummer).transform;
        raum.SetParent(eltern, false);
        var ort = new Vector3(Mitte.x - 90f + nummer * 60f, 1500f, Mitte.z);
        var vorlage = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Slum/" + datei);
        var go = (GameObject)PrefabUtility.InstantiatePrefab(vorlage, raum.gameObject.scene);
        go.transform.SetParent(raum, false);
        go.transform.localScale *= mass;
        var b = Grenzen(go);
        go.transform.position += ort - new Vector3(b.center.x, b.min.y, b.center.z);
        b = Grenzen(go);
        foreach (var mf in go.GetComponentsInChildren<MeshFilter>())
            if (mf.GetComponent<Collider>() == null && SlumBauen.Brauchbar(mf.sharedMesh)) mf.gameObject.AddComponent<MeshCollider>().sharedMesh = mf.sharedMesh;

        void Wandstueck(Vector3 m, Vector3 groesse)
        {
            var w = Punkt("Grenze", raum, m, Quaternion.identity).gameObject;
            w.AddComponent<BoxCollider>().size = groesse;
        }
        float fy = ort.y + bodenHoehe;
        Wandstueck(new Vector3(b.center.x, fy - 0.65f, b.center.z), new Vector3(b.size.x + 2f, 1f, b.size.z + 2f));
        foreach (float s in new[] { -1f, 1f })
        {
            Wandstueck(new Vector3(b.center.x + s * (b.extents.x + 0.5f), b.center.y + 2f, b.center.z), new Vector3(1f, b.size.y + 4f, b.size.z + 2f));
            Wandstueck(new Vector3(b.center.x, b.center.y + 2f, b.center.z + s * (b.extents.z + 0.5f)), new Vector3(b.size.x + 2f, b.size.y + 4f, 1f));
        }
        for (float x = b.min.x + 2f; x < b.max.x; x += 5f)
            for (float zz = b.min.z + 2f; zz < b.max.z; zz += 5f)
            {
                var l = Punkt("Lampe", raum, new Vector3(x, fy + 2.6f, zz), Quaternion.identity).gameObject.AddComponent<Light>();
                l.type = LightType.Point;
                l.range = 7f;
                l.intensity = 2.5f;
                l.color = new Color(1f, 0.9f, 0.75f);
            }

        Physics.SyncTransforms();
        var s0 = new Vector3(ort.x + start.x, fy, ort.z + start.y);
        var vor = Quaternion.Euler(0f, blick, 0f) * Vector3.forward;
        var tuerOrt = s0 - vor * 1.2f;
        var aussen = vor;
        if (Physics.Raycast(s0 + Vector3.up * 1.2f, -vor, out var h, 10f, ~0, QueryTriggerInteraction.Ignore))
        {
            var n = Vector3.ProjectOnPlane(h.normal, Vector3.up).normalized;
            if (n.sqrMagnitude > 0.5f && Vector3.Dot(n, vor) > 0.6f) aussen = n;
            tuerOrt = new Vector3(h.point.x, fy, h.point.z) + aussen * 0.05f;
        }
        var (tuer, davor) = Tuerstock("Ausgang", raum, tuerOrt, aussen, 1.2f, 2.3f, 0.12f, frei);
        bool eng = Physics.CheckCapsule(davor.position + Vector3.up * 0.6f, davor.position + Vector3.up * 1.6f, 0.35f, ~0, QueryTriggerInteraction.Ignore);
        if (eng)
        {
            davor.position = s0 + Vector3.up * 0.1f;
            tuer.transform.position = s0 + Vector3.up;
        }
        return (tuer, davor, raum.gameObject);
    }

    static void Verbinden((Tuer tuer, Transform davor) aussen, (Tuer tuer, Transform davor, GameObject raum) innen, string name)
    {
        aussen.tuer.ziel = innen.davor;
        aussen.tuer.raumBetreten = innen.raum;
        aussen.tuer.ortsName = name;
        aussen.tuer.hinweis = "[E] Eintreten: " + name;
        innen.tuer.ziel = aussen.davor;
        innen.tuer.raumVerlassen = innen.raum;
        innen.tuer.hinweis = "[E] Verlassen";
        innen.raum.SetActive(false);
    }

    static bool Frontseite(Transform haus, Vector3 zum, out Vector3 punkt, out Vector3 normal)
    {
        var b = Grenzen(haus.gameObject);
        float beste = float.MaxValue;
        punkt = normal = Vector3.zero;
        for (int i = 0; i < 4; i++)
        {
            var d = haus.rotation * Quaternion.Euler(0f, i * 90f, 0f) * Vector3.forward;
            float weit = Mathf.Max(b.extents.x, b.extents.z) * 1.5f;
            var quer = Vector3.Cross(Vector3.up, d);
            foreach (float s in new[] { 0f, -2f, 2f, -4f, 4f })
            {
                var von = new Vector3(b.center.x, 1.4f, b.center.z) + d * (weit + 4f) + quer * s;
                var treffer = Physics.RaycastAll(von, -d, weit * 2f, ~0, QueryTriggerInteraction.Ignore).OrderBy(x => x.distance).FirstOrDefault();
                if (treffer.collider == null || !treffer.collider.transform.IsChildOf(haus)) continue;
                var n = Vector3.ProjectOnPlane(treffer.normal, Vector3.up).normalized;
                if (Mathf.Abs(treffer.normal.y) > 0.3f || Vector3.Dot(n, d) < 0.8f) continue;
                var fuss = treffer.point + n * 2f;
                if (!Physics.Raycast(new Vector3(fuss.x, 2.5f, fuss.z), Vector3.down, out var grund, 4f, ~0, QueryTriggerInteraction.Ignore) || Mathf.Abs(grund.point.y) > 0.5f) continue;
                var unten = new Vector3(fuss.x, grund.point.y, fuss.z);
                if (Physics.CheckCapsule(unten + Vector3.up * 0.75f, unten + Vector3.up * 1.8f, 0.6f, ~0, QueryTriggerInteraction.Ignore)) continue;
                if (Physics.Raycast(unten + Vector3.up * 1.2f, n, 7f, ~0, QueryTriggerInteraction.Ignore)) continue;
                float wert = Vector3.Distance(unten, zum) + Mathf.Abs(s);
                if (wert >= beste) continue;
                beste = wert;
                punkt = new Vector3(treffer.point.x, grund.point.y, treffer.point.z);
                normal = n;
            }
        }
        return beste < float.MaxValue;
    }

    static Mesh Ausschnitt(MeshFilter mf, Func<Vector3, Vector3, Vector3, bool> nimm, out Material[] stoffe)
    {
        var quelle = mf.sharedMesh;
        var v = quelle.vertices;
        var n = quelle.normals;
        var uv = quelle.uv;
        var t = mf.transform;
        var welt = v.Select(p => t.TransformPoint(p)).ToArray();
        var drehung = t.worldToLocalMatrix.transpose;
        bool gespiegelt = t.localToWorldMatrix.determinant < 0f;
        var neu = new Dictionary<int, int>();
        var punkte = new List<Vector3>();
        var normalen = new List<Vector3>();
        var uvs = new List<Vector2>();
        var teile = new List<List<int>>();
        var namen = new List<Material>();
        var alle = mf.GetComponent<Renderer>().sharedMaterials;
        for (int s = 0; s < quelle.subMeshCount; s++)
        {
            var tri = quelle.GetTriangles(s);
            var liste = new List<int>();
            for (int i = 0; i < tri.Length; i += 3)
            {
                if (!nimm(welt[tri[i]], welt[tri[i + 1]], welt[tri[i + 2]])) continue;
                for (int k = 0; k < 3; k++)
                {
                    int alt = tri[i + k];
                    if (!neu.TryGetValue(alt, out int j))
                    {
                        neu[alt] = j = punkte.Count;
                        punkte.Add(welt[alt]);
                        normalen.Add(n.Length > 0 ? drehung.MultiplyVector(n[alt]).normalized : Vector3.up);
                        uvs.Add(uv.Length > 0 ? uv[alt] : Vector2.zero);
                    }
                    liste.Add(j);
                }
                if (gespiegelt) (liste[liste.Count - 1], liste[liste.Count - 2]) = (liste[liste.Count - 2], liste[liste.Count - 1]);
            }
            if (liste.Count == 0) continue;
            teile.Add(liste);
            namen.Add(alle[Mathf.Min(s, alle.Length - 1)]);
        }
        stoffe = namen.ToArray();
        if (punkte.Count == 0) return null;
        var mesh = new Mesh { name = "Alt_" + mf.name, indexFormat = IndexFormat.UInt32 };
        mesh.SetVertices(punkte);
        mesh.SetNormals(normalen);
        mesh.SetUVs(0, uvs);
        mesh.subMeshCount = teile.Count;
        for (int i = 0; i < teile.Count; i++) mesh.SetTriangles(teile[i], i);
        mesh.RecalculateBounds();
        return mesh;
    }

    static void Durchbruch(Mesh mesh, Func<Vector3, Vector3, Vector3, bool> trifft, Func<Vector3, bool> weg)
    {
        var punkte = mesh.vertices.ToList();
        var normalen = mesh.normals.ToList();
        var uvs = mesh.uv.ToList();
        int Halb(int i, int j)
        {
            punkte.Add((punkte[i] + punkte[j]) * 0.5f);
            normalen.Add((normalen[i] + normalen[j]).normalized);
            uvs.Add((uvs[i] + uvs[j]) * 0.5f);
            return punkte.Count - 1;
        }
        var teile = new List<List<int>>();
        for (int s = 0; s < mesh.subMeshCount; s++)
        {
            var tri = mesh.GetTriangles(s);
            var liste = new List<int>();
            var offen = new Stack<(int, int, int)>();
            for (int i = 0; i < tri.Length; i += 3) offen.Push((tri[i], tri[i + 1], tri[i + 2]));
            while (offen.Count > 0)
            {
                var (a, b, c) = offen.Pop();
                if (!trifft(punkte[a], punkte[b], punkte[c])) { liste.Add(a); liste.Add(b); liste.Add(c); continue; }
                float ab = Vector3.Distance(punkte[a], punkte[b]), bc = Vector3.Distance(punkte[b], punkte[c]), ca = Vector3.Distance(punkte[c], punkte[a]);
                float max = Mathf.Max(ab, Mathf.Max(bc, ca));
                if (max < 1.2f)
                {
                    if (!weg((punkte[a] + punkte[b] + punkte[c]) / 3f)) { liste.Add(a); liste.Add(b); liste.Add(c); }
                    continue;
                }
                if (max == bc) (a, b, c) = (b, c, a);
                else if (max == ca) (a, b, c) = (c, a, b);
                int m = Halb(a, b);
                offen.Push((a, m, c));
                offen.Push((m, b, c));
            }
            teile.Add(liste);
        }
        mesh.SetVertices(punkte);
        mesh.SetNormals(normalen);
        mesh.SetUVs(0, uvs);
        for (int i = 0; i < teile.Count; i++) mesh.SetTriangles(teile[i], i);
        mesh.RecalculateBounds();
    }

    static float Radius(Vector3 p) => Mathf.Sqrt((p.x - Mitte.x) * (p.x - Mitte.x) + (p.z - Mitte.z) * (p.z - Mitte.z));

    static void Uebernehmen(Scene alt, Transform wurzel, List<Mesh> netzliste)
    {
        var filter = alt.GetRootGameObjects().SelectMany(w => w.GetComponentsInChildren<MeshFilter>()).Where(m => m.sharedMesh != null && m.name.StartsWith("Viertel_")).ToList();
        var mauer = new GameObject("Stadtmauer").transform;
        mauer.SetParent(wurzel, false);
        var zentrum = new GameObject("Zentrum").transform;
        zentrum.SetParent(wurzel, false);

        void Teil(MeshFilter mf, Transform eltern, Func<Vector3, Vector3, Vector3, bool> nimm, bool fest, float hebung, bool durch = false)
        {
            var mesh = Ausschnitt(mf, nimm, out var stoffe);
            if (mesh == null) return;
            if (durch) Durchbruch(mesh, Offen, ImTunnel);
            netzliste.Add(mesh);
            var go = new GameObject(mesh.name);
            go.transform.SetParent(eltern, false);
            go.transform.position = Vector3.up * hebung;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterials = stoffe;
            if (fest) go.AddComponent<MeshCollider>().sharedMesh = mesh;
        }

        var zufahrt = new List<Vector2>();
        for (int i = 0; i < plan.gueter.Length; i += 2)
            if (V(plan.gueter, i).magnitude > 880f) zufahrt.Add(new Vector2(Mitte.x + plan.gueter[i], Mitte.z + plan.gueter[i + 1]));
        bool Offen(Vector3 a, Vector3 b, Vector3 c)
        {
            if (Mathf.Min(a.y, Mathf.Min(b.y, c.y)) > 17.5f || Mathf.Max(a.y, Mathf.Max(b.y, c.y)) < 9f) return false;
            var ecken = new[] { new Vector2(a.x, a.z), new Vector2(b.x, b.z), new Vector2(c.x, c.z) };
            for (int i = 0; i + 1 < zufahrt.Count; i++)
                for (int k = 0; k < 3; k++)
                {
                    Vector2 p = ecken[k], q = ecken[(k + 1) % 3];
                    if (Kreuzen(p, q, zufahrt[i], zufahrt[i + 1]) || Abstand2(p, zufahrt[i], zufahrt[i + 1]) < 5f || Abstand2(zufahrt[i], p, q) < 5f) return true;
                }
            return false;
        }

        bool ImTunnel(Vector3 p)
        {
            if (p.y < 9f || p.y > 17.5f) return false;
            var q = new Vector2(p.x, p.z);
            for (int i = 0; i + 1 < zufahrt.Count; i++)
                if (Abstand2(q, zufahrt[i], zufahrt[i + 1]) < 5.5f) return true;
            return false;
        }

        foreach (var mf in filter)
        {
            bool strasse = mf.name.Contains("Strasse");
            if (strasse)
            {
                Teil(mf, mauer, (a, b, c) => Radius((a + b + c) / 3f) > StadtRadius - 3f, true, 0f);
                if (mf.name == "Viertel_M2_Strasse") Teil(mf, zentrum, (a, b, c) => Radius((a + b + c) / 3f) < Zentrumsradius + 20f, false, 0.03f);
                continue;
            }
            Teil(mf, mauer, (a, b, c) => Radius(a) > StadtRadius - 3f && Radius(b) > StadtRadius - 3f && Radius(c) > StadtRadius - 3f, true, 0f, true);
            if (mf.name.StartsWith("Viertel_M2"))
                Teil(mf, zentrum, (a, b, c) => Radius(a) < Zentrumsradius && Radius(b) < Zentrumsradius && Radius(c) < Zentrumsradius, mf.name.Contains("Fassaden"), 0f);
        }

        foreach (var go in alt.GetRootGameObjects())
            if (PrefabUtility.IsOutermostPrefabInstanceRoot(go)) PrefabUtility.UnpackPrefabInstance(go, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
        var sammler = new GameObject("Uebernahme");
        SceneManager.MoveGameObjectToScene(sammler, alt);
        foreach (var go in alt.GetRootGameObjects())
            if (go.name == "Luftverkehr" || (go.name.StartsWith("Tor_") && go.name.EndsWith("_Zone"))) go.transform.SetParent(sammler.transform, true);
        foreach (var t in alt.GetRootGameObjects().SelectMany(w => w.GetComponentsInChildren<Transform>()).Where(t => t.name.StartsWith("Tor_") && t.name.Contains("_Fluegel_")).ToList())
            t.SetParent(sammler.transform, true);

        var kopie = Object.Instantiate(sammler);
        SceneManager.MoveGameObjectToScene(kopie, wurzel.gameObject.scene);
        foreach (var kind in kopie.transform.Cast<Transform>().ToList())
        {
            kind.name = kind.name.Replace("(Clone)", "");
            kind.SetParent(null, true);
        }
        Object.DestroyImmediate(kopie);

        var marker = new GameObject("Marker").transform;
        marker.SetParent(wurzel, false);
        Punkt("Marker_Zentrum", marker, Ort(0f, 0f), Quaternion.identity);
        foreach (var name in new[] { "Marker_X", "Marker_Y", "Marker_Z" })
        {
            var t = alt.GetRootGameObjects().SelectMany(w => w.GetComponentsInChildren<Transform>()).First(x => x.name == name);
            Punkt(name, marker, t.position, Quaternion.identity);
        }
    }

    static void Bodenscheibe(Transform wurzel, List<Mesh> netzliste)
    {
        var punkte = new List<Vector3> { Ort(0f, 0f, 0f) };
        var uv = new List<Vector2> { Vector2.zero };
        var tris = new List<int>();
        const int n = 180;
        for (int i = 0; i <= n; i++)
        {
            float w = i * Mathf.PI * 2f / n;
            var p = Ort(Mathf.Sin(w) * (StadtRadius + 2f), Mathf.Cos(w) * (StadtRadius + 2f), -0.01f);
            punkte.Add(p);
            uv.Add(new Vector2(p.x, p.z) / 6f);
            if (i > 0) tris.AddRange(new[] { 0, i, i + 1 });
        }
        var mesh = new Mesh { name = "Boden" };
        mesh.SetVertices(punkte);
        mesh.SetUVs(0, uv);
        mesh.SetTriangles(tris, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        netzliste.Add(mesh);
        var go = new GameObject("Boden");
        go.transform.SetParent(wurzel, false);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        go.AddComponent<MeshRenderer>().sharedMaterial = boden;
        go.AddComponent<MeshCollider>().sharedMesh = mesh;
    }

    static Bahnlinie Strecke(int nummer, Zug zug, Transform eltern, Vector3 unten0, Vector3 unten1)
    {
        var linie = new GameObject("Linie_" + zug.name).transform;
        linie.SetParent(eltern, false);
        var punkte = new List<Vector3>();
        for (int i = 0; i < zug.punkte.Length; i += 2)
        {
            var p = Ort(zug.punkte[i], zug.punkte[i + 1], Gleishoehe);
            if (punkte.Count == 0 || Vector3.Distance(p, punkte[punkte.Count - 1]) > 1f) punkte.Add(p);
        }
        Band(punkte, 4f, wand, linien[nummer], 4, 1);

        var bahn = linie.gameObject.AddComponent<Bahnlinie>();
        bahn.linie = zug.name;
        bahn.punkte = punkte.ToArray();

        var wagen = Modell("Assets/mod_stadt/aquaris.glb", linie, 30f, punkte[0], Quaternion.identity, "Zug_" + zug.name);
        var innen = wagen.transform.GetChild(0);
        innen.localPosition += Vector3.up * 3.8f;
        var streifen = GameObject.CreatePrimitive(PrimitiveType.Cube);
        Object.DestroyImmediate(streifen.GetComponent<Collider>());
        streifen.name = "Streifen";
        streifen.transform.SetParent(wagen.transform, false);
        streifen.transform.localPosition = new Vector3(0f, 0.35f, 0f);
        streifen.transform.localScale = new Vector3(3.6f, 0.4f, 22f);
        streifen.GetComponent<Renderer>().sharedMaterial = linien[nummer];
        bahn.zug = wagen.transform;
        bahn.sitz = Punkt("Sitz", wagen.transform, wagen.transform.TransformPoint(new Vector3(0f, 5.5f, 0f)), Quaternion.identity);
        wagen.transform.SetPositionAndRotation(punkte[0], Quaternion.LookRotation(punkte[1] - punkte[0]));

        var unten = new[] { unten0, unten1 };
        for (int halt = 0; halt < 2; halt++)
        {
            var ende = halt == 0 ? punkte[0] : punkte[punkte.Count - 1];
            var weiter = halt == 0 ? punkte[Mathf.Min(3, punkte.Count - 1)] : punkte[Mathf.Max(0, punkte.Count - 4)];
            var vor = Vector3.ProjectOnPlane(weiter - ende, Vector3.up).normalized;
            var quer = Vector3.Cross(Vector3.up, vor);
            var dreh = Quaternion.LookRotation(vor);

            var steig = Punkt("Bahnsteig_" + (halt + 1), linie, ende + quer * 9f, dreh);
            Block(steig, new Vector3(0f, -0.4f, 3f), new Vector3(8f, 0.8f, 16f), wand, true);
            Block(steig, new Vector3(4f, 0.7f, 3f), new Vector3(0.25f, 1.4f, 16f), kante, true);
            Block(steig, new Vector3(0f, 0.7f, -5f), new Vector3(8f, 1.4f, 0.25f), kante, true);
            Block(steig, new Vector3(0f, 0.7f, 11f), new Vector3(8f, 1.4f, 0.25f), kante, true);
            Block(steig, new Vector3(-4f, 0.02f, 3f), new Vector3(0.3f, 0.1f, 16f), linien[nummer], false);
            Block(steig, new Vector3(0f, 4.2f, 3f), new Vector3(6f, 0.3f, 10f), linien[nummer], false);
            foreach (float zz in new[] { -1.5f, 7.5f }) Block(steig, new Vector3(3f, 2.1f, zz), new Vector3(0.3f, 4.2f, 0.3f), dach, false);

            var oben = Punkt("Oben", steig, steig.TransformPoint(new Vector3(0f, 0.15f, 4f)), dreh);
            var boden2 = Punkt("Unten", steig, unten[halt] + Vector3.up * 0.15f, dreh);
            bahn.oben[halt] = oben;
            bahn.unten[halt] = boden2;

            var fuss = new Vector3(boden2.position.x, 0f, boden2.position.z);
            var ring = Punkt("Lift", linie, fuss, Quaternion.identity);
            Block(ring, new Vector3(0f, 0.06f, 0f), new Vector3(3f, 0.1f, 3f), linien[nummer], false);
            foreach (float sx in new[] { -1.5f, 1.5f })
                foreach (float sz in new[] { -1.5f, 1.5f })
                    Block(ring, new Vector3(sx, Gleishoehe / 2f, sz), new Vector3(0.16f, Gleishoehe, 0.16f), linien[nummer], false);
            var schild = Punkt("Schild", ring, fuss + Vector3.up * 5f, Quaternion.identity);
            Block(schild, Vector3.zero, new Vector3(1.6f, 1.6f, 1.6f), linien[nummer], false);

            void Zone(string name, Vector3 ort, BahnZone.Art art, float radius)
            {
                var go = Punkt(name, steig, ort, Quaternion.identity).gameObject;
                var k = go.AddComponent<SphereCollider>();
                k.isTrigger = true;
                k.radius = radius;
                var zone = go.AddComponent<BahnZone>();
                zone.bahn = bahn;
                zone.art = art;
                zone.halt = halt;
            }
            Zone("Zone_Hoch", fuss + Vector3.up, BahnZone.Art.Hoch, 2.6f);
            Zone("Zone_Runter", steig.TransformPoint(new Vector3(0f, 1f, 9f)), BahnZone.Art.Runter, 2.2f);
            Zone("Zone_Ein", steig.TransformPoint(new Vector3(-2.8f, 1f, 1f)), BahnZone.Art.Einsteigen, 2.8f);
        }
        return bahn;
    }

    [MenuItem("Spiel/14 Neue Hauptstadt und Tueren bauen (nach dem Slum)")]
    public static void Bauen()
    {
        Directory.CreateDirectory(Ordner);
        AssetDatabase.Refresh();
        plan = JsonUtility.FromJson<Plan>(File.ReadAllText(Ordner + "/Plan.json"));
        lose.Clear();
        tuerme.Clear();
        AssetDatabase.DeleteAsset(Ordner + "/Sperrfeld.mat");
        Stoffe();
        netze.Clear();
        schneisen.Clear();

        var welt = EditorSceneManager.OpenScene("Assets/Scenes/TEST SCENE.unity", OpenSceneMode.Single);
        var stadt = EditorSceneManager.OpenScene("Assets/Scenes/Stadt.unity", OpenSceneMode.Additive);
        var slum = EditorSceneManager.OpenScene("Assets/Scenes/Slum.unity", OpenSceneMode.Additive);
        var neu = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
        SceneManager.SetActiveScene(neu);

        foreach (var mf in slum.GetRootGameObjects().SelectMany(w => w.GetComponentsInChildren<MeshFilter>()))
            if (mf.GetComponent<Collider>() == null && SlumBauen.Brauchbar(mf.sharedMesh)) mf.gameObject.AddComponent<MeshCollider>().sharedMesh = mf.sharedMesh;

        var spieler = welt.GetRootGameObjects().SelectMany(w => w.GetComponentsInChildren<Transform>()).FirstOrDefault(t => t.CompareTag("Player"));
        var start = spieler != null ? spieler.position : Ort(0f, 1100f);

        var wurzel = new GameObject("Labyrinth").transform;
        var netzliste = new List<Mesh>();
        alleNetze = netzliste;
        altbestand.Clear();
        altbestand.AddRange(AlteBauten(stadt));
        Debug.Log("Spiel: alte runde Gebaeude gefunden: " + altbestand.Count);
        Uebernehmen(stadt, wurzel, netzliste);
        foreach (var w in stadt.GetRootGameObjects()) w.SetActive(false);
        Physics.SyncTransforms();

        var ringe = new[] { Ring(370f, 38f, 5f, 0.4f, Strassenhoehe), Ring(575f, 55f, 7f, 2.1f, Strassenhoehe), Ring(775f, 45f, 6f, 4f, Strassenhoehe) };
        foreach (var ring in ringe)
            for (int i = 0; i + 8 < ring.Count; i += 8)
                schneisen.Add((new Vector3(ring[i].x, 0f, ring[i].z), new Vector3(ring[i + 8].x, 0f, ring[i + 8].z), 6f, Strassenhoehe - 3f));
        var guete = Gueterpunkte();
        for (int i = 0; i + 1 < guete.Count; i++)
            schneisen.Add((new Vector3(guete[i].x, 0f, guete[i].z), new Vector3(guete[i + 1].x, 0f, guete[i + 1].z), 6f, 8f));
        foreach (var zug in plan.zuege)
            for (int i = 0; i + 3 < zug.punkte.Length; i += 2)
                schneisen.Add((Ort(zug.punkte[i], zug.punkte[i + 1]), Ort(zug.punkte[i + 2], zug.punkte[i + 3]), 12f, Strassenhoehe - 3f));
        foreach (var zug in plan.zuege)
            foreach (int i in new[] { 0, zug.punkte.Length - 2 })
                schneisen.Add((Ort(zug.punkte[i], zug.punkte[i + 1]), Ort(zug.punkte[i], zug.punkte[i + 1]), 32f, Strassenhoehe - 3f));

        sperren = new GameObject("Sperren").transform;
        sperren.SetParent(wurzel, false);
        Bodenscheibe(wurzel, netzliste);
        Blockbau();
        Physics.SyncTransforms();
        Strassenbau();
        Gueterbahn(wurzel);

        foreach (var ring in ringe) Band(ring, 11f, dach, neonGold, 24, 6);

        var bahnen = new GameObject("Bahnen").transform;
        bahnen.SetParent(wurzel, false);
        for (int i = 0; i < plan.zuege.Length; i++)
        {
            var z = plan.zuege[i];
            Strecke(i, z, bahnen, O(V(z.unten0)), O(V(z.unten1)));
        }

        var bewegung = new GameObject("Bewegung").AddComponent<StadtBewegung>();
        bewegung.transform.SetParent(wurzel, false);
        bewegung.spuren = ringe.Select(r => new StadtBewegung.Spur { punkte = r.ToArray() }).ToArray();
        var wagen = new List<StadtBewegung.Wagen>();
        var fahrzeuge = AssetDatabase.FindAssets("t:Model", new[] { "Assets/Stadt/Fahrzeuge" }).Select(AssetDatabase.GUIDToAssetPath).OrderBy(x => x).ToList();
        var zufall = new System.Random(3);
        for (int s = 0; s < ringe.Length; s++)
        {
            float lang = 0f;
            for (int i = 1; i < ringe[s].Count; i++) lang += Vector3.Distance(ringe[s][i - 1], ringe[s][i]);
            int anzahl = Mathf.RoundToInt(lang / 190f);
            for (int i = 0; i < anzahl; i++)
            {
                int richtung = i % 2 == 0 ? 1 : -1;
                var halter = new GameObject("Wagen_" + s + "_" + i).transform;
                halter.SetParent(bewegung.transform, false);
                string vorlagePfad = fahrzeuge[zufall.Next(fahrzeuge.Count)];
                var vorlage = AssetDatabase.LoadAssetAtPath<GameObject>(vorlagePfad);
                var go = (GameObject)PrefabUtility.InstantiatePrefab(vorlage, neu);
                go.transform.SetParent(halter, false);
                var b = Grenzen(go);
                go.transform.localScale *= ZielLaenge(vorlagePfad, true) / Mathf.Max(b.size.x, b.size.z);
                b = Grenzen(go);
                float dreh = b.size.x > b.size.z ? 90f : 180f;
                go.transform.localRotation = Quaternion.Euler(0f, dreh, 0f) * go.transform.localRotation;
                b = Grenzen(go);
                go.transform.position += new Vector3(-b.center.x, -b.min.y, -b.center.z);
                go.transform.localPosition += Vector3.right * 2.6f;
                wagen.Add(new StadtBewegung.Wagen { ding = halter, spur = s, weg = (i + 0.5f) * lang / anzahl, tempo = richtung * 14f });
                halter.position = ringe[s][(int)((i + 0.5f) / anzahl * (ringe[s].Count - 1))];
            }
        }
        bewegung.wagen = wagen.ToArray();
        Parkplaetze(wurzel, fahrzeuge);

        var schmuck = new GameObject("Schmuck").transform;
        schmuck.SetParent(wurzel, false);
        var dreher = new List<StadtBewegung.Dreher>();
        var kreise = new List<StadtBewegung.Kreis>();
        for (int i = 0; i < 2; i++)
        {
            var ring = Modell("Assets/mod_stadt/city_ring_-_sci-fi.glb", schmuck, 420f - i * 110f, Ort(0f, 0f, 250f + i * 90f), Quaternion.Euler(0f, 0f, 90f), "Zentrumsring_" + i);
            dreher.Add(new StadtBewegung.Dreher { ding = ring.transform, achse = Vector3.up, tempo = i == 0 ? 2.5f : -4f });
        }
        for (int i = 0; i < plan.eingaenge.Length; i++)
        {
            var e = plan.eingaenge[i];
            var vor = Richtung(e.dx, e.dy);
            Modell("Assets/mod_stadt/city_ring_-_sci-fi.glb", schmuck, 17f, Ort(e.x, e.y, 3.5f) + vor * 6f, Quaternion.LookRotation(vor) * Quaternion.Euler(0f, 90f, 0f), "Torring_" + i);
        }
        var kerne = new[] { (45f, 620f), (135f, 620f), (225f, 620f), (315f, 620f), (90f, 820f), (270f, 820f) };
        for (int i = 0; i < kerne.Length; i++)
        {
            var (winkel, r) = kerne[i];
            float w = winkel * Mathf.Deg2Rad;
            var kern = Modell("Assets/mod_stadt/theia_prime_b.glb", schmuck, 55f, Ort(Mathf.Sin(w) * r, Mathf.Cos(w) * r, 235f), Quaternion.identity, "Kern_" + i);
            dreher.Add(new StadtBewegung.Dreher { ding = kern.transform, achse = new Vector3(0.2f, 1f, 0.1f).normalized, tempo = 14f + i * 3f });
        }
        for (int i = 0; i < 5; i++)
        {
            float r = 320f + i * 130f;
            var schiff = Modell("Assets/mod_stadt/aquaris.glb", schmuck, 90f, Ort(0f, r, 330f + i * 22f), Quaternion.identity, "Schiff_" + i);
            kreise.Add(new StadtBewegung.Kreis { ding = schiff.transform, mitte = Ort(0f, 0f, 330f + i * 22f), radius = r, grad = i * 73f, tempo = (i % 2 == 0 ? 1f : -1f) * (16f + i * 2f) });
        }
        bewegung.dreher = dreher.ToArray();
        bewegung.kreise = kreise.ToArray();

        var tueren = new GameObject("Tueren").transform;
        var raeume = new GameObject("Innenraeume").transform;
        Physics.SyncTransforms();

        var vonAussen = Ort(0f, Zentrumsradius + 20f, 1.2f);
        float randR = 205f;
        if (Physics.Raycast(vonAussen, (Ort(0f, 0f, 1.2f) - vonAussen).normalized, out var fassade, 120f, ~0, QueryTriggerInteraction.Ignore))
            randR = Zentrumsradius + 20f - fassade.distance;
        var zentrum = Tuerstock("Zentralportal", tueren, Ort(0f, randR + 5f, 0.05f), Vector3.forward, 4f, 5.5f, 6f, licht);

        var slumObjekte = slum.GetRootGameObjects().SelectMany(w => w.GetComponentsInChildren<Transform>()).ToList();
        (Tuer, Transform) Slumtuer(string haus, string name)
        {
            foreach (var t in slumObjekte.Where(t => t.name == haus && t.GetComponent<LODGroup>() != null).OrderBy(t => Vector3.Distance(t.position, start)))
            {
                if (!Frontseite(t, start, out var p, out var n)) continue;
                Debug.Log("Spiel: Tuer " + name + " bei " + p.ToString("F0") + ", " + Vector3.Distance(p, start).ToString("F0") + " m vom Start");
                return Tuerstock(name, tueren, p + n * 0.12f, n, 1.4f, 2.5f, 1.2f, warm);
            }
            Debug.LogWarning("Spiel: keine freie Front fuer " + haus);
            return Tuerstock(name, tueren, start + Vector3.forward * 6f, Vector3.back, 1.4f, 2.5f, 1.2f, warm);
        }
        var laden = Slumtuer("game-ready_an_abandoned_shop", "Laden");
        var block = Slumtuer("abandoned_building_gameready", "Schule");

        var sack = plan.sackgasse;
        var hinein = Richtung(sack.dx, sack.dy);
        var turmOrt = Ort(sack.x, sack.y);
        var turmVor = -hinein;
        if (Physics.Raycast(turmOrt - hinein * 9f + Vector3.up * 1.5f, hinein, out var wandTreffer, 24f, ~0, QueryTriggerInteraction.Ignore))
        {
            turmVor = Vector3.ProjectOnPlane(wandTreffer.normal, Vector3.up).normalized;
            turmOrt = new Vector3(wandTreffer.point.x, 0f, wandTreffer.point.z) + turmVor * 0.55f;
        }
        else Debug.LogWarning("Spiel: keine Wand am Ende der Sackgasse.");
        var turm = Tuerstock("Turmeingang", tueren, turmOrt, turmVor, 2.4f, 3.4f, 0.6f, licht);
        Debug.Log("Spiel: Tuer Turm in Sackgasse bei " + turmOrt.ToString("F0"));

        Verbinden(zentrum, Innenraum(raeume, 0, "southwark_borough_control_bunker.glb", 1f, new Vector2(3.67f, 2.75f), 0.1f, 180f), "Kontrollzentrum");
        Verbinden(turm, Innenraum(raeume, 1, "dark_sci-fi_hallway.glb", 1f, new Vector2(1.21f, 1.23f), 0.5f, 345f), "Wartungsgang");
        float k2 = 4.2f / 3.6f;
        Verbinden(laden, Innenraum(raeume, 2, "silent_hill2_lakeview_hotel_kitchen.glb", 0.0213f * k2, new Vector2(-0.26f, -0.47f) * k2, 0f, 30f), "Vorratsküche");
        Verbinden(block, Innenraum(raeume, 3, "abandoned_school.glb", 1f, new Vector2(1.23f, -0.57f), 0.1f, 240f), "Alte Schule");

        var netzPfad = Ordner + "/Netze.asset";
        AssetDatabase.DeleteAsset(netzPfad);
        var bauten = new GameObject("Haeuser").transform;
        bauten.SetParent(wurzel, false);
        foreach (var paar in netze)
        {
            var mesh = new Mesh { name = "H" + paar.Key.Item1 + "_" + paar.Key.Item2.name, indexFormat = IndexFormat.UInt32 };
            mesh.SetVertices(paar.Value.punkte);
            mesh.SetUVs(0, paar.Value.uv);
            mesh.SetTriangles(paar.Value.tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            netzliste.Add(mesh);
            var go = new GameObject(mesh.name);
            go.transform.SetParent(bauten, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = paar.Key.Item2;
            if (go.name.EndsWith("_Dach") && SlumBauen.Brauchbar(mesh)) go.AddComponent<MeshCollider>().sharedMesh = mesh;
        }
        AssetDatabase.CreateAsset(netzliste[0], netzPfad);
        for (int i = 1; i < netzliste.Count; i++) AssetDatabase.AddObjectToAsset(netzliste[i], netzPfad);

        foreach (var tor in neu.GetRootGameObjects().SelectMany(w => w.GetComponentsInChildren<StadtTor>()))
        {
            var fremd = (tor.sperrenNachOeffnen ?? new Collider[0]).Count(c => c != null && c.gameObject.scene != neu) + tor.fluegel.Count(f => f == null || f.gameObject.scene != neu);
            Debug.Log("Spiel: " + tor.name + " Fluegel " + tor.fluegel.Length + ", Sperren " + (tor.sperrenNachOeffnen?.Length ?? 0) + ", fremde Verweise " + fremd);
        }

        foreach (var f in neu.GetRootGameObjects().SelectMany(w => w.GetComponentsInChildren<MeshFilter>()))
            if (f.name.StartsWith("Alt_") && f.name.EndsWith("_Details") && f.GetComponent<Collider>() == null && SlumBauen.Brauchbar(f.sharedMesh)) f.gameObject.AddComponent<MeshCollider>().sharedMesh = f.sharedMesh;

        KampfEinrichten.RoboterStadt(wurzel);

        EditorSceneManager.SaveScene(neu, Szene);
        AssetDatabase.SaveAssets();
        long dreiecke = netzliste.Sum(m => Enumerable.Range(0, m.subMeshCount).Sum(i => (long)m.GetIndexCount(i) / 3));
        Debug.Log("Spiel: Hauptstadt fertig, Bloecke " + plan.bloecke.Length + ", Haus-Kollider " + sperren.childCount + ", Netze " + netzliste.Count + ", Dreiecke " + dreiecke + ", Wagen " + wagen.Count);
    }
}
