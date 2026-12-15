using UnityEngine;

public class RuestungsStaender : InteraktionsZone
{
    public Ruestung ruestung;
    public GameObject anzeige;
    [HideInInspector] public bool gesperrt;

    protected override string HinweisText()
    {
        return "[" + Tasten.Anzeige(Tasten.Aktion.Interagieren) + "] Rüstung anziehen";
    }

    protected override bool KannInteragieren()
    {
        return !gesperrt && ruestung != null && !Inventar.Hat(Ruestung.Kennung);
    }

    protected override void Interagieren()
    {
        ruestung.Setzen(true);
        Meldung("Rüstung angelegt. Im Inventar [" + Tasten.Anzeige(Tasten.Aktion.Inventar) + "] kannst du sie aus- und wieder anziehen.", 4f);
    }

    protected override void Update()
    {
        base.Update();
        if (anzeige != null && anzeige.activeSelf == Inventar.Hat(Ruestung.Kennung)) anzeige.SetActive(!anzeige.activeSelf);
    }
}
