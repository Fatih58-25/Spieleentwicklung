using UnityEngine;

public class MechGang : MonoBehaviour
{
    public Transform gang;
    public Transform beinL;
    public Transform beinR;
    public float ausschlag = 16f;
    public float schrittMass = 2.2f;
    public bool schwebt;

    Vector3 vorher;
    float phase;
    float stark;
    float stoss;
    float aus;
    int angriffe;
    Quaternion ruheL, ruheR, gangDreh;
    Vector3 gangOrt;
    RoboterWaffe waffe;

    void Awake()
    {
        waffe = GetComponent<RoboterWaffe>();
        if (beinL != null) ruheL = beinL.localRotation;
        if (beinR != null) ruheR = beinR.localRotation;
        gangOrt = gang.localPosition;
        gangDreh = gang.localRotation;
        vorher = transform.position;
        phase = Random.value * 6f;
    }

    void Update()
    {
        float dt = Time.deltaTime;
        if (dt <= 0f) return;
        var d = transform.position - vorher;
        d.y = 0f;
        vorher = transform.position;
        float tempo = Mathf.Min(d.magnitude / dt, 9f);
        stark = Mathf.MoveTowards(stark, tempo > 0.3f ? 1f : 0f, dt * 4f);
        phase += tempo * schrittMass * dt;
        aus = Mathf.MoveTowards(aus, Anlage.Stillgelegt ? 1f : 0f, dt * 0.7f);
        if (waffe != null)
        {
            int jetzt = waffe.Schlaege + waffe.Schuesse;
            if (jetzt != angriffe) stoss = 1f;
            angriffe = jetzt;
        }
        stoss = Mathf.MoveTowards(stoss, 0f, dt * 2.5f);

        float winkel = Mathf.Sin(phase) * ausschlag * stark;
        Schwingen(beinL, ruheL, winkel);
        Schwingen(beinR, ruheR, -winkel);

        float hoehe, neige = Mathf.Sin(stoss * Mathf.PI) * 11f + aus * 16f, rolle;
        if (schwebt)
        {
            hoehe = (Mathf.Sin(Time.time * 1.7f) * 0.18f + 0.35f) * (1f - aus) - aus * 0.05f;
            rolle = Mathf.Sin(Time.time * 1.1f) * 3.5f * (1f - aus);
        }
        else
        {
            hoehe = Mathf.Abs(Mathf.Cos(phase)) * 0.08f * stark - aus * 0.22f;
            rolle = Mathf.Sin(phase) * 2.5f * stark;
        }
        gang.localPosition = gangOrt + Vector3.up * hoehe;
        gang.localRotation = Quaternion.Euler(neige, 0f, rolle) * gangDreh;
    }

    void Schwingen(Transform bein, Quaternion ruhe, float winkel)
    {
        if (bein == null) return;
        var achse = bein.parent.InverseTransformDirection(transform.right);
        bein.localRotation = Quaternion.AngleAxis(winkel, achse) * ruhe;
    }
}
