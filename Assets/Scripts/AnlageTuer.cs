using System;
using System.Collections;
using UnityEngine;

public class AnlageTuer : InteraktionsZone
{
    public Transform blatt;
    public Collider riegel;
    public float hub = 3.1f;
    public string aufforderung = "Tür aufschließen";

    public Func<string> Sperre { get; set; }
    public bool Offen { get; private set; }

    protected override string HinweisText()
    {
        return "[" + Tasten.Anzeige(Tasten.Aktion.Interagieren) + "] " + aufforderung;
    }

    protected override bool KannInteragieren()
    {
        return !Offen;
    }

    protected override void Interagieren()
    {
        var grund = Sperre?.Invoke();
        if (grund != null)
        {
            Meldung(grund, 3f);
            return;
        }
        Oeffnen();
    }

    public void Oeffnen()
    {
        if (Offen) return;
        Offen = true;
        Verlassen();
        Klang.Tuer();
        StartCoroutine(Fahren());
    }

    IEnumerator Fahren()
    {
        var start = blatt.position;
        for (float t = 0f; t < 1f; t += Time.deltaTime / 1.4f)
        {
            blatt.position = start + Vector3.up * (hub * Mathf.SmoothStep(0f, 1f, t));
            if (t > 0.6f && riegel != null) riegel.enabled = false;
            yield return null;
        }
        blatt.position = start + Vector3.up * hub;
        if (riegel != null) riegel.enabled = false;
    }
}
