#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

public static class AnlageGaenge
{
    const string Plandatei = "Assets/Spiel/Anlage/Gaenge.json";
    const string Kit = "Assets/SciFi Warehouse Kit/Prefabs/";

    [Serializable]
    class Stueck
    {
        public string art;
        public float drehung;
        public float x;
        public float z;
        public float mx;
        public float mz;
    }

    [Serializable]
    class Kappe
    {
        public float x;
        public float z;
        public bool laengs;
    }

    [Serializable]
    class Gangplan
    {
        public Stueck[] stuecke;
        public Kappe[] kappen;
    }

    static GameObject Vorlage(string pfad)
    {
        var v = AssetDatabase.LoadAssetAtPath<GameObject>(Kit + pfad + ".prefab");
        if (v == null) throw new Exception("Baustein fehlt: " + pfad);
        return v;
    }

    static Bounds Grenzen(GameObject go)
    {
        var rs = go.GetComponentsInChildren<MeshRenderer>(true);
        var b = rs[0].bounds;
        foreach (var r in rs) b.Encapsulate(r.bounds);
        return b;
    }

    static Transform Gruppe(Transform eltern, string name)
    {
        var t = new GameObject(name).transform;
        t.SetParent(eltern, false);
        return t;
    }

    static void Lampe(Transform eltern, Vector3 ort, float weite, float staerke, Color farbe)
    {
        var l = Gruppe(eltern, "Lampe").gameObject.AddComponent<Light>();
        l.transform.position = ort;
        l.type = LightType.Point;
        l.range = weite;
        l.intensity = staerke;
        l.color = farbe;
        l.shadows = LightShadows.None;
    }

    static void Matt(Transform wurzel)
    {
        foreach (var r in wurzel.GetComponentsInChildren<MeshRenderer>(true))
        {
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
        }
    }

    public static void Bauen(Transform raum, Vector3 ursprung)
    {
        var plan = JsonUtility.FromJson<Gangplan>(File.ReadAllText(Plandatei));
        var wurzel = Gruppe(raum, "Gaenge");
        var namen = new Dictionary<string, string> { { "P", "Corridor Passthrough" }, { "C", "Corridor Corner" }, { "T", "Corridor Tee" }, { "X", "Corridor 4-Way" } };
        var vorlagen = namen.ToDictionary(n => n.Key, n => Vorlage("Structures/Corridors/" + n.Value));
        for (int i = 0; i < plan.stuecke.Length; i++)
        {
            var s = plan.stuecke[i];
            var go = Object.Instantiate(vorlagen[s.art], wurzel);
            go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.Euler(0f, vorlagen[s.art].transform.eulerAngles.y + s.drehung, 0f));
            var b = Grenzen(go);
            float gx = Mathf.Round(b.min.x / 6f) * 6f, gz = Mathf.Round(b.min.z / 6f) * 6f;
            go.transform.position = ursprung + new Vector3(s.x - gx, 0f, s.z - gz);
            if (i % 2 == 0) Lampe(wurzel, ursprung + new Vector3(s.mx, 4.1f, s.mz), 11f, 1.7f, i % 6 == 0 ? new Color(1f, 0.72f, 0.45f) : new Color(0.68f, 0.82f, 1f));
        }
        var ende = Vorlage("Structures/Corridors/Corridor Deadend");
        foreach (var k in plan.kappen)
        {
            var go = Object.Instantiate(ende, wurzel);
            go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.Euler(0f, ende.transform.eulerAngles.y + (k.laengs ? 90f : 0f), 0f));
            var b = Grenzen(go);
            go.transform.position = ursprung + new Vector3(k.x - b.center.x, 0f, k.z - b.center.z);
        }
        Matt(wurzel);
        Lager(raum, ursprung);
        Debug.Log("Spiel: Gänge " + plan.stuecke.Length + " Stücke, " + plan.kappen.Length + " Enden.");
    }

    static void Lager(Transform raum, Vector3 ursprung)
    {
        var halle = LagerKitEinrichten.Haelfte(raum.gameObject.scene, raum);
        halle.name = "Lager_Zentrale";
        Transform Teilgruppe(string anfang) => halle.transform.Cast<Transform>().First(t => t.name.StartsWith(anfang));

        var gang = Teilgruppe("Corridors");
        float ende = gang.GetComponentsInChildren<Renderer>().Min(r => r.bounds.min.z);
        foreach (var teil in gang.Cast<Transform>().ToList())
        {
            var rs = teil.GetComponentsInChildren<Renderer>();
            if (rs.Length == 0) continue;
            var b = rs[0].bounds;
            foreach (var r in rs) b.Encapsulate(r.bounds);
            if (Mathf.Abs(b.center.x - 27f) < 5f && b.min.z < ende + 2f && b.size.z < 3f) Object.DestroyImmediate(teil.gameObject);
        }

        var waende = Teilgruppe("Walls");
        Transform tuerwand = null;
        foreach (var teil in waende.GetComponentsInChildren<Transform>(true).Where(t => t != waende).ToList())
        {
            if (teil == null) continue;
            bool tuer = teil.name.StartsWith("Wall Door") && !teil.name.StartsWith("Wall Door 02");
            bool glatt = teil.name.StartsWith("Wall Plain");
            if (!tuer && !glatt) continue;
            var rs = teil.GetComponentsInChildren<Renderer>();
            if (rs.Length == 0) continue;
            var b = rs[0].bounds;
            foreach (var r in rs) b.Encapsulate(r.bounds);
            if (tuer && Mathf.Abs(b.center.x - 33f) < 1f && Mathf.Abs(b.center.z - 12f) < 1f) tuerwand = teil;
            if (glatt && Mathf.Abs(b.center.x - 27f) < 1f && Mathf.Abs(b.center.z - 30f) < 1f && b.min.y < 1f && b.size.x < 7f) Object.DestroyImmediate(teil.gameObject);
        }
        if (tuerwand == null) throw new Exception("Türwand im Lager nicht gefunden.");
        var durchgang = Object.Instantiate(tuerwand.gameObject, tuerwand.parent);
        durchgang.transform.position = tuerwand.position + new Vector3(-6f, 0f, 18f);

        foreach (var r in Teilgruppe("Floors").GetComponentsInChildren<Renderer>(true))
        {
            if (r == null) continue;
            var c = r.bounds.center;
            if (c.x > 23.5f && c.x < 30.5f && c.z > 26.6f && c.z < 30.3f && c.y > 0.02f && c.y < 3.9f) Object.DestroyImmediate(r.gameObject);
        }

        var lichter = halle.GetComponentsInChildren<Light>(true);
        for (int i = 0; i < lichter.Length; i++)
        {
            if (i % 2 == 1) { Object.DestroyImmediate(lichter[i]); continue; }
            lichter[i].shadows = LightShadows.None;
            lichter[i].lightmapBakeType = LightmapBakeType.Realtime;
            lichter[i].range = Mathf.Max(lichter[i].range * 1.5f, 14f);
            lichter[i].intensity = Mathf.Max(lichter[i].intensity, 1.1f);
        }

        halle.transform.SetPositionAndRotation(ursprung + new Vector3(-97.8f, 0f, -27f), Quaternion.Euler(0f, -90f, 0f));
        foreach (var p in new[] { new Vector3(12f, 6f, 8f), new Vector3(12f, 6f, 22f), new Vector3(32f, 6f, 8f), new Vector3(32f, 6f, 22f), new Vector3(52f, 6f, 15f) })
            Lampe(raum, halle.transform.TransformPoint(p), 18f, 1.2f, new Color(0.85f, 0.9f, 1f));
        Matt(halle.transform);
        Fest(halle.transform);
    }

    const string Netzordner = "Assets/Spiel/Anlage/Netze";

    static Mesh Auswahl(Mesh quelle, Func<int, int, int, bool> dabei, string name)
    {
        var netz = Object.Instantiate(quelle);
        netz.name = name;
        for (int u = 0; u < quelle.subMeshCount; u++)
        {
            var alt = quelle.GetTriangles(u);
            var bleibt = new List<int>();
            for (int i = 0; i < alt.Length; i += 3)
                if (dabei(alt[i], alt[i + 1], alt[i + 2])) bleibt.AddRange(new[] { alt[i], alt[i + 1], alt[i + 2] });
            netz.SetTriangles(bleibt, u, false);
        }
        netz.RecalculateBounds();
        if (!AssetDatabase.IsValidFolder(Netzordner)) AssetDatabase.CreateFolder("Assets/Spiel/Anlage", "Netze");
        AssetDatabase.CreateAsset(netz, Netzordner + "/" + name + ".asset");
        return netz;
    }

    public static void Abtrennen(Transform modell, Vector3 ursprung, string von, string name, Bounds bereich)
    {
        var quelle = modell.GetComponentsInChildren<Transform>(true).First(t => t.name == von);
        var filter = quelle.GetComponent<MeshFilter>();
        var netz = filter.sharedMesh;
        var orte = netz.vertices.Select(p => quelle.TransformPoint(p) - ursprung).ToArray();
        var alle = netz.triangles;
        var eltern = new Dictionary<Vector3Int, Vector3Int>();
        Vector3Int Ecke(int i) => Vector3Int.RoundToInt(orte[i] * 500f);
        Vector3Int Wurzel(Vector3Int a)
        {
            if (!eltern.ContainsKey(a)) eltern[a] = a;
            while (eltern[a] != a)
            {
                eltern[a] = eltern[eltern[a]];
                a = eltern[a];
            }
            return a;
        }
        for (int i = 0; i < alle.Length; i += 3)
        {
            var a = Wurzel(Ecke(alle[i]));
            eltern[Wurzel(Ecke(alle[i + 1]))] = a;
            eltern[Wurzel(Ecke(alle[i + 2]))] = a;
        }
        var drin = new Dictionary<Vector3Int, bool>();
        foreach (var i in alle)
        {
            var w = Wurzel(Ecke(i));
            drin[w] = (!drin.TryGetValue(w, out var bisher) || bisher) && bereich.Contains(orte[i]);
        }
        if (!drin.ContainsValue(true)) throw new Exception("Teil nicht gefunden: " + name);
        var blatt = new GameObject(name);
        blatt.transform.SetParent(quelle.parent, false);
        blatt.transform.SetLocalPositionAndRotation(quelle.localPosition, quelle.localRotation);
        blatt.transform.localScale = quelle.localScale;
        blatt.AddComponent<MeshRenderer>().sharedMaterials = quelle.GetComponent<MeshRenderer>().sharedMaterials;
        blatt.AddComponent<MeshFilter>().sharedMesh = Auswahl(netz, (a, b, c) => drin[Wurzel(Ecke(a))], name);
        filter.sharedMesh = Auswahl(netz, (a, b, c) => !drin[Wurzel(Ecke(a))], von + "_Rest");
    }

    public static void Schwellen(Transform modell, Vector3 ursprung, float hoehe)
    {
        foreach (var k in modell.GetComponentsInChildren<MeshCollider>(true).Where(k => k.name.StartsWith("V_Gang")))
        {
            var t = k.transform;
            var netz = k.sharedMesh;
            var orte = netz.vertices.Select(p => t.TransformPoint(p).y - ursprung.y).ToArray();
            k.sharedMesh = Auswahl(netz, (a, b, c) => Mathf.Max(orte[a], orte[b], orte[c]) > hoehe, k.name + "_Kollision");
        }
    }

    public static void Fest(Transform wurzel)
    {
        foreach (var f in wurzel.GetComponentsInChildren<MeshFilter>(true))
            if (f.sharedMesh != null && f.sharedMesh.vertexCount > 0 && f.GetComponent<MeshRenderer>() != null && f.GetComponent<Collider>() == null)
                f.gameObject.AddComponent<MeshCollider>().sharedMesh = f.sharedMesh;
    }

    static bool Grund(Vector3 ort, Transform ausser)
    {
        return Physics.RaycastAll(ort + Vector3.up * 1.5f, Vector3.down, 3f, ~(1 << 2), QueryTriggerInteraction.Ignore)
            .Any(h => !h.collider.transform.IsChildOf(ausser));
    }

    public static int Tore(Transform raum, Material wand)
    {
        var alt = raum.Find("Tore");
        if (alt != null) Object.DestroyImmediate(alt.gameObject);
        var wurzel = Gruppe(raum, "Tore");
        Physics.SyncTransforms();
        var zonen = raum.GetComponentsInChildren<Tuer>(true).Select(t => t.transform.position).ToArray();
        var kisten = AssetDatabase.FindAssets("t:Prefab", new[] { Kit + "Props/Crates Barrels Pallets" }).Select(AssetDatabase.GUIDToAssetPath).OrderBy(p => p).ToArray();
        var zufall = new System.Random(11);
        int anzahl = 0;
        foreach (var r in raum.GetComponentsInChildren<MeshRenderer>(true).Where(r => r.name == "Bay Door").ToArray())
        {
            var b = r.bounds;
            if (zonen.Any(z => new Vector2(z.x - b.center.x, z.z - b.center.z).magnitude < 3.5f && Mathf.Abs(z.y - b.center.y) < 4f)) continue;
            bool quer = b.size.x < b.size.z;
            var n = quer ? Vector3.right : Vector3.forward;
            var fuss = new Vector3(b.center.x, b.min.y + 0.5f, b.center.z);
            bool vorn = Grund(fuss + n * 1.8f, r.transform), hinten = Grund(fuss - n * 1.8f, r.transform);
            if (!vorn && !hinten) continue;
            var innen = vorn ? n : -n;

            var riegel = r.GetComponent<Collider>();
            if (riegel == null) riegel = r.gameObject.AddComponent<BoxCollider>();
            var zone = Gruppe(wurzel, "Tor_" + (++anzahl)).gameObject;
            zone.layer = 2;
            zone.transform.position = new Vector3(b.center.x, b.min.y + 1.3f, b.center.z) + (vorn && hinten ? Vector3.zero : innen * 0.9f);
            var kugel = zone.AddComponent<SphereCollider>();
            kugel.isTrigger = true;
            kugel.radius = 2.8f;
            var tor = zone.AddComponent<AnlageTuer>();
            tor.blatt = r.transform;
            tor.riegel = riegel;
            tor.hub = Mathf.Min(b.size.y - 0.2f, 4.4f);
            tor.aufforderung = "Tor öffnen";

            if (vorn && hinten) continue;
            var aussen = -innen;
            var seite = Vector3.Cross(Vector3.up, aussen);
            float breit = (quer ? b.size.z : b.size.x) + 0.6f, tief = 4.2f, hoch = 5.2f, boden = b.min.y + 0.5f;
            void Block(Vector3 mitte, float quermass, float hochmass, float tiefmass)
            {
                var w = GameObject.CreatePrimitive(PrimitiveType.Cube);
                w.name = "Nische";
                w.transform.SetParent(wurzel, false);
                w.transform.SetPositionAndRotation(mitte, Quaternion.LookRotation(aussen));
                w.transform.localScale = new Vector3(quermass, hochmass, tiefmass);
                w.GetComponent<MeshRenderer>().sharedMaterial = wand;
            }
            var basis = new Vector3(b.center.x, boden, b.center.z);
            var mittig = basis + aussen * (tief / 2f + 0.2f);
            Block(mittig + Vector3.down * 0.2f, breit, 0.4f, tief);
            Block(mittig + Vector3.up * (hoch + 0.2f), breit, 0.4f, tief);
            Block(basis + aussen * (tief + 0.4f) + Vector3.up * (hoch / 2f), breit + 0.8f, hoch, 0.4f);
            foreach (float s in new[] { -1f, 1f }) Block(mittig + seite * s * (breit / 2f + 0.2f) + Vector3.up * (hoch / 2f), 0.4f, hoch, tief);
            for (int i = 0; i < 3 && kisten.Length > 0; i++)
            {
                var ding = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(kisten[zufall.Next(kisten.Length)]), wurzel);
                ding.transform.rotation = Quaternion.Euler(0f, zufall.Next(360), 0f);
                var g = Grenzen(ding);
                var ziel = basis + aussen * (tief - 0.6f) + seite * ((i - 1) * breit * 0.3f);
                ding.transform.position += ziel - new Vector3(g.center.x, g.min.y, g.center.z);
                Fest(ding.transform);
            }
            Lampe(wurzel, basis + aussen * 2f + Vector3.up * 3.6f, 8f, 2.6f, new Color(1f, 0.7f, 0.4f));
        }
        Matt(wurzel);
        return anzahl;
    }
}
#endif
