using UnityEngine;

public class Haustuer : InteraktionsZone
{
    public Transform ziel;
    public bool fuehrtHinein = true;

    protected override string HinweisText()
    {
        return fuehrtHinein ? "[" + Tasten.Anzeige(Tasten.Aktion.Interagieren) + "] Haus betreten" : "[" + Tasten.Anzeige(Tasten.Aktion.Interagieren) + "] Haus verlassen";
    }

    protected override bool KannInteragieren()
    {
        return ziel != null && !HausUebergang.Laeuft;
    }

    protected override void Interagieren()
    {
        var figur = GameObject.FindGameObjectWithTag(spielerTag);
        if (figur == null) return;
        Verlassen();
        HausUebergang.Wechseln(figur, ziel, fuehrtHinein);
    }
}
