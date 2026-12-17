#if UNITY_EDITOR
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class LagerKitEinrichten
{
    const string Paket = "Assets/SciFi Warehouse Kit";
    const string Demo = Paket + "/Demo/Scene/SciFi_Warehouse.unity";
    const string Bau = Paket + "/Prefabs/";
    const string Szene = "Assets/Scenes/Labyrinth.unity";
    static readonly Vector3 Suchmitte = new Vector3(-165f, 0.1f, -470f);

    [MenuItem("Spiel/24 Lager 7 einrichten")]
    public static void Einrichten()
    {
        UrpStoffe.Umwandeln(Paket);
        FrauEinrichten.Verkleinern(Paket);

        var szene = EditorSceneManager.OpenScene(Szene, OpenSceneMode.Single);
        var raeume = szene.GetRootGameObjects().SelectMany(o => o.GetComponentsInChildren<Transform>(true)).First(t => t.name == "Innenraeume");
        foreach (var name in new[] { "Raum_Lager7" })
        {
            var alt = raeume.Find(name);
            if (alt != null) Object.DestroyImmediate(alt.gameObject);
        }
        foreach (var o in szene.GetRootGameObjects().Where(o => o.name == "Lager7_Eingang").ToArray()) Object.DestroyImmediate(o);

        float rechts = 0f;
        foreach (var r in raeume.GetComponentsInChildren<Renderer>(true)) rechts = Mathf.Max(rechts, r.bounds.max.x);

        var raum = new GameObject("Raum_Lager7").transform;
        raum.SetParent(raeume, false);
        raum.position = Vector3.zero;
        var a = Haelfte(szene, raum);
        a.name = "Halle_A";

        var gang = a.transform.Find("Corridors");
        float ende = gang.GetComponentsInChildren<Renderer>().Min(r => r.bounds.min.z);
        var stumpf = new Vector3(27f, 0f, ende);
        foreach (var teil in gang.Cast<Transform>().ToList())
        {
            var rs = teil.GetComponentsInChildren<Renderer>();
            if (rs.Length == 0) continue;
            var b = rs[0].bounds;
            foreach (var r in rs) b.Encapsulate(r.bounds);
            if (Mathf.Abs(b.center.x - stumpf.x) < 5f && b.min.z < ende + 2f)
            {
                Debug.Log("Spiel: Gangende " + teil.name + " mass " + b.size.ToString("F1") + " bei " + b.center.ToString("F1"));
                if (b.size.z < 3f) Object.DestroyImmediate(teil.gameObject);
                else stumpf.x = b.center.x;
            }
        }

        stumpf.z = gang.GetComponentsInChildren<Renderer>().Min(r => r.bounds.min.z) + 0.05f;
        var zweite = Object.Instantiate(a, raum);
        zweite.name = "Halle_B";
        zweite.transform.RotateAround(stumpf, Vector3.up, 180f);

        var versatz = new Vector3(rechts + 260f, 1800f, 0f);
        a.transform.position += versatz;
        zweite.transform.position += versatz;
        Vector3 A(float x, float y, float z) => versatz + new Vector3(x, y, z);
        Vector3 B(float x, float y, float z) => versatz + stumpf + Quaternion.Euler(0f, 180f, 0f) * (new Vector3(x, y, z) - stumpf);

        foreach (var r in raum.GetComponentsInChildren<Renderer>(true))
        {
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
        }
        foreach (var halle in new[] { a, zweite })
        {
            var lichter = halle.GetComponentsInChildren<Light>(true);
            for (int i = 0; i < lichter.Length; i++)
            {
                if (i % 2 == 1) { Object.DestroyImmediate(lichter[i]); continue; }
                lichter[i].shadows = LightShadows.None;
                lichter[i].lightmapBakeType = LightmapBakeType.Realtime;
                lichter[i].range = Mathf.Max(lichter[i].range * 1.5f, 14f);
                lichter[i].intensity = Mathf.Max(lichter[i].intensity, 1.1f);
            }
        }
        foreach (var p in new[] { A(12f, 6f, 8f), A(12f, 6f, 22f), A(32f, 6f, 8f), A(32f, 6f, 22f), B(12f, 6f, 8f), B(12f, 6f, 22f), B(32f, 6f, 8f), B(32f, 6f, 22f) })
            Lampe(raum, p, 18f, 1.1f, new Color(0.85f, 0.9f, 1f));

        var innen = Punkt(raum, "Lager7_Davor", A(3.8f, 0.15f, 15f), Quaternion.LookRotation(Vector3.right));
        var ausgang = Zone(raum, "Lager7_Ausgang", A(1.4f, 1.1f, 15f), 2f);

        var kiste = Teil("Props/Crates Barrels Pallets", "Crate", raum);
        kiste.name = "Lager7_Kiste";
        Setzen(kiste, B(6f, 0f, 24f), Quaternion.Euler(0f, 30f, 0f));
        var suchen = Zone(raum, "Lager7_Suchen", B(6f, 1f, 24f), 2.6f).AddComponent<StoryZone>();
        suchen.aufforderung = "Kiste durchsuchen";
        Lampe(raum, B(6f, 2.6f, 24f), 7f, 4f, new Color(1f, 0.65f, 0.25f));
        var ereignis = raum.gameObject.AddComponent<LagerSieben>();
        ereignis.kiste = suchen;

        Physics.SyncTransforms();
        if (!LadenEinrichten.Wandplatz(Suchmitte, 100f, out var punkt, out var normal, out var boden, 30f, 14f, 7f)
            && !LadenEinrichten.Wandplatz(Suchmitte, 160f, out punkt, out normal, out boden, 30f, 10f, 3f))
            throw new System.Exception("Keine Hauswand fuer Lager 7 gefunden.");
        punkt.y = boden;
        var eingang = new GameObject("Lager7_Eingang").transform;
        SceneManager.MoveGameObjectToScene(eingang.gameObject, szene);
        eingang.SetPositionAndRotation(punkt, Quaternion.LookRotation(normal));
        Fassade(eingang, punkt, normal);

        var aussen = Punkt(eingang, "Davor", punkt + normal * 3.4f + Vector3.up * 0.15f, Quaternion.LookRotation(normal));
        var tuerAussen = Zone(eingang, "Lager7_Tuer", punkt + normal * 2f + Vector3.up, 2.4f).AddComponent<Tuer>();
        tuerAussen.ziel = innen;
        tuerAussen.raumBetreten = raum.gameObject;
        tuerAussen.hinweis = "[E] Lager 7 betreten";
        tuerAussen.ortsName = "Lager 7";
        var tuerInnen = ausgang.AddComponent<Tuer>();
        tuerInnen.ziel = aussen;
        tuerInnen.raumVerlassen = raum.gameObject;
        tuerInnen.hinweis = "[E] Lager verlassen";
        tuerInnen.ortsName = "Moderne Stadt";

        var marke = eingang.gameObject.AddComponent<KartenZiel>();
        marke.titel = "Lager 7";
        marke.farbe = new Color(1f, 0.6f, 0.15f);

        AnlageGaenge.Fest(raum);
        var wandstoff = AssetDatabase.LoadAssetAtPath<Material>("Assets/Spiel/Anlage/Stoffe/Nische_Wand.mat");
        if (wandstoff != null) AnlageGaenge.Tore(raum, wandstoff);
        raum.gameObject.SetActive(false);
        EditorSceneManager.MarkSceneDirty(szene);
        EditorSceneManager.SaveScene(szene);
        AssetDatabase.SaveAssets();
        long dreiecke = raum.GetComponentsInChildren<MeshFilter>(true).Where(f => f.sharedMesh != null).Sum(f => Enumerable.Range(0, f.sharedMesh.subMeshCount).Sum(i => (long)f.sharedMesh.GetIndexCount(i) / 3));
        Debug.Log("Spiel: Lager 7 bei " + punkt.ToString("F1") + " Normale " + normal.ToString("F2") + " innen " + innen.position.ToString("F1") + " Kiste " + B(6f, 0f, 24f).ToString("F1") + " Dreiecke " + dreiecke + " Lichter " + raum.GetComponentsInChildren<Light>(true).Length);
    }

    public static GameObject Haelfte(Scene ziel, Transform raum)
    {
        var halle = new GameObject("Halle");
        halle.transform.SetParent(raum, false);
        var demo = EditorSceneManager.OpenScene(Demo, OpenSceneMode.Additive);
        foreach (var wurzel in demo.GetRootGameObjects())
        {
            if (!(wurzel.name.StartsWith("Floors") || wurzel.name == "Walls" || wurzel.name == "Ceilings" || wurzel.name == "Corridors")) continue;
            var kopie = Object.Instantiate(wurzel);
            kopie.name = wurzel.name;
            SceneManager.MoveGameObjectToScene(kopie, ziel);
            kopie.transform.SetParent(halle.transform, true);
        }
        EditorSceneManager.CloseScene(demo, true);
        foreach (var k in halle.GetComponentsInChildren<MonoBehaviour>(true))
            if (k != null && !(k.GetType().Namespace ?? "").StartsWith("UnityEngine")) Object.DestroyImmediate(k);
        foreach (var k in halle.GetComponentsInChildren<Rigidbody>(true)) Object.DestroyImmediate(k);
        foreach (var k in halle.GetComponentsInChildren<AudioSource>(true)) Object.DestroyImmediate(k);
        foreach (var k in halle.GetComponentsInChildren<ReflectionProbe>(true)) Object.DestroyImmediate(k.gameObject);
        foreach (var k in halle.GetComponentsInChildren<Camera>(true)) Object.DestroyImmediate(k.gameObject);
        return halle;
    }

    static void Fassade(Transform eingang, Vector3 punkt, Vector3 normal)
    {
        var dreh = Quaternion.LookRotation(normal) * Quaternion.Euler(0f, -90f, 0f);
        var quer = Vector3.Cross(Vector3.up, normal);
        var namen = new[] { "Wall Window", "Wall BayDoor", "Wall Window" };
        for (int i = 0; i < namen.Length; i++)
        {
            var wand = Teil("Structures/Walls", namen[i], eingang);
            Setzen(wand, punkt + quer * ((i - 1) * 6f) + normal * (i == 1 ? 0.7f : 0.3f), dreh);
        }
        foreach (float seite in new[] { -9.2f, -3.1f, 3.1f, 9.2f })
        {
            var stuetze = Teil("Structures/Pillars and Beams", "Wall Support", eingang);
            Setzen(stuetze, punkt + quer * seite + normal * 0.9f, dreh);
        }
        var kisten = AssetDatabase.FindAssets("t:Prefab", new[] { Bau + "Props/Crates Barrels Pallets" }).Select(AssetDatabase.GUIDToAssetPath).OrderBy(p => p).ToArray();
        var zufall = new System.Random(7);
        foreach (var lage in new[] { new Vector2(-7.6f, 2.2f), new Vector2(-6f, 2.9f), new Vector2(6.4f, 2.3f), new Vector2(8f, 3.1f) })
        {
            var ding = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(kisten[zufall.Next(kisten.Length)]), eingang.gameObject.scene);
            ding.transform.SetParent(eingang, true);
            Setzen(ding, punkt + quer * lage.x + normal * lage.y, Quaternion.Euler(0f, zufall.Next(360), 0f));
        }

        var schrift = new GameObject("Schild").AddComponent<TextMesh>();
        schrift.transform.SetParent(eingang, false);
        schrift.transform.SetPositionAndRotation(punkt + normal * 1.55f + Vector3.up * 7.4f, Quaternion.LookRotation(-normal));
        schrift.text = "LAGER 7";
        schrift.anchor = TextAnchor.MiddleCenter;
        schrift.fontSize = 120;
        schrift.characterSize = 0.13f;
        schrift.fontStyle = FontStyle.Bold;
        schrift.color = new Color(1f, 0.62f, 0.15f);
        var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        schrift.font = font;
        schrift.GetComponent<MeshRenderer>().sharedMaterial = font.material;
        Lampe(eingang, punkt + normal * 3f + Vector3.up * 5.5f, 12f, 5f, new Color(1f, 0.6f, 0.2f));
    }

    static GameObject Teil(string ordner, string name, Transform eltern)
    {
        var pfade = AssetDatabase.FindAssets("t:Prefab", new[] { Bau + ordner }).Select(AssetDatabase.GUIDToAssetPath).OrderBy(p => p).ToList();
        var pfad = pfade.FirstOrDefault(p => System.IO.Path.GetFileNameWithoutExtension(p) == name) ?? pfade.First(p => System.IO.Path.GetFileNameWithoutExtension(p).StartsWith(name));
        var go = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(pfad), eltern.gameObject.scene);
        go.transform.SetParent(eltern, true);
        return go;
    }

    static void Setzen(GameObject go, Vector3 boden, Quaternion dreh)
    {
        go.transform.rotation = dreh;
        var rs = go.GetComponentsInChildren<Renderer>();
        var b = rs[0].bounds;
        foreach (var r in rs) b.Encapsulate(r.bounds);
        go.transform.position += boden - new Vector3(b.center.x, b.min.y, b.center.z);
    }

    static Transform Punkt(Transform eltern, string name, Vector3 ort, Quaternion dreh)
    {
        var p = new GameObject(name).transform;
        p.SetParent(eltern, false);
        p.SetPositionAndRotation(ort, dreh);
        return p;
    }

    static GameObject Zone(Transform eltern, string name, Vector3 ort, float radius)
    {
        var go = new GameObject(name);
        go.transform.SetParent(eltern, false);
        go.transform.position = ort;
        go.layer = 2;
        var kugel = go.AddComponent<SphereCollider>();
        kugel.isTrigger = true;
        kugel.radius = radius;
        return go;
    }

    static void Lampe(Transform eltern, Vector3 ort, float weite, float staerke, Color farbe)
    {
        var l = new GameObject("Lager7_Licht").AddComponent<Light>();
        l.transform.SetParent(eltern, false);
        l.transform.position = ort;
        l.type = LightType.Point;
        l.range = weite;
        l.intensity = staerke;
        l.color = farbe;
        l.shadows = LightShadows.None;
    }
}
#endif
