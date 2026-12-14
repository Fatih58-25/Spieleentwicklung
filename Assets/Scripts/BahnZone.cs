using UnityEngine;

public class BahnZone : InteraktionsZone
{
    public enum Art { Hoch, Runter, Einsteigen }

    public Bahnlinie bahn;
    public Art art;
    public int halt;

    Transform figur;

    string Ziel => bahn.linie + (2 - halt);

    protected override string HinweisText()
    {
        if (art == Art.Hoch) return "[E] Zum Bahnsteig " + bahn.linie + (halt + 1) + " (Zug nach " + Ziel + ")";
        if (art == Art.Runter) return "[E] Nach unten";
        if (!bahn.Faehrt && bahn.Station == halt) return "[E] Einsteigen nach " + Ziel;
        return "Der Zug ist unterwegs ...";
    }

    protected override bool KannInteragieren()
    {
        return bahn != null && !bahn.Beschaeftigt && !bahn.MitFahrgast;
    }

    protected override void Interagieren()
    {
        var spieler = GameObject.FindGameObjectWithTag(spielerTag);
        if (spieler == null) return;
        if (art == Art.Einsteigen)
        {
            if (bahn.Faehrt || bahn.Station != halt) return;
            bahn.Einsteigen(spieler);
        }
        else bahn.Aufzug(spieler, halt, art == Art.Hoch);
        Vergessen();
    }

    void Vergessen()
    {
        enabled = false;
        enabled = true;
    }

    protected override void Update()
    {
        if (imBereich)
        {
            if (figur == null)
            {
                var gefunden = GameObject.FindGameObjectWithTag(spielerTag);
                if (gefunden != null) figur = gefunden.transform;
            }
            if (figur != null && (figur.position - transform.position).sqrMagnitude > 25f) Vergessen();
        }
        base.Update();
    }
}
