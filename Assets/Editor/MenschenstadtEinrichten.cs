#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

public static class MenschenstadtEinrichten
{
    const string Ziel = "Assets/Scenes/StadtTest.unity";
    const string Ordner = "Assets/Spiel/Menschenstadt";
    const string Teile = Ordner + "/Bausteine";
    const string Stoffe = Ordner + "/Stoffe";
    const string DatenPfad = Ordner + "/Resources/Menschenstadt.asset";
    const string Flut = "Assets/Flooded_Grounds";
    const string Rpg = "Assets/RPG_FPS_game_assets_industrial";
    const string Paket = "Assets/default_city_pack_1_industrial/assets/textures/city";

    static readonly string[] AusFlut =
    {
        "LightHouse_A", "BLD_Bridge_A", "BLD_Bridge_B", "GuardHouse_A",
        "Struct_BillBoard_A", "Struct_Billboard_B", "Struct_Billboard_C", "Struct_Kiosk_A", "Struct_Pavilion_A", "Struct_Pavilion_B",
        "Struct_RadioTower_A", "Struct_Roundabout_A", "Struct_Fence1_Mid_A", "Struct_Fence2_Mid_A", "Struct_FlowerBox_A", "Struct_FlowerBox_B",
        "Struct_Pole_A", "Struct_Pole_B", "BGR_Factory_A", "BGR_Factory_B", "BGR_LargePipe_A", "BGR_Pipe_A", "BGR_Pipe_B",
        "Prop_Car_A", "Prop_Car1_DM", "Prop_ParkBench_A", "Prop_Lamp_A", "Prop_Lamp_B", "Prop_Lamp_C", "Prop_Lamp_D", "Prop_Lamp_E",
        "Prop_Boat_A", "Prop_Ship_A", "Prop_SmallTable_A", "Prop_SmallTable_B", "Prop_LargeTable_A", "Prop_Chair_A", "Prop_Chair_B",
        "Prop_ChurchBench_A", "Prop_Gravestone_A", "Prop_Gravestone_B", "Prop_Gravestone_C", "Prop_Gravestone_D", "Prop_Gravestone_E",
        "Prop_Clock_A", "Prop_Vase_A", "Prop_Vase_B", "Prop_Rug_A", "Prop_Rug_B", "Prop_Rug_C", "Prop_Rug_D",
        "Prop_Painting_A", "Prop_Painting_B", "Prop_Painting_C", "Prop_Painting_D", "Prop_FlyingSaucer",
        "Prop_Sofa_A", "Prop_Cabinet_A", "Prop_Cabinet_B", "Prop_Bed_A", "Prop_Bed_B", "Prop_Pulpit_A",
        "Rock_A", "Rock_B", "CobbleRock_A", "CobbleRock_B", "CobbleRock_C", "CobbleRock_D", "CobbleRock_E", "CobbleRock_F",
        "DecoBush_A", "DecoBush_B", "DecoBush_C", "DecoBush_D",
        "Grass_Med_A", "Grass_Med_B", "Grass_Med_C", "Grass_Small_A", "Grass_Small_B", "Grass_Tall_A", "Grass_Tall_B",
        "TreeCreator_Crinkly_A", "TreeCreator_Crinkly_B", "TreeCreator_Small_A", "TreeCreator_Small_B",
        "TreeCreator_Tall_A", "TreeCreator_Tall_B", "TreeCreator_Tall_C", "TreeCreator_Tall_C_Dead"
    };

    static readonly string[] AusRpg =
    {
        "Hangar_v1_full", "Hangar_v2_basic", "Hangar_v3", "Hangar_v4", "Cargo_container_v1_LD2close", "Cargo_container_v1_LD2open",
        "Dumpsters_v1_garbadge", "Dumpsters_v1_empty", "Barrel_v2_quadro", "Barrel_v3_single", "Wooden_box_v1_LD1", "Wooden_box_v1_LD2",
        "Wooden_box_v1_LD2square", "Oil_tank_v1", "Oil_tank_v2", "Concrete_fence_v2_S", "Concrete_fence_v1_L1", "UNIConcrete_wall_v1_S_single",
        "Road_block_v1", "Industrial_pipe_v1", "Pipes_set_v1_U_set_v1", "Pipes_set_v1_H_set_v1", "Generator_v1", "Conditioner_v1",
        "Electric_box_v1", "Palet_v1_set", "Bags_on_pallet_v1_1", "Bags_on_pallet_v1_2"
    };

    static readonly string[] Begehbar =
    {
        "Werk", "BrickHouse", "IndBuilding", "Turm_", "Barn", "Cabin", "Church", "Villa", "GreenHouse", "LightHouse",
        "Hangar", "Cargo_container", "GuardHouse", "BLD_Bridge", "Struct_Pavilion"
    };

    static readonly (string anfang, float faktor)[] Groessen =
    {
        ("TreeCreator_Crinkly_A", 0.5f), ("TreeCreator_Crinkly_B", 0.3f), ("TreeCreator_Small_A", 0.7f), ("TreeCreator_Small_B", 0.5f),
        ("TreeCreator_Tall_A", 0.3f), ("TreeCreator_Tall_B", 0.3f), ("TreeCreator_Tall_C_Dead", 0.33f), ("TreeCreator_Tall_C", 0.36f),
        ("DecoBush", 0.33f), ("Grass_", 0.6f), ("Rock_A", 0.35f), ("Rock_B", 0.25f), ("CobbleRock", 0.6f),
        ("Prop_FlyingSaucer", 0.15f), ("Struct_Pavilion_A", 0.7f), ("Struct_Pavilion_B", 0.6f), ("Struct_BillBoard", 0.7f), ("Struct_Billboard", 0.7f),
        ("Struct_FlowerBox", 0.5f), ("Struct_Pole_B", 0.36f), ("Struct_Pole_A", 0.75f), ("Prop_Car", 0.8f), ("Prop_Boat", 0.6f),
        ("Prop_Clock", 0.6f), ("Prop_Chair", 0.75f), ("Prop_Cabinet", 0.65f), ("Prop_Bed", 0.65f), ("Prop_Sofa", 0.8f),
        ("Prop_LargeTable", 0.6f), ("Prop_Gravestone", 0.7f)
    };

    static readonly List<StadtDaten.Baustein> bausteine = new List<StadtDaten.Baustein>();
    static Scene szene;

    [MenuItem("Spiel/25 Menschenstadt bauen")]
    public static void Einrichten()
    {
        var backen = Lightmapping.bakeOnSceneLoad;
        Lightmapping.bakeOnSceneLoad = Lightmapping.BakeOnSceneLoadMode.Never;
        try { Bauen(); }
        finally { Lightmapping.bakeOnSceneLoad = backen; }
    }

    [MenuItem("Spiel/26 Menschenstadt im Editor ansehen")]
    public static void Ansehen()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        var test = EditorSceneManager.OpenScene(Ziel);
        var slum = EditorSceneManager.OpenScene("Assets/Scenes/Slum.unity", OpenSceneMode.Additive);
        EditorSceneManager.OpenScene("Assets/Scenes/Labyrinth.unity", OpenSceneMode.Additive);
        SceneManager.SetActiveScene(test);
        var stadt = Menschenstadt.Bauen();
        if (stadt == null) return;
        foreach (var t in stadt.GetComponentsInChildren<Transform>(true)) t.gameObject.hideFlags = HideFlags.DontSave;
        SceneVisibilityManager.instance.Hide(stadt.Ersetzte(slum, true).ToArray(), true);
        EditorApplication.playModeStateChanged += Wegraeumen;
    }

    static void Wegraeumen(PlayModeStateChange lage)
    {
        if (lage != PlayModeStateChange.ExitingEditMode) return;
        EditorApplication.playModeStateChanged -= Wegraeumen;
        if (Menschenstadt.Aktiv != null) Object.DestroyImmediate(Menschenstadt.Aktiv.gameObject);
    }

    static void Bauen()
    {
        UrpStoffe.Umwandeln(Flut);
        UrpStoffe.Umwandeln(Rpg);
        FrauEinrichten.Verkleinern(Flut);
        FrauEinrichten.Verkleinern(Rpg);
        if (AssetDatabase.IsValidFolder("Assets/Spiel/Teststadt")) AssetDatabase.DeleteAsset("Assets/Spiel/Teststadt");
        Directory.CreateDirectory(Teile);
        Directory.CreateDirectory(Stoffe);
        Directory.CreateDirectory(Ordner + "/Resources");
        AssetDatabase.Refresh();
        bausteine.Clear();

        szene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        Licht();
        var stoffe = Materialien();
        Backen();
        var kreise = new List<Vector3>();
        var kaesten = new List<Vector4>();
        Freihalten(kreise, kaesten);

        var daten = AssetDatabase.LoadAssetAtPath<StadtDaten>(DatenPfad);
        if (daten == null)
        {
            daten = ScriptableObject.CreateInstance<StadtDaten>();
            AssetDatabase.CreateAsset(daten, DatenPfad);
        }
        daten.bausteine = bausteine.ToArray();
        daten.stoffe = stoffe;
        daten.freiKreise = kreise.ToArray();
        daten.freiKaesten = kaesten.ToArray();
        daten.klaenge = new[] { "3D_DeepRattle", "3D_LeafRustle", "3D_Taps", "3D_WindHowl" }.Select(n => Vorlage(Flut, n)).Where(g => g != null).ToArray();
        EditorUtility.SetDirty(daten);

        Auge();
        EditorSceneManager.SaveScene(szene, Ziel);
        AssetDatabase.SaveAssets();

        var plan = new StadtPlan(daten);
        Debug.Log("Spiel: Menschenstadt Bausteine " + bausteine.Count + " Haeuser " + plan.haeuser.Count + " Stuecke " + plan.stuecke.Count + " Knoten " + plan.punkte.Count + " Kreise " + kreise.Count + " Kaesten " + kaesten.Count);
        foreach (var g in plan.stuecke.GroupBy(s => s.name).OrderBy(g => g.Key)) Debug.Log("Spiel: Stueck " + g.Key + " x" + g.Count() + " " + bausteine.First(b => b.name == g.Key).mass);
        foreach (var n in bausteine.Select(b => b.name).Except(plan.stuecke.Select(s => s.name))) Debug.Log("Spiel: Ungenutzt " + n);
    }

    static void Licht()
    {
        var sonne = new GameObject("Sonne").AddComponent<Light>();
        sonne.type = LightType.Directional;
        sonne.color = new Color(1f, 0.93f, 0.83f);
        sonne.intensity = 1.25f;
        sonne.shadows = LightShadows.Hard;
        sonne.transform.rotation = Quaternion.Euler(42f, 140f, 0f);
        RenderSettings.sun = sonne;
        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = new Color(0.62f, 0.68f, 0.78f);
        RenderSettings.ambientEquatorColor = new Color(0.46f, 0.45f, 0.45f);
        RenderSettings.ambientGroundColor = new Color(0.22f, 0.2f, 0.18f);
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.Linear;
        RenderSettings.fogStartDistance = 350f;
        RenderSettings.fogEndDistance = 2600f;
        RenderSettings.fogColor = new Color(0.55f, 0.62f, 0.72f);
    }

    static Texture2D Bild(string pfad, bool durchsichtig)
    {
        var einfuhr = AssetImporter.GetAtPath(pfad) as TextureImporter;
        if (einfuhr == null)
        {
            Debug.LogWarning("Spiel: Bild fehlt " + pfad);
            return null;
        }
        if (!pfad.StartsWith("Assets/Stadt/") && (einfuhr.maxTextureSize != 1024 || einfuhr.alphaIsTransparency != durchsichtig || einfuhr.anisoLevel != 4))
        {
            einfuhr.maxTextureSize = 1024;
            einfuhr.alphaIsTransparency = durchsichtig;
            einfuhr.anisoLevel = 4;
            einfuhr.mipmapEnabled = true;
            einfuhr.wrapMode = durchsichtig ? TextureWrapMode.Clamp : TextureWrapMode.Repeat;
            einfuhr.textureCompression = TextureImporterCompression.Compressed;
            einfuhr.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Texture2D>(pfad);
    }

    static Material Stoff(string name, Texture bild, Color farbe, float glanz = 0f)
    {
        var pfad = Stoffe + "/" + name + ".mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(pfad);
        if (m == null)
        {
            m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            AssetDatabase.CreateAsset(m, pfad);
        }
        m.SetTexture("_BaseMap", bild);
        m.SetColor("_BaseColor", farbe);
        m.SetFloat("_Smoothness", glanz);
        m.enableInstancing = true;
        EditorUtility.SetDirty(m);
        return m;
    }

    static void Ausschneiden(Material m, float grenze)
    {
        m.SetFloat("_AlphaClip", 1f);
        m.SetFloat("_Cutoff", grenze);
        m.SetFloat("_Cull", 0f);
        m.EnableKeyword("_ALPHATEST_ON");
        m.renderQueue = (int)RenderQueue.AlphaTest;
        EditorUtility.SetDirty(m);
    }

    static Material[] Materialien()
    {
        var t = Ordner + "/Texturen/";
        Texture2D Eigen(string n) => Bild(t + n + ".png", false);
        var aus = new Material[(int)Stoffart.Anzahl];
        void Setze(Stoffart art, Material m) => aus[(int)art] = m;
        var weiss = Color.white;
        Setze(Stoffart.Ocker, Stoff("Wand_Ocker", Eigen("wand_ocker"), weiss));
        Setze(Stoffart.Terrakotta, Stoff("Wand_Terrakotta", Eigen("wand_terrakotta"), weiss));
        Setze(Stoffart.Creme, Stoff("Wand_Creme", Eigen("wand_creme"), weiss));
        Setze(Stoffart.Blaugrau, Stoff("Wand_Blaugrau", Eigen("wand_blaugrau"), weiss));
        Setze(Stoffart.Ziegel, Stoff("Wand_Ziegel", Eigen("wand_ziegel"), weiss));
        Setze(Stoffart.Erdgeschoss, Stoff("Erdgeschoss", Eigen("erdgeschoss"), weiss));
        Setze(Stoffart.DachRot, Stoff("Dach_Rot", Eigen("dach_rot"), weiss));
        Setze(Stoffart.DachSchiefer, Stoff("Dach_Schiefer", Eigen("dach_schiefer"), weiss));
        Setze(Stoffart.Pflaster, Stoff("Boden_Pflaster", Eigen("boden_pflaster"), weiss));
        Setze(Stoffart.Platten, Stoff("Boden_Platten", Eigen("boden_platten"), new Color(0.88f, 0.87f, 0.84f)));
        Setze(Stoffart.Asphalt, Stoff("Boden_Asphalt", Bild("Assets/Stadt/Texturen/Asphalt033_1K-JPG_Color.jpg", false), new Color(0.75f, 0.75f, 0.78f)));
        Setze(Stoffart.Gras, Stoff("Boden_Gras", Eigen("boden_gras"), weiss));
        Setze(Stoffart.Wasser, Stoff("Wasser", null, new Color(0.08f, 0.17f, 0.21f), 0.88f));
        Setze(Stoffart.Stein, Stoff("Stein", Bild("Assets/Stadt/Texturen/Concrete034_2K-JPG_Color.jpg", false), new Color(0.66f, 0.63f, 0.58f)));
        Setze(Stoffart.Holz, Stoff("Holz", null, new Color(0.36f, 0.25f, 0.15f)));
        Setze(Stoffart.MarkiseRot, Stoff("Markise_Rot", Eigen("markise_rot"), weiss));
        Setze(Stoffart.MarkiseGruen, Stoff("Markise_Gruen", Eigen("markise_gruen"), weiss));
        void Aufkleber(Stoffart art, string name, string datei, Color farbe)
        {
            var m = Stoff(name, Bild(Paket + "/" + datei, true), farbe);
            Ausschneiden(m, 0.4f);
            Setze(art, m);
        }
        Aufkleber(Stoffart.Graffiti, "Graffiti", "city_decals/ct_graffiti/ct_graffiti_class_1_a.png", weiss);
        Aufkleber(Stoffart.Gully1, "Gully_1", "roads/ct_road_sewer_decals_1_a.png", weiss);
        Aufkleber(Stoffart.Gully2, "Gully_2", "roads/ct_road_sewer_decals_2_a.png", weiss);
        Aufkleber(Stoffart.Flecken, "Flecken", "roads/road_splodge_decals_a.png", new Color(0.8f, 0.8f, 0.8f));
        Aufkleber(Stoffart.Risse, "Risse", "roads/ct_road_cracks_decals_1_a.png", weiss);
        return aus;
    }

    static GameObject Vorlage(string ordner, string name)
    {
        var pfad = AssetDatabase.FindAssets(name + " t:Prefab", new[] { ordner }).Select(AssetDatabase.GUIDToAssetPath)
            .FirstOrDefault(p => Path.GetFileNameWithoutExtension(p) == name);
        return pfad == null ? null : AssetDatabase.LoadAssetAtPath<GameObject>(pfad);
    }

    static void Backen()
    {
        var quelle = EditorSceneManager.OpenPreviewScene(Flut + "/Scenes/PreAsembeld_Buildings.unity");
        foreach (var w in quelle.GetRootGameObjects())
        {
            if (!w.name.StartsWith("Pref_")) continue;
            string n = w.name.Replace("Pref_", "");
            if (bausteine.Any(b => b.name == n)) continue;
            Netz(n, w, true);
            int stockwerke = n == "IndBuilding1_A" ? 4 : n == "IndBuilding1_B" ? 6 : n == "IndBuilding1_C" ? 3 : 0;
            if (stockwerke > 0) Netz("Turm_" + n.Substring(n.Length - 1), w, true, stockwerke);
        }
        EditorSceneManager.ClosePreviewScene(quelle);

        var karte = EditorSceneManager.OpenPreviewScene(Rpg + "/Map_v1.unity");
        Netz("Werk", karte.GetRootGameObjects().First(o => o.name == "Map_v1"), false);
        EditorSceneManager.ClosePreviewScene(karte);

        foreach (var (ordner, namen) in new[] { (Flut, AusFlut), (Rpg, AusRpg) })
            foreach (var name in namen)
            {
                var v = Vorlage(ordner, name);
                if (v == null)
                {
                    Debug.LogWarning("Spiel: Vorlage fehlt " + name);
                    continue;
                }
                var probe = (GameObject)PrefabUtility.InstantiatePrefab(v, szene);
                Netz(name, probe, false);
                Object.DestroyImmediate(probe);
            }
    }

    static readonly Dictionary<Material, Material> ersatz = new Dictionary<Material, Material>();

    static Material Ersatz(Material m)
    {
        if (m == null) return null;
        if (ersatz.TryGetValue(m, out var fertig) && fertig != null) return fertig;
        string n = (m.name + " " + (m.shader != null ? m.shader.name : "")).ToLowerInvariant();
        bool pflanze = n.Contains("leaf") || n.Contains("leaves") || n.Contains("bush") || n.Contains("grass");
        bool urp = m.shader != null && m.shader.name.StartsWith("Universal Render Pipeline");
        var aus = m;
        if (!urp)
        {
            var quelle = AssetDatabase.GetAssetPath(m);
            var haupt = m.HasProperty("_MainTex") ? m.GetTexture("_MainTex") : null;
            var farbe = m.HasProperty("_Color") ? m.GetColor("_Color") : Color.white;
            farbe.a = 1f;
            aus = Stoff("Ersatz_" + Path.GetFileNameWithoutExtension(quelle) + "_" + m.name.Replace(" ", "_"), haupt, farbe, 0.05f);
            if (pflanze) Ausschneiden(aus, 0.35f);
        }
        else if (pflanze && m.GetFloat("_AlphaClip") < 0.5f) Ausschneiden(m, 0.4f);
        if (!aus.enableInstancing)
        {
            aus.enableInstancing = true;
            EditorUtility.SetDirty(aus);
        }
        ersatz[m] = aus;
        return aus;
    }

    static void Netz(string name, GameObject quelle, bool fernbild, int stockwerke = 0)
    {
        var nachStoff = new Dictionary<Material, List<CombineInstance>>();
        var teile = new List<Bounds>();
        Bounds gesamt = default;
        bool erst = true;
        var zeichnerAlle = quelle.GetComponentsInChildren<MeshRenderer>();
        float grund = stockwerke > 0 && zeichnerAlle.Length > 0 ? zeichnerAlle.Min(r => r.bounds.min.y) : 0f;
        var fernStufen = new HashSet<Renderer>();
        foreach (var gruppe in quelle.GetComponentsInChildren<LODGroup>())
        {
            var stufen = gruppe.GetLODs();
            for (int i = 1; i < stufen.Length; i++)
                foreach (var r in stufen[i].renderers)
                    if (r != null && !stufen[0].renderers.Contains(r)) fernStufen.Add(r);
        }
        foreach (var r in zeichnerAlle)
        {
            var f = r.GetComponent<MeshFilter>();
            if (f == null || f.sharedMesh == null || !r.enabled || fernStufen.Contains(r)) continue;
            if (r.name.Contains("LOD1") || r.name.Contains("LOD2")) continue;
            var lagen = new List<float> { 0f };
            if (stockwerke > 0)
            {
                var modul = r.transform;
                while (modul.parent != null && modul.parent != quelle.transform) modul = modul.parent;
                float hoch = modul.position.y - grund;
                if (hoch >= 10.9f) lagen[0] = stockwerke * 5f;
                else if (hoch >= 5.9f)
                    for (int s = 1; s <= stockwerke; s++) lagen.Add(s * 5f);
            }
            var stoffe = r.sharedMaterials;
            foreach (float lage in lagen)
            {
                var kasten = r.bounds;
                kasten.center += Vector3.up * lage;
                if (erst) { gesamt = kasten; erst = false; } else gesamt.Encapsulate(kasten);
                if (kasten.size.y > 3f && Mathf.Min(kasten.size.x, kasten.size.z) > 3f) teile.Add(kasten);
                for (int i = 0; i < Mathf.Min(f.sharedMesh.subMeshCount, stoffe.Length); i++)
                {
                    var stoff = Ersatz(stoffe[i]);
                    if (stoff == null) continue;
                    if (!nachStoff.TryGetValue(stoff, out var liste)) nachStoff[stoff] = liste = new List<CombineInstance>();
                    liste.Add(new CombineInstance { mesh = f.sharedMesh, subMeshIndex = i, transform = Matrix4x4.Translate(Vector3.up * lage) * r.transform.localToWorldMatrix });
                }
            }
        }
        if (erst || nachStoff.Count == 0)
        {
            Debug.LogWarning("Spiel: Ohne Netz " + name);
            return;
        }
        var fuss = new Vector3(gesamt.center.x, gesamt.min.y, gesamt.center.z);
        float faktor = 1f;
        foreach (var g in Groessen)
            if (name.StartsWith(g.anfang))
            {
                faktor = g.faktor;
                break;
            }
        var schieben = Matrix4x4.Scale(Vector3.one * faktor) * Matrix4x4.Translate(-fuss);
        gesamt.size *= faktor;
        var zwischen = new List<CombineInstance>();
        foreach (var paar in nachStoff)
        {
            var liste = paar.Value.Select(c => { c.transform = schieben * c.transform; return c; }).ToArray();
            var halb = new Mesh { indexFormat = IndexFormat.UInt32 };
            halb.CombineMeshes(liste, true, true);
            zwischen.Add(new CombineInstance { mesh = halb, transform = Matrix4x4.identity });
        }
        long ecken = zwischen.Sum(c => (long)c.mesh.vertexCount);
        var netz = new Mesh { indexFormat = ecken > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16, name = name };
        netz.CombineMeshes(zwischen.ToArray(), false, false);
        netz.RecalculateBounds();
        MeshUtility.SetMeshCompression(netz, ModelImporterMeshCompression.Medium);
        foreach (var c in zwischen) Object.DestroyImmediate(c.mesh);
        AssetDatabase.CreateAsset(netz, Teile + "/" + name + ".asset");

        var vorlage = new GameObject(name);
        SceneManager.MoveGameObjectToScene(vorlage, szene);
        var nah = new GameObject("Nah");
        nah.transform.SetParent(vorlage.transform, false);
        nah.AddComponent<MeshFilter>().sharedMesh = netz;
        var zeichner = nah.AddComponent<MeshRenderer>();
        zeichner.sharedMaterials = nachStoff.Keys.ToArray();

        var stufenNeu = new List<LOD>();
        bool gross = gesamt.size.y > 4.5f || Mathf.Max(gesamt.size.x, gesamt.size.z) > 6.5f;
        if (fernbild)
        {
            var fern = Abbild(name, vorlage, gesamt.size, name.StartsWith("IndBuilding1") || name.StartsWith("Turm"));
            stufenNeu.Add(new LOD(0.085f, new Renderer[] { zeichner }));
            stufenNeu.Add(new LOD(0.008f, new Renderer[] { fern }));
        }
        else if (name == "Werk")
        {
            var grau = Stoff("Fern_Werk", null, new Color(0.45f, 0.45f, 0.47f));
            var kisten = teile.Select(b => new CombineInstance { mesh = Huelle(b.size, true), transform = Matrix4x4.Translate(b.center - fuss - Vector3.up * b.extents.y) }).ToArray();
            var grob = new Mesh { indexFormat = IndexFormat.UInt32, name = "Fern_Werk" };
            grob.CombineMeshes(kisten, true, true);
            AssetDatabase.CreateAsset(grob, Teile + "/Fern_Werk_Netz.asset");
            var fern = new GameObject("Fern");
            fern.transform.SetParent(vorlage.transform, false);
            fern.AddComponent<MeshFilter>().sharedMesh = grob;
            var fz = fern.AddComponent<MeshRenderer>();
            fz.sharedMaterial = grau;
            stufenNeu.Add(new LOD(0.3f, new Renderer[] { zeichner }));
            stufenNeu.Add(new LOD(0.01f, new Renderer[] { fz }));
        }
        else stufenNeu.Add(new LOD(gross ? 0.02f : 0.012f, new Renderer[] { zeichner }));

        if (!gross) zeichner.shadowCastingMode = ShadowCastingMode.Off;
        var lod = vorlage.AddComponent<LODGroup>();
        lod.SetLODs(stufenNeu.ToArray());
        lod.RecalculateBounds();

        bool ohne = name.StartsWith("Grass") || name.StartsWith("DecoBush") || name.StartsWith("Prop_Rug") || name.StartsWith("Prop_Painting")
            || name.StartsWith("Prop_Vase") || name.StartsWith("CobbleRock") || name.StartsWith("Prop_Lamp") || name == "Electric_box_v1" || name == "Conditioner_v1";
        if (Begehbar.Any(name.StartsWith))
        {
            var k = nah.AddComponent<MeshCollider>();
            k.sharedMesh = netz;
        }
        else if (name.StartsWith("Struct_Pole"))
        {
            var k = vorlage.AddComponent<CapsuleCollider>();
            k.radius = 0.15f;
            k.height = gesamt.size.y;
            k.center = new Vector3(name == "Struct_Pole_B" ? 0.15f - gesamt.size.x * 0.5f : 0f, gesamt.size.y * 0.5f, 0f);
        }
        else if (name.StartsWith("TreeCreator") || name.StartsWith("Struct_RadioTower"))
        {
            var k = vorlage.AddComponent<CapsuleCollider>();
            k.radius = name.StartsWith("Struct_RadioTower") ? Mathf.Min(gesamt.size.x, gesamt.size.z) * 0.25f : 0.35f;
            k.height = gesamt.size.y * (name.StartsWith("TreeCreator") ? 0.6f : 1f);
            k.center = Vector3.up * k.height * 0.5f;
        }
        else if (!ohne)
        {
            var k = vorlage.AddComponent<BoxCollider>();
            k.center = Vector3.up * gesamt.size.y * 0.5f;
            k.size = gesamt.size * 0.94f;
        }

        var fertig = PrefabUtility.SaveAsPrefabAsset(vorlage, Teile + "/" + name + ".prefab");
        Object.DestroyImmediate(vorlage);
        bausteine.Add(new StadtDaten.Baustein { name = name, vorlage = fertig, mass = gesamt.size });
    }

    static Renderer Abbild(string name, GameObject vorlage, Vector3 mass, bool flach)
    {
        vorlage.transform.position = new Vector3(0f, -4000f, 0f);
        var sonne = RenderSettings.sun;
        var art = RenderSettings.ambientMode;
        var hell = RenderSettings.ambientSkyColor;
        bool nebel = RenderSettings.fog;
        sonne.enabled = false;
        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.ambientLight = Color.white * 1.1f;
        RenderSettings.fog = false;
        var fuss = vorlage.transform.position;
        var mitte = fuss + Vector3.up * mass.y * 0.5f;
        var bild = new Texture2D(768, 256, TextureFormat.RGB24, false);
        bild.SetPixels(0, 0, 256, 256, Foto(mitte + Vector3.forward * (mass.z * 0.5f + 30f), Quaternion.LookRotation(Vector3.back), mass.x, mass.y, mass.z + 60f));
        bild.SetPixels(256, 0, 256, 256, Foto(mitte + Vector3.right * (mass.x * 0.5f + 30f), Quaternion.LookRotation(Vector3.left), mass.z, mass.y, mass.x + 60f));
        bild.SetPixels(512, 0, 256, 256, Foto(fuss + Vector3.up * (mass.y + 30f), Quaternion.Euler(90f, 0f, 0f), mass.x, mass.z, mass.y + 60f));
        bild.Apply();
        sonne.enabled = true;
        RenderSettings.ambientMode = art;
        RenderSettings.ambientSkyColor = hell;
        RenderSettings.fog = nebel;
        var pfad = Teile + "/Fern_" + name + ".png";
        File.WriteAllBytes(pfad, bild.EncodeToPNG());
        Object.DestroyImmediate(bild);
        vorlage.transform.position = Vector3.zero;
        AssetDatabase.ImportAsset(pfad);
        var einfuhr = (TextureImporter)AssetImporter.GetAtPath(pfad);
        einfuhr.wrapMode = TextureWrapMode.Clamp;
        einfuhr.maxTextureSize = 1024;
        einfuhr.npotScale = TextureImporterNPOTScale.None;
        einfuhr.SaveAndReimport();
        var stoff = Stoff("Fern_" + name, AssetDatabase.LoadAssetAtPath<Texture2D>(pfad), Color.white);
        var netz = Huelle(mass * 0.97f, flach);
        netz.name = "Fern_" + name;
        AssetDatabase.CreateAsset(netz, Teile + "/Fern_" + name + "_Netz.asset");
        var fern = new GameObject("Fern");
        fern.transform.SetParent(vorlage.transform, false);
        fern.AddComponent<MeshFilter>().sharedMesh = netz;
        var z = fern.AddComponent<MeshRenderer>();
        z.sharedMaterial = stoff;
        z.shadowCastingMode = ShadowCastingMode.Off;
        return z;
    }

    static Color[] Foto(Vector3 ort, Quaternion dreh, float breite, float hoehe, float tiefe)
    {
        var auge = new GameObject("Auge").AddComponent<Camera>();
        auge.transform.SetPositionAndRotation(ort, dreh);
        auge.orthographic = true;
        auge.orthographicSize = hoehe * 0.5f;
        auge.aspect = breite / hoehe;
        auge.nearClipPlane = 1f;
        auge.farClipPlane = tiefe;
        auge.clearFlags = CameraClearFlags.SolidColor;
        auge.backgroundColor = new Color(0.42f, 0.34f, 0.29f);
        var ziel = new RenderTexture(256, 256, 24);
        RenderPipeline.SubmitRenderRequest(auge, new RenderPipeline.StandardRequest { destination = ziel });
        RenderTexture.active = ziel;
        var t = new Texture2D(256, 256, TextureFormat.RGB24, false);
        t.ReadPixels(new Rect(0, 0, 256, 256), 0, 0);
        t.Apply();
        RenderTexture.active = null;
        var farben = t.GetPixels();
        Object.DestroyImmediate(t);
        Object.DestroyImmediate(ziel);
        Object.DestroyImmediate(auge.gameObject);
        return farben;
    }

    static Mesh Huelle(Vector3 m, bool flach)
    {
        var p = new List<Vector3>();
        var uv = new List<Vector2>();
        var d = new List<int>();
        float x = m.x * 0.5f, z = m.z * 0.5f;
        float traufe = flach ? m.y * 0.93f : m.y * 0.6f;
        float first = flach ? traufe : m.y * 0.92f;
        bool laengs = m.x >= m.z;
        Vector2 Vorne(Vector3 v) => new Vector2((0.5f - v.x / m.x) / 3f, v.y / m.y);
        Vector2 Seite(Vector3 v) => new Vector2((1.5f + v.z / m.z) / 3f, v.y / m.y);
        Vector2 Oben(Vector3 v) => new Vector2((2.5f + v.x / m.x) / 3f, 0.5f + v.z / m.z);
        void Vieleck(Vector3 aussen, System.Func<Vector3, Vector2> wie, params Vector3[] ecken)
        {
            int n = p.Count;
            p.AddRange(ecken);
            uv.AddRange(ecken.Select(wie));
            bool richtig = Vector3.Dot(Vector3.Cross(ecken[1] - ecken[0], ecken[2] - ecken[0]), aussen) > 0f;
            for (int i = 1; i < ecken.Length - 1; i++)
                d.AddRange(richtig ? new[] { n, n + i, n + i + 1 } : new[] { n, n + i + 1, n + i });
        }
        foreach (float s in new[] { 1f, -1f })
        {
            if (flach || laengs) Vieleck(Vector3.forward * s, Vorne, new Vector3(-x, 0, s * z), new Vector3(-x, traufe, s * z), new Vector3(x, traufe, s * z), new Vector3(x, 0, s * z));
            else Vieleck(Vector3.forward * s, Vorne, new Vector3(-x, 0, s * z), new Vector3(-x, traufe, s * z), new Vector3(0, first, s * z), new Vector3(x, traufe, s * z), new Vector3(x, 0, s * z));
            if (flach || !laengs) Vieleck(Vector3.right * s, Seite, new Vector3(s * x, 0, -z), new Vector3(s * x, traufe, -z), new Vector3(s * x, traufe, z), new Vector3(s * x, 0, z));
            else Vieleck(Vector3.right * s, Seite, new Vector3(s * x, 0, -z), new Vector3(s * x, traufe, -z), new Vector3(s * x, first, 0), new Vector3(s * x, traufe, z), new Vector3(s * x, 0, z));
            if (flach) continue;
            if (laengs) Vieleck(Vector3.up, Oben, new Vector3(-x, traufe, s * z), new Vector3(-x, first, 0), new Vector3(x, first, 0), new Vector3(x, traufe, s * z));
            else Vieleck(Vector3.up, Oben, new Vector3(s * x, traufe, -z), new Vector3(0, first, -z), new Vector3(0, first, z), new Vector3(s * x, traufe, z));
        }
        if (flach) Vieleck(Vector3.up, Oben, new Vector3(-x, traufe, -z), new Vector3(-x, traufe, z), new Vector3(x, traufe, z), new Vector3(x, traufe, -z));
        var netz = new Mesh();
        netz.SetVertices(p);
        netz.SetUVs(0, uv);
        netz.SetTriangles(d, 0);
        netz.RecalculateNormals();
        netz.RecalculateBounds();
        return netz;
    }

    static void Freihalten(List<Vector3> kreise, List<Vector4> kaesten)
    {
        void Kreis(Vector3 p, float radius)
        {
            var d = p - StadtRegel.Mitte;
            float r = new Vector2(d.x, d.z).magnitude;
            if (r < 900f || r > StadtRegel.Aussen + 60f) return;
            if (kreise.Any(k => (new Vector2(k.x - p.x, k.y - p.z)).magnitude + radius <= k.z)) return;
            kreise.Add(new Vector3(p.x, p.z, radius));
        }

        void Kasten(Renderer r)
        {
            if (r is ParticleSystemRenderer || r is TrailRenderer || r is LineRenderer) return;
            var b = r.bounds;
            if (b.max.y > 0.4f && b.min.y < 8f && b.size.x < 150f && b.size.z < 150f && StadtRegel.ImGebiet(b.center))
                kaesten.Add(new Vector4(b.center.x, b.center.z, b.extents.x, b.extents.z));
        }

        foreach (var pfad in new[] { "Assets/Scenes/TEST SCENE.unity", "Assets/Scenes/Labyrinth.unity", "Assets/Scenes/Slum.unity" })
        {
            var s = EditorSceneManager.OpenPreviewScene(pfad);
            bool slum = pfad.EndsWith("Slum.unity");
            foreach (var wurzel in s.GetRootGameObjects())
            {
                if (slum)
                {
                    foreach (var b in wurzel.GetComponentsInChildren<BewohnerVerwaltung>(true))
                    {
                        Kreis(b.tor, 45f);
                        Kreis(b.torInnen, 30f);
                    }
                    foreach (var r in wurzel.GetComponentsInChildren<Rebell>(true)) Kreis(r.transform.position, 10f);
                    foreach (Transform art in wurzel.transform)
                    {
                        string n = art.name;
                        if (n.StartsWith("Bezirk") || n == "Haeuserzeilen" || n == "Hochhaeuser" || n == "Gassenhaeuser" || n == "Gruenguertel" || n == "Schutt" || n == "Schrott" || n == "Kulisse" || n == "Tankstellen" || n == "Boden" || n == "Wiese" || n == "Wege" || n == "Bewohner" || n == "Roboter" || n.StartsWith("Haustuer")) continue;
                        foreach (var r in art.GetComponentsInChildren<Renderer>()) Kasten(r);
                    }
                    continue;
                }
                foreach (var m in wurzel.GetComponentsInChildren<MonoBehaviour>(true))
                {
                    if (m == null) continue;
                    var ort = m.transform.position;
                    switch (m.GetType().Name)
                    {
                        case "PlayerMovement":
                        case "Freund":
                        case "HausInnen":
                            Kreis(ort, 28f);
                            break;
                        case "Schlacht":
                            Kreis(ort, 34f);
                            break;
                        case "StadtTor":
                            Kreis(ort, 26f);
                            break;
                        case "Motorrad":
                        case "RuestungsStaender":
                        case "Sparring":
                            Kreis(ort, 22f);
                            break;
                        case "NpcFigur":
                        case "KartenZiel":
                        case "StoryZone":
                        case "GegenstandAufheben":
                        case "Tuer":
                        case "Bett":
                            Kreis(ort, 16f);
                            break;
                        case "Hochhaus":
                            var turm = (Hochhaus)m;
                            var rechts = m.transform.right * turm.halb.x;
                            var vorn = m.transform.forward * turm.halb.y;
                            kaesten.Add(new Vector4(ort.x, ort.z, Mathf.Abs(rechts.x) + Mathf.Abs(vorn.x), Mathf.Abs(rechts.z) + Mathf.Abs(vorn.z)));
                            break;
                        case "Geschichte":
                            var weg = ((Geschichte)m).weg;
                            if (weg == null) break;
                            for (int i = 0; i < weg.Length; i += 2) Kreis(weg[i], 9f);
                            break;
                    }
                }
                foreach (var r in wurzel.GetComponentsInChildren<Renderer>()) Kasten(r);
            }
            EditorSceneManager.ClosePreviewScene(s);
        }
        Debug.Log("Spiel: Menschenstadt freigehalten Kreise " + kreise.Count + " Kaesten " + kaesten.Count);
    }

    static void Auge()
    {
        var auge = new GameObject("Besichtigung") { tag = "MainCamera" };
        var kamera = auge.AddComponent<Camera>();
        kamera.farClipPlane = 3500f;
        kamera.nearClipPlane = 0.2f;
        auge.AddComponent<AudioListener>();
        var k = auge.AddComponent<CharacterController>();
        k.height = 1.8f;
        k.radius = 0.35f;
        k.center = new Vector3(0f, -0.75f, 0f);
        k.enabled = false;
        auge.AddComponent<Besichtigung>();
        var ort = StadtRegel.Punkt(20f, 1500f, 75f);
        auge.transform.SetPositionAndRotation(ort, Quaternion.LookRotation(StadtRegel.Mitte + Vector3.up * -40f - ort));
    }
}
#endif
