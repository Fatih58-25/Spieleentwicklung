using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

public class Werte : MonoBehaviour
{
    public const int Hoechststufe = 100;

    public static Werte Instanz { get; private set; }
    public static bool Offen => Instanz != null && Instanz.offen;

    public int Stufe { get; private set; } = 1;
    public int Erfahrung { get; private set; }
    public int Punkte { get; private set; }
    public int Staerke { get; private set; }
    public int Schnelligkeit { get; private set; }
    public int Ausdauer { get; private set; }
    public int Leben { get; private set; }
    public float Puste { get; private set; }

    public float MaxPuste => 100f + 3f * Ausdauer;
    public int Bedarf => 60 + 6 * Stufe;

    PlayerMovement bewegung;
    Ruestung ruestung;
    SpielerLeben spielerLeben;
    Animator animator;
    readonly HashSet<int> besiegt = new HashSet<int>();
    float kraft = 1f;
    int schwung;
    bool angegriffen;
    float ruhtBis;
    float aufstiegBis;
    float erfahrungBis;
    string erfahrungText = "";
    bool offen;
    float vorherigeZeit = 1f;
    CursorLockMode vorherigeSperre;
    bool vorherigSichtbar;
    GUIStyle titel, text, knopf, klein;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Zuruecksetzen() => Instanz = null;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Starten()
    {
        var go = new GameObject("WerteWaechter");
        DontDestroyOnLoad(go);
        go.AddComponent<WerteWaechter>();
    }

    void Awake()
    {
        Instanz = this;
        bewegung = GetComponent<PlayerMovement>();
        ruestung = GetComponent<Ruestung>();
        spielerLeben = GetComponent<SpielerLeben>();
        animator = GetComponent<Animator>();
        Puste = MaxPuste;
        if (GetComponent<Schritte>() == null) gameObject.AddComponent<Schritte>();
        EnemyHitReceiver.AnyDamaged += Gegnerschaden;
    }

    void OnDestroy()
    {
        EnemyHitReceiver.AnyDamaged -= Gegnerschaden;
        if (offen) Schliessen();
        if (Instanz == this) Instanz = null;
    }

    void Gegnerschaden(EnemyHitReceiver gegner, float schaden)
    {
        if (gegner == null || gegner.CurrentHealth > 0f || !besiegt.Add(gegner.GetInstanceID())) return;
        Gib(Mathf.RoundToInt(Mathf.Clamp(40f + gegner.MaxHealth * 0.02f, 50f, 220f)));
    }

    public void Gib(int menge)
    {
        if (Stufe >= Hoechststufe || menge <= 0) return;
        Erfahrung += menge;
        erfahrungText = "+" + menge + " Erfahrung";
        erfahrungBis = Time.unscaledTime + 2.5f;
        while (Stufe < Hoechststufe && Erfahrung >= Bedarf)
        {
            Erfahrung -= Bedarf;
            Stufe++;
            Punkte++;
            aufstiegBis = Time.unscaledTime + 3.5f;
        }
        if (Stufe >= Hoechststufe) Erfahrung = 0;
    }

    public void Verteilen(int welcher)
    {
        if (Punkte <= 0) return;
        Punkte--;
        if (welcher == 0) Staerke++;
        else if (welcher == 1) Schnelligkeit++;
        else if (welcher == 2) Ausdauer++;
        else Leben++;
        Anwenden(true);
    }

    void Anwenden(bool erzwingen)
    {
        float neu = (RingTraeger.HatRing ? 1.2f : 1f) * (ruestung != null && ruestung.Angelegt ? Ruestung.Verbesserung : 1f);
        bool anders = !Mathf.Approximately(neu, kraft);
        if (!anders && !erzwingen) return;
        kraft = neu;
        if (bewegung != null)
        {
            bewegung.staerke = kraft;
            bewegung.schadenBonus = 1f + 0.02f * Staerke;
            bewegung.tempoBonus = 1f + 0.006f * Schnelligkeit;
        }
        if (animator != null && anders) animator.speed = Mathf.Min(kraft, 1.35f);
        if (spielerLeben != null) spielerLeben.Staerken(kraft * (1f + 0.03f * Leben));
    }

    void Update()
    {
        Anwenden(false);
        var k = Keyboard.current;
        if (k != null && Tasten.Gedrueckt(Tasten.Aktion.Werte))
        {
            if (offen) Schliessen();
            else if (!InteraktionsZone.GlobalGesperrt && Time.timeScale > 0f) Oeffnen();
        }
        else if (offen && k != null && k.escapeKey.wasPressedThisFrame) Schliessen();

        float dt = Time.deltaTime;
        if (dt <= 0f || bewegung == null) return;
        if (bewegung.IsAttacking && (bewegung.SwingId != schwung || !angegriffen))
        {
            Puste -= bewegung.ComboIndex >= bewegung.attacks.Length ? 14f : 6f;
            ruhtBis = Time.time + 0.8f;
        }
        schwung = bewegung.SwingId;
        angegriffen = bewegung.IsAttacking;
        if (bewegung.Rennt)
        {
            Puste -= 11f * dt;
            ruhtBis = Time.time + 0.6f;
        }
        else if (Time.time >= ruhtBis) Puste += (20f + 0.3f * Ausdauer) * dt;
        Puste = Mathf.Clamp(Puste, 0f, MaxPuste);
        if (Puste <= 0.5f) bewegung.erschoepft = true;
        else if (Puste > MaxPuste * 0.25f) bewegung.erschoepft = false;
    }

    public void Oeffnen()
    {
        if (offen) return;
        offen = true;
        InteraktionsZone.GlobalGesperrt = true;
        vorherigeZeit = Time.timeScale > 0f ? Time.timeScale : 1f;
        Time.timeScale = 0f;
        vorherigeSperre = Cursor.lockState;
        vorherigSichtbar = Cursor.visible;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    public void Schliessen()
    {
        if (!offen) return;
        offen = false;
        InteraktionsZone.GlobalGesperrt = false;
        Time.timeScale = vorherigeZeit;
        Cursor.lockState = vorherigeSperre;
        Cursor.visible = vorherigSichtbar;
    }

    static void Flaeche(Rect r, Color farbe)
    {
        var alt = GUI.color;
        GUI.color = farbe;
        GUI.DrawTexture(r, Texture2D.whiteTexture);
        GUI.color = alt;
    }

    void Stile(float s)
    {
        if (titel == null)
        {
            titel = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
            text = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleLeft, fontStyle = FontStyle.Bold };
            klein = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleLeft };
            knopf = new GUIStyle(GUI.skin.button) { fontStyle = FontStyle.Bold };
        }
        titel.fontSize = Mathf.RoundToInt(34f * s);
        text.fontSize = Mathf.RoundToInt(19f * s);
        klein.fontSize = Mathf.RoundToInt(16f * s);
        knopf.fontSize = Mathf.RoundToInt(28f * s);
        titel.normal.textColor = new Color(0.95f, 0.85f, 0.6f);
        text.normal.textColor = Color.white;
        klein.normal.textColor = new Color(0.75f, 0.8f, 0.85f);
    }

    void OnGUI()
    {
        float s = Screen.height / 1080f;
        Stile(s);
        if (offen)
        {
            GUI.depth = -20;
            Fenster(s);
            return;
        }
        if (Time.timeScale <= 0f || Geschichte.ImFilm) return;

        float x = 30f * s, unten = Screen.height;
        var puste = new Rect(x, unten - 30f * s, 380f * s, 11f * s);
        Flaeche(puste, new Color(0f, 0f, 0f, 0.6f));
        Flaeche(new Rect(puste.x + 2f, puste.y + 2f, (puste.width - 4f) * Puste / MaxPuste, puste.height - 4f), bewegung != null && bewegung.erschoepft ? new Color(0.85f, 0.35f, 0.1f) : new Color(0.95f, 0.8f, 0.25f));
        var balken = new Rect(x, unten - 72f * s, 380f * s, 8f * s);
        Flaeche(balken, new Color(0f, 0f, 0f, 0.6f));
        float anteil = Stufe >= Hoechststufe ? 1f : Erfahrung / (float)Bedarf;
        Flaeche(new Rect(balken.x + 1f, balken.y + 1f, (balken.width - 2f) * anteil, balken.height - 2f), new Color(0.35f, 0.65f, 1f));
        string zeile = "Stufe " + Stufe + (Punkte > 0 ? "   [" + Tasten.Anzeige(Tasten.Aktion.Werte) + "] " + Punkte + (Punkte == 1 ? " Punkt frei" : " Punkte frei") : "   [" + Tasten.Anzeige(Tasten.Aktion.Werte) + "] Werte");
        var oben = new Rect(x, unten - 100f * s, 500f * s, 28f * s);
        text.normal.textColor = Color.black;
        GUI.Label(new Rect(oben.x + 2f, oben.y + 2f, oben.width, oben.height), zeile, text);
        text.normal.textColor = Punkte > 0 ? new Color(1f, 0.85f, 0.35f) : Color.white;
        GUI.Label(oben, zeile, text);
        text.normal.textColor = Color.white;

        if (Time.unscaledTime < erfahrungBis) GUI.Label(new Rect(x, unten - 128f * s, 400f * s, 26f * s), erfahrungText, klein);
        if (Time.unscaledTime < aufstiegBis)
        {
            var r = new Rect(0f, Screen.height * 0.22f, Screen.width, 60f * s);
            GUI.Label(r, "Stufe " + Stufe + " erreicht! +1 Punkt", titel);
        }
    }

    void Fenster(float s)
    {
        Flaeche(new Rect(0f, 0f, Screen.width, Screen.height), new Color(0f, 0f, 0f, 0.7f));
        float b = 860f * s, h = 620f * s;
        var r = new Rect((Screen.width - b) / 2f, (Screen.height - h) / 2f, b, h);
        Flaeche(r, new Color(0.13f, 0.11f, 0.09f, 0.98f));
        GUI.Label(new Rect(r.x, r.y + 14f * s, b, 46f * s), "Charakter", titel);
        float y = r.y + 76f * s;
        GUI.Label(new Rect(r.x + 40f * s, y, 400f * s, 30f * s), "Stufe " + Stufe + " von " + Hoechststufe, text);
        GUI.Label(new Rect(r.x + 460f * s, y, 360f * s, 30f * s), "Freie Punkte: " + Punkte, text);
        y += 36f * s;
        var balken = new Rect(r.x + 40f * s, y, b - 80f * s, 14f * s);
        Flaeche(balken, new Color(0f, 0f, 0f, 0.7f));
        Flaeche(new Rect(balken.x + 2f, balken.y + 2f, (balken.width - 4f) * (Stufe >= Hoechststufe ? 1f : Erfahrung / (float)Bedarf), balken.height - 4f), new Color(0.35f, 0.65f, 1f));
        y += 18f * s;
        GUI.Label(new Rect(r.x + 40f * s, y, b, 28f * s), Stufe >= Hoechststufe ? "Höchste Stufe erreicht." : "Erfahrung " + Erfahrung + " / " + Bedarf + "  (Roboter besiegen und Missionen erfüllen)", klein);
        y += 44f * s;

        string[] namen = { "Stärke", "Schnelligkeit", "Ausdauer", "Leben" };
        int[] wert = { Staerke, Schnelligkeit, Ausdauer, Leben };
        string[] wirkung =
        {
            "Schaden +" + (2 * Staerke) + " %",
            "Lauftempo +" + (0.6f * Schnelligkeit).ToString("0.#") + " %",
            "Puste " + Mathf.RoundToInt(MaxPuste),
            "Leben " + Mathf.CeilToInt(spielerLeben != null ? spielerLeben.maxLeben : 0f)
        };
        for (int i = 0; i < namen.Length; i++)
        {
            GUI.Label(new Rect(r.x + 40f * s, y, 220f * s, 54f * s), namen[i], text);
            GUI.Label(new Rect(r.x + 280f * s, y, 80f * s, 54f * s), wert[i].ToString(), text);
            GUI.Label(new Rect(r.x + 380f * s, y, 320f * s, 54f * s), wirkung[i], klein);
            GUI.enabled = Punkte > 0;
            if (GUI.Button(new Rect(r.xMax - 120f * s, y + 3f * s, 72f * s, 48f * s), "+", knopf)) Verteilen(i);
            GUI.enabled = true;
            y += 66f * s;
        }
        string ausruestung = "Verstärkung durch Ausrüstung: +" + Mathf.RoundToInt((kraft - 1f) * 100f) + " %" + (RingTraeger.HatRing ? "  (Ring)" : "") + (ruestung != null && ruestung.Angelegt ? "  (Rüstung)" : "");
        GUI.Label(new Rect(r.x + 40f * s, y + 8f * s, b - 80f * s, 30f * s), ausruestung, klein);
        GUI.Label(new Rect(r.x + 40f * s, r.yMax - 46f * s, b - 80f * s, 30f * s), "[" + Tasten.Anzeige(Tasten.Aktion.Werte) + "] oder [Esc] schließen", klein);
    }
}

public class WerteWaechter : MonoBehaviour
{
    float naechste;

    void Update()
    {
        if (Werte.Instanz != null || Time.unscaledTime < naechste) return;
        naechste = Time.unscaledTime + 0.25f;
        var spieler = GameObject.FindGameObjectWithTag("Player");
        if (spieler != null && spieler.GetComponent<PlayerMovement>() != null) spieler.AddComponent<Werte>();
    }
}
