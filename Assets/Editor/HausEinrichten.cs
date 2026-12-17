#if UNITY_EDITOR
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class HausEinrichten
{
    const string Ordner = "Assets/Spiel/Haus";
    const string Huette = "Assets/Slum/post-apocalyptic__house__dirty__old__wooden.glb";
    const float InnenHoehe = 500f;
    static readonly Vector3 Wohnviertel = new Vector3(-275f, 0f, -175f);

    static readonly Vector3 TuerLokal = new Vector3(2.41f, 0f, 1.39f);
    static readonly Vector3 FlaecheMitte = new Vector3(0.3f, 0f, -3.15f);
    static readonly Vector3 FlaecheHalb = new Vector3(5.9f, 1.6f, 6.1f);

    [MenuItem("Spiel/Haus mit Bett einrichten")]
    static void Menue()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        Bauen();
    }

    public static void Bauen()
    {
        var wege = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
        var start = EditorSceneManager.OpenScene(wege.First(p => p.EndsWith("TEST SCENE.unity")), OpenSceneMode.Single);
        foreach (var name in new[] { "Haus", "Haus_Innen" })
        {
            var alt = start.GetRootGameObjects().FirstOrDefault(g => g.name == name);
            if (alt != null) Object.DestroyImmediate(alt);
        }
        FreundEinrichten.Entfernen(start);
        foreach (var pfad in wege)
            if (pfad != start.path) EditorSceneManager.OpenScene(pfad, OpenSceneMode.Additive);
        Physics.SyncTransforms();

        var spieler = GameObject.FindGameObjectWithTag("Player").transform;
        Platz(Wohnviertel, out Vector3 ort, out Quaternion dreh);
        var aussen = Aussen(ort, dreh, start);
        var innen = Innen(new Vector3(ort.x, InnenHoehe, ort.z), start);

        var draussen = Punkt(aussen.transform, "Vor_der_Tuer", ort + dreh * (TuerLokal + new Vector3(0f, 0.1f, 1.3f)), dreh);
        var tuerBlatt = Grenzen(innen.transform, "Tuer_Blatt");
        var zurMitte = new Vector3(innen.transform.position.x - tuerBlatt.center.x, 0f, innen.transform.position.z - tuerBlatt.center.z);
        zurMitte = Mathf.Abs(zurMitte.x) > Mathf.Abs(zurMitte.z) ? new Vector3(Mathf.Sign(zurMitte.x), 0f, 0f) : new Vector3(0f, 0f, Mathf.Sign(zurMitte.z));
        var drinnen = Punkt(innen.transform, "Hinter_der_Tuer", new Vector3(tuerBlatt.center.x, InnenHoehe + 0.05f, tuerBlatt.center.z) + zurMitte * 1.4f, Quaternion.LookRotation(zurMitte));

        var steuerung = spieler.GetComponent<CharacterController>();
        steuerung.enabled = false;
        spieler.SetPositionAndRotation(draussen.position + Vector3.up * 0.2f, dreh);
        steuerung.enabled = true;

        var staender = start.GetRootGameObjects().FirstOrDefault(g => g.name == "RuestungsStaender");
        if (staender != null)
        {
            var neben = ort + dreh * new Vector3(4.6f, 0f, 2.4f);
            if (Physics.Raycast(neben + Vector3.up * 2f, Vector3.down, out var unten, 6f, ~0, QueryTriggerInteraction.Ignore)) neben.y = unten.point.y;
            var blick = spieler.position - neben;
            blick.y = 0f;
            staender.transform.SetPositionAndRotation(neben, Quaternion.LookRotation(blick));
        }

        var rein = Zone<Haustuer>(aussen.transform, "Eingang", ort + dreh * (TuerLokal + new Vector3(0f, 1f, 0.6f)));
        Kugel(rein.gameObject, 1.2f);
        rein.ziel = drinnen;
        rein.fuehrtHinein = true;
        var raus = Zone<Haustuer>(innen.transform, "Ausgang", new Vector3(tuerBlatt.center.x, InnenHoehe + 1f, tuerBlatt.center.z) + zurMitte * 0.6f);
        Kugel(raus.gameObject, 1.3f);
        raus.ziel = draussen;
        raus.fuehrtHinein = false;

        var matratze = Grenzen(innen.transform, "Bett_Matratze");
        var kissen = Grenzen(innen.transform, "Bett_Kissen");
        var laengs = new Vector3(kissen.center.x - matratze.center.x, 0f, kissen.center.z - matratze.center.z);
        laengs = Mathf.Abs(laengs.x) > Mathf.Abs(laengs.z) ? new Vector3(Mathf.Sign(laengs.x), 0f, 0f) : new Vector3(0f, 0f, Mathf.Sign(laengs.z));
        var seite = Vector3.Cross(Vector3.up, laengs);
        if (Vector3.Dot(seite, innen.transform.position - matratze.center) < 0f) seite = -seite;
        var liege = Punkt(innen.transform, "Liegeplatz", new Vector3(matratze.center.x, matratze.max.y + 0.02f, matratze.center.z) - laengs * 0.3f - Vector3.Cross(Vector3.up, -laengs) * 0.35f, Quaternion.LookRotation(-laengs));
        var auf = Punkt(innen.transform, "Aufstehplatz", new Vector3(matratze.center.x, InnenHoehe + 0.05f, matratze.center.z) + seite * 1.35f, Quaternion.LookRotation(seite));
        var bett = Zone<Bett>(innen.transform, "Schlafplatz", matratze.center);
        var feld = bett.gameObject.AddComponent<BoxCollider>();
        feld.isTrigger = true;
        feld.size = new Vector3(Mathf.Abs(laengs.x) > 0.5f ? 2.6f : 2.8f, 1.6f, Mathf.Abs(laengs.z) > 0.5f ? 2.6f : 2.8f);
        bett.liegeplatz = liege;
        bett.aufstehplatz = auf;

        var marke = draussen.gameObject.AddComponent<KartenZiel>();
        marke.titel = "Zuhause";
        marke.farbe = new Color(1f, 0.85f, 0.35f);
        marke.haus = true;
        innen.AddComponent<HausInnen>();

        var tisch = Grenzen(innen.transform, "Tisch_Platte").center;
        var platz = Punkt(innen.transform, "Freundplatz", new Vector3(tisch.x, InnenHoehe + 0.05f, tisch.z) - zurMitte * 1.7f, Quaternion.LookRotation(zurMitte));
        var stelle = ort + dreh * new Vector3(-1.2f, 0f, 3.6f);
        if (Physics.Raycast(stelle + Vector3.up * 2f, Vector3.down, out var grund, 6f, ~0, QueryTriggerInteraction.Ignore)) stelle.y = grund.point.y;
        FreundEinrichten.Setzen(start, stelle + Vector3.up * 0.05f, dreh, draussen, platz);

        EditorSceneManager.MarkSceneDirty(start);
        EditorSceneManager.SaveScene(start);
        AssetDatabase.SaveAssets();
        Debug.Log("Spiel: Haus bei " + ort.ToString("F1") + ", " + Vector3.Distance(ort, spieler.position).ToString("F0") + " m vom Start.");
    }

    static bool Wohnboden(Vector3 punkt)
    {
        return Physics.Raycast(punkt + Vector3.up * 3f, Vector3.down, out var h, 8f, ~0, QueryTriggerInteraction.Ignore) && h.collider.name == "Boden";
    }

    static void Platz(Vector3 spieler, out Vector3 ort, out Quaternion dreh)
    {
        var teile = Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None)
            .Where(r => r is MeshRenderer || r is SkinnedMeshRenderer)
            .Select(r => r.bounds)
            .Where(b => Mathf.Max(b.size.x, b.size.z) < 80f && Vector3.Distance(b.center, spieler) < 220f)
            .ToArray();
        float besterWert = float.MaxValue;
        ort = spieler;
        dreh = Quaternion.identity;
        bool gefunden = false;
        for (float weite = 0f; weite <= 100f; weite += 3f)
        {
            for (int w = 0; w < 360; w += 8)
            {
                var p = spieler + Quaternion.Euler(0f, w, 0f) * Vector3.forward * weite;
                if (!Physics.Raycast(p + Vector3.up * 30f, Vector3.down, out var boden, 60f, ~0, QueryTriggerInteraction.Ignore)) continue;
                p.y = boden.point.y;
                if (Mathf.Abs(p.y - spieler.y) > 1.5f) continue;
                for (int gier = 0; gier < 4; gier++)
                {
                    var r = Quaternion.Euler(0f, gier * 90f, 0f);
                    var mitte = p + r * FlaecheMitte + Vector3.up * 2.2f;
                    if (Physics.CheckBox(mitte, FlaecheHalb, r, ~0, QueryTriggerInteraction.Ignore)) continue;
                    var hinten = r * Vector3.back;
                    if (!Physics.Raycast(new Vector3(mitte.x, p.y + 1.5f, mitte.z), hinten, out var wand, FlaecheHalb.z + 3.2f, ~0, QueryTriggerInteraction.Ignore)) continue;
                    if (wand.distance < FlaecheHalb.z || Mathf.Abs(wand.normal.y) > 0.3f) continue;
                    if (wand.collider.bounds.size.y < 5f || wand.collider.bounds.max.y < p.y + 5f) continue;
                    bool hoch = true;
                    foreach (float hy in new[] { 0.5f, 3.2f, 5f })
                        hoch &= Physics.Raycast(new Vector3(mitte.x, p.y + hy, mitte.z), hinten, out var oben, FlaecheHalb.z + 3.6f, ~0, QueryTriggerInteraction.Ignore) && Mathf.Abs(oben.distance - wand.distance) < 0.7f;
                    if (!hoch) continue;
                    var vorn = p + r * new Vector3(0.3f, 2.2f, FlaecheMitte.z + FlaecheHalb.z + 5f);
                    if (Physics.CheckBox(vorn, new Vector3(4.5f, 1.6f, 3.5f), r, ~0, QueryTriggerInteraction.Ignore)) continue;
                    var huelle = new Bounds(mitte, Vector3.zero);
                    foreach (var ecke in new[] { new Vector3(-1, 0, -1), new Vector3(1, 0, -1), new Vector3(-1, 0, 1), new Vector3(1, 0, 1) })
                        huelle.Encapsulate(mitte + r * Vector3.Scale(ecke, FlaecheHalb));
                    huelle.Expand(new Vector3(0f, FlaecheHalb.y * 2f, 0f));
                    if (teile.Any(b => b.Intersects(huelle) && b.max.y > p.y + 0.6f)) continue;
                    bool eben = true;
                    foreach (var ecke in new[] { new Vector3(-5, 0, -6), new Vector3(5, 0, -6), new Vector3(-5, 0, 6), new Vector3(5, 0, 6) })
                    {
                        var q = mitte + r * ecke;
                        eben &= Physics.Raycast(new Vector3(q.x, p.y + 3f, q.z), Vector3.down, out var h, 8f, ~0, QueryTriggerInteraction.Ignore) && Mathf.Abs(h.point.y - p.y) < 0.35f;
                    }
                    if (!eben) continue;
                    bool abseits = true;
                    for (float lx = -8f; lx <= 8f; lx += 4f)
                        for (float lz = -9f; lz <= 12f; lz += 3f)
                            abseits &= Wohnboden(p + r * new Vector3(lx, 0f, FlaecheMitte.z + lz));
                    if (!abseits) continue;
                    float wert = weite + (wand.distance - FlaecheHalb.z) * 4f;
                    if (wert >= besterWert) continue;
                    besterWert = wert;
                    ort = p;
                    dreh = r;
                    gefunden = true;
                }
            }
            if (gefunden && weite > besterWert + 6f) break;
        }
        if (!gefunden) throw new System.Exception("Kein freier Platz für das Haus gefunden.");
        Debug.Log("Spiel: Hausplatz " + ort.ToString("F1") + ", Wert " + besterWert.ToString("F1"));
    }

    static GameObject Aussen(Vector3 ort, Quaternion dreh, UnityEngine.SceneManagement.Scene szene)
    {
        var wurzel = new GameObject("Haus");
        UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(wurzel, szene);
        var huette = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(Huette), szene);
        huette.transform.SetParent(wurzel.transform, false);
        wurzel.transform.SetPositionAndRotation(ort, dreh);
        foreach (var r in huette.GetComponentsInChildren<Renderer>())
        {
            if (r.sharedMaterials.Any(m => m != null && m.name == "Ground")) { r.enabled = false; continue; }
            var netz = r.GetComponent<MeshFilter>();
            if (netz != null && netz.sharedMesh != null && r.GetComponent<Collider>() == null) r.gameObject.AddComponent<MeshCollider>().sharedMesh = netz.sharedMesh;
            if (r.sharedMaterials.Any(m => m != null && m.name == "Wall"))
            {
                var b = r.localBounds;
                Debug.Log("Spiel: Haus Wand " + wurzel.transform.InverseTransformPoint(r.bounds.center).ToString("F2") + " " + b.size.ToString("F2"));
            }
        }
        return wurzel;
    }

    static Material Stoff(string name)
    {
        string pfad = Ordner + "/" + name + ".mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(pfad);
        if (m != null) return m;
        m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        var bild = AssetDatabase.LoadAssetAtPath<Texture2D>(Ordner + "/" + name + ".jpg");
        if (bild != null)
        {
            m.SetTexture("_BaseMap", bild);
            m.SetColor("_BaseColor", new Color(0.62f, 0.6f, 0.58f));
        }
        m.SetFloat("_Smoothness", 0.1f);
        if (name == "Metall") { m.SetColor("_BaseColor", new Color(0.28f, 0.28f, 0.3f)); m.SetFloat("_Metallic", 0.7f); m.SetFloat("_Smoothness", 0.45f); }
        if (name == "Tuerrot") m.SetColor("_BaseColor", new Color(0.45f, 0.13f, 0.1f));
        if (name == "Kiste") m.SetColor("_BaseColor", new Color(0.3f, 0.36f, 0.2f));
        if (name == "Lampenschirm" || name == "Fenster")
        {
            var farbe = name == "Fenster" ? new Color(0.5f, 0.68f, 0.85f) : new Color(1f, 0.75f, 0.4f);
            m.SetColor("_BaseColor", farbe);
            m.SetColor("_EmissionColor", farbe * (name == "Fenster" ? 0.8f : 1.6f));
            m.EnableKeyword("_EMISSION");
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
        }
        AssetDatabase.CreateAsset(m, pfad);
        return m;
    }

    static GameObject Innen(Vector3 ort, UnityEngine.SceneManagement.Scene szene)
    {
        var wurzel = new GameObject("Haus_Innen");
        UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(wurzel, szene);
        wurzel.transform.position = ort;
        var raum = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(Ordner + "/Innenraum.fbx"), szene);
        raum.transform.SetParent(wurzel.transform, false);
        foreach (var r in raum.GetComponentsInChildren<MeshRenderer>())
        {
            r.sharedMaterials = r.sharedMaterials.Select(m => Stoff(m.name.Split(' ')[0])).ToArray();
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            if (!r.name.StartsWith("Flach") && !r.name.StartsWith("Deko") && !r.name.StartsWith("Regal_Ding"))
                r.gameObject.AddComponent<MeshCollider>().sharedMesh = r.GetComponent<MeshFilter>().sharedMesh;
        }
        Licht(wurzel.transform, "Deckenlicht", new Vector3(0f, 2.9f, 0f), 4f, 9f, new Color(1f, 0.86f, 0.66f));
        var lampe = Grenzen(wurzel.transform, "Lampe_Schirm").center;
        Licht(wurzel.transform, "Nachtlicht", wurzel.transform.InverseTransformPoint(lampe) + Vector3.up * 0.25f, 1f, 4f, new Color(1f, 0.7f, 0.4f));
        return wurzel;
    }

    static void Licht(Transform eltern, string name, Vector3 ort, float staerke, float weite, Color farbe)
    {
        var l = new GameObject(name).AddComponent<Light>();
        l.transform.SetParent(eltern, false);
        l.transform.localPosition = ort;
        l.type = LightType.Point;
        l.intensity = staerke;
        l.range = weite;
        l.color = farbe;
        l.shadows = LightShadows.None;
    }

    static Bounds Grenzen(Transform wurzel, string name)
    {
        return wurzel.GetComponentsInChildren<MeshRenderer>().First(r => r.name == name).bounds;
    }

    static Transform Punkt(Transform eltern, string name, Vector3 ort, Quaternion dreh)
    {
        var t = new GameObject(name).transform;
        t.SetParent(eltern, false);
        t.SetPositionAndRotation(ort, dreh);
        return t;
    }

    static T Zone<T>(Transform eltern, string name, Vector3 ort) where T : InteraktionsZone
    {
        var t = Punkt(eltern, name, ort, Quaternion.identity);
        t.gameObject.layer = 2;
        return t.gameObject.AddComponent<T>();
    }

    static void Kugel(GameObject go, float radius)
    {
        var k = go.AddComponent<SphereCollider>();
        k.isTrigger = true;
        k.radius = radius;
    }
}
#endif
