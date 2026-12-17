using UnityEngine;

public class LagerSieben : MonoBehaviour
{
    public StoryZone kiste;

    static bool betreten;
    static bool geleert;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Zuruecksetzen()
    {
        betreten = false;
        geleert = false;
    }

    public void Frisch()
    {
        Zuruecksetzen();
    }

    void Start()
    {
        if (kiste == null) return;
        kiste.Aktiv = !geleert;
        kiste.Aktion = Durchsuchen;
    }

    void OnEnable()
    {
        if (!Application.isPlaying || betreten || Geschichte.Instanz == null) return;
        betreten = true;
        Geschichte.Instanz.Reden.Zuruf("Du", "Was für ein riesiges Lager ... Wer hortet hier all dieses Material?", 6f);
    }

    void Durchsuchen()
    {
        if (geleert || Geschichte.Instanz == null) return;
        geleert = true;
        kiste.Aktiv = false;
        if (Werte.Instanz != null) Werte.Instanz.Gib(150);
        Geschichte.Instanz.Reden.Zuruf("Du", "Lieferlisten ... Jemand beliefert von hier aus die Werkstätten der Maschinen.", 6f);
    }
}
