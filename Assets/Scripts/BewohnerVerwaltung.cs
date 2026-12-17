using System.Collections.Generic;
using UnityEngine;

public class BewohnerVerwaltung : MonoBehaviour
{
    [System.Serializable]
    public class Gruppe
    {
        public Bewohner[] leute;
    }

    public enum Phase { Zuhause, ZurSchlange, Ansteht, DurchsTor, InDerFabrik, Heimweg }

    class Arbeiter
    {
        public Bewohner figur;
        public Phase phase;
        public float zeit;
        public int heim;
        public int heimNr;
        public bool drinnen;
        public bool zumHaus;
        public float hausFrist;
        public Runde besuch;
        public int platz = -1;
    }

    class Runde
    {
        public readonly List<Bewohner> leute = new List<Bewohner>();
        public readonly List<Bewohner> gaeste = new List<Bewohner>();
        public bool steht;
        public float zeit;
        public float wort;
        public Vector3 mitte;
        public int knoten;
    }

    public WegNetz netz;
    public Bewohner[] arbeiter;
    public Gruppe[] gruppen;
    public Vector3 tor;
    public Vector3 torInnen;
    public Vector3 schlangeRichtung;
    public Vector3[] heime;
    public Vector3[] heimTueren;
    public float sichtweite = 150f;
    public int gruppenNah = 9;
    public float abstand = 1.1f;
    public Vector2 schichtDauer = new Vector2(45f, 110f);
    public Vector2 pauseDauer = new Vector2(55f, 120f);
    public Vector2 einlassTakt = new Vector2(2.5f, 4f);

    readonly List<Arbeiter> belegschaft = new List<Arbeiter>();
    readonly List<Arbeiter> schlange = new List<Arbeiter>();
    readonly List<Runde> runden = new List<Runde>();
    readonly List<Vector3> pfad = new List<Vector3>();
    Camera kamera;
    Transform spieler;
    int torKnoten;
    float einlass;
    float umzug;

    public int InSchlange => schlange.Count;
    public int Anzahl(Phase phase) => belegschaft.FindAll(a => a.phase == phase).Count;
    public int StehendeGruppen => runden.FindAll(r => r.steht).Count;

    bool aufgestellt;

    void Start()
    {
        if (!aufgestellt) Aufstellen();
    }

    public void NeuVerteilen(WegNetz neu, System.Func<Vector3, bool> ersetzt)
    {
        netz = neu;
        if (heimTueren != null)
            for (int i = 0; i < heimTueren.Length; i++)
                if (heimTueren[i] != Vector3.zero && ersetzt(heimTueren[i])) heimTueren[i] = Vector3.zero;
        foreach (var a in belegschaft)
        {
            a.figur.Verstecken(false);
            a.figur.Rede(false);
        }
        belegschaft.Clear();
        schlange.Clear();
        runden.Clear();
        Aufstellen();
    }

    public void Anpassen()
    {
        if (Menge.Anteil >= 1f) return;
        var bleiben = new List<Bewohner>();
        for (int i = 0; i < arbeiter.Length; i++)
        {
            if (Menge.Behalten(i)) bleiben.Add(arbeiter[i]);
            else arbeiter[i].gameObject.SetActive(false);
        }
        var reste = new List<Gruppe>();
        for (int i = 0; i < gruppen.Length; i++)
        {
            if (Menge.Behalten(i)) reste.Add(gruppen[i]);
            else
                foreach (var f in gruppen[i].leute) f.gameObject.SetActive(false);
        }
        arbeiter = bleiben.ToArray();
        gruppen = reste.ToArray();
        gruppenNah = Menge.Von(gruppenNah);
        NeuVerteilen(netz, ort => false);
    }

    void Aufstellen()
    {
        aufgestellt = true;
        var held = GameObject.FindWithTag("Player");
        if (held != null) spieler = held.transform;
        torKnoten = netz.Naechster(tor + schlangeRichtung * 18f);
        foreach (var sicht in FindObjectsByType<TPSCamera>(FindObjectsSortMode.None)) sicht.collisionLayers &= ~(1 << 2);

        foreach (var g in gruppen)
        {
            var runde = new Runde();
            runde.leute.AddRange(g.leute);
            runde.knoten = netz.Naechster(g.leute[0].transform.position);
            runden.Add(runde);
            Stellen(runde, netz.punkte[runde.knoten], true);
            runde.zeit = Random.Range(3f, 45f);
        }

        for (int i = 0; i < arbeiter.Length; i++)
        {
            var a = new Arbeiter { figur = arbeiter[i], heimNr = i % heime.Length, heim = netz.Naechster(heime[i % heime.Length]) };
            belegschaft.Add(a);
            if (i % 5 < 2)
            {
                a.phase = Phase.Ansteht;
                a.figur.Setze(Platz(schlange.Count));
                a.figur.Blicke(tor);
                a.platz = schlange.Count;
                schlange.Add(a);
            }
            else if (i % 5 == 2)
            {
                a.phase = Phase.InDerFabrik;
                a.zeit = Random.Range(5f, 60f);
                a.figur.Setze(torInnen);
                a.figur.Verstecken(true);
            }
            else
            {
                a.phase = Phase.Zuhause;
                a.zeit = Random.Range(8f, 80f);
                a.hausFrist = a.zeit * Random.Range(0.45f, 0.8f);
                a.figur.Setze(netz.punkte[a.heim] + Quer(i));
            }
        }
    }

    static Vector3 Quer(int i) => Quaternion.Euler(0f, i * 137.5f, 0f) * Vector3.forward * 1.1f;

    Vector3 Platz(int i)
    {
        var seite = Vector3.Cross(Vector3.up, schlangeRichtung);
        return tor + schlangeRichtung * (1.5f + i * abstand) + seite * (Mathf.Sin(i * 1.7f) * 0.18f);
    }

    void Update()
    {
        if (kamera == null) kamera = Camera.main;
        if (kamera == null) return;
        float dt = Time.deltaTime;
        var auge = kamera.transform.position;

        einlass -= dt;
        foreach (var a in belegschaft) Weiter(a, dt);
        foreach (var r in runden) Weiter(r, dt);

        umzug -= dt;
        if (umzug <= 0f)
        {
            umzug = 1f;
            Umziehen(auge, kamera.transform.forward);
        }

        foreach (var a in belegschaft) a.figur.Schritt(dt, auge, spieler, sichtweite);
        foreach (var r in runden)
            foreach (var f in r.leute) f.Schritt(dt, auge, spieler, sichtweite);
    }

    void Weiter(Arbeiter a, float dt)
    {
        var f = a.figur;
        switch (a.phase)
        {
            case Phase.Zuhause:
                a.zeit -= dt;
                if (a.drinnen)
                {
                    if (a.zeit > 0f) return;
                    f.Setze(heimTueren[a.heimNr]);
                    f.Verstecken(false);
                    a.drinnen = false;
                }
                else
                {
                    if (a.zumHaus)
                    {
                        if (!f.Angekommen) return;
                        f.Verstecken(true);
                        a.drinnen = true;
                        a.zumHaus = false;
                        return;
                    }
                    if (a.besuch == null) Besuchen(a);
                    else if (!a.besuch.steht) Abschied(a);
                    else if (f.Angekommen) f.Blicke(a.besuch.mitte);
                    if (a.besuch == null) Plaudern(a);
                    if (a.zeit > 0f)
                    {
                        if (a.besuch == null && a.zeit < a.hausFrist && HatTuer(a))
                        {
                            f.Rede(false);
                            a.zumHaus = true;
                            f.GeheZu(heimTueren[a.heimNr]);
                        }
                        return;
                    }
                }
                Abschied(a);
                Losgehen(f, netz.Naechster(f.transform.position), torKnoten);
                a.phase = Phase.ZurSchlange;
                break;

            case Phase.ZurSchlange:
                if (!f.Angekommen) return;
                a.phase = Phase.Ansteht;
                a.platz = schlange.Count;
                schlange.Add(a);
                f.GeheZu(Platz(a.platz));
                break;

            case Phase.Ansteht:
                int platz = schlange.IndexOf(a);
                if (platz != a.platz)
                {
                    a.platz = platz;
                    f.GeheZu(Platz(platz));
                }
                if (!f.Angekommen) return;
                f.Blicke(tor);
                if (platz != 0 || einlass > 0f) return;
                einlass = Random.Range(einlassTakt.x, einlassTakt.y);
                schlange.RemoveAt(0);
                f.GeheZu(tor, torInnen);
                a.phase = Phase.DurchsTor;
                break;

            case Phase.DurchsTor:
                if (!f.Angekommen) return;
                f.Verstecken(true);
                a.phase = Phase.InDerFabrik;
                a.zeit = Random.Range(schichtDauer.x, schichtDauer.y);
                break;

            case Phase.InDerFabrik:
                a.zeit -= dt;
                if (a.zeit > 0f) return;
                var seite = Vector3.Cross(Vector3.up, schlangeRichtung) * 2.4f;
                f.Setze(torInnen + seite);
                f.Verstecken(false);
                netz.Weg(torKnoten, a.heim, pfad);
                pfad.Insert(0, tor + seite);
                pfad.Insert(1, netz.punkte[torKnoten] + seite);
                f.Gehe(pfad);
                a.phase = Phase.Heimweg;
                break;

            case Phase.Heimweg:
                if (!f.Angekommen) return;
                a.phase = Phase.Zuhause;
                a.zeit = Random.Range(pauseDauer.x, pauseDauer.y);
                a.hausFrist = a.zeit * Random.Range(0.45f, 0.8f);
                f.GeheZu(netz.punkte[a.heim] + Quer(belegschaft.IndexOf(a)));
                break;
        }
    }

    bool HatTuer(Arbeiter a)
    {
        return heimTueren != null && a.heimNr < heimTueren.Length && heimTueren[a.heimNr] != Vector3.zero;
    }

    void Losgehen(Bewohner f, int von, int nach)
    {
        if (netz.Weg(von, nach, pfad)) f.Gehe(pfad);
        else f.GeheZu(netz.punkte[nach]);
    }

    void Besuchen(Arbeiter a)
    {
        var ort = a.figur.transform.position;
        foreach (var r in runden)
        {
            if (!r.steht || r.gaeste.Count >= 2 || r.zeit < 8f || (r.mitte - ort).sqrMagnitude > 14f * 14f) continue;
            a.besuch = r;
            r.gaeste.Add(a.figur);
            var platz = r.mitte + Quaternion.Euler(0f, 45f + r.gaeste.Count * 150f, 0f) * Vector3.forward * 1.8f;
            a.figur.GeheZu(platz);
            return;
        }
    }

    void Plaudern(Arbeiter a)
    {
        if (!a.figur.Angekommen) return;
        foreach (var anderer in belegschaft)
        {
            if (anderer == a || anderer.phase != Phase.Zuhause || !anderer.figur.Angekommen) continue;
            if ((anderer.figur.transform.position - a.figur.transform.position).sqrMagnitude > 16f) continue;
            a.figur.Blicke(anderer.figur.transform.position);
            bool ich = Mathf.Repeat(Time.time + belegschaft.IndexOf(a) * 3.3f, 7f) < 3.2f;
            a.figur.Rede(ich);
            return;
        }
        a.figur.Rede(false);
    }

    void Abschied(Arbeiter a)
    {
        a.figur.Rede(false);
        if (a.besuch == null) return;
        a.besuch.gaeste.Remove(a.figur);
        a.besuch = null;
    }

    void Stellen(Runde r, Vector3 mitte, bool sofort)
    {
        r.steht = true;
        r.mitte = mitte;
        r.zeit = Random.Range(35f, 95f);
        r.wort = 0f;
        for (int i = 0; i < r.leute.Count; i++)
        {
            var platz = mitte + Quaternion.Euler(0f, i * 360f / r.leute.Count, 0f) * Vector3.forward * (0.7f + r.leute.Count * 0.12f);
            if (sofort) r.leute[i].Setze(platz);
            else r.leute[i].GeheZu(platz);
            r.leute[i].Blicke(mitte);
        }
    }

    void Weiter(Runde r, float dt)
    {
        if (!r.steht)
        {
            foreach (var f in r.leute)
                if (!f.Angekommen) return;
            Stellen(r, netz.punkte[r.knoten], false);
            return;
        }

        r.zeit -= dt;
        r.wort -= dt;
        foreach (var f in r.leute)
            if (f.Angekommen) f.Blicke(r.mitte);
        if (r.wort <= 0f)
        {
            r.wort = Random.Range(2f, 5f);
            int alle = r.leute.Count + r.gaeste.Count;
            int wer = Random.Range(0, alle);
            for (int i = 0; i < alle; i++)
            {
                var f = i < r.leute.Count ? r.leute[i] : r.gaeste[i - r.leute.Count];
                f.Rede(i == wer && f.Angekommen);
            }
        }
        if (r.zeit > 0f) return;

        int ziel = netz.ImRing(r.mitte, 25f, 80f);
        if (ziel < 0 || !netz.Weg(r.knoten, ziel, pfad))
        {
            r.zeit = 10f;
            return;
        }
        r.steht = false;
        r.knoten = ziel;
        foreach (var f in r.gaeste) f.Rede(false);
        r.gaeste.Clear();
        float gang = Random.Range(1.05f, 1.4f);
        foreach (var f in r.leute)
        {
            f.tempo = gang;
            f.Gehe(pfad);
        }
    }

    void Umziehen(Vector3 auge, Vector3 vorne)
    {
        if (spieler == null) return;
        Runde weit = null;
        int nahe = 0;
        foreach (var r in runden)
        {
            float d = Vector3.Distance(r.leute[0].transform.position, spieler.position);
            if (d < 170f) nahe++;
            else if (d > 260f && (weit == null || Random.value < 0.3f)) weit = r;
        }
        if (weit == null || nahe >= gruppenNah) return;
        int knoten = netz.ImRing(spieler.position, 45f, 140f);
        if (knoten < 0) return;
        var ort = netz.punkte[knoten];
        var zu = ort - auge;
        if (zu.magnitude < 110f && Vector3.Dot(zu.normalized, vorne) > 0.35f) return;
        weit.knoten = knoten;
        foreach (var f in weit.gaeste) f.Rede(false);
        weit.gaeste.Clear();
        Stellen(weit, ort, true);
    }
}
