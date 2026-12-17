using System.Collections;
using UnityEngine;

public class Tuer : InteraktionsZone
{
    public Transform ziel;
    public GameObject raumBetreten;
    public GameObject raumVerlassen;
    public string hinweis = "[E] Eintreten";
    public string ortsName = "";

    public bool Leise => name.StartsWith("Metro");

    protected override string HinweisText()
    {
        return hinweis;
    }

    protected override bool KannInteragieren()
    {
        return ziel != null && !TuerBlende.Laeuft;
    }

    protected override void Interagieren()
    {
        var spieler = GameObject.FindGameObjectWithTag(spielerTag);
        if (spieler == null) return;
        if (!Leise) Klang.Tuer();
        TuerBlende.Starten(this, spieler);
    }

    Transform figur;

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

    public void Vergessen()
    {
        enabled = false;
        enabled = true;
    }
}

public class TuerBlende : MonoBehaviour
{
    public static bool Laeuft { get; private set; }

    float schwarz;
    string titel = "";
    GUIStyle stil;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Zuruecksetzen()
    {
        Laeuft = false;
    }

    public static void Starten(Tuer tuer, GameObject spieler)
    {
        var blende = new GameObject("TuerBlende").AddComponent<TuerBlende>();
        blende.StartCoroutine(blende.Reisen(tuer, spieler));
    }

    IEnumerator Reisen(Tuer tuer, GameObject spieler)
    {
        Laeuft = true;
        InteraktionsZone.GlobalGesperrt = true;
        var bewegung = spieler.GetComponent<PlayerMovement>();
        if (bewegung != null) bewegung.gesperrt = true;

        yield return Faden(1f, 0.6f);

        titel = tuer.ortsName;
        if (tuer.raumBetreten != null) tuer.raumBetreten.SetActive(true);

        var steuerung = spieler.GetComponent<CharacterController>();
        if (steuerung != null) steuerung.enabled = false;
        spieler.transform.SetPositionAndRotation(tuer.ziel.position, tuer.ziel.rotation);
        Physics.SyncTransforms();
        if (steuerung != null) steuerung.enabled = true;
        if (bewegung != null) bewegung.FallStoppen();

        var befreien = spieler.GetComponent<Befreien>();
        if (befreien != null) befreien.Ortswechsel(tuer.raumBetreten != null ? tuer.ziel.position : (Vector3?)null);
        var kamera = Camera.main != null ? Camera.main.GetComponent<TPSCamera>() : null;
        if (kamera != null) kamera.Blickrichtung(tuer.ziel.eulerAngles.y);

        tuer.Vergessen();
        if (tuer.raumVerlassen != null) tuer.raumVerlassen.SetActive(false);

        yield return new WaitForSeconds(0.8f);
        yield return Faden(0f, 0.6f);

        if (bewegung != null) bewegung.gesperrt = false;
        InteraktionsZone.GlobalGesperrt = false;
        Laeuft = false;
        Destroy(gameObject);
    }

    IEnumerator Faden(float ziel, float dauer)
    {
        float anfang = schwarz;
        for (float t = 0f; t < dauer; t += Time.unscaledDeltaTime)
        {
            schwarz = Mathf.Lerp(anfang, ziel, t / dauer);
            yield return null;
        }
        schwarz = ziel;
    }

    void OnGUI()
    {
        if (schwarz <= 0f) return;
        GUI.depth = -1000;
        var alt = GUI.color;
        GUI.color = new Color(0f, 0f, 0f, schwarz);
        GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), Texture2D.whiteTexture);
        if (!string.IsNullOrEmpty(titel))
        {
            if (stil == null) stil = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontSize = 32 };
            stil.normal.textColor = Color.white;
            GUI.color = new Color(1f, 1f, 1f, schwarz);
            GUI.Label(new Rect(0f, Screen.height * 0.46f, Screen.width, 60f), titel, stil);
        }
        GUI.color = alt;
    }
}
