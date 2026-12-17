using System.Collections.Generic;
using System.Text.RegularExpressions;
using UnityEngine;

public class WaechterVerwaltung : MonoBehaviour
{
    public WegNetz netz;
    public Waechter[] waechter;
    public Rebell[] rebellen;
    public bool immerFeindlich;
    public float sichtweite = 170f;
    public int inDerNaehe = 5;
    public Vector2 aufstandAbstand = new Vector2(40f, 90f);
    public bool nachschub = true;
    public Vector2 nachschubZeit = new Vector2(25f, 45f);
    public float nachschubAbstand = 60f;

    class Eintrag
    {
        public string art;
        public Vector3 heimat;
        public Transform eltern;
        public float rueck = -1f;
    }

    Eintrag[] eintraege;
    readonly Dictionary<string, GameObject> vorlagen = new Dictionary<string, GameObject>();
    GameObject lager;
    Vector3[] tore;
    Vector3 stadtMitte;
    float stadtRadius;
    int zaehler;

    SpielerLeben held;
    Camera kamera;
    float umzug;
    float aufstand;
    float suche;

    void Start()
    {
        foreach (var w in waechter)
        {
            w.netz = netz;
            w.immerFeindlich = immerFeindlich;
        }
        if (rebellen != null)
            foreach (var r in rebellen) r.figur.Verstecken(true);
        aufstand = Time.time + Random.Range(10f, 25f);
        VorlagenBauen();
    }

    public void Anpassen()
    {
        for (int i = 0; i < waechter.Length; i++)
        {
            if (waechter[i] == null || Menge.Behalten(i)) continue;
            waechter[i].gameObject.SetActive(false);
            waechter[i] = null;
            if (eintraege != null) eintraege[i] = null;
        }
        if (immerFeindlich) Verstaerken(Menge.Von(45));
        inDerNaehe = Mathf.Max(2, Menge.Von(immerFeindlich ? 12 : inDerNaehe));
    }

    public GameObject Vorlage(string art) => vorlagen.TryGetValue(art, out var v) ? v : null;

    public void Verstaerken(int anzahl)
    {
        if (eintraege == null || netz == null || netz.punkte.Length == 0) return;
        var figuren = new List<Waechter>(waechter);
        var liste = new List<Eintrag>(eintraege);
        var muster = System.Array.FindAll(eintraege, e => e != null);
        if (muster.Length == 0) return;
        var orte = new List<Vector3>();
        foreach (var w in waechter)
            if (w != null) orte.Add(w.transform.position);
        for (int versuch = 0, neu = 0; neu < anzahl && versuch < anzahl * 40; versuch++)
        {
            var ort = netz.punkte[Random.Range(0, netz.punkte.Length)];
            if (immerFeindlich && Friedenszone.Gilt(ort) || orte.Exists(o => Flach(o, ort) < 22f)) continue;
            var m = muster[neu % muster.Length];
            if (!vorlagen.TryGetValue(m.art, out var vorlage) || vorlage == null) continue;
            var go = Instantiate(vorlage, m.eltern, false);
            go.name = m.art + "_" + (++zaehler + 100);
            go.transform.SetPositionAndRotation(ort, Quaternion.Euler(0f, Random.value * 360f, 0f));
            go.SetActive(true);
            var w = go.GetComponentInChildren<Waechter>();
            if (w == null)
            {
                Destroy(go);
                continue;
            }
            w.netz = netz;
            w.immerFeindlich = immerFeindlich;
            figuren.Add(w);
            liste.Add(new Eintrag { art = m.art, heimat = ort, eltern = m.eltern });
            orte.Add(ort);
            neu++;
        }
        waechter = figuren.ToArray();
        eintraege = liste.ToArray();
    }

    public void NeuVerteilen(WegNetz neu, System.Func<Vector3, bool> ersetzt)
    {
        netz = neu;
        foreach (var w in waechter)
        {
            if (w == null) continue;
            w.netz = neu;
            if (ersetzt(w.transform.position)) w.Versetzen(neu.punkte[neu.Naechster(w.transform.position)]);
        }
        if (eintraege == null) return;
        foreach (var e in eintraege)
        {
            if (e == null || !ersetzt(e.heimat)) continue;
            var ort = neu.punkte[neu.Naechster(e.heimat)];
            e.heimat = ort;
        }
    }

    void Update()
    {
        if (kamera == null) kamera = Camera.main;
        if (kamera == null || Time.timeScale <= 0f) return;
        if (held == null && Time.time >= suche)
        {
            suche = Time.time + 1f;
            held = FindFirstObjectByType<SpielerLeben>();
        }
        float dt = Time.deltaTime;
        var auge = kamera.transform.position;

        foreach (var w in waechter)
        {
            if (w == null) continue;
            var d = w.transform.position - auge;
            w.Zeigen(d.x * d.x + d.z * d.z < sichtweite * sichtweite);
            w.Schritt(dt, held);
        }
        if (rebellen != null)
            foreach (var r in rebellen) r.Schritt(dt, auge, held != null ? held.transform : null, sichtweite);

        if (held == null) return;
        Nachschub(auge);
        if (Time.time >= umzug && !Anlage.Stillgelegt)
        {
            umzug = Time.time + 2f;
            Umziehen(auge, kamera.transform.forward);
        }
        if (rebellen != null && rebellen.Length > 0 && Time.time >= aufstand) Aufstand();
    }

    static string Art(string name) => Regex.Replace(name, @"[_ ]?\(?\d+\)?$", "");

    static float Flach(Vector3 a, Vector3 b) => new Vector2(a.x - b.x, a.z - b.z).magnitude;

    void VorlagenBauen()
    {
        if (!nachschub || waechter == null) return;
        eintraege = new Eintrag[waechter.Length];
        lager = new GameObject("Roboter_Vorlagen");
        lager.SetActive(false);
        lager.transform.SetParent(transform, false);
        for (int i = 0; i < waechter.Length; i++)
        {
            var w = waechter[i];
            if (w == null) continue;
            string art = Art(w.name);
            eintraege[i] = new Eintrag { art = art, heimat = w.transform.position, eltern = w.transform.parent };
            if (vorlagen.ContainsKey(art)) continue;
            var v = Instantiate(w.gameObject, lager.transform);
            v.name = art;
            vorlagen[art] = v;
        }
    }

    bool ToreFinden()
    {
        if (tore != null) return true;
        var mitten = new List<Vector3>();
        foreach (var seite in new[] { "Nord", "Ost", "Sued", "West" })
        {
            var a = GameObject.Find("Tor_" + seite + "_Fluegel_Links");
            var b = GameObject.Find("Tor_" + seite + "_Fluegel_Rechts");
            if (a != null && b != null) mitten.Add((a.transform.position + b.transform.position) * 0.5f);
        }
        if (mitten.Count < 2) return false;
        var summe = Vector3.zero;
        foreach (var m in mitten) summe += m;
        stadtMitte = summe / mitten.Count;
        stadtRadius = 0f;
        foreach (var m in mitten) stadtRadius += Flach(m, stadtMitte) / mitten.Count;
        tore = new Vector3[mitten.Count];
        for (int i = 0; i < tore.Length; i++)
        {
            var nach = stadtMitte - mitten[i];
            nach.y = 0f;
            tore[i] = mitten[i] - nach.normalized * 12f;
        }
        return true;
    }

    void Nachschub(Vector3 auge)
    {
        if (!nachschub || eintraege == null || Anlage.Stillgelegt) return;
        for (int i = 0; i < eintraege.Length; i++)
        {
            var e = eintraege[i];
            if (e == null) continue;
            var w = waechter[i];
            if (w != null && !w.Tot && !(w.leben != null && w.leben.IsDead))
            {
                e.rueck = -1f;
                continue;
            }
            if (e.rueck < 0f)
            {
                e.rueck = Time.time + Random.Range(nachschubZeit.x, nachschubZeit.y);
                continue;
            }
            if (Time.time < e.rueck) continue;
            e.rueck = Neu(i, auge) ? -1f : Time.time + 4f;
        }
    }

    bool Neu(int i, Vector3 auge)
    {
        var e = eintraege[i];
        if (!vorlagen.TryGetValue(e.art, out var vorlage) || vorlage == null) return false;
        var start = e.heimat;
        bool marsch = false;
        if (ToreFinden() && Flach(e.heimat, stadtMitte) > stadtRadius + 25f)
        {
            float beste = float.MaxValue;
            foreach (var t in tore)
            {
                float d = Flach(t, e.heimat);
                if (d >= beste) continue;
                beste = d;
                start = t;
            }
            start.y = e.heimat.y;
            marsch = true;
        }
        if (Flach(start, auge) < nachschubAbstand) return false;
        var alt = waechter[i];
        if (alt != null) Destroy(alt.gameObject);
        var go = Instantiate(vorlage, e.eltern, false);
        go.name = e.art + "_" + (++zaehler);
        var ziel = marsch ? e.heimat : start + transform.forward;
        var blick = ziel - start;
        blick.y = 0f;
        go.transform.SetPositionAndRotation(start, blick.sqrMagnitude > 0.01f ? Quaternion.LookRotation(blick) : Quaternion.identity);
        go.SetActive(true);
        var neu = go.GetComponentInChildren<Waechter>();
        if (neu == null)
        {
            Destroy(go);
            return false;
        }
        neu.netz = netz;
        neu.immerFeindlich = immerFeindlich;
        waechter[i] = neu;
        if (marsch) neu.Marschieren(e.heimat);
        return true;
    }

    void Umziehen(Vector3 auge, Vector3 vorne)
    {
        var ort = held.transform.position;
        Waechter weit = null;
        int nahe = 0;
        foreach (var w in waechter)
        {
            if (w == null || w.Tot) continue;
            float d = Vector3.Distance(w.transform.position, ort);
            if (d < 130f) nahe++;
            else if (d > 220f && !w.Wuetend && !w.Marschiert && (weit == null || Random.value < 0.3f)) weit = w;
        }
        if (weit == null || nahe >= inDerNaehe) return;
        int knoten = netz.ImRing(ort, immerFeindlich ? 60f : 35f, 120f);
        if (knoten < 0) return;
        var neu = netz.punkte[knoten];
        var zu = neu - auge;
        if (zu.magnitude < 90f && Vector3.Dot(zu.normalized, vorne) > 0.35f) return;
        weit.Versetzen(neu);
    }

    void Aufstand()
    {
        aufstand = Time.time + 5f;
        var ort = held.transform.position;
        Waechter feind = null;
        float beste = 90f;
        foreach (var w in waechter)
        {
            if (w == null || w.Tot || w.Wuetend || w.Opfer != null || !w.Sichtbar) continue;
            float d = Vector3.Distance(w.transform.position, ort);
            if (d >= beste) continue;
            beste = d;
            feind = w;
        }
        if (feind == null) return;

        var frei = new List<Rebell>();
        foreach (var r in rebellen)
            if (r.Frei) frei.Add(r);
        int anzahl = Mathf.Min(frei.Count, Random.Range(1, 4));
        int gestartet = 0;
        for (int i = 0; i < anzahl; i++)
        {
            int knoten = netz.ImRing(feind.transform.position, 8f, 22f);
            if (knoten < 0) break;
            frei[i].netz = netz;
            frei[i].Losgehen(netz.punkte[knoten] + Random.insideUnitSphere.x * Vector3.right, feind);
            if (gestartet == 0) feind.Angreifen(frei[i]);
            gestartet++;
        }
        if (gestartet > 0) aufstand = Time.time + Random.Range(aufstandAbstand.x, aufstandAbstand.y);
    }

    void LateUpdate()
    {
        if (rebellen == null) return;
        foreach (var w in waechter)
        {
            if (w == null || w.Tot || w.Wuetend || w.Opfer != null) continue;
            foreach (var r in rebellen)
                if (r.Lebt && r.feind == w) { w.Angreifen(r); break; }
        }
    }
}
