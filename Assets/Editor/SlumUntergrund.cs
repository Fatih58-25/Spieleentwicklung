#if UNITY_EDITOR
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

public static partial class SlumBauen
{
    const string UBahnTeile = "Assets/Abandoned World/Modular Subway Tunnels/Prefabs/";
    const string AlteMetro = "old-metro-tunnel-free/source/ver.fbx";
    const float Tunnelboden = -9f;
    const float Treppenbreite = 4.2f;
    const float Steigung = 0.57735f;
    const float MetroMass = 2.5f;
    const float HallenLaenge = 73.2f;
    const float MetroEnde = 13.85f * MetroMass;
    const float MetroAbsatz = Tunnelboden + (1.44f - 0.41f) * MetroMass;
    static int netzNummer;

    struct Station
    {
        public Vector2 ort;
        public float grad;
    }

    static float Lauf(float von) => (BodenHoehe - von) / Steigung;

    static Station Platzsuche(float winkel, float radius, float ende, float laufweg)
    {
        for (int versuch = 0; versuch < 3000; versuch++)
        {
            float w = winkel + Zahl(-1f, 1f) * versuch * 0.012f;
            var ort = Polar(w * Mathf.Deg2Rad, radius + Zahl(-1f, 1f) * versuch * 0.08f);
            float grad = w + 90f + Zahl(-35f, 35f);
            var vor = new Vector2(Mathf.Sin(grad * Mathf.Deg2Rad), Mathf.Cos(grad * Mathf.Deg2Rad));
            var felderNeu = new[] { -1f, 1f }.Select(s => new Feld(ort + vor * (s * (ende + laufweg / 2f + 1f)), Treppenbreite / 2f + 1.2f, laufweg / 2f + 3f, grad)).ToArray();
            if (!felderNeu.All(f => Rechteckfrei(f, 1f, 1f))) continue;
            foreach (var f in felderNeu) FeldRein(f);
            return new Station { ort = ort, grad = grad };
        }
        throw new System.Exception("Kein Platz fuer die U-Bahn bei " + winkel);
    }

    static void Untergrundbahn(Transform wurzel)
    {
        netzNummer = 0;
        var halter = new GameObject("Untergrund").transform;
        halter.SetParent(wurzel, false);
        var beton = Stoff("Mauer_Beton", 512, (u, v) => Putz(u, v, new Color(0.37f, 0.37f, 0.36f), 241));

        var neu = Platzsuche(200f, 1130f, HallenLaenge / 2f, Lauf(Tunnelboden + 0.9f));
        UBahnHalle(halter, neu, beton, wurzel);
        var alt = Platzsuche(38f, 1150f, MetroEnde, Lauf(MetroAbsatz));
        Metro(halter, alt, beton, wurzel);
    }

    static Transform Gruppe(Transform eltern, string name, Vector3 ort, float grad)
    {
        var t = new GameObject(name).transform;
        t.SetParent(eltern, false);
        t.SetPositionAndRotation(ort, Quaternion.Euler(0f, grad, 0f));
        return t;
    }

    static Mesh Netz(Netzbau bau)
    {
        var m = bau.Fertig("Unter_" + netzNummer++);
        Kacheln(m);
        return m;
    }

    static GameObject Bauteil(Transform eltern, string name, Netzbau bau, Material stoff, bool fest)
    {
        var go = new GameObject(name);
        go.transform.SetParent(eltern, false);
        var netz = Netz(bau);
        go.AddComponent<MeshFilter>().sharedMesh = netz;
        go.AddComponent<MeshRenderer>().sharedMaterial = stoff;
        if (fest) go.AddComponent<MeshCollider>().sharedMesh = netz;
        return go;
    }

    static void Beidseitig(MeshCollider kollider)
    {
        var quelle = kollider.sharedMesh;
        var tris = quelle.triangles;
        var alle = new int[tris.Length * 2];
        tris.CopyTo(alle, 0);
        for (int i = 0; i < tris.Length; i += 3)
        {
            alle[tris.Length + i] = tris[i];
            alle[tris.Length + i + 1] = tris[i + 2];
            alle[tris.Length + i + 2] = tris[i + 1];
        }
        var m = new Mesh { name = "Unter_" + netzNummer, indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
        m.vertices = quelle.vertices;
        m.triangles = alle;
        m.RecalculateBounds();
        AssetDatabase.CreateAsset(m, Ordner + "/Unter_" + netzNummer++ + ".asset");
        kollider.sharedMesh = m;
    }

    static void Fest(GameObject go)
    {
        foreach (var k in go.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(k);
        foreach (var f in go.GetComponentsInChildren<MeshFilter>(true))
        {
            if (f.sharedMesh == null || !Brauchbar(f.sharedMesh)) continue;
            var k = f.gameObject.AddComponent<MeshCollider>();
            k.sharedMesh = f.sharedMesh;
            Beidseitig(k);
        }
    }

    static GameObject Baustein(string pfad, Transform eltern, Vector3 ort, float grad, bool fest, float mass = 1f)
    {
        var vorlage = AssetDatabase.LoadAssetAtPath<GameObject>(UBahnTeile + pfad + ".prefab");
        if (vorlage == null) throw new System.Exception("Teil fehlt: " + pfad);
        var go = (GameObject)PrefabUtility.InstantiatePrefab(vorlage, eltern.gameObject.scene);
        PrefabUtility.UnpackPrefabInstance(go, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
        go.transform.SetParent(eltern, false);
        go.transform.localPosition = ort;
        go.transform.localRotation = Quaternion.Euler(0f, grad, 0f) * go.transform.localRotation;
        go.transform.localScale *= mass;
        if (fest) Fest(go);
        return go;
    }

    static void Lampe(Transform eltern, Vector3 ort, float weite, float staerke, Color farbe)
    {
        var licht = new GameObject("Lampe").AddComponent<Light>();
        licht.transform.SetParent(eltern, false);
        licht.transform.localPosition = ort;
        licht.type = LightType.Point;
        licht.range = weite;
        licht.intensity = staerke;
        licht.color = farbe;
        licht.shadows = LightShadows.None;
    }

    static void Aufgang(Transform eltern, Vector3 unten, float grad, float decke, Material beton, Transform slum)
    {
        var halter = new GameObject("Aufgang").transform;
        halter.SetParent(eltern, false);
        halter.localPosition = unten;
        halter.localRotation = Quaternion.Euler(0f, grad, 0f);
        float von = halter.position.y;
        float hoch = BodenHoehe - von, lauf = Lauf(von);
        float innen = Treppenbreite / 2f;

        var stufen = new Netzbau();
        int anzahl = Mathf.CeilToInt(hoch / 0.19f);
        for (int i = 0; i < anzahl; i++)
        {
            float tief = lauf / anzahl;
            stufen.Klotz(new Vector3(0f, -0.3f, i * tief + tief / 2f), new Vector3(Treppenbreite, 0.3f + (i + 1) * hoch / anzahl, tief + 0.02f), Quaternion.identity, 8);
        }
        Bauteil(halter, "Stufen", stufen, beton, false);

        var rampe = new GameObject("Rampe").AddComponent<BoxCollider>();
        rampe.transform.SetParent(halter, false);
        float schraeg = Mathf.Sqrt(hoch * hoch + lauf * lauf);
        var neigung = Quaternion.Euler(-Mathf.Atan2(hoch, lauf) * Mathf.Rad2Deg, 0f, 0f);
        rampe.transform.localPosition = new Vector3(0f, hoch / 2f, lauf / 2f) + neigung * new Vector3(0f, -0.15f, 0f);
        rampe.transform.localRotation = neigung;
        rampe.size = new Vector3(Treppenbreite, 0.3f, schraeg + 0.1f);

        var waende = new Netzbau();
        float rand = hoch + 1.35f;
        foreach (float s in new[] { -1f, 1f })
            waende.Klotz(new Vector3(s * (innen + 0.2f), -0.4f, lauf / 2f - 0.1f), new Vector3(0.4f, rand + 0.4f, lauf + 0.2f), Quaternion.identity, 8);
        waende.Klotz(new Vector3(0f, decke, -0.2f), new Vector3(Treppenbreite + 0.8f, rand - decke, 0.4f), Quaternion.identity, 8);
        waende.Klotz(new Vector3(0f, -0.4f, -0.2f), new Vector3(Treppenbreite, 0.4f, 0.5f), Quaternion.identity, 8);
        Bauteil(halter, "Waende", waende, beton, true);

        var dach = new Netzbau();
        foreach (float s in new[] { -1f, 1f })
            foreach (float z in new[] { lauf - 0.3f, lauf - 4.5f })
                dach.Klotz(new Vector3(s * (innen + 0.2f), rand, z), new Vector3(0.16f, 2.2f, 0.16f), Quaternion.identity, 1);
        dach.Klotz(new Vector3(0f, rand + 2.2f, lauf - 2.4f), new Vector3(Treppenbreite + 1.1f, 0.18f, 5.4f), Quaternion.Euler(0f, 0f, 2f), 3);
        var haus = new GameObject("Dach");
        haus.transform.SetParent(halter, false);
        var netz = dach.Fertig("Unter_" + netzNummer++);
        haus.AddComponent<MeshFilter>().sharedMesh = netz;
        haus.AddComponent<MeshRenderer>().sharedMaterial = atlas;
        haus.AddComponent<MeshCollider>().sharedMesh = netz;
        Lampe(halter, new Vector3(0f, rand + 1.9f, lauf - 2.4f), 14f, 5f, new Color(1f, 0.75f, 0.35f));
        Lampe(halter, new Vector3(0f, hoch * 0.35f + 2.6f, lauf * 0.35f), 13f, 4f, new Color(0.85f, 0.9f, 1f));

        var loch = halter.localToWorldMatrix * Matrix4x4.TRS(new Vector3(0f, BodenHoehe - von, lauf / 2f - 0.1f), Quaternion.identity, new Vector3(Treppenbreite, 4f, lauf + 0.2f));
        foreach (var name in new[] { "Boden", "Wiese", "Wege" })
        {
            var teil = slum.Find(name);
            if (teil != null) Ausschneiden(teil.GetComponent<MeshFilter>(), loch);
        }
    }

    struct Ecke3
    {
        public Vector3 p;
        public Vector2 uv;
        public static Ecke3 Zwischen(Ecke3 a, Ecke3 b, float t) => new Ecke3 { p = Vector3.Lerp(a.p, b.p, t), uv = Vector2.Lerp(a.uv, b.uv, t) };
    }

    static void Ausschneiden(MeshFilter filter, Matrix4x4 kasten)
    {
        var alt = filter.sharedMesh;
        var zuLokal = filter.transform.worldToLocalMatrix * kasten;
        var ebenen = new List<Plane>();
        var mitte = zuLokal.MultiplyPoint3x4(Vector3.zero);
        foreach (var achse in new[] { Vector3.right, Vector3.up, Vector3.forward })
            foreach (float s in new[] { -0.5f, 0.5f })
            {
                var andere = new[] { Vector3.right, Vector3.up, Vector3.forward }.Where(a => a != achse).Select(a => zuLokal.MultiplyVector(a)).ToArray();
                var n = Vector3.Cross(andere[0], andere[1]).normalized;
                var punkt = zuLokal.MultiplyPoint3x4(achse * s);
                if (Vector3.Dot(n, punkt - mitte) < 0f) n = -n;
                ebenen.Add(new Plane(n, punkt));
            }
        var huelle = new Bounds(mitte, Vector3.zero);
        for (int i = 0; i < 8; i++) huelle.Encapsulate(zuLokal.MultiplyPoint3x4(new Vector3((i & 1) - 0.5f, ((i >> 1) & 1) - 0.5f, ((i >> 2) & 1) - 0.5f)));

        var v = alt.vertices;
        var uv = alt.uv.Length == v.Length ? alt.uv : new Vector2[v.Length];
        var punkte = new List<Vector3>(v);
        var uvs = new List<Vector2>(uv);
        var neu = new List<int[]>();
        bool geschnitten = false;
        for (int s = 0; s < alt.subMeshCount; s++)
        {
            var d = alt.GetTriangles(s);
            var tris = new List<int>(d.Length);
            for (int i = 0; i < d.Length; i += 3)
            {
                var b = new Bounds(v[d[i]], Vector3.zero);
                b.Encapsulate(v[d[i + 1]]);
                b.Encapsulate(v[d[i + 2]]);
                if (!b.Intersects(huelle))
                {
                    tris.Add(d[i]); tris.Add(d[i + 1]); tris.Add(d[i + 2]);
                    continue;
                }
                geschnitten = true;
                var rest = new List<Ecke3>();
                for (int k = 0; k < 3; k++) rest.Add(new Ecke3 { p = v[d[i + k]], uv = uv[d[i + k]] });
                foreach (var ebene in ebenen)
                {
                    var draussen = new List<Ecke3>();
                    var drinnen = new List<Ecke3>();
                    for (int k = 0; k < rest.Count; k++)
                    {
                        Ecke3 a = rest[k], c = rest[(k + 1) % rest.Count];
                        float da = ebene.GetDistanceToPoint(a.p), dc = ebene.GetDistanceToPoint(c.p);
                        if (da > 0f) draussen.Add(a); else drinnen.Add(a);
                        if (da > 0f != dc > 0f)
                        {
                            var x = Ecke3.Zwischen(a, c, da / (da - dc));
                            draussen.Add(x);
                            drinnen.Add(x);
                        }
                    }
                    if (draussen.Count > 2)
                    {
                        int erste = punkte.Count;
                        foreach (var e in draussen) { punkte.Add(e.p); uvs.Add(e.uv); }
                        for (int k = 1; k + 1 < draussen.Count; k++) { tris.Add(erste); tris.Add(erste + k); tris.Add(erste + k + 1); }
                    }
                    rest = drinnen;
                    if (rest.Count < 3) break;
                }
            }
            neu.Add(tris.ToArray());
        }
        if (!geschnitten) return;

        var netz = new Mesh { name = "Unter_" + netzNummer, indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
        netz.SetVertices(punkte);
        netz.SetUVs(0, uvs);
        netz.subMeshCount = neu.Count;
        for (int s = 0; s < neu.Count; s++) netz.SetTriangles(neu[s], s);
        netz.RecalculateNormals();
        netz.RecalculateTangents();
        netz.RecalculateBounds();
        AssetDatabase.CreateAsset(netz, Ordner + "/Unter_" + netzNummer++ + ".asset");
        filter.sharedMesh = netz;
        var kollider = filter.GetComponent<MeshCollider>();
        if (kollider != null) kollider.sharedMesh = netz;
    }

    static void UBahnHalle(Transform eltern, Station s, Material beton, Transform slum)
    {
        const float teil = 3.66f, bahnsteig = 0.9f, tuerX = 2.5f;
        var halter = Gruppe(eltern, "Station_Neu", new Vector3(s.ort.x, Tunnelboden, s.ort.y), s.grad);
        float anfang = -HallenLaenge / 2f;

        for (int i = 0; i < 20; i++) Baustein("Tunnel/SM_Tunnel_Big", halter, new Vector3(0f, 0f, anfang + i * teil), 0f, true);
        var grund = new Netzbau();
        grund.Klotz(new Vector3(0f, -0.4f, 0f), new Vector3(10.6f, 0.4f, HallenLaenge), Quaternion.identity, 8);
        grund.Klotz(new Vector3(2.65f, 0f, 0f), new Vector3(4.9f, bahnsteig, HallenLaenge), Quaternion.identity, 8);
        Bauteil(halter, "Grund", grund, beton, true);

        var huelle = new Netzbau();
        float halbL = HallenLaenge / 2f, hoch = 8.1f, links = tuerX - Treppenbreite / 2f, rechts = tuerX + Treppenbreite / 2f;
        var e = Ecken(new Vector3(0f, hoch, 0f), 11.4f, HallenLaenge, Quaternion.identity);
        huelle.Viereck(e[0], e[3], e[2], e[1], 8);
        foreach (float seite in new[] { -1f, 1f })
        {
            huelle.Klotz(new Vector3(seite * 5.6f, -0.4f, 0f), new Vector3(0.3f, hoch + 0.4f, HallenLaenge + 0.6f), Quaternion.identity, 8);
            float z = seite * (halbL + 0.2f);
            huelle.Klotz(new Vector3((-5.6f + links) / 2f, -0.4f, z), new Vector3(links + 5.6f, hoch + 0.4f, 0.2f), Quaternion.identity, 8);
            huelle.Klotz(new Vector3((rechts + 5.6f) / 2f, -0.4f, z), new Vector3(5.6f - rechts, hoch + 0.4f, 0.2f), Quaternion.identity, 8);
            huelle.Klotz(new Vector3(tuerX, bahnsteig + 3.25f, z), new Vector3(Treppenbreite, hoch - bahnsteig - 3.25f, 0.2f), Quaternion.identity, 8);
        }
        Bauteil(halter, "Huelle", huelle, beton, true);

        var rampe = new GameObject("Bahnsteigrampe").AddComponent<BoxCollider>();
        rampe.transform.SetParent(halter, false);
        rampe.transform.localPosition = new Vector3(-0.3f, bahnsteig / 2f - 0.08f, anfang + 5f);
        rampe.transform.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(bahnsteig, 1.6f) * Mathf.Rad2Deg);
        rampe.size = new Vector3(1.9f, 0.16f, 5f);
        var sicht = new Netzbau();
        sicht.Klotz(new Vector3(0f, -0.08f, 0f), new Vector3(1.9f, 0.16f, 5f), Quaternion.identity, 8);
        Bauteil(rampe.transform, "Platte", sicht, beton, false);

        foreach (float ende in new[] { -1f, 1f })
        {
            var wand = Gruppe(halter, "Stirnwand", Vector3.zero, 0f);
            wand.localPosition = Vector3.zero;
            wand.localRotation = Quaternion.identity;
            float z = ende * HallenLaenge / 2f;
            foreach (float dreh in new[] { 0f, 180f }) Baustein("Tunnel/SM_Tunnel_Big_wall", wand, new Vector3(0f, 0f, z), dreh, true);
            var tuer = halter.localToWorldMatrix * Matrix4x4.TRS(new Vector3(tuerX, bahnsteig + 1.65f, z), Quaternion.identity, new Vector3(Treppenbreite, 3.2f, 1.6f));
            foreach (var f in wand.GetComponentsInChildren<MeshFilter>()) Ausschneiden(f, tuer);
            Aufgang(halter, new Vector3(tuerX, bahnsteig, z + ende * 0.2f), ende > 0f ? 0f : 180f, 3.25f, beton, slum);
        }

        for (int i = 0; i < 12; i++) Baustein("Tunnel/SM_Railway", halter, new Vector3(-2.6f, 0f, anfang + (i + 1) * 6.01f), 0f, false);
        for (int i = 0; i < 3; i++) Baustein("Train/SM_train_" + (i % 2 + 1), halter, new Vector3(-2.6f, 0.3f, 2f + i * 8.1f), 0f, true, 1.25f);
        for (int i = 0; i < 7; i++) Baustein("Train/SM_bench_" + (i % 2 + 1), halter, new Vector3(4.4f, bahnsteig, anfang + 8f + i * 9f), 90f, true);
        for (int i = 0; i < 8; i++) Lampe(halter, new Vector3(i % 2 == 0 ? 2f : -1.5f, 5.6f, anfang + 4.5f + i * 9.2f), 15f, i == 5 ? 2f : 9f, new Color(0.92f, 0.9f, 0.78f));
    }

    static Texture2D MetroBild(string stoff)
    {
        var namen = new Dictionary<string, string>
        {
            { "Material.001", "NnZw" }, { "Material.002", "\u0441\u0442\u0435\u043d\u044b" }, { "Material.003", "ac09" }, { "Material.004", "ef7eb" },
            { "Material.005", "\u0440\u0436\u0430\u0432" }, { "Material.006", "texture_pbr_20250901" }, { "Material.007", "texture_pbr_202509011" },
            { "Material.008", "texture_pbr_202509012" }, { "Material.009", "texture_pbr_202509013" }, { "Material.011", "texture_pbr_202509014" },
            { "Material.012", "texture_pbr_202509015" }, { "Material.013", "texture_pbr_202509016" }
        };
        if (!namen.TryGetValue(stoff, out var anfang)) return null;
        var dateien = System.IO.Directory.GetFiles(Modelle + "old-metro-tunnel-free/textures").Where(f => !f.EndsWith(".meta")).Select(f => f.Replace('\\', '/')).ToList();
        var datei = dateien.FirstOrDefault(f => System.IO.Path.GetFileNameWithoutExtension(f) == anfang)
            ?? dateien.FirstOrDefault(f => System.IO.Path.GetFileName(f).StartsWith(anfang) && !f.Contains("normal") && !f.Contains("Normal"));
        var bild = datei == null ? null : AssetDatabase.LoadAssetAtPath<Texture2D>(datei);
        if (bild == null) Debug.Log("Spiel: Metro-Textur fehlt fuer " + stoff);
        return bild;
    }

    static void Metro(Transform eltern, Station s, Material beton, Transform slum)
    {
        var halter = Gruppe(eltern, "Station_Alt", new Vector3(s.ort.x, Tunnelboden, s.ort.y), s.grad);
        var go = (GameObject)PrefabUtility.InstantiatePrefab(Vorlage(AlteMetro), eltern.gameObject.scene);
        PrefabUtility.UnpackPrefabInstance(go, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
        foreach (var k in go.GetComponentsInChildren<Camera>(true)) Object.DestroyImmediate(k.gameObject);
        foreach (var k in go.GetComponentsInChildren<Light>(true)) Object.DestroyImmediate(k.gameObject);
        var b = Grenzen(go);
        go.transform.localScale *= MetroMass * 27.7f / Mathf.Max(b.size.x, b.size.z);
        if (b.size.x > b.size.z) go.transform.rotation = Quaternion.Euler(0f, 90f, 0f) * go.transform.rotation;
        b = Grenzen(go);
        go.transform.position += new Vector3(-b.center.x, -b.min.y - 0.41f * MetroMass, -b.center.z);
        go.transform.SetParent(halter, false);

        var doppelt = new Dictionary<Material, Material>();
        foreach (var r in go.GetComponentsInChildren<Renderer>())
            r.sharedMaterials = r.sharedMaterials.Select(m =>
            {
                if (m == null) return m;
                if (doppelt.TryGetValue(m, out var neu)) return neu;
                neu = new Material(m);
                var bild = MetroBild(m.name);
                if (bild != null)
                {
                    neu.SetTexture("_BaseMap", bild);
                    neu.SetColor("_BaseColor", Color.white);
                }
                if (neu.HasProperty("_Cull")) neu.SetFloat("_Cull", 0f);
                neu.doubleSidedGI = true;
                if (neu.HasProperty("_Smoothness")) neu.SetFloat("_Smoothness", 0.15f);
                if (neu.HasProperty("_Metallic")) neu.SetFloat("_Metallic", 0f);
                AssetDatabase.CreateAsset(neu, Ordner + "/Metro_" + doppelt.Count + ".mat");
                return doppelt[m] = neu;
            }).ToArray();

        float absatz = MetroAbsatz - Tunnelboden;
        foreach (float ende in new[] { -1f, 1f })
        {
            var tuer = halter.localToWorldMatrix * Matrix4x4.TRS(new Vector3(0f, absatz + 1.65f, ende * MetroEnde), Quaternion.identity, new Vector3(Treppenbreite, 3.2f, 2.4f));
            foreach (var f in go.GetComponentsInChildren<MeshFilter>()) Ausschneiden(f, tuer);
        }
        Fest(go);
        foreach (float ende in new[] { -1f, 1f })
            Aufgang(halter, new Vector3(0f, absatz, ende * (MetroEnde + 0.2f)), ende > 0f ? 0f : 180f, 3.25f, beton, slum);

        var boden = new Netzbau();
        boden.Klotz(new Vector3(0f, -0.62f, 0f), new Vector3(21.6f * MetroMass, 0.4f, 27.6f * MetroMass), Quaternion.identity, 8);
        Bauteil(halter, "Unterboden", boden, beton, true);

        var huelle = new Netzbau();
        float decke = (2.84f - 0.41f) * MetroMass, halbX = 10.95f * MetroMass;
        var e = Ecken(new Vector3(0f, decke, 0f), halbX * 2f, MetroEnde * 2f, Quaternion.identity);
        huelle.Viereck(e[0], e[3], e[2], e[1], 8);
        foreach (float seite in new[] { -1f, 1f })
            huelle.Klotz(new Vector3(seite * (halbX + 0.2f), -0.4f, 0f), new Vector3(0.4f, decke + 0.4f, MetroEnde * 2f), Quaternion.identity, 8);
        Bauteil(halter, "Huelle", huelle, beton, true);

        float x = 9.3f * MetroMass, z = 10f * MetroMass;
        foreach (var p in new[] { new Vector2(-x, -z * 0.5f), new Vector2(-x, z * 0.5f), new Vector2(x, -z * 0.5f), new Vector2(x, z * 0.5f), new Vector2(0f, -z), new Vector2(0f, z), new Vector2(-x * 0.5f, z), new Vector2(x * 0.5f, -z), new Vector2(0f, -MetroEnde + 3f), new Vector2(0f, MetroEnde - 3f) })
            Lampe(halter, new Vector3(p.x, 4.6f, p.y), 17f, 8f, new Color(0.8f, 0.88f, 0.85f));
    }
}
#endif
