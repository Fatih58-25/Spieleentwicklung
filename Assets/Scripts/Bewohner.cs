using System.Collections.Generic;
using UnityEngine;

public class Bewohner : MonoBehaviour
{
    public Animator animator;
    public float tempo = 1.35f;
    public float spur;
    public int gang;

    static readonly int TempoWert = Animator.StringToHash("Tempo");
    static readonly int RedenWert = Animator.StringToHash("Reden");
    static readonly RaycastHit[] treffer = new RaycastHit[12];

    readonly List<Vector3> weg = new List<Vector3>();
    Renderer[] teile;
    Vector3 blick;
    bool hatBlick;
    bool redet;
    bool geht;
    bool nah = true;
    int ziel;
    float bodenPause;
    float boden;
    float versatz;

    public bool Angekommen => ziel >= weg.Count;
    public bool Versteckt { get; private set; }

    void Awake()
    {
        teile = GetComponentsInChildren<Renderer>(true);
        boden = transform.position.y;
        versatz = Random.value;
        Einstellen();
    }

    void Einstellen()
    {
        if (animator == null || !animator.isActiveAndEnabled) return;
        animator.keepAnimatorStateOnDisable = true;
        animator.SetFloat("Versatz", versatz);
        animator.SetInteger("Gang", gang);
        animator.SetBool(RedenWert, redet);
        animator.SetFloat(TempoWert, geht ? 1f : 0f);
    }

    public void Gehe(List<Vector3> punkte)
    {
        weg.Clear();
        weg.AddRange(punkte);
        ziel = 0;
        hatBlick = false;
        Rede(false);
    }

    public void GeheZu(params Vector3[] punkte)
    {
        weg.Clear();
        weg.AddRange(punkte);
        ziel = 0;
        hatBlick = false;
        Rede(false);
    }

    public void Bleib()
    {
        weg.Clear();
        ziel = 0;
    }

    public void Blicke(Vector3 punkt)
    {
        blick = punkt;
        hatBlick = true;
    }

    public void Rede(bool an)
    {
        if (an && !redet && animator != null && animator.isActiveAndEnabled) animator.SetInteger("Art", Random.Range(0, 5));
        redet = an;
        if (animator != null && animator.isActiveAndEnabled) animator.SetBool(RedenWert, an);
    }

    public void Setze(Vector3 ort)
    {
        transform.position = ort;
        boden = ort.y;
        bodenPause = 0f;
        Bleib();
    }

    public void Verstecken(bool an)
    {
        Versteckt = an;
        Anzeigen();
    }

    void Anzeigen()
    {
        bool an = nah && !Versteckt;
        foreach (var r in teile) r.enabled = an;
        if (animator == null || animator.enabled == an) return;
        animator.enabled = an;
        if (an) Einstellen();
    }

    public void Schritt(float dt, Vector3 auge, Transform spieler, float sichtweite)
    {
        if (Versteckt) return;
        var ort = transform.position;
        float dx = ort.x - auge.x, dz = ort.z - auge.z;
        bool nahJetzt = dx * dx + dz * dz < sichtweite * sichtweite;
        if (nahJetzt != nah)
        {
            nah = nahJetzt;
            bodenPause = 0f;
            Anzeigen();
        }

        bool laeuft = false;
        var richtung = Vector3.zero;
        float rest = tempo * dt;
        while (rest > 0f && ziel < weg.Count)
        {
            var punkt = weg[ziel];
            if (ziel > 0 && ziel < weg.Count - 1)
            {
                var strecke = punkt - weg[ziel - 1];
                strecke.y = 0f;
                punkt += Vector3.Cross(Vector3.up, strecke.normalized) * spur;
            }
            var d = punkt - ort;
            d.y = 0f;
            float weite = d.magnitude;
            if (weite < 0.15f)
            {
                ziel++;
                continue;
            }
            richtung = d / weite;
            if (spieler != null && nah && Versperrt(spieler.position, ort, richtung)) break;
            float los = Mathf.Min(rest, weite);
            ort += richtung * los;
            rest -= los;
            laeuft = true;
        }

        if (nah)
        {
            bodenPause -= dt;
            if (bodenPause <= 0f)
            {
                bodenPause = laeuft ? 0.15f : 1.5f;
                boden = Boden(ort);
            }
            ort.y = Mathf.MoveTowards(ort.y, boden, 3f * dt);
        }
        transform.position = ort;

        var vorne = laeuft ? richtung : hatBlick ? blick - ort : Vector3.zero;
        vorne.y = 0f;
        if (vorne.sqrMagnitude > 0.01f) transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(vorne), 360f * dt);

        if (laeuft == geht) return;
        geht = laeuft;
        if (animator != null && animator.isActiveAndEnabled) animator.SetFloat(TempoWert, geht ? 1f : 0f);
    }

    static bool Versperrt(Vector3 spieler, Vector3 ort, Vector3 richtung)
    {
        var d = spieler - ort;
        if (Mathf.Abs(d.y) > 2f) return false;
        d.y = 0f;
        return d.sqrMagnitude < 1f && Vector3.Dot(d, richtung) > 0.2f;
    }

    float Boden(Vector3 ort)
    {
        int n = Physics.RaycastNonAlloc(new Vector3(ort.x, ort.y + 1.2f, ort.z), Vector3.down, treffer, 4f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        float best = float.MinValue;
        for (int i = 0; i < n; i++)
        {
            if (treffer[i].collider is CharacterController) continue;
            best = Mathf.Max(best, treffer[i].point.y);
        }
        return best > float.MinValue ? best : ort.y;
    }
}
