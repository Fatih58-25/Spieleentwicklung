using UnityEngine;

public class Rebell : MonoBehaviour
{
    public Bewohner figur;
    public Waechter feind;
    public WegNetz netz;

    readonly System.Collections.Generic.List<Vector3> weg = new System.Collections.Generic.List<Vector3>();
    bool zieht;
    float naechsterWeg;

    float naechsterSchlag;
    float ende;
    int widerstand;

    public static event System.Action<Vector3> Gefallen;

    public bool Lebt { get; private set; }
    public bool Frei => !Lebt && !zieht && Time.time >= ende;

    public void Losgehen(Vector3 ort, Waechter ziel)
    {
        feind = ziel;
        Lebt = true;
        zieht = false;
        widerstand = 3;
        ende = Time.time + 60f;
        figur.Setze(ort);
        figur.Verstecken(false);
        figur.tempo = Random.Range(3.2f, 4.2f);
        var a = figur.animator;
        if (a != null && a.isActiveAndEnabled) a.Play("Stehen", 0, 0f);
    }

    public void Getroffen()
    {
        if (!Lebt) return;
        if (--widerstand <= 0) { Sterben(); return; }
        var a = figur.animator;
        if (a != null && a.isActiveAndEnabled) a.CrossFadeInFixedTime("Treffer", 0.08f, 0, 0f);
        naechsterSchlag = Time.time + 0.8f;
    }

    public void Sterben()
    {
        if (!Lebt) return;
        Lebt = false;
        ende = Time.time + 25f;
        figur.Bleib();
        figur.Rede(false);
        var a = figur.animator;
        if (a != null && a.isActiveAndEnabled) a.CrossFadeInFixedTime("Tod", 0.1f, 0, 0f);
        Gefallen?.Invoke(transform.position);
    }

    public void Schritt(float dt, Vector3 auge, Transform spieler, float sichtweite)
    {
        if (zieht)
        {
            Abziehen(dt, auge, spieler, sichtweite);
            return;
        }
        if (!Lebt)
        {
            if (Time.time >= ende && !figur.Versteckt) figur.Verstecken(true);
            return;
        }
        if (feind == null || feind.Tot || Time.time > ende)
        {
            Lebt = false;
            zieht = true;
            ende = Time.time + 25f;
            naechsterWeg = Time.time + Random.Range(2f, 4f);
            figur.Bleib();
            figur.tempo = Random.Range(1.2f, 1.7f);
            var sieg = figur.animator;
            if (sieg != null && sieg.isActiveAndEnabled) sieg.CrossFadeInFixedTime("Stehen", 0.2f, 0, 0f);
            return;
        }
        var zu = feind.transform.position - transform.position;
        zu.y = 0f;
        if (zu.magnitude > 2f)
        {
            if (figur.Angekommen) figur.GeheZu(feind.transform.position - zu.normalized * 1.6f);
        }
        else
        {
            figur.Bleib();
            figur.Blicke(feind.transform.position);
            if (Time.time >= naechsterSchlag)
            {
                naechsterSchlag = Time.time + Random.Range(0.9f, 1.6f);
                var a = figur.animator;
                if (a != null && a.isActiveAndEnabled) a.CrossFadeInFixedTime("Schlag", 0.1f, 0, 0f);
            }
        }
        figur.Schritt(dt, auge, spieler, sichtweite);
    }

    void Abziehen(float dt, Vector3 auge, Transform spieler, float sichtweite)
    {
        if (Time.time >= ende && (spieler == null || (spieler.position - transform.position).sqrMagnitude > 1600f))
        {
            zieht = false;
            figur.Verstecken(true);
            return;
        }
        if (figur.Angekommen && Time.time >= naechsterWeg)
        {
            naechsterWeg = Time.time + Random.Range(3f, 7f);
            int nach = netz != null ? netz.ImRing(transform.position, 10f, 30f) : -1;
            if (nach >= 0 && netz.Weg(netz.Naechster(transform.position), nach, weg)) figur.GeheZu(weg.ToArray());
        }
        figur.Schritt(dt, auge, spieler, sichtweite);
    }
}
