using UnityEngine;

public class Bett : InteraktionsZone
{
    public Transform liegeplatz;
    public Transform aufstehplatz;

    protected override string HinweisText()
    {
        return "[" + Tasten.Anzeige(Tasten.Aktion.Interagieren) + "] Schlafen";
    }

    protected override bool KannInteragieren()
    {
        return liegeplatz != null && aufstehplatz != null && !HausUebergang.Laeuft && Geschichte.DarfSchlafen;
    }

    protected override void Interagieren()
    {
        var figur = GameObject.FindGameObjectWithTag(spielerTag);
        if (figur != null) HausUebergang.Schlafen(figur, liegeplatz, aufstehplatz);
    }
}
