using UnityEngine;

public class FabrikBahn : MonoBehaviour
{
    public GameObject zugVorlage;
    public Vector3 halteStadt;
    public Vector3 halteWerk;
    public Vector3[] punkte;
    public float rand = 40f;
    public float hoechstTempo = 14f;
    public float beschleunigung = 1.2f;
    public float ladezeit = 14f;

    Transform[] wagen;
    float[] versatz;
    float[] weg;
    float laenge;
    float u;
    float tempo;
    float wartezeit;
    float ziel;
    bool faehrt;

    public bool Faehrt => faehrt;
    public float Weg => u;
    public float Laenge => laenge;

    void Start()
    {
        if (zugVorlage == null || punkte == null || punkte.Length < 2)
        {
            enabled = false;
            return;
        }
        weg = new float[punkte.Length];
        for (int i = 1; i < punkte.Length; i++) weg[i] = weg[i - 1] + Vector3.Distance(punkte[i - 1], punkte[i]);
        laenge = weg[weg.Length - 1] - 2f * rand;

        var zug = Instantiate(zugVorlage, transform).transform;
        zug.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
        wagen = new Transform[zug.childCount];
        versatz = new float[wagen.Length];
        for (int i = 0; i < wagen.Length; i++)
        {
            wagen[i] = zug.GetChild(i);
            versatz[i] = wagen[i].localPosition.z;
        }
        Stellen();
    }

    Vector3 Punkt(float s)
    {
        int i = 1;
        while (i < weg.Length - 1 && weg[i] < s) i++;
        return Vector3.LerpUnclamped(punkte[i - 1], punkte[i], (s - weg[i - 1]) / Mathf.Max(0.001f, weg[i] - weg[i - 1]));
    }

    void Stellen()
    {
        for (int i = 0; i < wagen.Length; i++)
        {
            float s = rand + u + versatz[i];
            var vorn = Punkt(s + 4f);
            var hinten = Punkt(s - 4f);
            wagen[i].SetPositionAndRotation((vorn + hinten) * 0.5f, Quaternion.LookRotation(vorn - hinten));
        }
    }

    void Update()
    {
        if (!faehrt)
        {
            wartezeit += Time.deltaTime;
            if (wartezeit < ladezeit) return;
            faehrt = true;
            ziel = u < laenge * 0.5f ? laenge : 0f;
            return;
        }
        float soll = Mathf.Min(hoechstTempo, Mathf.Sqrt(2f * beschleunigung * Mathf.Abs(ziel - u)) + 0.4f);
        tempo = Mathf.MoveTowards(tempo, soll, beschleunigung * Time.deltaTime);
        u = Mathf.MoveTowards(u, ziel, tempo * Time.deltaTime);
        Stellen();
        if (u != ziel) return;
        faehrt = false;
        tempo = 0f;
        wartezeit = 0f;
    }
}
