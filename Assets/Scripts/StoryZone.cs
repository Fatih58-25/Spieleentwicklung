using System;

public class StoryZone : InteraktionsZone
{
    public string aufforderung = "Benutzen";

    public bool Aktiv { get; set; }
    public Action Aktion { get; set; }

    protected override string HinweisText()
    {
        return "[" + Tasten.Anzeige(Tasten.Aktion.Interagieren) + "] " + aufforderung;
    }

    protected override bool KannInteragieren()
    {
        return Aktiv && !HausUebergang.Laeuft;
    }

    protected override void Interagieren()
    {
        Aktion?.Invoke();
    }
}
