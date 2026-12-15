using UnityEngine;

public class RingTraeger : MonoBehaviour
{
    public static RingTraeger Instanz { get; private set; }

    public bool traegtRing;
    public GameObject ringAnzeige;

    Ruestung ruestung;

    public static bool HatRing
    {
        get { return Instanz != null && Instanz.traegtRing; }
    }

    void Awake()
    {
        Instanz = this;
        Aktualisieren();
    }

    void OnDestroy()
    {
        if (Instanz == this) Instanz = null;
    }

    public void RingAnlegen()
    {
        traegtRing = true;
        Aktualisieren();
    }

    public void RingAblegen()
    {
        traegtRing = false;
        Aktualisieren();
    }

    void LateUpdate()
    {
        Aktualisieren();
    }

    void Aktualisieren()
    {
        if (ringAnzeige == null) return;
        if (ruestung == null) ruestung = GetComponent<Ruestung>();
        bool sichtbar = traegtRing && (ruestung == null || !ruestung.Angelegt);
        if (ringAnzeige.activeSelf != sichtbar) ringAnzeige.SetActive(sichtbar);
    }
}
