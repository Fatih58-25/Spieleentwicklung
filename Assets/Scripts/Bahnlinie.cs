using System.Collections;
using UnityEngine;

public class Bahnlinie : MonoBehaviour
{
    public string linie = "A";
    public Vector3[] punkte;
    public Transform zug;
    public Transform sitz;
    public Transform[] unten = new Transform[2];
    public Transform[] oben = new Transform[2];
    public float tempo = 17f;
    public float beschleunigung = 4f;
    public float haltezeit = 14f;

    float[] weg;
    float laenge;
    float u;
    float v;
    float warten;
    int station;
    bool faehrt;
    bool beschaeftigt;
    bool raus;
    Transform fahrgast;

    public bool Faehrt => faehrt;
    public int Station => station;
    public bool Beschaeftigt => beschaeftigt;
    public bool MitFahrgast => fahrgast != null;

    void Start()
    {
        if (punkte == null || punkte.Length < 2 || zug == null)
        {
            enabled = false;
            return;
        }
        weg = new float[punkte.Length];
        for (int i = 1; i < punkte.Length; i++) weg[i] = weg[i - 1] + Vector3.Distance(punkte[i - 1], punkte[i]);
        laenge = weg[weg.Length - 1];
        Setzen();
    }

    void Setzen()
    {
        int i = 1;
        while (i < weg.Length - 1 && weg[i] < u) i++;
        var a = punkte[i - 1];
        var b = punkte[i];
        float t = Mathf.InverseLerp(weg[i - 1], weg[i], u);
        zug.SetPositionAndRotation(Vector3.Lerp(a, b, t), Quaternion.LookRotation(b - a));
    }

    void Update()
    {
        Fahrt();
        if (fahrgast != null) fahrgast.position = sitz.position;
    }

    void Fahrt()
    {
        if (!faehrt)
        {
            warten += Time.deltaTime;
            if (warten >= haltezeit && !beschaeftigt)
            {
                faehrt = true;
                warten = 0f;
            }
            return;
        }
        float ziel = station == 0 ? laenge : 0f;
        float soll = Mathf.Min(tempo, Mathf.Sqrt(2f * beschleunigung * Mathf.Abs(ziel - u)) + 0.6f);
        v = Mathf.MoveTowards(v, soll, beschleunigung * Time.deltaTime);
        u = Mathf.MoveTowards(u, ziel, v * Time.deltaTime);
        Setzen();
        if (u != ziel) return;
        faehrt = false;
        v = 0f;
        station = 1 - station;
        raus = fahrgast != null;
    }

    void LateUpdate()
    {
        if (raus && warten > 0.6f) Aussteigen();
    }

    public void Einsteigen(GameObject spieler)
    {
        if (faehrt || fahrgast != null || beschaeftigt) return;
        Festhalten(spieler, true);
        fahrgast = spieler.transform;
        fahrgast.SetPositionAndRotation(sitz.position, zug.rotation);
        warten = haltezeit - 2.5f;
    }

    void Aussteigen()
    {
        var spieler = fahrgast.gameObject;
        fahrgast = null;
        raus = false;
        spieler.transform.position = oben[station].position;
        Festhalten(spieler, false);
        var befreien = spieler.GetComponent<Befreien>();
        if (befreien != null) befreien.Ortswechsel(null);
    }

    static void Festhalten(GameObject spieler, bool fest)
    {
        var bewegung = spieler.GetComponent<PlayerMovement>();
        var steuerung = spieler.GetComponent<CharacterController>();
        if (fest)
        {
            if (bewegung != null) bewegung.gesperrt = true;
            if (steuerung != null) steuerung.enabled = false;
            return;
        }
        Physics.SyncTransforms();
        if (steuerung != null) steuerung.enabled = true;
        if (bewegung != null)
        {
            bewegung.gesperrt = false;
            bewegung.FallStoppen();
        }
    }

    public void Aufzug(GameObject spieler, int halt, bool hoch)
    {
        if (beschaeftigt || fahrgast != null) return;
        StartCoroutine(Fahren(spieler, hoch ? oben[halt].position : unten[halt].position, hoch));
    }

    IEnumerator Fahren(GameObject spieler, Vector3 ziel, bool hoch)
    {
        beschaeftigt = true;
        Festhalten(spieler, true);
        var t = spieler.transform;
        var start = t.position;
        var mitte = hoch ? new Vector3(start.x, ziel.y, start.z) : new Vector3(ziel.x, start.y, ziel.z);
        foreach (var (von, nach) in new[] { (start, mitte), (mitte, ziel) })
        {
            float dauer = Mathf.Max(0.3f, Vector3.Distance(von, nach) / 16f);
            for (float s = 0f; s < dauer; s += Time.deltaTime)
            {
                t.position = Vector3.Lerp(von, nach, Mathf.SmoothStep(0f, 1f, s / dauer));
                yield return null;
            }
            t.position = nach;
        }
        Festhalten(spieler, false);
        beschaeftigt = false;
    }
}
