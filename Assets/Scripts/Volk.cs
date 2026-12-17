using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

public class Volk : MonoBehaviour
{
    class Mensch
    {
        public Bewohner figur;
        public Transform[] arme;
        public bool jubelt;
        public bool springt;
        public float versatz;
        public float boden;
        public bool steht;
    }

    readonly List<Mensch> menschen = new List<Mensch>();
    readonly List<Vector3> pfad = new List<Vector3>();
    Bewohner[] vorlagen;
    WegNetz netz;
    Transform spieler;
    int anzahl;
    bool feier;
    bool gerufen;
    bool voll;
    float takt;

    public static Volk Feier { get; private set; }
    public int Anzahl => menschen.Count;
    public int Jubelnde => menschen.FindAll(m => m.jubelt).Count;

    static Bewohner[] Muster(BewohnerVerwaltung von)
    {
        var alle = new List<Bewohner>(von.arbeiter);
        foreach (var g in von.gruppen) alle.AddRange(g.leute);
        alle.RemoveAll(b => b == null);
        return alle.ToArray();
    }

    public static Volk Spazieren(WegNetz netz, BewohnerVerwaltung von, int anzahl)
    {
        var volk = new GameObject("Volk_Spaziergaenger").AddComponent<Volk>();
        volk.netz = netz;
        volk.vorlagen = Muster(von);
        volk.anzahl = anzahl;
        return volk;
    }

    public static void Feiern()
    {
        if (Feier != null) return;
        var von = FindFirstObjectByType<BewohnerVerwaltung>();
        WegNetz netz = null;
        foreach (var v in FindObjectsByType<WaechterVerwaltung>(FindObjectsSortMode.None))
            if (v.immerFeindlich) netz = v.netz;
        if (von == null || netz == null) return;
        Feier = new GameObject("Volk_Feier").AddComponent<Volk>();
        Feier.netz = netz;
        Feier.vorlagen = Muster(von);
        Feier.anzahl = Menge.Von(60);
        Feier.feier = true;
    }

    void OnDestroy()
    {
        if (Feier == this) Feier = null;
    }

    bool Hier(Vector3 ort)
    {
        if (ort.y > 100f) return false;
        if (!feier) return StadtRegel.ImGebiet(ort);
        int k = netz.Naechster(ort);
        return (netz.punkte[k] - ort).sqrMagnitude < 40f * 40f;
    }

    bool ImBlick(Vector3 ort)
    {
        var kamera = Camera.main;
        if (kamera == null) return false;
        var d = ort - kamera.transform.position;
        return d.sqrMagnitude < 60f * 60f && Vector3.Dot(d.normalized, kamera.transform.forward) > 0.45f;
    }

    bool Ziel(Vector3 um, float von, float bis, bool verdeckt, out Vector3 ort)
    {
        for (int versuch = 0; versuch < 8; versuch++)
        {
            int k = netz.ImRing(um, von, bis);
            if (k < 0) continue;
            ort = netz.punkte[k] + new Vector3(Random.Range(-1.6f, 1.6f), 0f, Random.Range(-1.6f, 1.6f));
            if (!verdeckt || !ImBlick(ort)) return true;
        }
        ort = um;
        return false;
    }

    static bool Gerade(Vector3 von, Vector3 nach)
    {
        var d = nach - von;
        return !Physics.Raycast(von + Vector3.up * 1.2f, d.normalized, d.magnitude, ~(1 << 2), QueryTriggerInteraction.Ignore);
    }

    static bool Freiplatz(Vector3 um, float von, float bis, out Vector3 ort)
    {
        for (int versuch = 0; versuch < 14; versuch++)
        {
            var p = um + Quaternion.Euler(0f, Random.value * 360f, 0f) * Vector3.forward * Random.Range(von, bis);
            if (!Physics.Raycast(p + Vector3.up * 2.5f, Vector3.down, out var h, 5f, ~(1 << 2), QueryTriggerInteraction.Ignore) || Mathf.Abs(h.point.y - um.y) > 0.6f) continue;
            if (Physics.CheckCapsule(h.point + Vector3.up * 0.8f, h.point + Vector3.up * 1.6f, 0.4f, ~(1 << 2), QueryTriggerInteraction.Ignore)) continue;
            if (!Gerade(um, h.point)) continue;
            ort = h.point;
            return true;
        }
        ort = um;
        return false;
    }

    void Losgehen(Mensch m, Vector3 ziel)
    {
        var f = m.figur;
        m.steht = false;
        f.tempo = Random.Range(1.1f, m.jubelt ? 2.2f : 1.5f);
        if (!Gerade(f.transform.position, ziel) && netz.Weg(netz.Naechster(f.transform.position), netz.Naechster(ziel), pfad))
        {
            pfad.Add(ziel);
            f.Gehe(pfad);
        }
        else f.GeheZu(ziel);
    }

    void Dazu()
    {
        var um = spieler.position;
        bool schonDa = feier && menschen.Count % 2 == 0;
        Vector3 start;
        if (schonDa) schonDa = Freiplatz(um, 4f, 18f, out start);
        else start = um;
        if (!schonDa && !Ziel(um, feier ? 16f : 6f, feier ? 55f : 55f, !feier && voll, out start)) return;
        var vorlage = vorlagen[(menschen.Count * 7 + 3) % vorlagen.Length];
        var f = Instantiate(vorlage, transform);
        f.name = "Mensch_" + menschen.Count;
        f.Verstecken(false);
        f.Setze(start);
        foreach (var r in f.GetComponentsInChildren<Renderer>(true)) r.shadowCastingMode = ShadowCastingMode.Off;
        var m = new Mensch { figur = f, jubelt = feier && menschen.Count % 5 != 4, springt = menschen.Count % 3 == 0, versatz = Random.value * 10f };
        if (f.animator != null && f.animator.isHuman)
        {
            var a = f.animator;
            m.arme = new[]
            {
                a.GetBoneTransform(HumanBodyBones.LeftUpperArm), a.GetBoneTransform(HumanBodyBones.LeftLowerArm), a.GetBoneTransform(HumanBodyBones.LeftHand),
                a.GetBoneTransform(HumanBodyBones.RightUpperArm), a.GetBoneTransform(HumanBodyBones.RightLowerArm), a.GetBoneTransform(HumanBodyBones.RightHand)
            };
            if (System.Array.Exists(m.arme, t => t == null)) m.arme = null;
        }
        menschen.Add(m);
        if (schonDa && m.jubelt) f.Blicke(um);
        else if (m.jubelt && (Freiplatz(um, 3f, 16f, out var platz) || Ziel(um, 3f, 30f, false, out platz))) Losgehen(m, platz);
        else if (Ziel(start, 15f, 60f, false, out var weg)) Losgehen(m, weg);
    }

    void Update()
    {
        if (spieler == null)
        {
            var held = GameObject.FindGameObjectWithTag("Player");
            if (held == null) return;
            spieler = held.transform;
        }
        var kamera = Camera.main;
        if (kamera == null || vorlagen.Length == 0) return;
        float dt = Time.deltaTime;
        var um = spieler.position;
        takt -= Time.unscaledDeltaTime;
        if (takt <= 0f)
        {
            takt = 0.1f;
            if (Hier(um))
            {
                for (int i = 0; i < 4 && menschen.Count < anzahl; i++) Dazu();
                voll |= menschen.Count >= anzahl;
                Nachholen(um);
                if (feier && !gerufen && Jubelnde > 5 && Geschichte.Instanz != null && !Geschichte.ImFilm)
                {
                    gerufen = true;
                    Geschichte.Instanz.Reden.Zuruf("Menschen", "Wir sind frei! Die Maschinen stehen still! Danke, {name}!", 7f);
                }
            }
        }
        var auge = kamera.transform.position;
        foreach (var m in menschen)
        {
            var f = m.figur;
            f.Schritt(dt, auge, spieler, 90f);
            if (dt <= 0f || !f.Angekommen) continue;
            if (m.jubelt)
            {
                if (!m.steht)
                {
                    m.steht = true;
                    m.boden = f.transform.position.y;
                }
                f.Blicke(um);
            }
            else if (Ziel(f.transform.position, 15f, 60f, false, out var weiter)) Losgehen(m, weiter);
        }
    }

    void Nachholen(Vector3 um)
    {
        float grenze = feier ? 75f : 85f;
        int getan = 0;
        foreach (var m in menschen)
        {
            var ort = m.figur.transform.position;
            if ((ort - um).sqrMagnitude < grenze * grenze || ImBlick(ort)) continue;
            if (!Ziel(um, feier ? 18f : 25f, feier ? 45f : 80f, true, out var neu)) continue;
            m.figur.Setze(neu);
            m.steht = false;
            if (m.jubelt && Freiplatz(um, 3f, 16f, out var frei)) Losgehen(m, frei);
            else if (Ziel(um, 3f, 60f, false, out var ziel)) Losgehen(m, ziel);
            if (++getan >= 4) return;
        }
    }

    static void Richten(Transform gelenk, Transform ende, Vector3 richtung)
    {
        gelenk.rotation = Quaternion.FromToRotation(ende.position - gelenk.position, richtung) * gelenk.rotation;
    }

    void LateUpdate()
    {
        if (Time.timeScale <= 0f) return;
        foreach (var m in menschen)
        {
            if (!m.jubelt || m.arme == null || m.figur.Versteckt) continue;
            var f = m.figur.transform;
            float t = Time.time * 5f + m.versatz;
            float winken = 0.15f + 0.3f * Mathf.Sin(t * 1.4f);
            Richten(m.arme[0], m.arme[1], Vector3.up * 0.8f - f.right * 0.65f + f.forward * 0.1f);
            Richten(m.arme[1], m.arme[2], Vector3.up - f.right * winken + f.forward * 0.15f);
            Richten(m.arme[3], m.arme[4], Vector3.up * 0.8f + f.right * 0.65f + f.forward * 0.1f);
            Richten(m.arme[4], m.arme[5], Vector3.up + f.right * winken + f.forward * 0.15f);
            if (!m.steht) continue;
            var ort = f.position;
            ort.y = m.boden + (m.springt ? Mathf.Max(0f, Mathf.Sin(t * 1.2f)) * 0.22f : 0f);
            f.position = ort;
        }
    }
}
