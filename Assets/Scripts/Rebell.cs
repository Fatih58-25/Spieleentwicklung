using UnityEngine;

public class Rebell : MonoBehaviour
{
    public Bewohner figur;
    public Waechter feind;

    float naechsterSchlag;
    float ende;
    int widerstand;

    public bool Lebt { get; private set; }
    public bool Frei => !Lebt && Time.time >= ende;

    public void Losgehen(Vector3 ort, Waechter ziel)
    {
        feind = ziel;
        Lebt = true;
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
    }

    public void Schritt(float dt, Vector3 auge, Transform spieler, float sichtweite)
    {
        if (!Lebt)
        {
            if (Time.time >= ende && !figur.Versteckt) figur.Verstecken(true);
            return;
        }
        if (feind == null || feind.Tot || Time.time > ende)
        {
            Lebt = false;
            ende = Time.time;
            figur.Verstecken(true);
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
}
