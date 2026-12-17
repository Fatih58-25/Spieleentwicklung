#if UNITY_EDITOR
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class LadenEinrichten
{
    const string MarktPfad = "Assets/Spiel/Markt/Supermarkt.fbx";
    const string TuerPfad = "Assets/neu/door_pack_asset__key_pack_one_material.glb";
    const string LabyrinthSzene = "Assets/Scenes/Labyrinth.unity";
    const string SlumSzene = "Assets/Scenes/Slum.unity";
    const bool TuerUmdrehen = false;

    static readonly string[] Varianten = { "wood_door_OLD_D", "wood_door_OLD_W", "wood_door_W", "wood_door_G", "wood_door_B", "wood_door_P_W", "wood_door_T_W" };

    static Transform Finde(string name, string eltern = null)
    {
        return Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None)
            .FirstOrDefault(t => t.name == name && (eltern == null || (t.parent != null && t.parent.name == eltern)));
    }

    [MenuItem("Spiel/Supermarkt einrichten")]
    public static void Markt()
    {
        AssetDatabase.Refresh();
        var imp = AssetImporter.GetAtPath(MarktPfad) as ModelImporter;
        if (imp != null)
        {
            imp.isReadable = false;
            imp.meshCompression = ModelImporterMeshCompression.Off;
            imp.addCollider = false;
            imp.SaveAndReimport();
        }
        var szene = EditorSceneManager.OpenScene(LabyrinthSzene, OpenSceneMode.Single);
        Physics.SyncTransforms();
        var raeume = Finde("Innenraeume");
        var laden = Finde("Laden", "Tueren");
        if (raeume == null || laden == null) throw new System.Exception("Innenraeume oder Laden-Tuer nicht gefunden.");
        var aussenTuer = laden.GetComponentInChildren<Tuer>(true);
        var aussenDavor = laden.Find("Davor");

        var alt = raeume.Find("Raum_Supermarkt");
        if (alt != null) Object.DestroyImmediate(alt.gameObject);

        float rechts = float.MinValue;
        float zMitte = 0f;
        int zaehler = 0;
        foreach (var r in raeume.GetComponentsInChildren<Renderer>(true))
        {
            rechts = Mathf.Max(rechts, r.bounds.max.x);
            zMitte += r.bounds.center.z;
            zaehler++;
        }
        var ort = new Vector3(rechts + 40f, 1500f, zaehler > 0 ? zMitte / zaehler : 0f);

        var raum = new GameObject("Raum_Supermarkt").transform;
        raum.SetParent(raeume, false);
        var modell = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(MarktPfad), szene);
        PrefabUtility.UnpackPrefabInstance(modell, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
        modell.transform.SetParent(raum, false);
        var kollider = modell.GetComponentsInChildren<MeshFilter>(true).Where(f => f.name.StartsWith("KOLL_")).ToArray();
        foreach (var f in kollider)
        {
            var netz = f.sharedMesh;
            var kasten = f.gameObject.AddComponent<BoxCollider>();
            kasten.center = netz.bounds.center;
            kasten.size = netz.bounds.size;
            Object.DestroyImmediate(f.GetComponent<MeshRenderer>());
            Object.DestroyImmediate(f);
        }
        var sicht = modell.GetComponentsInChildren<Renderer>(true);
        var b = sicht[0].bounds;
        foreach (var r in sicht) b.Encapsulate(r.bounds);
        modell.transform.position += ort - new Vector3(b.center.x, b.min.y, b.center.z);
        Physics.SyncTransforms();
        var boxen = modell.GetComponentsInChildren<BoxCollider>(true);
        var boden = boxen.First(c => c.name == "KOLL_Boden").bounds;
        var waende = boxen.Where(c => c.name.StartsWith("KOLL_Wand")).Select(c => c.bounds).ToArray();
        sicht = modell.GetComponentsInChildren<Renderer>(true);
        b = sicht[0].bounds;
        foreach (var r in sicht) b.Encapsulate(r.bounds);
        Debug.Log("Spiel: Supermarkt Groesse " + b.size.ToString("F1") + " bei " + b.center.ToString("F1") + " Kollider " + kollider.Length + " Waende " + waende.Length);

        var floorY = ort.y;
        float zWand = waende.Where(w => w.size.x > w.size.z).OrderBy(w => w.center.z).First().max.z;
        float xMitte = boden.center.x;
        Debug.Log("Spiel: Supermarkt Suedwand innen z=" + zWand.ToString("F2") + " Raum x " + xMitte.ToString("F1"));

        int lichter = 0;
        for (float x = xMitte - 10f; x <= xMitte + 10.1f; x += 6.7f)
            for (float z = boden.center.z - 4.5f; z <= boden.center.z + 4.6f; z += 6.5f)
            {
                var l = new GameObject("Marktlicht").AddComponent<Light>();
                l.transform.SetParent(raum, false);
                l.transform.position = new Vector3(x, floorY + 3.7f, z);
                l.type = LightType.Point;
                l.range = 9f;
                l.intensity = 3.2f;
                l.color = new Color(1f, 0.95f, 0.85f);
                l.shadows = LightShadows.None;
                lichter++;
            }

        var tuerOrt = new Vector3(xMitte - 4.5f, floorY, zWand);
        var nach = Vector3.forward;
        var tuerModell = TuerModell(raum, "Markt_Ausgangstuer", "wood_door_G", 2.3f, tuerOrt, nach);
        var davor = new GameObject("Markt_Davor").transform;
        davor.SetParent(raum, false);
        davor.SetPositionAndRotation(tuerOrt + nach * 2.2f + Vector3.up * 0.1f, Quaternion.LookRotation(nach));
        var zone = new GameObject("Markt_Ausgang");
        zone.transform.SetParent(raum, false);
        zone.transform.position = tuerOrt + nach * 1.0f + Vector3.up;
        zone.layer = 2;
        var kugel = zone.AddComponent<SphereCollider>();
        kugel.isTrigger = true;
        kugel.radius = 1.6f;
        var innenTuer = zone.AddComponent<Tuer>();
        innenTuer.ziel = aussenDavor;
        innenTuer.raumVerlassen = raum.gameObject;
        innenTuer.hinweis = "[E] Laden verlassen";
        innenTuer.ortsName = "Slum";

        aussenTuer.ziel = davor;
        aussenTuer.raumBetreten = raum.gameObject;
        aussenTuer.ortsName = "Kais Laden";
        aussenTuer.hinweis = "[E] Kais Laden betreten";

        LadenAufraeumen(laden, out var kante);
        var slumSzene = EditorSceneManager.OpenScene(SlumSzene, OpenSceneMode.Additive);
        Physics.SyncTransforms();
        if (!Wandplatz(LadenMitte, 70f, out var wandPunkt, out var wandNormal, out var wandBoden)) throw new System.Exception("Keine Wand fuer Kais Laden gefunden.");
        laden.SetPositionAndRotation(new Vector3(wandPunkt.x, wandBoden, wandPunkt.z) + wandNormal * 0.02f, Quaternion.LookRotation(wandNormal));
        EditorSceneManager.CloseScene(slumSzene, true);
        FassadeUmbauen(laden, kante);
        raum.gameObject.SetActive(false);

        EditorSceneManager.MarkSceneDirty(szene);
        EditorSceneManager.SaveScene(szene);
        AssetDatabase.SaveAssets();
        Debug.Log("Spiel: Supermarkt eingerichtet, " + lichter + " Lichter, Tuer " + (tuerModell != null));
    }

    static readonly Vector3 LadenMitte = new Vector3(-373.5f, 0.1f, -190.3f);

    internal static bool Wandplatz(Vector3 mitte, float radius, out Vector3 punkt, out Vector3 normal, out float bodenY, float von = 30f, float freiMin = 15f, float halb = 0.8f)
    {
        punkt = normal = Vector3.zero;
        bodenY = 0f;
        float beste = float.MinValue;
        for (float gx = -radius; gx <= radius; gx += 3f)
            for (float gz = -radius; gz <= radius; gz += 3f)
            {
                if (!Physics.Raycast(new Vector3(mitte.x + gx, mitte.y + von, mitte.z + gz), Vector3.down, out var g, 60f, ~0, QueryTriggerInteraction.Ignore)) continue;
                if (g.normal.y < 0.9f || Mathf.Abs(g.point.y - mitte.y) > 1f) continue;
                for (int w = 0; w < 360; w += 20)
                {
                    var d = Quaternion.Euler(0f, w, 0f) * Vector3.forward;
                    if (!Physics.Raycast(g.point + Vector3.up * 1.2f, d, out var h, 14f, ~0, QueryTriggerInteraction.Ignore)) continue;
                    if (h.distance < 2f || Mathf.Abs(h.normal.y) > 0.15f) continue;
                    var n = new Vector3(h.normal.x, 0f, h.normal.z).normalized;
                    if (Vector3.Dot(n, -d) < 0.85f) continue;
                    var quer = Vector3.Cross(Vector3.up, n);
                    bool flach = true;
                    foreach (float sx in new[] { -halb, 0f, halb })
                        foreach (float y in new[] { 0.4f, 1.3f, 2.2f, 3.1f })
                        {
                            var q = h.point + n * 0.5f + quer * sx;
                            q.y = g.point.y + y;
                            flach &= Physics.Raycast(q, -n, out var h2, 1f, ~0, QueryTriggerInteraction.Ignore) && Mathf.Abs(h2.distance - 0.5f) < 0.1f;
                        }
                    if (!flach) continue;
                    float frei = 26f;
                    foreach (float y in new[] { 1.3f, 2.6f })
                    {
                        var q = h.point + n * 0.4f;
                        q.y = g.point.y + y;
                        if (Physics.Raycast(q, n, out var h3, 26f, ~0, QueryTriggerInteraction.Ignore)) frei = Mathf.Min(frei, h3.distance);
                    }
                    if (frei < freiMin) continue;
                    var davor = h.point + n * 1.2f;
                    if (!Physics.Raycast(new Vector3(davor.x, g.point.y + 2f, davor.z), Vector3.down, out var gh, 4f, ~0, QueryTriggerInteraction.Ignore) || Mathf.Abs(gh.point.y - g.point.y) > 0.3f) continue;
                    if (Physics.CheckCapsule(gh.point + Vector3.up * 0.45f, gh.point + Vector3.up * 1.7f, 0.4f, ~0, QueryTriggerInteraction.Ignore)) continue;
                    float wert = frei - Vector3.Distance(h.point, mitte) * 0.15f;
                    if (wert <= beste) continue;
                    beste = wert;
                    punkt = h.point;
                    normal = n;
                    bodenY = gh.point.y;
                }
            }
        return beste > float.MinValue;
    }

    static void LadenAufraeumen(Transform laden, out Material kante)
    {
        kante = null;
        foreach (Transform c in laden)
        {
            var r = c.GetComponent<MeshRenderer>();
            if (r != null && kante == null && r.sharedMaterial != null && r.sharedMaterial.name.ToLower().Contains("kante")) kante = r.sharedMaterial;
        }
        if (kante == null)
            foreach (Transform c in laden)
            {
                var r = c.GetComponent<MeshRenderer>();
                if (r != null && r.sharedMaterial != null && !r.sharedMaterial.name.ToLower().Contains("blatt")) { kante = r.sharedMaterial; break; }
            }
        foreach (var c in laden.Cast<Transform>().Where(c => c.GetComponent<MeshRenderer>() != null || c.name.StartsWith("Laden_")).ToArray())
            Object.DestroyImmediate(c.gameObject);
    }

    static void FassadeUmbauen(Transform laden, Material kante)
    {
        const float breite = 0.885f;
        void Rahmen(string name, Vector3 ort, Vector3 groesse)
        {
            var w = GameObject.CreatePrimitive(PrimitiveType.Cube);
            w.name = name;
            w.transform.SetParent(laden, false);
            w.transform.localPosition = ort;
            w.transform.localScale = groesse;
            Object.DestroyImmediate(w.GetComponent<BoxCollider>());
            if (kante != null) w.GetComponent<MeshRenderer>().sharedMaterial = kante;
        }
        Rahmen("Laden_Pfosten_L", new Vector3(-breite / 2f - 0.07f, 1.2f, 0.1f), new Vector3(0.14f, 2.4f, 0.2f));
        Rahmen("Laden_Pfosten_R", new Vector3(breite / 2f + 0.07f, 1.2f, 0.1f), new Vector3(0.14f, 2.4f, 0.2f));
        Rahmen("Laden_Sturz", new Vector3(0f, 2.38f, 0.1f), new Vector3(breite + 0.42f, 0.16f, 0.2f));
        var tuer = TuerModell(laden, "Laden_Tuermodell", "wood_door_G", 2.3f, laden.position, laden.forward);
        var s = new GameObject("Laden_Schild");
        s.transform.SetParent(laden, false);
        s.transform.localPosition = new Vector3(0f, 2.85f, 0.14f);
        s.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
        var text = s.AddComponent<TextMesh>();
        text.text = "KAIS LADEN";
        text.anchor = TextAnchor.MiddleCenter;
        text.alignment = TextAlignment.Center;
        text.characterSize = 0.14f;
        text.fontSize = 64;
        text.fontStyle = FontStyle.Bold;
        text.color = new Color(1f, 0.86f, 0.5f);
        var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        text.font = font;
        s.GetComponent<MeshRenderer>().sharedMaterial = font.material;
        Debug.Log("Spiel: Ladentuer " + laden.position.ToString("F1") + " Blick " + laden.forward.ToString("F2") + " Modell " + (tuer != null));
    }

    static GameObject TuerModell(Transform eltern, string name, string variante, float hoehe, Vector3 grund, Vector3 normal)
    {
        var vorlage = AssetDatabase.LoadAssetAtPath<GameObject>(TuerPfad);
        var inst = (GameObject)PrefabUtility.InstantiatePrefab(vorlage);
        PrefabUtility.UnpackPrefabInstance(inst, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
        var teil = inst.GetComponentsInChildren<MeshRenderer>(true).FirstOrDefault(r => r.name.StartsWith(variante + "_Material"));
        if (teil == null)
        {
            var namen = string.Join(", ", inst.GetComponentsInChildren<MeshRenderer>(true).Select(r => r.name));
            Debug.LogWarning("Spiel: Tuermodell " + variante + " fehlt. Vorhanden: " + namen);
            Object.DestroyImmediate(inst);
            return null;
        }
        var halter = new GameObject(name).transform;
        halter.SetParent(eltern, false);
        halter.position = Vector3.zero;
        halter.rotation = Quaternion.identity;
        var modell = teil.transform;
        modell.SetParent(null, true);
        Object.DestroyImmediate(inst);
        modell.SetParent(halter, true);
        var b = teil.bounds;
        float faktor = hoehe / b.size.y;
        modell.localScale *= faktor;
        b = teil.bounds;
        if (b.size.x < b.size.z) modell.RotateAround(b.center, Vector3.up, 90f);
        b = teil.bounds;
        modell.position += new Vector3(-b.center.x, -b.min.y, -b.center.z);
        b = teil.bounds;
        float tiefe = Mathf.Min(b.size.x, b.size.z);
        var n = new Vector3(normal.x, 0f, normal.z).normalized;
        halter.SetPositionAndRotation(grund + n * (tiefe / 2f - 0.02f), Quaternion.LookRotation(TuerUmdrehen ? -n : n));
        return halter.gameObject;
    }

    static bool Fassade(Vector3 von, List<Vector3> belegt, out Vector3 punkt, out Vector3 normal)
    {
        punkt = normal = Vector3.zero;
        float beste = float.MaxValue;
        var ausgang = new Vector3(von.x, von.y + 1.2f, von.z);
        for (int w = 0; w < 360; w += 10)
        {
            var d = Quaternion.Euler(0f, w, 0f) * Vector3.forward;
            if (!Physics.Raycast(ausgang, d, out var h, 28f, ~0, QueryTriggerInteraction.Ignore)) continue;
            if (h.distance < 3f || Mathf.Abs(h.normal.y) > 0.25f) continue;
            var n = new Vector3(h.normal.x, 0f, h.normal.z).normalized;
            if (Vector3.Dot(n, -d) < 0.7f) continue;
            var quer = Vector3.Cross(Vector3.up, n);
            bool breit = true;
            foreach (float s in new[] { -0.7f, 0.7f })
                foreach (float y in new[] { 0.35f, 1.2f, 2.1f })
                {
                    var q = h.point + n * 0.6f + quer * s;
                    q = new Vector3(q.x, von.y + y, q.z);
                    if (!Physics.Raycast(q, -n, out var h2, 1.2f, ~0, QueryTriggerInteraction.Ignore) || Mathf.Abs(h2.distance - 0.6f) > 0.12f) breit = false;
                }
            if (!breit) continue;
            var davor = h.point + n * 1.0f;
            var grund = new Vector3(davor.x, von.y, davor.z);
            if (!Physics.Raycast(new Vector3(davor.x, von.y + 2f, davor.z), Vector3.down, out var gh, 4f, ~0, QueryTriggerInteraction.Ignore) || Mathf.Abs(gh.point.y - von.y) > 0.6f) continue;
            grund.y = gh.point.y;
            if (Physics.CheckCapsule(grund + Vector3.up * 0.45f, grund + Vector3.up * 1.7f, 0.4f, ~0, QueryTriggerInteraction.Ignore)) continue;
            if (belegt.Any(o => (o - h.point).sqrMagnitude < 36f)) continue;
            float wert = h.distance;
            if (wert >= beste) continue;
            beste = wert;
            punkt = new Vector3(h.point.x, gh.point.y, h.point.z);
            normal = n;
        }
        return beste < float.MaxValue;
    }

    [MenuItem("Spiel/Haustueren einrichten")]
    public static void Haeuser()
    {
        AssetDatabase.Refresh();
        var slum = EditorSceneManager.OpenScene(SlumSzene, OpenSceneMode.Single);
        Physics.SyncTransforms();
        foreach (var alt in slum.GetRootGameObjects().Where(g => g.name == "Haustueren").ToArray()) Object.DestroyImmediate(alt);
        var verw = Object.FindFirstObjectByType<BewohnerVerwaltung>(FindObjectsInactive.Include);
        if (verw == null || verw.heime == null) throw new System.Exception("BewohnerVerwaltung nicht gefunden.");
        var wurzel = new GameObject("Haustueren").transform;
        var ziele = new Vector3[verw.heime.Length];
        var belegt = new List<Vector3>();
        var bericht = new StringBuilder();
        for (int i = 0; i < verw.heime.Length; i++)
        {
            var heim = verw.heime[i];
            if (!Fassade(heim, belegt, out var punkt, out var n))
            {
                bericht.AppendLine("Heim " + i + " " + heim.ToString("F0") + ": keine Wand gefunden");
                continue;
            }
            var tuer = TuerModell(wurzel, "Haustuer_" + i, Varianten[i % Varianten.Length], 2.15f, punkt, n);
            if (tuer == null) continue;
            ziele[i] = punkt + n * 1.1f;
            belegt.Add(punkt);
            bericht.AppendLine("Heim " + i + " " + heim.ToString("F0") + " Tuer " + punkt.ToString("F1") + " Abstand " + Vector3.Distance(heim, punkt).ToString("F1"));
        }
        verw.heimTueren = ziele;
        EditorUtility.SetDirty(verw);
        EditorSceneManager.MarkSceneDirty(slum);
        EditorSceneManager.SaveScene(slum);
        AssetDatabase.SaveAssets();
        Debug.Log("Spiel: Haustueren\n" + bericht + ziele.Count(z => z != Vector3.zero) + " von " + ziele.Length);
    }
}
#endif
