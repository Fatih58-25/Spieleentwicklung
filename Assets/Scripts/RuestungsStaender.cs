using UnityEngine;

public class RuestungsStaender : InteraktionsZone
{
    public Ruestung ruestung;
    public GameObject anzeige;

    protected override string HinweisText()
    {
        return ruestung != null && ruestung.Angelegt ? "E: Rüstung ablegen" : "E: Rüstung anziehen";
    }

    protected override bool KannInteragieren()
    {
        return ruestung != null;
    }

    protected override void Interagieren()
    {
        ruestung.Setzen(!ruestung.Angelegt);
        if (anzeige != null) anzeige.SetActive(!ruestung.Angelegt);
    }
}
