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
    static readonly List<(List<Vector2> punkte, float halb)> linien = new List<(List<Vector2>, float)>();
    static void Kacheln(Mesh netz)
    {
        var v = netz.vertices;
        var n = netz.normals;
        var uv = new Vector2[v.Length];
        for (int i = 0; i < v.Length; i++)
            uv[i] = (Mathf.Abs(n[i].y) > 0.6f ? new Vector2(v[i].x, v[i].z) : Mathf.Abs(n[i].x) > Mathf.Abs(n[i].z) ? new Vector2(v[i].z, v[i].y) : new Vector2(v[i].x, v[i].y)) / 4f;
        netz.uv = uv;
        netz.RecalculateTangents();
        EditorUtility.SetDirty(netz);
    }

    class Block
    {
        public GameObject vorlage;
        public float breite, tiefe, vor;
    }

    class Front
    {
        public string name;
        public Transform halter;
        public float breite, hoehe, tiefe;
    }

    static bool Rechteckfrei(Feld f, float randStrasse, float randFeld)
    {
        var ax = new Vector2(f.cos, -f.sin);
        var az = new Vector2(f.sin, f.cos);
        int nx = Mathf.Max(1, Mathf.CeilToInt(f.ex * 2f / 3f)), nz = Mathf.Max(1, Mathf.CeilToInt(f.ez * 2f / 3f));
        for (int i = 0; i <= nx; i++)
            for (int k = 0; k <= nz; k++)
            {
                var p = f.mitte + ax * (-f.ex + 2f * f.ex * i / nx) + az * (-f.ez + 2f * f.ez * k / nz);
                if ((p - new Vector2(Mitte.x, Mitte.z)).magnitude < Innen + 5f) return false;
                if (ImWerk(p, 5f)) return false;
                if (strassen.Irgendeins(p, 9f, s => s.Abstand(p) < randStrasse)) return false;
                if (felder.Irgendeins(p, 2f, o => o.Abstand(p) < randFeld)) return false;
            }
        return true;
    }

    static Front Fassade(string gebaeude)
    {
        var alles = (GameObject)PrefabUtility.InstantiatePrefab(Vorlage("fps_map_ghost_city.glb"));
        PrefabUtility.UnpackPrefabInstance(alles, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
        var teile = gebaeude.Split(',').Select(n => alles.GetComponentsInChildren<MeshRenderer>().First(r => r.name == "Object_" + n).transform).ToList();
        var halter = new GameObject("Front_" + gebaeude).transform;
        var dreher = new GameObject("Dreher").transform;
        foreach (var t in teile) t.SetParent(dreher, true);
        Object.DestroyImmediate(alles);

        Bounds Kasten()
        {
            var rs = dreher.GetComponentsInChildren<MeshRenderer>();
            var k = rs[0].bounds;
            foreach (var r in rs) k.Encapsulate(r.bounds);
            return k;
        }
        var b = Kasten();
        bool duennX = b.size.x < b.size.z;
        float seite = 0f;
        foreach (var f in dreher.GetComponentsInChildren<MeshFilter>())
        {
            var v = f.sharedMesh.vertices;
            var d = f.sharedMesh.triangles;
            for (int i = 0; i < d.Length; i += 3)
            {
                var a = f.transform.TransformPoint(v[d[i]]);
                var n = Vector3.Cross(f.transform.TransformPoint(v[d[i + 1]]) - a, f.transform.TransformPoint(v[d[i + 2]]) - a);
                float quer = duennX ? n.x : n.z;
                if (Mathf.Abs(quer) > 0.9f * n.magnitude) seite += quer;
            }
        }
        float grad = duennX ? (seite >= 0f ? -90f : 90f) : (seite >= 0f ? 0f : 180f);
        dreher.rotation = Quaternion.Euler(0f, grad, 0f);
        b = Kasten();
        dreher.position += new Vector3(-b.center.x, -b.min.y, -b.max.z);
        dreher.SetParent(halter, true);
        return new Front { name = gebaeude, halter = halter, breite = b.size.x, hoehe = b.size.y, tiefe = b.size.z };
    }

    static void Anbringen(Front f, Transform eltern, Vector3 ort, float grad, float breite, float hoehe, float dick = 3f)
    {
        var kopie = Object.Instantiate(f.halter.gameObject, eltern).transform;
        kopie.localPosition = ort;
        kopie.localRotation = Quaternion.Euler(0f, grad, 0f);
        kopie.localScale = new Vector3(breite / f.breite, hoehe / f.hoehe, Mathf.Min(1f, dick / f.tiefe));
    }

    static void Zusammenfassen(GameObject wurzel, string datei)
    {
        var gruppen = new Dictionary<Material, List<CombineInstance>>();
        var alt = wurzel.GetComponentsInChildren<MeshRenderer>();
        foreach (var r in alt)
        {
            var netz = r.GetComponent<MeshFilter>().sharedMesh;
            for (int s = 0; s < netz.subMeshCount; s++)
            {
                var m = r.sharedMaterials[Mathf.Min(s, r.sharedMaterials.Length - 1)];
                if (!gruppen.TryGetValue(m, out var liste)) gruppen[m] = liste = new List<CombineInstance>();
                liste.Add(new CombineInstance { mesh = netz, subMeshIndex = s, transform = wurzel.transform.worldToLocalMatrix * r.transform.localToWorldMatrix });
            }
        }
        var teile = new List<CombineInstance>();
        var stoffListe = new List<Material>();
        foreach (var g in gruppen)
        {
            var teil = new Mesh { indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            teil.CombineMeshes(g.Value.ToArray(), true, true);
            teile.Add(new CombineInstance { mesh = teil, transform = Matrix4x4.identity });
            stoffListe.Add(g.Key);
        }
        var alles = new Mesh { name = datei, indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
        alles.CombineMeshes(teile.ToArray(), false, false);
        alles.RecalculateBounds();
        string pfad = Ordner + "/" + datei + ".asset";
        AssetDatabase.DeleteAsset(pfad);
        AssetDatabase.CreateAsset(alles, pfad);
        foreach (var t in teile) Object.DestroyImmediate(t.mesh);
        foreach (var k in wurzel.transform.Cast<Transform>().ToList()) Object.DestroyImmediate(k.gameObject);
        wurzel.AddComponent<MeshFilter>().sharedMesh = alles;
        wurzel.AddComponent<MeshRenderer>().sharedMaterials = stoffListe.ToArray();
    }

    static List<Block> Bloecke()
    {
        var namen = new[] { "4,6,8", "10,12,14", "16", "18", "24", "34", "36", "38", "40", "54", "56" };
        var front = namen.ToDictionary(n => n, Fassade);

        var mauern = new[]
        {
            Stoff("Mauer_Grau", 512, (u, v) => Putz(u, v, new Color(0.46f, 0.45f, 0.43f), 211)),
            Stoff("Mauer_Sand", 512, (u, v) => Putz(u, v, new Color(0.5f, 0.44f, 0.34f), 223)),
            Stoff("Mauer_Ziegel", 512, (u, v) => Ziegel(u, v, 231) * (0.7f + 0.5f * Rauschen(u * 6f, v * 6f, 6, 233)))
        };
        var plan = new (string vorn, string hinten, string links, string rechts)[]
        {
            ("4,6,8", "16", null, "24"), ("10,12,14", "18", "16", null), ("16", "24", null, null), ("18", "16", "24", "24"),
            ("24", null, "16", null), ("34", "24", null, "16"), ("36", "10,12,14", null, "16"), ("38", "36", "16", "24"),
            ("40", "38", "18", "16"), ("54", "36", null, null), ("56", null, null, null), ("18", "4,6,8", null, "16"),
            ("16", "18", "24", null), ("24", "36", null, "16"), ("10,12,14", "36", null, "24"), ("38", "18", "16", null)
        };
        var liste = new List<Block>();
        for (int i = 0; i < plan.Length; i++)
        {
            var p = plan[i];
            var vorn = front[p.vorn];
            float breit = Mathf.Min(vorn.breite, 30f) * Zahl(0.9f, 1.05f);
            float hoch = Mathf.Min(vorn.hoehe, 26f) * Zahl(0.85f, 1.1f);
            float tief = Zahl(9f, 14f);
            float vor = Mathf.Clamp(vorn.tiefe * 0.5f, 0.25f, 1.8f);
            var wurzel = new GameObject("Block_" + i);

            var schmal = new[] { "16", "24", "18" };
            var rueck = front[p.hinten ?? namen[zufall.Next(namen.Length)]];
            var links = front[p.links ?? schmal[zufall.Next(schmal.Length)]];
            var rechts = front[p.rechts ?? schmal[zufall.Next(schmal.Length)]];
            Anbringen(vorn, wurzel.transform, new Vector3(0f, 0f, vor), 0f, breit, hoch);
            Anbringen(rueck, wurzel.transform, new Vector3(0f, 0f, -tief - 0.3f), 180f, breit, hoch * Zahl(0.85f, 1f), 0.8f);
            Anbringen(links, wurzel.transform, new Vector3(-breit / 2f - 0.15f, 0f, -tief / 2f), -90f, tief, hoch * Zahl(0.8f, 1f), 0.8f);
            Anbringen(rechts, wurzel.transform, new Vector3(breit / 2f + 0.15f, 0f, -tief / 2f), 90f, tief, hoch * Zahl(0.8f, 1f), 0.8f);

            var bau = new Netzbau();
            float kern = hoch * (i % 4 == 1 ? Zahl(0.55f, 0.7f) : Zahl(0.9f, 0.96f));
            var mauer = mauern[i % mauern.Length];
            const int wand = 8;
            bau.Klotz(new Vector3(0f, -0.4f, -tief / 2f - 0.05f), new Vector3(breit - 0.25f, kern + 0.4f, tief - 0.1f), Quaternion.identity, wand);
            foreach (var (von, nach) in new[]
            {
                (new Vector2(-breit / 2f, -0.3f), new Vector2(breit / 2f, -0.3f)), (new Vector2(-breit / 2f, -tief), new Vector2(breit / 2f, -tief)),
                (new Vector2(-breit / 2f, -tief), new Vector2(-breit / 2f, 0f)), (new Vector2(breit / 2f, -tief), new Vector2(breit / 2f, 0f))
            })
            {
                float lang = Vector2.Distance(von, nach);
                var richtung = (nach - von) / lang;
                float s = 0f;
                while (s < lang)
                {
                    float w = Mathf.Min(Zahl(0.9f, 2.8f), lang - s);
                    if (Chance(0.6f))
                    {
                        var m = von + richtung * (s + w / 2f);
                        bau.Klotz(new Vector3(m.x, kern, m.y), new Vector3(Mathf.Abs(richtung.x) * w + 0.35f, Zahl(0.3f, Chance(0.15f) ? 4f : 1.8f), Mathf.Abs(richtung.y) * w + 0.35f), Quaternion.identity, wand);
                    }
                    s += w;
                }
            }
            for (int k = 0; k < 14; k++)
                bau.Klotz(new Vector3(Zahl(-0.42f, 0.42f) * breit, kern, Zahl(-0.9f, -0.1f) * tief), new Vector3(Zahl(0.3f, 2.2f), Zahl(0.1f, 0.8f), Zahl(0.2f, 1.6f)), Quaternion.Euler(Zahl(-15f, 15f), Zahl(0f, 360f), Zahl(-15f, 15f)), wand);
            for (int k = 0; k < 16; k++)
            {
                float x = Zahl(-0.5f, 0.5f) * breit;
                bau.Klotz(new Vector3(x, -0.1f, vor + Zahl(-0.2f, 0.7f)), new Vector3(Zahl(0.2f, 1.1f), Zahl(0.1f, 0.55f), Zahl(0.2f, 0.9f)), Quaternion.Euler(Zahl(-20f, 20f), Zahl(0f, 360f), Zahl(-20f, 20f)), wand);
            }
            var innen = new GameObject("Kern");
            innen.transform.SetParent(wurzel.transform, false);
            var netz = bau.Fertig("Kern_" + i);
            Kacheln(netz);
            innen.AddComponent<MeshFilter>().sharedMesh = netz;
            innen.AddComponent<MeshRenderer>().sharedMaterial = mauer;

            Zusammenfassen(wurzel, "Block_" + i);
            AssetDatabase.DeleteAsset(Ordner + "/Kern_" + i + ".asset");
            var ferne = new Netzbau();
            ferne.Klotz(new Vector3(0f, -0.4f, -tief / 2f), new Vector3(breit, hoch * 0.9f + 0.4f, tief), Quaternion.identity, wand);
            var fern = new GameObject("Fern");
            fern.transform.SetParent(wurzel.transform, false);
            var fernNetz = ferne.Fertig("Fern_" + i);
            Kacheln(fernNetz);
            fern.AddComponent<MeshFilter>().sharedMesh = fernNetz;
            fern.AddComponent<MeshRenderer>().sharedMaterial = mauer;
            float ganz = tief + vor + 0.6f;
            var kasten = wurzel.AddComponent<BoxCollider>();
            kasten.center = new Vector3(0f, hoch / 2f, (vor + 0.15f - tief - 0.45f) / 2f);
            kasten.size = new Vector3(breit + 0.5f, hoch, ganz);
            var gruppe = wurzel.AddComponent<LODGroup>();
            gruppe.SetLODs(new[] { new LOD(0.07f, new Renderer[] { wurzel.GetComponent<MeshRenderer>() }), new LOD(0.012f, new Renderer[] { fern.GetComponent<MeshRenderer>() }) });
            gruppe.RecalculateBounds();
            var vorlage = PrefabUtility.SaveAsPrefabAsset(wurzel, Ordner + "/Block_" + i + ".prefab");
            Object.DestroyImmediate(wurzel);
            liste.Add(new Block { vorlage = vorlage, breite = breit + 0.5f, tiefe = ganz, vor = vor + 0.15f });
        }
        foreach (var f in front.Values) Object.DestroyImmediate(f.halter.gameObject);
        return liste;
    }

    static void Haeuserzeilen(Transform wurzel, List<Block> bloecke, bool hauptstrassen, int menge)
    {
        var halter = new GameObject(hauptstrassen ? "Haeuserzeilen" : "Gassenhaeuser").transform;
        halter.SetParent(wurzel, false);
        var mitte = new Vector2(Mitte.x, Mitte.z);
        int gesetzt = 0;
        foreach (var (punkte, halb) in linien.Where(l => l.halb >= 2.9f == hauptstrassen).OrderByDescending(l => l.halb).ThenBy(l => Vector2.Distance(l.punkte[0], mitte)).ToList())
        {
            var weg = new List<float> { 0f };
            for (int i = 1; i < punkte.Count; i++) weg.Add(weg[i - 1] + Vector2.Distance(punkte[i - 1], punkte[i]));
            float gesamt = weg[weg.Count - 1];
            foreach (float seite in new[] { -1f, 1f })
            {
                float s = Zahl(0f, 7f);
                while (s < gesamt && gesetzt < menge)
                {
                    var block = bloecke[zufall.Next(bloecke.Count)];
                    float t = s + block.breite / 2f;
                    if (t > gesamt) break;
                    int i = 1;
                    while (i < weg.Count - 1 && weg[i] < t) i++;
                    var richtung = (punkte[i] - punkte[i - 1]).normalized;
                    var p = Vector2.Lerp(punkte[i - 1], punkte[i], Mathf.InverseLerp(weg[i - 1], weg[i], t));
                    var quer = new Vector2(-richtung.y, richtung.x) * seite;
                    var vorn = p + quer * (halb * 1.2f + 1.4f);
                    var zurStrasse = -quer;
                    float grad = Mathf.Atan2(zurStrasse.x, zurStrasse.y) * Mathf.Rad2Deg;
                    var feld = new Feld(vorn + quer * (block.tiefe / 2f), block.breite / 2f, block.tiefe / 2f, grad);
                    float abstand = (vorn - mitte).magnitude;
                    float ende = 1450f + 160f * (Rauschen(Mathf.Atan2(vorn.x - mitte.x, vorn.y - mitte.y) * 4f + 40f, 0.5f, 4096, 17) - 0.5f);
                    bool luecke = Chance(abstand < 1300f ? 0.05f : 0.4f);
                    if (luecke || abstand > ende || !Rechteckfrei(feld, 0.5f, 0.7f))
                    {
                        s += 4f;
                        continue;
                    }
                    FeldRein(feld);
                    var go = (GameObject)PrefabUtility.InstantiatePrefab(block.vorlage, halter);
                    var ort = vorn + quer * block.vor;
                    go.transform.SetPositionAndRotation(new Vector3(ort.x, BodenHoehe - 0.05f, ort.y), Quaternion.Euler(0f, grad, 0f));
                    gesetzt++;
                    s += block.breite + Zahl(0.3f, Chance(0.2f) ? 9f : 2.5f);
                }
            }
        }
        Debug.Log("Spiel: Haeuserzeilen " + gesetzt);
    }

    static void Wahrzeichen(Transform wurzel)
    {
        var halter = new GameObject("Wahrzeichen").transform;
        halter.SetParent(wurzel, false);

        void Bau(string datei, float mass, float max, float winkel, float radius, float ausblenden = 0.01f, bool werk = false, bool scan = false)
        {
            var (platz, halb) = Vorbereitet(datei, mass, max, true, scan, 1f);
            for (int versuch = 0; versuch < 400; versuch++)
            {
                float w = (winkel + Zahl(-1f, 1f) * versuch * 0.06f) * Mathf.Deg2Rad;
                var p = Polar(w, radius + Zahl(-1f, 1f) * versuch * 0.5f);
                float grad = w * Mathf.Rad2Deg + 180f;
                var feld = new Feld(p, halb.x, halb.y, grad);
                bool ok = werk ? ImWerk(p, -6f) && !strassen.Irgendeins(p, halb.x, s => s.Abstand(p) < Mathf.Max(halb.x, halb.y)) && !felder.Irgendeins(p, halb.x, o => o.Abstand(p) < Mathf.Max(halb.x, halb.y) * 0.7f)
                    : Rechteckfrei(feld, 1f, 1f);
                if (!ok) continue;
                FeldRein(feld);
                Setzen(platz, halter, p, grad, ausblenden);
                return;
            }
            Object.DestroyImmediate(platz.gameObject);
            Debug.Log("Spiel: kein Platz fuer " + datei);
        }

        Bau("fab_genbaku_dome.glb", 1f, 60f, 20f, 1100f);
        Bau("fab_genbaku_dome.glb", 0.8f, 60f, 245f, 1180f);
        Bau("glb/GLB/Steampunk Clock Tower Building.glb", 1000f, 19f, 3f, 1040f);
        Bau("glb/GLB/Steampunk Clock Tower Building.glb", 1000f, 16f, 185f, 1090f);
        Bau("glb/GLB/Stylized Police Station Building.glb", 1000f, 17f, 352f, 1010f);
        Bau("glb/GLB/Stylized Police Station Building.glb", 1000f, 17f, 272f, 1050f);
        foreach (var (w, r) in new[] { (40f, 1180f), (95f, 1120f), (170f, 1200f), (215f, 1050f), (300f, 1160f), (335f, 1230f) })
            Bau("Assets/Leicht/kitbash_haus.gltf", 0.85f, 40f, w, r);
        foreach (var (w, r) in new[] { (65f, 1010f), (145f, 1010f), (230f, 1280f), (315f, 1010f) })
            Bau("glb/GLB/Post-Apocalyptic Vault Shelter Entrance.glb", 1000f, 13f, w, r);
        foreach (var (w, r) in new[] { (112f, 1420f), (141f, 1470f), (157f, 1400f) })
            Bau("glb/GLB/Industrial Refinery Processing Plant Complex.glb", 1000f, 42f, w, r, 0.01f, true);
        foreach (var (w, r) in new[] { (118f, 1560f), (149f, 1580f) })
            Bau("glb/GLB/Industrial Nuclear Cooling Tower.glb", 1000f, 48f, w, r, 0.01f, true);
    }

    static void Tankstellen(Transform wurzel)
    {
        const string pfad = "Assets/RetroStyleGames/GasStation/Scenes/FreeStore/GasStation_FreeStore_Demo_URP.unity";
        var ziel = wurzel.gameObject.scene;
        var halter = new GameObject("Tankstellen").transform;
        halter.SetParent(wurzel, false);
        var quelle = EditorSceneManager.OpenScene(pfad, OpenSceneMode.Additive);
        SceneManager.SetActiveScene(ziel);
        var muster = new GameObject("Tankstelle");
        foreach (var go in quelle.GetRootGameObjects())
        {
            if (go.GetComponentsInChildren<MeshRenderer>().Length == 0 || go.GetComponentInChildren<Camera>() != null) continue;
            var kopie = Object.Instantiate(go);
            SceneManager.MoveGameObjectToScene(kopie, ziel);
            kopie.name = go.name;
            kopie.transform.SetParent(muster.transform, true);
        }
        EditorSceneManager.CloseScene(quelle, true);
        foreach (var c in muster.GetComponentsInChildren<Component>(true).Where(c => c is MonoBehaviour || c is Light || c is AudioSource || c is ReflectionProbe).OrderBy(c => c is MonoBehaviour ? 0 : 1).ToList())
            if (c != null) Object.DestroyImmediate(c);
        foreach (var k in muster.GetComponentsInChildren<Rigidbody>(true).ToList()) Object.DestroyImmediate(k);
        foreach (var f in muster.GetComponentsInChildren<MeshFilter>(true))
            if (f.sharedMesh != null && f.GetComponent<Collider>() == null) f.gameObject.AddComponent<BoxCollider>();

        var b = Grenzen(muster);
        muster.transform.position += new Vector3(-b.center.x, -b.min.y, -b.center.z);
        var halb = new Vector2(b.extents.x, b.extents.z);
        int gesetzt = 0;
        foreach (var (winkel, radius) in new[] { (8f, 1180f), (100f, 1220f), (190f, 1150f), (282f, 1210f) })
        {
            for (int versuch = 0; versuch < 500; versuch++)
            {
                float w = (winkel + Zahl(-1f, 1f) * versuch * 0.05f) * Mathf.Deg2Rad;
                var p = Polar(w, radius + Zahl(-1f, 1f) * versuch * 0.4f);
                float grad = w * Mathf.Rad2Deg + 90f * zufall.Next(4);
                var feld = new Feld(p, Mathf.Min(halb.x, 24f), Mathf.Min(halb.y, 24f), grad);
                if (!Rechteckfrei(feld, -1.5f, 1f)) continue;
                FeldRein(feld);
                var kopie = Object.Instantiate(muster, halter);
                kopie.name = "Tankstelle";
                kopie.transform.SetPositionAndRotation(new Vector3(p.x, BodenHoehe, p.y), Quaternion.Euler(0f, grad, 0f));
                gesetzt++;
                break;
            }
        }
        Object.DestroyImmediate(muster);
        Debug.Log("Spiel: Tankstellen " + gesetzt + ", Groesse " + (halb * 2f));
    }

    static Material Megascan(string fbx)
    {
        string ordner = Path.GetDirectoryName(fbx).Replace('\\', '/');
        string name = Path.GetFileNameWithoutExtension(fbx);
        string pfad = Ordner + "/Fund_" + name + ".mat";
        var mat = new Material(Shader.Find("Universal Render Pipeline/Lit")) { enableInstancing = true };
        Texture2D Bild(params string[] enden) => enden.Select(e => AssetDatabase.LoadAssetAtPath<Texture2D>(ordner + "/" + name + "_1K_" + e + ".jpg")).FirstOrDefault(t => t != null);
        mat.SetTexture("_BaseMap", Bild("BaseColor", "Albedo"));
        var normal = Bild("Normal");
        if (normal != null)
        {
            var importer = (TextureImporter)AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(normal));
            if (importer.textureType != TextureImporterType.NormalMap)
            {
                importer.textureType = TextureImporterType.NormalMap;
                importer.SaveAndReimport();
                normal = Bild("Normal");
            }
            mat.SetTexture("_BumpMap", normal);
            mat.EnableKeyword("_NORMALMAP");
        }
        mat.SetFloat("_Smoothness", 0.12f);
        AssetDatabase.DeleteAsset(pfad);
        AssetDatabase.CreateAsset(mat, pfad);
        return mat;
    }

    static void Schutt(Transform wurzel)
    {
        var halter = new GameObject("Schutt").transform;
        halter.SetParent(wurzel, false);

        var sorten = new (string[] teile, int menge, float groesse, float streu)[]
        {
            (new[] { "unfinished_building_low:0,2,3", "unfinished_building_low:4,5,8,11" }, 14, 2.2f, 2.2f),
            (new[] { "unfinished_building_low:14,15", "unfinished_building_low:20,24,27", "unfinished_building_low:36,37" }, 9, 3f, 2f),
            (new[] { "unfinished_building_low:38,39,40,41", "unfinished_building_low:45,46,47" }, 8, 0.95f, 1.6f),
            (new[] { "unfinished_building_low:30,32,48,49", "unfinished_building_low:33,34,35", "unfinished_building_low:57,59" }, 10, 1.6f, 2.4f),
            (new[] { "junkyard_low:0,3,9", "junkyard_low:12,17,19", "junkyard_low:21,24" }, 12, 1.1f, 2f),
            (new[] { "junkyard_low:27,30,36", "junkyard_low:39,44", "unfinished_building_low:1,6" }, 11, 1.3f, 2.2f)
        };
        var dateien = new Dictionary<string, string[]>();
        foreach (var o in new[] { "unfinished_building_low", "junkyard_low" })
            dateien[o] = Directory.GetFiles(Modelle + o, "*.fbx", SearchOption.AllDirectories).Select(f => f.Replace('\\', '/')).OrderBy(f => f, System.StringComparer.Ordinal).ToArray();
        var stoffJe = new Dictionary<string, Material>();

        var muster = new List<GameObject>();
        for (int v = 0; v < 12; v++)
        {
            var sorte = sorten[v % sorten.Length];
            var auswahl = sorte.teile.Select(t =>
            {
                var teile = t.Split(':');
                var nummern = teile[1].Split(',');
                var liste = dateien[teile[0]];
                return liste[Mathf.Min(liste.Length - 1, int.Parse(nummern[zufall.Next(nummern.Length)]))];
            }).ToList();
            var go = new GameObject("Schutt_" + v);
            for (int i = 0; i < sorte.menge; i++)
            {
                string fbx = auswahl[i % auswahl.Count];
                if (!stoffJe.TryGetValue(fbx, out var mat)) stoffJe[fbx] = mat = Megascan(fbx);
                var teil = (GameObject)PrefabUtility.InstantiatePrefab(Vorlage(fbx));
                PrefabUtility.UnpackPrefabInstance(teil, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
                foreach (var r in teil.GetComponentsInChildren<MeshRenderer>()) r.sharedMaterials = Enumerable.Repeat(mat, r.sharedMaterials.Length).ToArray();
                var b = Grenzen(teil);
                teil.transform.localScale *= sorte.groesse * Zahl(0.6f, 1.2f) / Mathf.Max(0.001f, Mathf.Max(b.size.x, b.size.y, b.size.z));
                teil.transform.rotation = Quaternion.Euler(Zahl(-9f, 9f), Zahl(0f, 360f), Zahl(-9f, 9f)) * teil.transform.rotation;
                b = Grenzen(teil);
                float a = Zahl(0f, Mathf.PI * 2f), d = Mathf.Sqrt(Zahl(0f, 1f)) * sorte.streu;
                teil.transform.position += new Vector3(Mathf.Cos(a) * d - b.center.x, -b.min.y - 0.03f, Mathf.Sin(a) * d - b.center.z);
                teil.transform.SetParent(go.transform, true);
            }
            Zusammenfassen(go, "Schutt_" + v);
            var kasten = go.AddComponent<BoxCollider>();
            var g = go.GetComponent<MeshFilter>().sharedMesh.bounds;
            kasten.center = g.center;
            kasten.size = new Vector3(g.size.x * 0.6f, Mathf.Min(g.size.y, 1.2f), g.size.z * 0.6f);
            kasten.center = new Vector3(g.center.x, kasten.size.y / 2f, g.center.z);
            var gruppe = go.AddComponent<LODGroup>();
            gruppe.SetLODs(new[] { new LOD(0.025f, new Renderer[] { go.GetComponent<MeshRenderer>() }) });
            gruppe.RecalculateBounds();
            muster.Add(PrefabUtility.SaveAsPrefabAsset(go, Ordner + "/Schutt_" + v + ".prefab"));
            Object.DestroyImmediate(go);
        }

        int gesetzt = 0;
        for (int versuch = 0; versuch < 6000 && gesetzt < 650; versuch++)
        {
            var rand = raender[zufall.Next(raender.Count)];
            var seite = new Vector2(-rand.richtung.y, rand.richtung.x) * (Chance(0.5f) ? 1f : -1f);
            var p = rand.p + seite * (rand.halb + Zahl(0.6f, 2.4f));
            float d = (p - new Vector2(Mitte.x, Mitte.z)).magnitude;
            if (d < Innen + 10f || d > Aussen || ImWerk(p, 7f)) continue;
            if (strassen.Irgendeins(p, 9f, s => s.Abstand(p) < 0.5f) || felder.Irgendeins(p, 2f, f => f.Abstand(p) < 0.6f)) continue;
            var go = (GameObject)PrefabUtility.InstantiatePrefab(muster[zufall.Next(muster.Count)], halter);
            go.transform.SetPositionAndRotation(new Vector3(p.x, BodenHoehe, p.y), Quaternion.Euler(0f, Zahl(0f, 360f), 0f));
            gesetzt++;
        }
        Debug.Log("Spiel: Schutthaufen " + gesetzt);
    }

}
#endif
