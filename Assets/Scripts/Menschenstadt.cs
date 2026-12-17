using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

public class Menschenstadt : MonoBehaviour
{
    const float Raster = 96f;

    public static Menschenstadt Aktiv { get; private set; }
    public static Texture KartenBild => Aktiv != null ? Aktiv.karte : null;

    class Zelle
    {
        public Vector3 mitte;
        public Transform wurzel;
        public GameObject nah;
        public readonly List<StadtPlan.Haus> haeuser = new List<StadtPlan.Haus>();
        public readonly List<StadtPlan.Viereck> boden = new List<StadtPlan.Viereck>();
        public readonly List<StadtPlan.Viereck> mauern = new List<StadtPlan.Viereck>();
        public readonly List<StadtPlan.Stueck> klein = new List<StadtPlan.Stueck>();
        public readonly List<StadtPlan.Aufkleber> aufkleber = new List<StadtPlan.Aufkleber>();
    }

    class Bauer
    {
        readonly List<Vector3> punkte = new List<Vector3>();
        readonly List<Vector2> bilder = new List<Vector2>();
        readonly SortedDictionary<Stoffart, List<int>> flaechen = new SortedDictionary<Stoffart, List<int>>();

        List<int> Liste(Stoffart s)
        {
            if (!flaechen.TryGetValue(s, out var l)) flaechen[s] = l = new List<int>();
            return l;
        }

        public void Viereck(Stoffart s, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector2 ua, Vector2 ub, Vector2 uc, Vector2 ud)
        {
            int n = punkte.Count;
            punkte.Add(a); punkte.Add(b); punkte.Add(c); punkte.Add(d);
            bilder.Add(ua); bilder.Add(ub); bilder.Add(uc); bilder.Add(ud);
            var l = Liste(s);
            l.Add(n); l.Add(n + 1); l.Add(n + 2); l.Add(n); l.Add(n + 2); l.Add(n + 3);
        }

        public void Rechteck(Stoffart s, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Rect uv)
        {
            Viereck(s, a, b, c, d, new Vector2(uv.xMin, uv.yMin), new Vector2(uv.xMin, uv.yMax), new Vector2(uv.xMax, uv.yMax), new Vector2(uv.xMax, uv.yMin));
        }

        public void Dreieck(Stoffart s, Vector3 a, Vector3 b, Vector3 c)
        {
            int n = punkte.Count;
            punkte.Add(a); punkte.Add(b); punkte.Add(c);
            bilder.Add(new Vector2(0.01f, 0.06f)); bilder.Add(new Vector2(0.035f, 0.1f)); bilder.Add(new Vector2(0.06f, 0.06f));
            var l = Liste(s);
            l.Add(n); l.Add(n + 1); l.Add(n + 2);
        }

        public bool Leer => punkte.Count == 0;

        public GameObject Fertig(string name, Transform eltern, Material[] stoffe, bool fest, bool schatten, List<Mesh> netze)
        {
            var netz = new Mesh { name = name, indexFormat = punkte.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
            netz.SetVertices(punkte);
            netz.SetUVs(0, bilder);
            netz.subMeshCount = flaechen.Count;
            var mats = new Material[flaechen.Count];
            int i = 0;
            foreach (var paar in flaechen)
            {
                netz.SetTriangles(paar.Value, i);
                mats[i] = stoffe[(int)paar.Key];
                i++;
            }
            netz.RecalculateNormals();
            netz.RecalculateBounds();
            netze.Add(netz);
            var g = new GameObject(name);
            g.transform.SetParent(eltern, false);
            g.AddComponent<MeshFilter>().sharedMesh = netz;
            var z = g.AddComponent<MeshRenderer>();
            z.sharedMaterials = mats;
            z.shadowCastingMode = schatten ? ShadowCastingMode.On : ShadowCastingMode.Off;
            if (fest) g.AddComponent<MeshCollider>().sharedMesh = netz;
            return g;
        }
    }

    StadtDaten daten;
    readonly Dictionary<string, StadtDaten.Baustein> bausteine = new Dictionary<string, StadtDaten.Baustein>();
    readonly Dictionary<Vector2Int, Zelle> zellen = new Dictionary<Vector2Int, Zelle>();
    readonly List<Mesh> netze = new List<Mesh>();
    Texture2D karte;
    float takt;

    public int Haeuser { get; private set; }
    public int Stuecke { get; private set; }
    public int Knoten { get; private set; }
    public StadtPlan Plan { get; private set; }

    public static bool Vorhanden => Resources.Load<StadtDaten>("Menschenstadt") != null;

    public static Menschenstadt Bauen()
    {
        var daten = Resources.Load<StadtDaten>("Menschenstadt");
        if (daten == null)
        {
            Debug.LogWarning("Menschenstadt: Daten fehlen. Im Menü Spiel > 25 Menschenstadt bauen wählen.");
            return null;
        }
        var stadt = new GameObject("Menschenstadt").AddComponent<Menschenstadt>();
        stadt.daten = daten;
        Aktiv = stadt;
        stadt.Errichten();
        return stadt;
    }

    void Errichten()
    {
        foreach (var b in daten.bausteine) bausteine[b.name] = b;
        Plan = new StadtPlan(daten);
        Tuerme();
        TreppenFreilegen();
        foreach (var h in Plan.haeuser) Bei(h.ort).haeuser.Add(h);
        foreach (var v in Plan.boden) Bei((v.a + v.c) * 0.5f).boden.Add(v);
        foreach (var v in Plan.mauern) Bei((v.a + v.c) * 0.5f).mauern.Add(v);
        foreach (var a in Plan.aufkleber) Bei(a.ort).aufkleber.Add(a);

        var gross = new GameObject("Grosses").transform;
        gross.SetParent(transform, false);
        foreach (var s in Plan.stuecke)
        {
            if (!bausteine.TryGetValue(s.name, out var b)) continue;
            var m = b.mass * s.groesse;
            if (m.y > 4.5f || Mathf.Max(m.x, m.z) > 6.5f) Stellen(s, gross);
            else Bei(s.ort).klein.Add(s);
        }
        foreach (var z in zellen.Values) Grundbau(z);
        foreach (var k in Plan.klaenge)
        {
            var g = Instantiate(daten.klaenge[k.klang], transform);
            g.transform.position = k.ort;
        }
        Haeuser = Plan.haeuser.Count;
        Stuecke = Plan.stuecke.Count;
    }

    Zelle Bei(Vector3 p)
    {
        var k = new Vector2Int(Mathf.FloorToInt(p.x / Raster), Mathf.FloorToInt(p.z / Raster));
        if (zellen.TryGetValue(k, out var z)) return z;
        z = new Zelle { mitte = new Vector3((k.x + 0.5f) * Raster, 0f, (k.y + 0.5f) * Raster) };
        z.wurzel = new GameObject("Zelle_" + k.x + "_" + k.y).transform;
        z.wurzel.SetParent(transform, false);
        zellen[k] = z;
        return z;
    }

    void Stellen(StadtPlan.Stueck s, Transform eltern)
    {
        var b = bausteine[s.name];
        var g = Instantiate(b.vorlage, eltern);
        g.name = s.name;
        g.transform.SetPositionAndRotation(s.ort, Quaternion.Euler(0f, s.dreh, 0f));
        if (s.groesse != 1f) g.transform.localScale = Vector3.one * s.groesse;
    }

    static float Kachel(Stoffart s)
    {
        switch (s)
        {
            case Stoffart.Pflaster: return 4f;
            case Stoffart.Platten: return 5f;
            case Stoffart.Asphalt: return 6f;
            case Stoffart.Gras: return 5f;
            default: return 3f;
        }
    }

    void Grundbau(Zelle z)
    {
        var boden = new Bauer();
        foreach (var v in z.boden)
        {
            float k = Kachel(v.stoff);
            Vector2 U(Vector3 p) => new Vector2((p.x - z.mitte.x) / k, (p.z - z.mitte.z) / k);
            boden.Viereck(v.stoff, v.a, v.b, v.c, v.d, U(v.a), U(v.b), U(v.c), U(v.d));
        }
        if (!boden.Leer) boden.Fertig("Boden", z.wurzel, daten.stoffe, true, false, netze);

        var bau = new Bauer();
        foreach (var h in z.haeuser) Haus(bau, h);
        foreach (var v in z.mauern)
        {
            float breit = (v.d - v.a).magnitude, hoch = (v.b - v.a).magnitude;
            float k = v.stoff == Stoffart.Stein ? 3f : 1.6f;
            bau.Rechteck(v.stoff, v.a, v.b, v.c, v.d, new Rect(0f, 0f, breit / k, hoch / k));
        }
        if (!bau.Leer) bau.Fertig("Haeuser", z.wurzel, daten.stoffe, true, true, netze);
    }

    void Tuerme()
    {
        foreach (var t in FindObjectsByType<Hochhaus>(FindObjectsSortMode.InstanceID))
        {
            if (t.slums != null) t.slums.SetActive(false);
            if (t.stadt != null) t.stadt.SetActive(true);
            Vector3 x = t.transform.right * (t.halb.x + 2.5f), z = t.transform.forward * (t.halb.y + 2.5f);
            var m = new Vector3(t.transform.position.x, StadtRegel.Boden - 0.01f, t.transform.position.z);
            Plan.boden.Add(new StadtPlan.Viereck { stoff = Stoffart.Pflaster, a = m - x - z, b = m - x + z, c = m + x + z, d = m + x - z });
            if (string.IsNullOrEmpty(t.baustein)) continue;
            var ort = t.transform.position - t.transform.rotation * new Vector3(t.versatz.x, 0f, t.versatz.y);
            ort.y = StadtRegel.Boden;
            Plan.stuecke.Add(new StadtPlan.Stueck { name = t.baustein, ort = ort, dreh = t.transform.eulerAngles.y, groesse = t.groesse });
        }
    }

    void TreppenFreilegen()
    {
        foreach (var rampe in FindObjectsByType<BoxCollider>(FindObjectsSortMode.None))
        {
            var halter = rampe.transform.parent;
            if (rampe.name != "Rampe" || halter == null || halter.name != "Aufgang") continue;
            var vorn = Vector3.ProjectOnPlane(rampe.transform.forward, Vector3.up);
            float lang = vorn.magnitude * rampe.size.z * 0.5f + 0.2f, breit = rampe.size.x * 0.5f;
            vorn.Normalize();
            Ausschneiden(rampe.transform.position, Vector3.Cross(Vector3.up, vorn), breit, vorn, lang);
        }
    }

    void Ausschneiden(Vector3 mitte, Vector3 quer, float breit, Vector3 vorn, float lang)
    {
        var achsen = new[] { quer, -quer, vorn, -vorn };
        var halb = new[] { breit, breit, lang, lang };
        float weit = breit + lang;
        var neu = new List<StadtPlan.Viereck>(Plan.boden.Count);
        foreach (var v in Plan.boden)
        {
            if (Mathf.Min(v.a.x, v.b.x, v.c.x, v.d.x) > mitte.x + weit || Mathf.Max(v.a.x, v.b.x, v.c.x, v.d.x) < mitte.x - weit
                || Mathf.Min(v.a.z, v.b.z, v.c.z, v.d.z) > mitte.z + weit || Mathf.Max(v.a.z, v.b.z, v.c.z, v.d.z) < mitte.z - weit)
            {
                neu.Add(v);
                continue;
            }
            var rest = new List<Vector3> { v.a, v.b, v.c, v.d };
            var stuecke = new List<List<Vector3>>();
            for (int i = 0; i < 4 && rest.Count >= 3; i++)
            {
                var aussen = Teil(rest, mitte, achsen[i], halb[i], true);
                if (aussen.Count >= 3) stuecke.Add(aussen);
                rest = Teil(rest, mitte, achsen[i], halb[i], false);
            }
            if (rest.Count < 3)
            {
                neu.Add(v);
                continue;
            }
            foreach (var s in stuecke)
                for (int i = 1; i + 1 < s.Count; i += 2)
                    neu.Add(new StadtPlan.Viereck { stoff = v.stoff, a = s[0], b = s[i], c = s[i + 1], d = s[Mathf.Min(i + 2, s.Count - 1)] });
        }
        Plan.boden.Clear();
        Plan.boden.AddRange(neu);
    }

    static List<Vector3> Teil(List<Vector3> ecken, Vector3 mitte, Vector3 achse, float halb, bool aussen)
    {
        var aus = new List<Vector3>();
        float Weite(Vector3 p) => ((p.x - mitte.x) * achse.x + (p.z - mitte.z) * achse.z - halb) * (aussen ? 1f : -1f);
        for (int i = 0; i < ecken.Count; i++)
        {
            Vector3 a = ecken[i], b = ecken[(i + 1) % ecken.Count];
            float wa = Weite(a), wb = Weite(b);
            if (wa >= 0f) aus.Add(a);
            if (wa * wb < 0f) aus.Add(Vector3.Lerp(a, b, wa / (wa - wb)));
        }
        return aus;
    }

    static void Haus(Bauer bau, StadtPlan.Haus h)
    {
        var lage = Quaternion.Euler(0f, h.dreh, 0f);
        Vector3 E(float x, float y, float z) => h.ort + lage * new Vector3(x, y, z);
        float hx = h.breit * 0.5f, hz = h.tief * 0.5f;
        float eg = 3.4f, oben = eg + (h.etagen - 1) * 3f;

        void Wand(float lx, float lz, float rx, float rz, float breit, int versatz)
        {
            int felder = Mathf.Max(1, Mathf.RoundToInt(breit / 3.2f));
            float u0 = (h.lageU + versatz) * 0.25f, u1 = u0 + felder * 0.25f;
            bau.Rechteck(Stoffart.Erdgeschoss, E(lx, 0f, lz), E(lx, eg, lz), E(rx, eg, rz), E(rx, 0f, rz), new Rect(u0, 0f, u1 - u0, 1f));
            float v0 = h.lageV * 0.25f;
            bau.Rechteck(h.wand, E(lx, eg, lz), E(lx, oben, lz), E(rx, oben, rz), E(rx, eg, rz), new Rect(u0, v0, u1 - u0, (h.etagen - 1) * 0.25f));
        }

        Wand(hx, hz, -hx, hz, h.breit, 0);
        Wand(-hx, -hz, hx, -hz, h.breit, 1);
        Wand(-hx, hz, -hx, -hz, h.tief, 2);
        Wand(hx, -hz, hx, hz, h.tief, 3);

        if (h.flach)
        {
            bau.Rechteck(Stoffart.Stein, E(-hx, oben, -hz), E(-hx, oben, hz), E(hx, oben, hz), E(hx, oben, -hz), new Rect(0f, 0f, h.tief / 3f, h.breit / 3f));
            return;
        }

        bool laengs = h.breit >= h.tief;
        var dach = laengs ? lage : lage * Quaternion.Euler(0f, 90f, 0f);
        Vector3 D(float x, float y, float z) => h.ort + dach * new Vector3(x, y, z);
        float a = (laengs ? h.breit : h.tief) * 0.5f, b = (laengs ? h.tief : h.breit) * 0.5f;
        float first = oben + b * 0.72f, ue = 0.3f, tropf = oben - ue * 0.5f;
        float schraeg = new Vector2(b + ue, first - tropf).magnitude;
        var uv = new Rect(0f, 0f, (a + ue) * 2f / 3f, schraeg / 3f);
        bau.Rechteck(h.dach, D(a + ue, tropf, b + ue), D(a + ue, first, 0f), D(-a - ue, first, 0f), D(-a - ue, tropf, b + ue), uv);
        bau.Rechteck(h.dach, D(-a - ue, tropf, -b - ue), D(-a - ue, first, 0f), D(a + ue, first, 0f), D(a + ue, tropf, -b - ue), uv);
        bau.Dreieck(h.wand, D(a, oben, -b), D(a, first - 0.05f, 0f), D(a, oben, b));
        bau.Dreieck(h.wand, D(-a, oben, b), D(-a, first - 0.05f, 0f), D(-a, oben, -b));
    }

    static void Kasten(Bauer bau, Stoffart s, Vector3 fuss, Quaternion lage, Vector3 mass)
    {
        Vector3 E(float x, float y, float z) => fuss + lage * new Vector3(x * mass.x * 0.5f, y * mass.y, z * mass.z * 0.5f);
        var uv = new Rect(0f, 0f, 0.4f, 0.4f);
        bau.Rechteck(s, E(-1, 0, 1), E(1, 0, 1), E(1, 1, 1), E(-1, 1, 1), uv);
        bau.Rechteck(s, E(1, 0, -1), E(-1, 0, -1), E(-1, 1, -1), E(1, 1, -1), uv);
        bau.Rechteck(s, E(-1, 0, -1), E(-1, 0, 1), E(-1, 1, 1), E(-1, 1, -1), uv);
        bau.Rechteck(s, E(1, 0, 1), E(1, 0, -1), E(1, 1, -1), E(1, 1, 1), uv);
        bau.Rechteck(s, E(-1, 1, 1), E(1, 1, 1), E(1, 1, -1), E(-1, 1, -1), uv);
    }

    void Feinbau(Zelle z)
    {
        z.nah = new GameObject("Nah");
        z.nah.transform.SetParent(z.wurzel, false);
        var bau = new Bauer();
        foreach (var h in z.haeuser)
        {
            var lage = Quaternion.Euler(0f, h.dreh, 0f);
            float oben = 3.4f + (h.etagen - 1) * 3f;
            if (h.kamin) Kasten(bau, Stoffart.Ziegel, h.ort + lage * new Vector3(h.breit * 0.24f, oben, -h.tief * 0.16f), lage, new Vector3(0.6f, h.flach ? 0.9f : Mathf.Min(h.breit, h.tief) * 0.36f + 0.7f, 0.6f));
            if (h.flach)
            {
                Kasten(bau, Stoffart.Stein, h.ort + lage * new Vector3(0f, oben, h.tief * 0.5f - 0.1f), lage, new Vector3(h.breit, 0.45f, 0.2f));
                Kasten(bau, Stoffart.Stein, h.ort + lage * new Vector3(0f, oben, -h.tief * 0.5f + 0.1f), lage, new Vector3(h.breit, 0.45f, 0.2f));
            }
            if (!h.laden) continue;
            var stoff = h.lageU % 2 == 0 ? Stoffart.MarkiseRot : Stoffart.MarkiseGruen;
            float w = Mathf.Min(h.breit - 0.6f, 4.2f) * 0.5f, vorn = h.tief * 0.5f;
            Vector3 E(float x, float y, float zz) => h.ort + lage * new Vector3(x, y, zz);
            var uv = new Rect(0f, 0f, w, 1f);
            bau.Rechteck(stoff, E(w, 2.55f, vorn + 0.95f), E(w, 3.1f, vorn + 0.02f), E(-w, 3.1f, vorn + 0.02f), E(-w, 2.55f, vorn + 0.95f), uv);
            bau.Rechteck(stoff, E(-w, 2.55f, vorn + 0.95f), E(-w, 3.1f, vorn + 0.02f), E(w, 3.1f, vorn + 0.02f), E(w, 2.55f, vorn + 0.95f), uv);
        }
        if (!bau.Leer) bau.Fertig("Zierat", z.nah.transform, daten.stoffe, false, true, netze);

        var bilder = new Bauer();
        foreach (var a in z.aufkleber)
        {
            var r = a.lage * Vector3.right * (a.breit * 0.5f);
            var u = a.lage * Vector3.up * (a.hoch * 0.5f);
            bilder.Rechteck(a.stoff, a.ort - r - u, a.ort - r + u, a.ort + r + u, a.ort + r - u, a.uv);
        }
        if (!bilder.Leer) bilder.Fertig("Aufkleber", z.nah.transform, daten.stoffe, false, false, netze);

        foreach (var s in z.klein) Stellen(s, z.nah.transform);
    }

    void Update()
    {
        takt -= Time.unscaledDeltaTime;
        if (takt > 0f) return;
        takt = 0.2f;
        var kamera = Camera.main;
        if (kamera == null) return;
        var auge = kamera.transform.position;
        int neu = 0;
        foreach (var z in zellen.Values)
        {
            float dx = z.mitte.x - auge.x, dz = z.mitte.z - auge.z;
            float grenze = z.nah != null && z.nah.activeSelf ? 205f : 180f;
            bool an = dx * dx + dz * dz < grenze * grenze && auge.y < 160f;
            if (z.nah == null)
            {
                if (an && neu < 2)
                {
                    Feinbau(z);
                    neu++;
                    takt = 0.02f;
                }
            }
            else if (z.nah.activeSelf != an) z.nah.SetActive(an);
        }
    }

    public bool Ersetzt(Vector3 p)
    {
        if (!StadtRegel.ImGebiet(p)) return false;
        foreach (var k in daten.freiKreise)
        {
            float dx = p.x - k.x, dz = p.z - k.y;
            if (dx * dx + dz * dz < k.z * k.z) return false;
        }
        return true;
    }

    static bool Weicht(string art)
    {
        return art.StartsWith("Bezirk") || art == "Haeuserzeilen" || art == "Hochhaeuser" || art == "Gassenhaeuser" || art == "Gruenguertel" || art == "Schutt" || art == "Schrott" || art == "Kulisse" || art == "Tankstellen";
    }

    public List<GameObject> Ersetzte(Scene slum, bool figurenAuch)
    {
        var aus = new List<GameObject>();
        bool Weg(Transform teil)
        {
            var teile = teil.GetComponentsInChildren<Renderer>(true);
            if (teile.Length == 0) return Ersetzt(teil.position);
            var b = teile[0].bounds;
            foreach (var r in teile) b.Encapsulate(r.bounds);
            return Ersetzt(b.center);
        }
        foreach (var wurzel in slum.GetRootGameObjects())
        {
            if (wurzel.name == "Haustueren")
            {
                aus.AddRange(wurzel.transform.Cast<Transform>().Where(t => Ersetzt(t.position)).Select(t => t.gameObject));
                continue;
            }
            foreach (Transform art in wurzel.transform)
            {
                if (art.name == "Bewohner" || art.name == "Roboter")
                {
                    if (figurenAuch) aus.Add(art.gameObject);
                }
                else if (Weicht(art.name)) aus.AddRange(art.Cast<Transform>().Where(Weg).Select(t => t.gameObject));
            }
        }
        return aus;
    }

    public void Uebernehmen()
    {
        var slum = SceneManager.GetSceneByName("Slum");
        if (!slum.isLoaded) return;
        foreach (var g in Ersetzte(slum, false)) g.SetActive(false);

        BewohnerVerwaltung bewohner = null;
        WaechterVerwaltung roboter = null;
        foreach (var wurzel in slum.GetRootGameObjects())
        {
            if (bewohner == null) bewohner = wurzel.GetComponentInChildren<BewohnerVerwaltung>(true);
            if (roboter == null) roboter = wurzel.GetComponentInChildren<WaechterVerwaltung>(true);
        }
        var alt = bewohner != null ? bewohner.netz : roboter != null ? roboter.netz : null;
        var netz = NetzBauen(alt);
        if (bewohner != null)
        {
            bewohner.NeuVerteilen(netz, Ersetzt);
            bewohner.gruppenNah = Menge.Von(16);
            Volk.Spazieren(netz, bewohner, Menge.Von(48));
        }
        if (roboter != null)
        {
            roboter.NeuVerteilen(netz, Ersetzt);
            roboter.Verstaerken(Menge.Von(16));
            roboter.inDerNaehe = Menge.Von(8);
        }
        KarteZeichnen();
    }

    WegNetz NetzBauen(WegNetz alt)
    {
        var punkte = new List<Vector3>(Plan.punkte);
        var kanten = Plan.kanten.Select(k => new List<int>(k)).ToList();
        int neu = punkte.Count;
        if (alt != null)
        {
            var feld = new Dictionary<Vector2Int, List<int>>();
            for (int i = 0; i < neu; i++)
            {
                var k = new Vector2Int(Mathf.FloorToInt(punkte[i].x / 14f), Mathf.FloorToInt(punkte[i].z / 14f));
                if (!feld.TryGetValue(k, out var l)) feld[k] = l = new List<int>();
                l.Add(i);
            }
            var nummer = new int[alt.punkte.Length];
            for (int i = 0; i < alt.punkte.Length; i++)
            {
                nummer[i] = -1;
                if (Ersetzt(alt.punkte[i])) continue;
                nummer[i] = punkte.Count;
                punkte.Add(alt.punkte[i]);
                kanten.Add(new List<int>());
            }
            for (int i = 0; i < alt.punkte.Length; i++)
            {
                int a = nummer[i];
                if (a < 0) continue;
                for (int n = alt.anfang[i]; n < alt.anfang[i + 1]; n++)
                {
                    int b = nummer[alt.nachbarn[n]];
                    if (b >= 0) kanten[a].Add(b);
                }
                var k = new Vector2Int(Mathf.FloorToInt(punkte[a].x / 14f), Mathf.FloorToInt(punkte[a].z / 14f));
                for (int x = -1; x <= 1; x++)
                    for (int z = -1; z <= 1; z++)
                        if (feld.TryGetValue(k + new Vector2Int(x, z), out var l))
                            foreach (int b in l)
                                if ((punkte[a] - punkte[b]).sqrMagnitude < 144f)
                                {
                                    kanten[a].Add(b);
                                    kanten[b].Add(a);
                                }
            }
        }
        var netz = gameObject.AddComponent<WegNetz>();
        netz.punkte = punkte.ToArray();
        netz.anfang = new int[punkte.Count + 1];
        for (int i = 0; i < punkte.Count; i++) netz.anfang[i + 1] = netz.anfang[i] + kanten[i].Count;
        netz.nachbarn = kanten.SelectMany(k => k).ToArray();
        Knoten = punkte.Count;
        return netz;
    }

    void KarteZeichnen()
    {
        var welt = Resources.Load<WeltkartenDaten>("Weltkarte");
        if (welt == null) return;
        var versteckt = new List<Renderer>();
        var himmel = new[] { "Stars", "Moon", "Luftverkehr", "Sky", "Himmel", "Dunst", "Fernboden", "Schmuck" };
        foreach (var r in FindObjectsByType<Renderer>(FindObjectsSortMode.None))
            if (r.enabled && himmel.Any(n => r.gameObject.name.StartsWith(n)))
            {
                r.enabled = false;
                versteckt.Add(r);
            }
        bool nebel = RenderSettings.fog;
        float stufen = QualitySettings.lodBias;
        RenderSettings.fog = false;
        QualitySettings.lodBias = 1000f;

        var kamera = new GameObject("KartenFoto").AddComponent<Camera>();
        kamera.enabled = false;
        kamera.orthographic = true;
        kamera.orthographicSize = welt.groesse * 0.5f;
        kamera.clearFlags = CameraClearFlags.SolidColor;
        kamera.backgroundColor = new Color(0.05f, 0.07f, 0.09f, 1f);
        kamera.nearClipPlane = 1f;
        kamera.farClipPlane = 700f;
        kamera.transform.SetPositionAndRotation(new Vector3(welt.ursprung.x + welt.groesse * 0.5f, 450f, welt.ursprung.y + welt.groesse * 0.5f), Quaternion.Euler(90f, 0f, 0f));
        var ziel = new RenderTexture(2048, 2048, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        RenderPipeline.SubmitRenderRequest(kamera, new RenderPipeline.StandardRequest { destination = ziel });
        var vorher = RenderTexture.active;
        RenderTexture.active = ziel;
        karte = new Texture2D(2048, 2048, TextureFormat.RGB24, false) { wrapMode = TextureWrapMode.Clamp };
        karte.ReadPixels(new Rect(0, 0, 2048, 2048), 0, 0);
        karte.Apply(false, true);
        RenderTexture.active = vorher;
        Destroy(kamera.gameObject);
        ziel.Release();
        Destroy(ziel);

        RenderSettings.fog = nebel;
        QualitySettings.lodBias = stufen;
        foreach (var r in versteckt) r.enabled = true;
    }

    void OnDestroy()
    {
        foreach (var n in netze)
            if (Application.isPlaying) Destroy(n);
            else DestroyImmediate(n);
        if (karte != null) Destroy(karte);
        if (Aktiv == this) Aktiv = null;
    }
}
