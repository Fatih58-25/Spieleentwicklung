using System.Collections.Generic;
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
        if (Time.time >= umzug)
        {
            umzug = Time.time + 2f;
            Umziehen(auge, kamera.transform.forward);
        }
        if (rebellen != null && rebellen.Length > 0 && Time.time >= aufstand) Aufstand();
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
            else if (d > 220f && !w.Wuetend && (weit == null || Random.value < 0.3f)) weit = w;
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
