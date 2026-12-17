using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class Schlacht : MonoBehaviour
{
    public GameObject[] kaempferVorlagen;
    public GameObject[] feindVorlagen;
    public Vector3 richtung = Vector3.right;
    public float abstand = 13f;

    class Streiter
    {
        public Transform ort;
        public Animator animator;
        public RoboterWaffe waffe;
        public bool steht = true;
        public float naechsteSalve;
    }

    readonly List<Streiter> unsere = new List<Streiter>();
    readonly List<Streiter> feinde = new List<Streiter>();

    public int Gefallene { get; private set; }
    public bool Vorbei { get; private set; }

    public IEnumerator Ablauf(Gespraech reden, Action<Vector3, Vector3> kamera)
    {
        Aufstellen();
        var mitte = transform.position;
        var vor = richtung.normalized;
        var quer = Vector3.Cross(Vector3.up, vor);
        if (Vector3.Dot(quer, Vector3.forward) < 0f) quer = -quer;
        var hoch = Vector3.up;

        kamera(mitte + quer * 12f + hoch * 3.6f, mitte + hoch * 1.2f);
        reden.Zuruf("Falk", "Da kommen sie! Feuer!", 2.5f);
        yield return Gefecht(3.2f);

        kamera(mitte - vor * (abstand * 0.5f + 4.5f) + quer * 2.6f + hoch * 2.6f, mitte + vor * abstand * 0.4f + hoch * 1.3f);
        yield return Gefecht(1.2f);
        Faellt(1);
        reden.Zuruf("Falk", "Unsere Kugeln prallen einfach ab!", 2.5f);
        yield return Gefecht(1.8f);
        Faellt(3);
        yield return Gefecht(1.4f);

        kamera(mitte + quer * 8f + vor * 1.5f + hoch * 2.2f, mitte - vor * 3f + hoch * 1f);
        yield return Gefecht(0.8f);
        Faellt(2);
        reden.Zuruf("Falk", "{name}, lauf! Wir halten sie nicht!", 3f);
        yield return Gefecht(2.6f);
        Faellt(0);
        yield return Gefecht(1.6f);

        kamera(mitte + quer * 9f - vor * 1f + hoch * 4.5f, mitte + hoch * 0.4f);
        foreach (var f in feinde)
        {
            f.ort.rotation = Quaternion.LookRotation(vor);
            Spiele(f, "Gehen", 0.3f);
        }
        float bis = Time.time + 3f;
        while (Time.time < bis)
        {
            foreach (var f in feinde) Bewegen(f, vor, 2.2f);
            yield return null;
        }
        foreach (var f in feinde) f.ort.gameObject.SetActive(false);
        Vorbei = true;
    }

    IEnumerator Gefecht(float dauer)
    {
        float bis = Time.time + dauer;
        while (Time.time < bis)
        {
            Schiessen(unsere, feinde);
            Schiessen(feinde, unsere);
            foreach (var f in feinde)
            {
                var ziel = Naechster(unsere, f);
                if (ziel == null) continue;
                if (Vector3.Distance(f.ort.position, ziel.ort.position) > 6f) Bewegen(f, -richtung.normalized, 0.7f);
            }
            yield return null;
        }
    }

    void Schiessen(List<Streiter> wer, List<Streiter> auf)
    {
        foreach (var s in wer)
        {
            if (!s.steht || Time.time < s.naechsteSalve) continue;
            var ziel = Naechster(auf, s);
            if (ziel == null) continue;
            s.naechsteSalve = Time.time + UnityEngine.Random.Range(0.9f, 1.7f);
            var hin = ziel.ort.position - s.ort.position;
            hin.y = 0f;
            s.ort.rotation = Quaternion.LookRotation(hin);
            Spiele(s, "Schuss", 0.1f);
            if (s.waffe != null) s.waffe.Salve(ziel.ort);
        }
    }

    static Streiter Naechster(List<Streiter> liste, Streiter von)
    {
        Streiter beste = null;
        float weite = float.MaxValue;
        foreach (var s in liste)
        {
            if (!s.steht) continue;
            float d = (s.ort.position - von.ort.position).sqrMagnitude;
            if (d >= weite) continue;
            weite = d;
            beste = s;
        }
        return beste;
    }

    void Faellt(int nummer)
    {
        if (nummer >= unsere.Count || !unsere[nummer].steht) return;
        unsere[nummer].steht = false;
        Gefallene++;
        Spiele(unsere[nummer], "Tod", 0.1f);
    }

    static void Spiele(Streiter s, string name, float blende)
    {
        if (s.animator != null && s.animator.isActiveAndEnabled) s.animator.CrossFadeInFixedTime(name, blende, 0, 0f);
    }

    static void Bewegen(Streiter s, Vector3 wohin, float tempo)
    {
        var p = s.ort.position + wohin * (tempo * Time.deltaTime);
        s.ort.position = Boden(p);
    }

    static Vector3 Boden(Vector3 p)
    {
        if (Physics.Raycast(p + Vector3.up * 2f, Vector3.down, out var h, 6f, ~(1 << 2), QueryTriggerInteraction.Ignore)) p.y = h.point.y;
        return p;
    }

    public void Aufstellen()
    {
        foreach (var alt in unsere) if (alt.ort != null) Destroy(alt.ort.gameObject);
        foreach (var alt in feinde) if (alt.ort != null) Destroy(alt.ort.gameObject);
        unsere.Clear();
        feinde.Clear();
        Gefallene = 0;
        Vorbei = false;
        var vor = richtung.normalized;
        var quer = Vector3.Cross(Vector3.up, vor);
        for (int i = 0; i < kaempferVorlagen.Length; i++)
        {
            float seite = (i - (kaempferVorlagen.Length - 1) * 0.5f) * 1.9f;
            var p = transform.position - vor * (abstand * 0.5f + (i % 2) * 0.9f) + quer * seite;
            unsere.Add(Neu(kaempferVorlagen[i], p, vor, 0.3f));
        }
        for (int i = 0; i < feindVorlagen.Length; i++)
        {
            float seite = (i - (feindVorlagen.Length - 1) * 0.5f) * 2.8f;
            var p = transform.position + vor * (abstand * 0.5f + (i % 2) * 1.2f) + quer * seite;
            feinde.Add(Neu(feindVorlagen[i], p, -vor, 0.8f));
        }
    }

    Streiter Neu(GameObject vorlage, Vector3 ort, Vector3 blick, float warten)
    {
        var go = Instantiate(vorlage, Boden(ort), Quaternion.LookRotation(blick), transform);
        return new Streiter
        {
            ort = go.transform,
            animator = go.GetComponentInChildren<Animator>(),
            waffe = go.GetComponent<RoboterWaffe>(),
            naechsteSalve = Time.time + warten + UnityEngine.Random.value * 0.6f
        };
    }
}
