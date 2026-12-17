using System.Collections;
using UnityEngine;

public class HausUebergang : MonoBehaviour
{
    static HausUebergang instanz;

    float dunkel;
    string text = "";
    GUIStyle stil;

    public static bool Laeuft { get; private set; }
    public static event System.Action Ausgeschlafen;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Zuruecksetzen()
    {
        instanz = null;
        Laeuft = false;
        Ausgeschlafen = null;
    }

    static HausUebergang Instanz
    {
        get
        {
            if (instanz == null) instanz = new GameObject("HausUebergang").AddComponent<HausUebergang>();
            return instanz;
        }
    }

    public static void Wechseln(GameObject spieler, Transform ziel, bool innen)
    {
        if (!Laeuft) Instanz.StartCoroutine(Instanz.Gehen(spieler, ziel, innen));
    }

    public static void Schlafen(GameObject spieler, Transform liegeplatz, Transform aufstehplatz)
    {
        if (!Laeuft) Instanz.StartCoroutine(Instanz.Ruhen(spieler, liegeplatz, aufstehplatz));
    }

    IEnumerator Gehen(GameObject spieler, Transform ziel, bool innen)
    {
        Sperren(spieler, true);
        Klang.Tuer();
        yield return Blenden(1f, 0.35f);
        Versetzen(spieler, ziel.position, ziel.rotation);
        var befreien = spieler.GetComponent<Befreien>();
        if (befreien != null) befreien.Ortswechsel(innen ? ziel.position : (Vector3?)null);
        yield return new WaitForSeconds(0.25f);
        yield return Blenden(0f, 0.45f);
        Sperren(spieler, false);
    }

    IEnumerator Ruhen(GameObject spieler, Transform liegeplatz, Transform aufstehplatz)
    {
        Sperren(spieler, true);
        var faehigkeiten = spieler.GetComponent<PlayerFaehigkeiten>();
        if (faehigkeiten != null)
        {
            faehigkeiten.Schleichen(false);
            faehigkeiten.SchwertSetzen(false);
        }
        yield return Blenden(1f, 0.8f);

        var animator = spieler.GetComponent<Animator>();
        var controller = spieler.GetComponent<CharacterController>();
        var bewegung = spieler.GetComponent<PlayerMovement>();
        var animationen = spieler.GetComponent<SpielerAnimationen>();
        bool wurzel = animator.applyRootMotion;
        if (bewegung != null) bewegung.enabled = false;
        if (animationen != null) animationen.enabled = false;
        if (faehigkeiten != null) faehigkeiten.enabled = false;
        animator.applyRootMotion = false;
        controller.enabled = false;
        spieler.transform.SetPositionAndRotation(liegeplatz.position, liegeplatz.rotation);
        Kamera(liegeplatz.eulerAngles.y + 90f);
        animator.Play("S_Tod", 0, 0.99f);

        yield return new WaitForSeconds(0.3f);
        text = "Du schläfst ...";
        yield return Blenden(0.35f, 1f);
        yield return new WaitForSeconds(2.5f);
        yield return Blenden(1f, 0.8f);

        var leben = spieler.GetComponent<SpielerLeben>();
        if (leben != null) leben.Ausruhen();
        animator.applyRootMotion = wurzel;
        if (bewegung != null) animator.Play(bewegung.locomotionState, 0, 0f);
        Versetzen(spieler, aufstehplatz.position, aufstehplatz.rotation);
        if (bewegung != null) bewegung.enabled = true;
        if (animationen != null) animationen.enabled = true;
        if (faehigkeiten != null) faehigkeiten.enabled = true;

        text = "Ausgeschlafen. Dein Leben ist wieder voll.";
        yield return new WaitForSeconds(0.3f);
        yield return Blenden(0f, 0.9f);
        Sperren(spieler, false);
        foreach (var w in FindObjectsByType<Waechter>(FindObjectsInactive.Include, FindObjectsSortMode.None)) w.Beruhigen();
        foreach (var w in FindObjectsByType<RoboterWaffe>(FindObjectsInactive.Include, FindObjectsSortMode.None)) w.Beruhigen();
        foreach (var r in FindObjectsByType<RobotAI>(FindObjectsInactive.Include, FindObjectsSortMode.None)) r.Beruhigen();
        Ausgeschlafen?.Invoke();
        yield return new WaitForSeconds(2f);
        if (!Laeuft) text = "";
    }

    void Sperren(GameObject spieler, bool an)
    {
        Laeuft = an;
        InteraktionsZone.GlobalGesperrt = an;
        var bewegung = spieler.GetComponent<PlayerMovement>();
        if (bewegung != null) bewegung.gesperrt = an;
        if (an) text = "";
    }

    static void Versetzen(GameObject spieler, Vector3 ort, Quaternion drehung)
    {
        var controller = spieler.GetComponent<CharacterController>();
        InteraktionsZone.AlleVerlassen();
        controller.enabled = false;
        spieler.transform.SetPositionAndRotation(ort, drehung);
        controller.enabled = true;
        var bewegung = spieler.GetComponent<PlayerMovement>();
        if (bewegung != null) bewegung.FallStoppen();
        Kamera(drehung.eulerAngles.y);
    }

    static void Kamera(float drehung)
    {
        if (Camera.main == null) return;
        var kamera = Camera.main.GetComponent<TPSCamera>();
        if (kamera != null) kamera.Springen(drehung);
    }

    IEnumerator Blenden(float ziel, float dauer)
    {
        float von = dunkel;
        for (float t = 0f; t < dauer; t += Time.deltaTime)
        {
            dunkel = Mathf.Lerp(von, ziel, t / dauer);
            yield return null;
        }
        dunkel = ziel;
    }

    void OnGUI()
    {
        GUI.depth = -50;
        if (dunkel > 0f)
        {
            var alt = GUI.color;
            GUI.color = new Color(0f, 0f, 0f, dunkel);
            GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), Texture2D.whiteTexture);
            GUI.color = alt;
        }
        if (text.Length == 0) return;
        if (stil == null) stil = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
        stil.fontSize = Mathf.RoundToInt(30f * Screen.height / 1080f);
        stil.normal.textColor = Color.white;
        GUI.Label(new Rect(0f, Screen.height * 0.4f, Screen.width, 60f), text, stil);
    }
}
