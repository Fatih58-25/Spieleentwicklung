#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

public static class AnlageEinrichten
{
    const string Ordner = "Assets/Spiel/Anlage";
    const string Stoffordner = Ordner + "/Stoffe";
    const string Bauordner = Ordner + "/Prefabs";
    const string LabyrinthSzene = "Assets/Scenes/Labyrinth.unity";
    public const string HologrammPfad = Bauordner + "/BriefHologramm.prefab";
    static readonly Vector3 Zentrum = new Vector3(-165f, 0.1f, -1261f);

    [Serializable]
    class Stoffeintrag
    {
        public string name;
        public float[] farbe;
        public string bild;
        public float[] licht;
        public string lichtbild;
        public bool alpha;
        public float metall;
        public float glatt;
    }

    [Serializable]
    class Stoffliste
    {
        public Stoffeintrag[] stoffe;
    }

    [Serializable]
    class Lichteintrag
    {
        public float[] farbe;
        public float weite;
        public float staerke;
        public string gruppe;
    }

    [Serializable]
    class Lichtliste
    {
        public Lichteintrag[] lichter;
    }

    static void Verzeichnis(string pfad)
    {
        if (AssetDatabase.IsValidFolder(pfad)) return;
        AssetDatabase.CreateFolder(Path.GetDirectoryName(pfad).Replace('\\', '/'), Path.GetFileName(pfad));
    }

    static Texture2D Bild(string name)
    {
        if (string.IsNullOrEmpty(name)) return null;
        var pfad = Ordner + "/Texturen/" + name;
        var imp = AssetImporter.GetAtPath(pfad) as TextureImporter;
        if (imp == null) return null;
        if (imp.maxTextureSize > 1024)
        {
            imp.maxTextureSize = 1024;
            imp.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Texture2D>(pfad);
    }

    static Color Farbe(float[] f, float a = 1f) => f != null && f.Length >= 3 ? new Color(f[0], f[1], f[2], f.Length > 3 ? f[3] : a) : Color.white;

    static Material Stoff(Stoffeintrag e)
    {
        var pfad = Stoffordner + "/" + e.name + ".mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(pfad);
        if (m == null)
        {
            m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            AssetDatabase.CreateAsset(m, pfad);
        }
        m.SetColor("_BaseColor", Farbe(e.farbe));
        m.SetTexture("_BaseMap", Bild(e.bild));
        bool spiegel = e.glatt > 0.95f && e.metall > 0.2f;
        m.SetFloat("_Metallic", spiegel ? 0.2f : e.metall);
        m.SetFloat("_Smoothness", spiegel ? 0.3f : e.glatt);
        var glut = Bild(e.lichtbild);
        if (e.licht != null && e.licht.Length >= 3)
        {
            m.SetColor("_EmissionColor", Farbe(e.licht));
            m.SetTexture("_EmissionMap", glut);
            m.EnableKeyword("_EMISSION");
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
        }
        if (e.alpha)
        {
            m.SetFloat("_AlphaClip", 1f);
            m.SetFloat("_Cutoff", 0.35f);
            m.SetFloat("_Cull", 0f);
            m.EnableKeyword("_ALPHATEST_ON");
            m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.AlphaTest;
        }
        m.enableInstancing = true;
        EditorUtility.SetDirty(m);
        return m;
    }

    public static GameObject Modell(string name, bool lesbar = false)
    {
        Verzeichnis(Stoffordner);
        var pfad = Ordner + "/" + name + ".fbx";
        var imp = AssetImporter.GetAtPath(pfad) as ModelImporter;
        if (imp == null) throw new Exception("Modell fehlt: " + pfad);
        var liste = JsonUtility.FromJson<Stoffliste>(File.ReadAllText(Ordner + "/" + name + "_Stoffe.json"));
        imp.isReadable = lesbar;
        imp.meshCompression = ModelImporterMeshCompression.Off;
        imp.addCollider = false;
        imp.importCameras = false;
        imp.importLights = false;
        imp.importAnimation = false;
        imp.animationType = ModelImporterAnimationType.None;
        imp.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
        foreach (var e in liste.stoffe)
            imp.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), e.name), Stoff(e));
        imp.SaveAndReimport();
        var vorlage = AssetDatabase.LoadAssetAtPath<GameObject>(pfad);
        int offen = vorlage.GetComponentsInChildren<Renderer>(true).SelectMany(r => r.sharedMaterials)
            .Count(m => m == null || !AssetDatabase.GetAssetPath(m).StartsWith(Stoffordner));
        Debug.Log("Spiel: Modell " + name + " mit " + liste.stoffe.Length + " Stoffen, ohne Zuordnung: " + offen);
        return vorlage;
    }

    static GameObject Ausgepackt(GameObject vorlage, Transform eltern)
    {
        var go = (GameObject)PrefabUtility.InstantiatePrefab(vorlage, eltern.gameObject.scene);
        PrefabUtility.UnpackPrefabInstance(go, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
        go.transform.SetParent(eltern, false);
        return go;
    }

    static Bounds Grenzen(GameObject go)
    {
        var rs = go.GetComponentsInChildren<Renderer>(true).Where(r => r is MeshRenderer).ToArray();
        var b = rs[0].bounds;
        foreach (var r in rs) b.Encapsulate(r.bounds);
        return b;
    }

    public static Material Nischenstoff()
    {
        var m = Schein("Nische_Wand", Color.white, false);
        m.shader = Shader.Find("Universal Render Pipeline/Lit");
        m.SetColor("_BaseColor", new Color(0.42f, 0.44f, 0.47f));
        m.SetFloat("_Metallic", 0.3f);
        m.SetFloat("_Smoothness", 0.35f);
        EditorUtility.SetDirty(m);
        return m;
    }

    static Material Schein(string name, Color farbe, bool durchsichtig)
    {
        Verzeichnis(Stoffordner);
        var pfad = Stoffordner + "/" + name + ".mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(pfad);
        if (m == null)
        {
            m = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
            AssetDatabase.CreateAsset(m, pfad);
        }
        m.SetColor("_BaseColor", farbe);
        if (durchsichtig)
        {
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", 2f);
            m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.One);
            m.SetFloat("_SrcBlendAlpha", (float)UnityEngine.Rendering.BlendMode.One);
            m.SetFloat("_DstBlendAlpha", (float)UnityEngine.Rendering.BlendMode.One);
            m.SetFloat("_ZWrite", 0f);
            m.SetOverrideTag("RenderType", "Transparent");
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.SetShaderPassEnabled("DepthOnly", false);
            m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
        }
        EditorUtility.SetDirty(m);
        return m;
    }

    static Light Lampe(Transform eltern, string name, Vector3 welt, Color farbe, float weite, float staerke)
    {
        var l = new GameObject(name).AddComponent<Light>();
        l.transform.SetParent(eltern, false);
        l.transform.position = welt;
        l.type = LightType.Point;
        l.color = farbe;
        l.range = weite;
        l.intensity = staerke;
        l.shadows = LightShadows.None;
        return l;
    }

    static Transform Punkt(Transform eltern, string name, Vector3 welt, Quaternion dreh)
    {
        var t = new GameObject(name).transform;
        t.SetParent(eltern, false);
        t.SetPositionAndRotation(welt, dreh);
        return t;
    }

    static T Zone<T>(Transform eltern, string name, Vector3 welt, float radius) where T : Component
    {
        var go = Punkt(eltern, name, welt, Quaternion.identity).gameObject;
        go.layer = 2;
        var k = go.AddComponent<SphereCollider>();
        k.isTrigger = true;
        k.radius = radius;
        return go.AddComponent<T>();
    }

    static void Hologramm()
    {
        var vorlage = Modell("HoloGeraet");
        var wurzel = new GameObject("BriefHologramm");
        var modell = Ausgepackt(vorlage, wurzel.transform);
        var teile = modell.GetComponentsInChildren<MeshRenderer>(true);
        var figur = teile.First(r => r.name.StartsWith("HOLO_Figur"));
        var glas = teile.First(r => r.name.StartsWith("HOLO_Glas"));
        var holo = Schein("Holo_Figur", new Color(0.25f, 0.75f, 1f, 0.55f), true);
        var hauch = Schein("Holo_Glas", new Color(0.2f, 0.6f, 1f, 0.08f), true);
        figur.sharedMaterials = figur.sharedMaterials.Select(_ => holo).ToArray();
        glas.sharedMaterials = glas.sharedMaterials.Select(_ => hauch).ToArray();
        figur.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        glas.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        var b = figur.bounds;
        var fuss = Punkt(wurzel.transform, "Figur", new Vector3(b.center.x, b.min.y, b.center.z), Quaternion.identity);
        figur.transform.SetParent(fuss, true);
        var h = wurzel.AddComponent<BriefHologramm>();
        h.figur = fuss;
        h.schein = Lampe(wurzel.transform, "Holoschein", new Vector3(0f, b.center.y, 0.4f), new Color(0.35f, 0.75f, 1f), 4f, 2.5f);
        var sockel = Grenzen(modell);
        var k = wurzel.AddComponent<BoxCollider>();
        k.center = new Vector3(0f, b.min.y / 2f, 0f);
        k.size = new Vector3(sockel.size.x * 0.8f, b.min.y, sockel.size.z * 0.8f);
        PrefabUtility.SaveAsPrefabAsset(wurzel, HologrammPfad);
        Object.DestroyImmediate(wurzel);
        Debug.Log("Spiel: Hologramm Figur " + b.size.ToString("F2") + " ab " + b.min.y.ToString("F2"));
    }

    class Art
    {
        public string name, modell;
        public float leben, gehen, laufen, nah, fern, nahSchaden, fernSchaden;
        public bool boss;
    }

    static readonly Art[] Arten =
    {
        new Art { name = "Nashorn", modell = "RoboterRhino", leben = 600f, gehen = 2.2f, laufen = 6.5f, nah = 3f, fern = 16f, nahSchaden = 900f, fernSchaden = 260f },
        new Art { name = "Laeufer", modell = "RoboterPvo", leben = 450f, gehen = 2.4f, laufen = 7f, nah = 2.8f, fern = 24f, nahSchaden = 700f, fernSchaden = 320f },
        new Art { name = "Koloss", modell = "RoboterKoloss", leben = 1100f, gehen = 1.8f, laufen = 5.2f, nah = 3.6f, fern = 18f, nahSchaden = 1800f, fernSchaden = 420f },
        new Art { name = "Waechter_Boss", modell = "Endboss", leben = 6000f, gehen = 2.5f, laufen = 6f, nah = 5f, fern = 28f, nahSchaden = 9000f, fernSchaden = 4000f, boss = true }
    };

    static GameObject Roboter(Art art)
    {
        var vorlage = Modell(art.modell);
        var wurzel = new GameObject(art.name);
        var huelle = Punkt(wurzel.transform, "Visual", Vector3.zero, Quaternion.identity);
        var gang = Punkt(huelle, "Gang", Vector3.zero, Quaternion.identity);
        var modell = Ausgepackt(vorlage, gang);
        var b = Grenzen(modell);
        var teile = modell.GetComponentsInChildren<Transform>(true);

        var kapsel = wurzel.AddComponent<CapsuleCollider>();
        kapsel.center = new Vector3(0f, b.center.y, 0f);
        kapsel.height = b.size.y;
        kapsel.radius = Mathf.Clamp(Mathf.Min(b.size.x, b.size.z) * 0.45f, 0.5f, 1.6f);

        var leben = wurzel.AddComponent<EnemyHitReceiver>();
        leben.maxHealth = art.leben;
        leben.nurKlinge = true;
        leben.maxPoise = art.boss ? 1500f : art.leben * 0.4f;
        leben.knockbackResistance = art.boss ? 0.98f : 0.8f;
        leben.slowMoOnKill = art.boss;
        leben.visualRoot = huelle;
        RoboterEinrichten.Effekte(leben);
        if (art.boss) leben.deathVfxScale = 0.35f;

        var waffe = RoboterEinrichten.Waffe(wurzel);
        waffe.selbststaendig = false;
        waffe.muendung = Punkt(wurzel.transform, "Muendung", new Vector3(0f, b.center.y, b.max.z * 0.85f), Quaternion.identity);

        var w = wurzel.AddComponent<Waechter>();
        w.leben = leben;
        w.waffe = waffe;
        w.sichtweite = 35f;
        w.gehTempo = art.gehen;
        w.laufTempo = art.laufen;
        w.nahBereich = art.nah;
        w.fernBereich = art.fern;
        w.nahSchaden = art.nahSchaden;
        w.fernSchaden = art.fernSchaden;
        w.schiesst = true;
        w.waffenHoehe = b.center.y;
        w.schlagDauer = art.boss ? 1.4f : 1.1f;

        var mech = wurzel.AddComponent<MechGang>();
        mech.gang = gang;
        mech.beinL = teile.FirstOrDefault(t => t.name == "BEIN_L");
        mech.beinR = teile.FirstOrDefault(t => t.name == "BEIN_R");
        mech.ausschlag = 14f;
        mech.schrittMass = art.boss ? 1f : 2f;
        mech.schwebt = art.boss;

        bool beine = mech.beinL != null && mech.beinR != null;
        var prefab = PrefabUtility.SaveAsPrefabAsset(wurzel, Bauordner + "/" + art.name + ".prefab");
        Object.DestroyImmediate(wurzel);
        Debug.Log("Spiel: Roboter " + art.name + " Masse " + b.size.ToString("F1") + " Beine " + beine);
        return prefab;
    }

    static GameObject Karte()
    {
        var wurzel = new GameObject("Schluesselkarte_Fund");
        var modell = Punkt(wurzel.transform, "Modell", Vector3.up * 0.9f, Quaternion.identity);
        void Teil(string name, Vector3 ort, Vector3 mass, Material m)
        {
            var t = GameObject.CreatePrimitive(PrimitiveType.Cube);
            t.name = name;
            Object.DestroyImmediate(t.GetComponent<Collider>());
            t.transform.SetParent(modell, false);
            t.transform.localPosition = ort;
            t.transform.localScale = mass;
            t.GetComponent<MeshRenderer>().sharedMaterial = m;
        }
        Teil("Platte", Vector3.zero, new Vector3(0.42f, 0.27f, 0.025f), Schein("Karte_Platte", new Color(0.05f, 0.32f, 0.42f), false));
        Teil("Streifen", new Vector3(0f, 0.06f, 0f), new Vector3(0.43f, 0.05f, 0.03f), Schein("Karte_Streifen", new Color(0.4f, 2f, 2.4f), false));
        Teil("Chip", new Vector3(-0.11f, -0.05f, 0f), new Vector3(0.09f, 0.07f, 0.032f), Schein("Karte_Chip", new Color(2.2f, 1.6f, 0.4f), false));
        modell.gameObject.AddComponent<SchluesselSchweben>();
        Lampe(modell, "Schein", modell.position, new Color(0.4f, 0.9f, 1f), 5f, 3f);
        wurzel.layer = 2;
        var k = wurzel.AddComponent<SphereCollider>();
        k.isTrigger = true;
        k.center = Vector3.up * 0.9f;
        k.radius = 2.2f;
        var g = wurzel.AddComponent<GegenstandAufheben>();
        g.objekt = modell.gameObject;
        g.gegenstandName = Anlage.KartenKennung;
        g.hinweis = "[E] Schlüsselkarte nehmen";
        g.meldung = "Du nimmst die Schlüsselkarte. Damit lässt sich der Zentralrechner abschalten.";
        var prefab = PrefabUtility.SaveAsPrefabAsset(wurzel, Bauordner + "/Schluesselkarte.prefab");
        Object.DestroyImmediate(wurzel);
        return prefab;
    }

    [MenuItem("Spiel/Anlage einrichten")]
    public static void Bauen()
    {
        AssetDatabase.Refresh();
        Verzeichnis(Stoffordner);
        Verzeichnis(Bauordner);
        var szene = EditorSceneManager.OpenScene(LabyrinthSzene, OpenSceneMode.Single);
        Hologramm();
        var karte = Karte();
        var roboter = Arten.Select(Roboter).ToArray();
        var vorlage = Modell("Anlage", true);
        AssetDatabase.SaveAssets();

        var raeume = Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None).FirstOrDefault(t => t.name == "Innenraeume");
        if (raeume == null) throw new Exception("Innenraeume nicht gefunden.");
        foreach (var o in szene.GetRootGameObjects().Where(o => o.name == "Anlage_Steuerung" || o.name == "Anlage_Eingang" || o.name == "Kontrollzentrum_Eingang").ToArray()) Object.DestroyImmediate(o);
        var alt = raeume.Find("Raum_Anlage");
        if (alt != null) Object.DestroyImmediate(alt.gameObject);

        float rechts = float.MinValue;
        foreach (var r in raeume.GetComponentsInChildren<Renderer>(true)) rechts = Mathf.Max(rechts, r.bounds.max.x);
        var ursprung = new Vector3(rechts + 220f, 1800f, 0f);

        var raum = new GameObject("Raum_Anlage").transform;
        raum.SetParent(raeume, false);
        raum.position = Vector3.zero;
        var modell = Ausgepackt(vorlage, raum);
        modell.name = "Modell";
        modell.transform.position += ursprung;

        int kasten = 0;
        foreach (var f in modell.GetComponentsInChildren<MeshFilter>(true).Where(f => f.name.StartsWith("KOLL_")).ToArray())
        {
            var netz = f.sharedMesh;
            var k = f.gameObject.AddComponent<BoxCollider>();
            k.center = netz.bounds.center;
            k.size = netz.bounds.size;
            Object.DestroyImmediate(f.GetComponent<MeshRenderer>());
            Object.DestroyImmediate(f);
            kasten++;
        }
        foreach (var r in modell.GetComponentsInChildren<MeshRenderer>(true))
        {
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
        }

        AnlageGaenge.Abtrennen(modell.transform, ursprung, "V_GangN", "TUER_Rohr", new Bounds(new Vector3(0f, 1.6f, -36.95f), new Vector3(2.5f, 3.6f, 0.7f)));
        AnlageGaenge.Fest(modell.transform);
        AnlageGaenge.Schwellen(modell.transform, ursprung, 0.65f);
        foreach (var k in modell.GetComponentsInChildren<MeshCollider>(true).Where(k => k.name.StartsWith("DREH_")).ToArray()) Object.DestroyImmediate(k);
        AnlageGaenge.Bauen(raum, ursprung);

        var alles = modell.GetComponentsInChildren<Transform>(true);
        Transform Marke(string name)
        {
            var t = alles.FirstOrDefault(x => x.name == name);
            if (t == null) throw new Exception("Marke fehlt: " + name);
            return t;
        }
        Vector3 Ort(string name) => Marke("M_" + name).position;
        Quaternion Zu(Vector3 von, Vector3 nach)
        {
            var d = nach - von;
            d.y = 0f;
            return d.sqrMagnitude > 0.01f ? Quaternion.LookRotation(d) : Quaternion.identity;
        }

        var werte = JsonUtility.FromJson<Lichtliste>(File.ReadAllText(Ordner + "/Anlage_Lichter.json")).lichter;
        var gruppen = new Dictionary<string, List<Light>>();
        for (int i = 0; i < werte.Length; i++)
        {
            var e = werte[i];
            var l = Lampe(raum, "Licht_" + i, Marke("L_" + i).position, Farbe(e.farbe), e.weite, e.staerke * 1.25f);
            var g = e.gruppe ?? "";
            if (!gruppen.ContainsKey(g)) gruppen[g] = new List<Light>();
            gruppen[g].Add(l);
        }
        Light[] Gruppe(string name) => gruppen.ContainsKey(name) ? gruppen[name].ToArray() : new Light[0];

        var steuerung = new GameObject("Anlage_Steuerung").AddComponent<Anlage>();
        steuerung.raum = raum;
        var halter = Punkt(raum, "Roboter", Vector3.zero, Quaternion.identity);
        steuerung.roboterEltern = halter;

        AnlageTuer Tuer(string nr, string aufforderung)
        {
            var blatt = Marke("TUER_" + nr);
            var b = blatt.GetComponent<Renderer>().bounds;
            var riegel = Punkt(raum, "Riegel_" + nr, b.center, Quaternion.identity).gameObject.AddComponent<BoxCollider>();
            riegel.size = new Vector3(Mathf.Max(0.35f, b.size.x), b.size.y, Mathf.Max(0.35f, b.size.z));
            if (aufforderung == null) return null;
            var t = Zone<AnlageTuer>(raum, "Tuer_" + nr, new Vector3(b.center.x, b.min.y + 1.2f, b.center.z), 2.6f);
            t.blatt = blatt;
            t.riegel = riegel;
            t.hub = b.size.y - 0.15f;
            t.aufforderung = aufforderung;
            Debug.Log("Spiel: Tür " + nr + " bei " + b.center.ToString("F1") + " Mass " + b.size.ToString("F1"));
            return t;
        }
        steuerung.tuerRechner1 = Tuer("C1", "Raumschifftür aufschließen");
        steuerung.tuerRechner2 = Tuer("C2", "Raumschifftür aufschließen");
        steuerung.tuerNord = Tuer("N", "Tür öffnen");
        Tuer("Aus", null);

        var torNetz = Marke("TUER_Labor");
        var torKasten = torNetz.GetComponent<Renderer>().bounds;
        var labor = Zone<AnlageTuer>(raum, "Tor_Labor", new Vector3(torKasten.center.x, torKasten.min.y + 1.2f, torKasten.center.z), 3.2f);
        labor.blatt = torNetz;
        labor.riegel = torNetz.GetComponent<Collider>();
        labor.hub = torKasten.size.y - 0.15f;
        labor.aufforderung = "Tor öffnen";

        var rohrNetz = Marke("TUER_Rohr");
        var rohrKasten = rohrNetz.GetComponent<Renderer>().bounds;
        var rohr = Zone<AnlageTuer>(raum, "Tor_Rohr", new Vector3(rohrKasten.center.x, rohrKasten.min.y + 1.2f, rohrKasten.center.z), 3f);
        rohr.blatt = rohrNetz;
        rohr.riegel = rohrNetz.GetComponent<Collider>();
        rohr.hub = rohrKasten.size.y - 0.15f;
        rohr.aufforderung = "Tor öffnen";

        var fern = new List<AnlageTuer>();
        var fernZu = new List<AnlageTuer>();
        foreach (var nr in new[] { 1, 2 })
        {
            var blatt = Marke("TUER_F" + nr);
            var b = blatt.GetComponent<Renderer>().bounds;
            var hinein = Ort("Kern" + nr) - b.center;
            hinein.y = 0f;
            hinein.Normalize();
            var mitte2 = new Vector3(b.center.x, b.min.y + 1.2f, b.center.z);
            var drinZone = Zone<AnlageTuer>(raum, "Tuer_F" + nr, mitte2 + hinein * 1.7f, 1.2f);
            var zuZone = Zone<AnlageTuer>(raum, "Tuer_F" + nr + "_Gang", mitte2 - hinein * 1.5f, 1.2f);
            foreach (var t in new[] { drinZone, zuZone })
            {
                t.blatt = blatt;
                t.riegel = blatt.GetComponent<Collider>();
                t.hub = b.size.y - 0.1f;
                t.aufforderung = "Tür öffnen";
            }
            fern.Add(drinZone);
            fernZu.Add(zuZone);
        }
        steuerung.fernTueren = fern.ToArray();
        steuerung.fernRiegel = fernZu.ToArray();
        steuerung.bodenY = ursprung.y;

        var wandstoff = Nischenstoff();
        int tore = AnlageGaenge.Tore(raum, wandstoff);
        var lager7 = raeume.Find("Raum_Lager7");
        if (lager7 != null)
        {
            bool war = lager7.gameObject.activeSelf;
            lager7.gameObject.SetActive(true);
            AnlageGaenge.Fest(lager7);
            tore += AnlageGaenge.Tore(lager7, wandstoff);
            lager7.gameObject.SetActive(war);
        }
        Debug.Log("Spiel: " + tore + " Tore lassen sich öffnen.");

        StoryZone Benutzen(string name, Vector3 ort, string text)
        {
            var z = Zone<StoryZone>(raum, name, ort, 2.1f);
            z.aufforderung = text;
            return z;
        }
        steuerung.rechner = new[] { Benutzen("Rechner_1", Ort("Computer1"), "Rechner mit Schlüssel abschalten"), Benutzen("Rechner_2", Ort("Computer2"), "Rechner mit Schlüssel abschalten") };
        steuerung.kern = new[] { Marke("M_Kern1"), Marke("M_Kern2") };
        steuerung.kamera = new[] { Marke("M_Kamera1"), Marke("M_Kamera2") };
        steuerung.kernRaum = new[] { Marke("M_KernRaum1"), Marke("M_KernRaum2") };
        steuerung.kernDreh = new[] { Marke("DREH_1"), Marke("DREH_2") };
        Renderer[] Kernteile(string vorne) => modell.GetComponentsInChildren<MeshRenderer>(true)
            .Where(r => r.sharedMaterials.Any(m => m != null && m.name.StartsWith(vorne))).Cast<Renderer>().ToArray();
        steuerung.kernBild1 = Kernteile("KERN1__");
        steuerung.kernBild2 = Kernteile("KERN2__");
        steuerung.kernLicht1 = Gruppe("Kern1");
        steuerung.kernLicht2 = Gruppe("Kern2");

        var nabe = Ort("Nabe");
        var bossOrt = Ort("Boss");
        var vorBoss = Ort("Gespraech") - bossOrt;
        vorBoss.y = 0f;
        vorBoss.Normalize();
        var meister = Ort("Meister");
        steuerung.endbossVorlage = roboter[3];
        steuerung.bossOrt = Punkt(raum, "Boss_Platz", bossOrt, Quaternion.LookRotation(vorBoss));
        steuerung.karteVorlage = karte;
        steuerung.meisterZone = Benutzen("Zentralrechner", meister, "Zentralrechner mit Schlüsselkarte abschalten");
        steuerung.meisterOrt = Punkt(raum, "Meister_Blick", meister - vorBoss * 1.2f + Vector3.up * 0.4f, Quaternion.identity);
        steuerung.meisterKamera = Punkt(raum, "Meister_Kamera", meister + vorBoss * 4.5f + Vector3.up * 2.2f, Quaternion.identity);
        steuerung.meisterLicht = Gruppe("Meister");

        steuerung.vorlagen = roboter.Take(3).ToArray();
        var mitte = new Vector3(nabe.x, ursprung.y, ursprung.z);
        Transform Wache(Vector3 ort, Vector3 blick)
        {
            if (Physics.Raycast(ort + Vector3.up * 3f, Vector3.down, out var h, 8f, ~(1 << 2), QueryTriggerInteraction.Ignore)) ort.y = h.point.y;
            return Punkt(raum, "Wachplatz", ort, Zu(ort, blick));
        }
        Physics.SyncTransforms();
        var wachen = new List<Transform>();
        var sorten = new List<int>();
        foreach (var (winkel, sorte) in new[] { (68f, 0), (292f, 0), (22f, 2) })
        {
            var ort = mitte + Quaternion.Euler(0f, winkel, 0f) * Vector3.back * 15.5f;
            ort.y = ursprung.y + 0.1f;
            wachen.Add(Wache(ort, mitte));
            sorten.Add(sorte);
        }
        foreach (var nr in new[] { "Wache1", "Wache2" })
        {
            wachen.Add(Wache(Ort(nr), Ort("Nabe")));
            sorten.Add(1);
        }
        steuerung.wachPlaetze = wachen.ToArray();
        steuerung.wachArten = sorten.ToArray();
        steuerung.baender = new[] { "Band0", "Band1", "Band2" }.Select(n => Punkt(raum, n, Ort(n), Zu(Ort(n), Ort("FabrikAus")))).ToArray();
        steuerung.fabrikRaum = Marke("M_FabrikRaum");
        steuerung.bauZeit = 20f;

        var ankunft = Ort("Ankunft");
        var drinnen = Punkt(raum, "Anlage_Ankunft", ankunft, Zu(ankunft, Ort("Ankunft_Blick")));
        var ausgang = Zone<Tuer>(raum, "Anlage_Ausgang", Ort("Ausgang"), 1.3f);
        var davor = Zentrale(szene, raum, drinnen, out var ziel);
        Kontrollzentrum(szene, raeume, Marke("TUER_Aus"));
        ausgang.ziel = davor;
        ausgang.raumVerlassen = raum.gameObject;
        ausgang.hinweis = "[E] Zentrale verlassen";
        ausgang.ortsName = "Stadt";
        steuerung.ziel = ziel;

        Stadtroboter(szene, roboter, davor.position);

        var sicht = Grenzen(modell);
        raum.gameObject.SetActive(false);
        EditorSceneManager.MarkSceneDirty(szene);
        EditorSceneManager.SaveScene(szene);
        AssetDatabase.SaveAssets();
        Debug.Log("Spiel: Anlage eingerichtet, Grösse " + sicht.size.ToString("F0") + " bei " + sicht.center.ToString("F0") + ", " + kasten + " Kollider, " + werte.Length + " Lichter, Kernteile " + steuerung.kernBild1.Length + "/" + steuerung.kernBild2.Length + ", Gruppen " + string.Join(" ", gruppen.Select(g => g.Key + ":" + g.Value.Count)));
    }

    static void Schrift(Transform eltern, Vector3 welt, Quaternion dreh, string inhalt, float groesse)
    {
        var s = Punkt(eltern, "Schild", welt, dreh);
        var text = s.gameObject.AddComponent<TextMesh>();
        text.text = inhalt;
        text.anchor = TextAnchor.MiddleCenter;
        text.alignment = TextAlignment.Center;
        text.characterSize = groesse;
        text.fontSize = 64;
        text.fontStyle = FontStyle.Bold;
        text.color = new Color(1f, 0.75f, 0.3f);
        var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        text.font = font;
        s.GetComponent<MeshRenderer>().sharedMaterial = font.material;
    }

    static Transform Portal(UnityEngine.SceneManagement.Scene szene)
    {
        var portal = szene.GetRootGameObjects().SelectMany(o => o.GetComponentsInChildren<Transform>(true)).FirstOrDefault(t => t.name == "Zentralportal");
        if (portal == null) throw new Exception("Hauptgebäude (Zentralportal) nicht gefunden.");
        return portal;
    }

    static Transform Zentrale(UnityEngine.SceneManagement.Scene szene, Transform raum, Transform drinnen, out KartenZiel ziel)
    {
        var portal = Portal(szene);
        foreach (var alt in portal.Cast<Transform>().Where(t => t.name == "Schild" || t.name == "Kartenziel").ToArray()) Object.DestroyImmediate(alt.gameObject);
        var tuer = portal.GetComponentsInChildren<Tuer>(true).First();
        var davor = portal.Find("Davor");
        tuer.ziel = drinnen;
        tuer.raumBetreten = raum.gameObject;
        tuer.raumVerlassen = null;
        tuer.hinweis = "[E] Zentrale betreten";
        tuer.ortsName = "Zentrale";
        EditorUtility.SetDirty(tuer);
        Schrift(portal, portal.TransformPoint(new Vector3(0f, 4.6f, 0.3f)), Quaternion.LookRotation(-portal.forward), "ZENTRALE", 0.16f);
        ziel = Punkt(portal, "Kartenziel", davor.position, Quaternion.identity).gameObject.AddComponent<KartenZiel>();
        ziel.titel = "Zentrale";
        ziel.farbe = new Color(1f, 0.55f, 0.15f);
        ziel.enabled = false;
        Debug.Log("Spiel: Zentrale im Hauptgebäude, Eingang " + davor.position.ToString("F1"));
        return davor;
    }

    static void Kontrollzentrum(UnityEngine.SceneManagement.Scene szene, Transform raeume, Transform blattVorlage)
    {
        var raum = raeume.Find("Raum_0");
        if (raum == null) throw new Exception("Innenraum des Kontrollzentrums nicht gefunden.");
        var vorlage = Modell("Kontrollzentrum", true);
        var ausgang = raum.Find("Ausgang");
        bool war = raum.gameObject.activeSelf;
        raum.gameObject.SetActive(true);
        foreach (var alt in raum.Cast<Transform>().Where(t => t != ausgang).ToArray()) Object.DestroyImmediate(alt.gameObject);
        var ort = new Vector3(Zentrum.x - 90f, 1500f, Zentrum.z);
        var modell = Ausgepackt(vorlage, raum);
        modell.name = "Modern";
        modell.transform.position += ort;
        foreach (var f in modell.GetComponentsInChildren<MeshFilter>(true).Where(f => f.name.StartsWith("KOLL_")).ToArray())
        {
            var k = f.gameObject.AddComponent<BoxCollider>();
            k.center = f.sharedMesh.bounds.center;
            k.size = f.sharedMesh.bounds.size;
            Object.DestroyImmediate(f.GetComponent<MeshRenderer>());
            Object.DestroyImmediate(f);
        }
        foreach (var r in modell.GetComponentsInChildren<MeshRenderer>(true))
        {
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
        }
        AnlageGaenge.Fest(modell.transform);
        var werte = JsonUtility.FromJson<Lichtliste>(File.ReadAllText(Ordner + "/Kontrollzentrum_Lichter.json")).lichter;
        var marken = modell.GetComponentsInChildren<Transform>(true);
        for (int i = 0; i < werte.Length; i++)
            Lampe(raum, "Licht_" + i, marken.First(t => t.name == "L_" + i).position, Farbe(werte[i].farbe), werte[i].weite, werte[i].staerke * 1.25f);
        var eingang = marken.First(t => t.name == "M_Ausgang").position;
        ausgang.SetPositionAndRotation(new Vector3(eingang.x, ort.y + 0.02f, eingang.z), Quaternion.LookRotation(Vector3.back));
        var innenTuer = ausgang.GetComponentsInChildren<Tuer>(true).First();
        var innenDavor = ausgang.Find("Davor");
        raum.gameObject.SetActive(war);

        var aussenDavor = Eingang(szene, blattVorlage);
        var aussenTuer = aussenDavor.parent.GetComponentsInChildren<Tuer>(true).First();
        aussenTuer.ziel = innenDavor;
        aussenTuer.raumBetreten = raum.gameObject;
        aussenTuer.hinweis = "[E] Kontrollzentrum betreten";
        aussenTuer.ortsName = "Kontrollzentrum";
        innenTuer.ziel = aussenDavor;
        innenTuer.raumVerlassen = raum.gameObject;
        innenTuer.hinweis = "[E] Verlassen";
        innenTuer.ortsName = "Stadt";
        EditorUtility.SetDirty(innenTuer);
        raum.gameObject.SetActive(false);
    }

    static Transform Eingang(UnityEngine.SceneManagement.Scene szene, Transform blattVorlage)
    {
        Physics.SyncTransforms();
        var netz = Stadtwache(szene).netz;
        Vector3 punkt = default, n = default;
        float boden = 0f;
        bool gefunden = false;
        var probiert = new List<Vector3>();
        foreach (var p in netz.punkte.Where(q => q.z > Zentrum.z + 100f).OrderBy(q => (q - Zentrum).sqrMagnitude))
        {
            if (probiert.Any(o => (o - p).sqrMagnitude < 400f)) continue;
            probiert.Add(p);
            if (probiert.Count > 120) break;
            if (!LadenEinrichten.Wandplatz(p, 14f, out punkt, out n, out boden, 3f, 9f, 1.5f)) continue;
            gefunden = true;
            break;
        }
        if (!gefunden) throw new Exception("Keine Wand für den Eingang des Kontrollzentrums gefunden.");

        var wurzel = new GameObject("Kontrollzentrum_Eingang").transform;
        wurzel.SetPositionAndRotation(new Vector3(punkt.x, boden, punkt.z), Quaternion.LookRotation(n));

        var blatt = new GameObject("Eingangstuer").transform;
        blatt.gameObject.AddComponent<MeshFilter>().sharedMesh = blattVorlage.GetComponent<MeshFilter>().sharedMesh;
        blatt.gameObject.AddComponent<MeshRenderer>().sharedMaterials = blattVorlage.GetComponent<MeshRenderer>().sharedMaterials;
        blatt.SetPositionAndRotation(Vector3.zero, Quaternion.LookRotation(n) * blattVorlage.rotation);
        blatt.localScale = blattVorlage.lossyScale;
        var r = blatt.GetComponent<MeshRenderer>();
        var b = r.bounds;
        var soll = new Vector3(punkt.x, boden + b.extents.y, punkt.z) + n * 0.16f;
        blatt.position += soll - b.center;
        blatt.SetParent(wurzel, true);
        float breit = 2.2f, hoch = b.size.y;

        var rahmen = Schein("Eingang_Rahmen", new Color(0.09f, 0.1f, 0.12f), false);
        var glut = Schein("Eingang_Licht", new Color(2.2f, 0.9f, 0.2f), false);
        void Block(string name, Vector3 ort, Vector3 mass, Material m, bool fest)
        {
            var w = GameObject.CreatePrimitive(PrimitiveType.Cube);
            w.name = name;
            if (!fest) Object.DestroyImmediate(w.GetComponent<Collider>());
            w.transform.SetParent(wurzel, false);
            w.transform.localPosition = ort;
            w.transform.localScale = mass;
            w.GetComponent<MeshRenderer>().sharedMaterial = m;
        }
        Block("Pfosten_L", new Vector3(-breit / 2f - 0.25f, hoch / 2f + 0.1f, 0.2f), new Vector3(0.5f, hoch + 0.2f, 0.4f), rahmen, true);
        Block("Pfosten_R", new Vector3(breit / 2f + 0.25f, hoch / 2f + 0.1f, 0.2f), new Vector3(0.5f, hoch + 0.2f, 0.4f), rahmen, true);
        Block("Sturz", new Vector3(0f, hoch + 0.45f, 0.25f), new Vector3(breit + 1f, 0.5f, 0.5f), rahmen, true);
        Block("Streifen_L", new Vector3(-breit / 2f - 0.06f, hoch / 2f, 0.41f), new Vector3(0.07f, hoch - 0.2f, 0.03f), glut, false);
        Block("Streifen_R", new Vector3(breit / 2f + 0.06f, hoch / 2f, 0.41f), new Vector3(0.07f, hoch - 0.2f, 0.03f), glut, false);
        Block("Verschluss", new Vector3(0f, hoch / 2f, 0.14f), new Vector3(breit, hoch, 0.28f), rahmen, true);
        wurzel.Find("Verschluss").GetComponent<MeshRenderer>().enabled = false;

        Schrift(wurzel, wurzel.TransformPoint(new Vector3(0f, hoch + 0.45f, 0.52f)), Quaternion.LookRotation(-n), "KONTROLLZENTRUM", 0.065f);
        Lampe(wurzel, "Eingangslicht", wurzel.TransformPoint(new Vector3(0f, hoch + 0.2f, 1.6f)), new Color(1f, 0.65f, 0.3f), 10f, 5f);

        var davor = Punkt(wurzel, "Davor", new Vector3(punkt.x, boden + 0.1f, punkt.z) + n * 2.4f, Quaternion.LookRotation(n));
        Zone<Tuer>(wurzel, "Kontrollzentrum_Zugang", new Vector3(punkt.x, boden + 1f, punkt.z) + n * 1.1f, 1.6f);
        Debug.Log("Spiel: Eingang des Kontrollzentrums bei " + wurzel.position.ToString("F1") + " Blick " + n.ToString("F2") + " Tür " + b.size.ToString("F1"));
        return davor;
    }

    static WaechterVerwaltung Stadtwache(UnityEngine.SceneManagement.Scene szene)
    {
        var verw = Object.FindObjectsByType<WaechterVerwaltung>(FindObjectsInactive.Include, FindObjectsSortMode.None)
            .FirstOrDefault(v => v.gameObject.scene == szene && v.immerFeindlich);
        if (verw == null) throw new Exception("Wächter der Stadt nicht gefunden.");
        return verw;
    }

    static void Stadtroboter(UnityEngine.SceneManagement.Scene szene, GameObject[] roboter, Vector3 eingang)
    {
        var verw = Stadtwache(szene);
        var namen = Arten.Take(3).Select(a => a.name + "_").ToArray();
        var liste = verw.waechter.Where(w => w != null && !namen.Any(n => w.name.StartsWith(n))).ToList();
        foreach (var w in verw.waechter.Where(w => w != null && namen.Any(n => w.name.StartsWith(n))).ToArray())
            Object.DestroyImmediate(w.gameObject);
        var eltern = liste[0].transform.parent;
        var belegt = new List<Vector3> { eingang };
        var zufall = new System.Random(7);
        var punkte = verw.netz.punkte.OrderBy(_ => zufall.Next()).ToArray();
        var zaehler = new int[3];
        foreach (var art in new[] { 0, 1, 2, 0, 1 })
        {
            foreach (var p in punkte)
            {
                float weite = new Vector2(p.x - eingang.x, p.z - eingang.z).magnitude;
                if (weite < 45f || weite > 220f) continue;
                if (belegt.Any(o => (o - p).sqrMagnitude < 2500f)) continue;
                if (liste.Any(w => (w.transform.position - p).sqrMagnitude < 144f)) continue;
                if (!Physics.Raycast(p + Vector3.up * 2f, Vector3.down, out var h, 5f, ~0, QueryTriggerInteraction.Ignore)) continue;
                if (Physics.CheckCapsule(h.point + Vector3.up * 1.4f, h.point + Vector3.up * 3f, 1.2f, ~0, QueryTriggerInteraction.Ignore)) continue;
                var go = (GameObject)PrefabUtility.InstantiatePrefab(roboter[art], szene);
                go.transform.SetParent(eltern, true);
                go.transform.SetPositionAndRotation(h.point, Quaternion.Euler(0f, zufall.Next(360), 0f));
                go.name = Arten[art].name + "_" + (++zaehler[art]);
                liste.Add(go.GetComponent<Waechter>());
                belegt.Add(p);
                Debug.Log("Spiel: " + go.name + " bei " + h.point.ToString("F1"));
                break;
            }
        }
        verw.waechter = liste.ToArray();
        EditorUtility.SetDirty(verw);
    }
}
#endif
