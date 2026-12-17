using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

[DefaultExecutionOrder(-200)]
public class SpielMenue : MonoBehaviour
{
    enum Seite { Zu, Haupt, Ton, Grafik, Tasten, Spiel, Gesten }

    static SpielMenue instanz;
    static readonly string[] stufenNamen = { "Niedrig", "Mittel", "Hoch" };
    static readonly Dictionary<UniversalRenderPipelineAsset, Vector2> anlagen = new Dictionary<UniversalRenderPipelineAsset, Vector2>();
    static int leistung = 1;
    static Camera eingestellt;
    static bool gemerkt;
    static float lodVorher;
    static int mipVorher;
    public static int Stufen => stufenNamen.Length;
    public static bool Offen => instanz != null && instanz.seite != Seite.Zu;

    Seite seite;
    Tasten.Aktion? warten;
    float vorherigeZeit = 1f;
    CursorLockMode vorherigeSperre;
    bool vorherigSichtbar;
    bool warGesperrt;
    bool laedt;
    Vector2 rollen;
    GUIStyle titel, knopf, text, feld, mitte;
    float lautstaerke = 1f;
    bool stumm;
    int stufeVorher;
    int syncVorher;
    float maus = 1f;
    float sichtfeld = 1f;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Zuruecksetzen() => instanz = null;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Starten()
    {
        if (instanz != null) return;
        var go = new GameObject("SpielMenue");
        DontDestroyOnLoad(go);
        instanz = go.AddComponent<SpielMenue>();
    }

    void Awake()
    {
        stufeVorher = QualitySettings.GetQualityLevel();
        syncVorher = QualitySettings.vSyncCount;
        lautstaerke = PlayerPrefs.GetFloat("Ton_Laut", 1f);
        stumm = PlayerPrefs.GetInt("Ton_Stumm", 0) == 1;
        maus = PlayerPrefs.GetFloat("Maus", 1f);
        sichtfeld = PlayerPrefs.GetFloat("Sichtfeld", 1f);
        int speicher = SystemInfo.graphicsMemorySize;
        Leistungsstufe(PlayerPrefs.GetInt("Leistung", speicher < 3000 ? 0 : speicher < 7000 ? 1 : 2));
        QualitySettings.vSyncCount = PlayerPrefs.GetInt("Grafik_VSync", syncVorher);
        Application.targetFrameRate = PlayerPrefs.GetInt("Grafik_Bilder", -1);
        TonAnwenden();
    }

    void OnApplicationQuit()
    {
        if (!Application.isEditor) return;
        foreach (var a in anlagen)
        {
            a.Key.renderScale = a.Value.x;
            a.Key.shadowDistance = a.Value.y;
        }
        anlagen.Clear();
        if (gemerkt)
        {
            QualitySettings.lodBias = lodVorher;
            QualitySettings.globalTextureMipmapLimit = mipVorher;
            gemerkt = false;
        }
        if (QualitySettings.GetQualityLevel() != stufeVorher) QualitySettings.SetQualityLevel(stufeVorher, false);
        QualitySettings.vSyncCount = syncVorher;
    }

    public static void Leistungsstufe(int stufe)
    {
        leistung = Mathf.Clamp(stufe, 0, stufenNamen.Length - 1);
        if (QualitySettings.GetQualityLevel() != 0) QualitySettings.SetQualityLevel(0, true);
        if (!gemerkt)
        {
            gemerkt = true;
            lodVorher = QualitySettings.lodBias;
            mipVorher = QualitySettings.globalTextureMipmapLimit;
        }
        QualitySettings.lodBias = new[] { 0.45f, 0.65f, 0.9f }[leistung];
        QualitySettings.globalTextureMipmapLimit = new[] { 2, 1, 0 }[leistung];
        if (GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset anlage)
        {
            if (!anlagen.ContainsKey(anlage)) anlagen[anlage] = new Vector2(anlage.renderScale, anlage.shadowDistance);
            anlage.renderScale = new[] { 0.6f, 0.75f, 0.9f }[leistung];
            anlage.shadowDistance = new[] { 0f, 0f, 20f }[leistung];
        }
        eingestellt = null;
    }

    static void KameraAnpassen()
    {
        var kamera = Camera.main;
        if (kamera == null || kamera == eingestellt) return;
        eingestellt = kamera;
        float weite = new[] { 250f, 350f, 500f }[leistung];
        kamera.farClipPlane = weite;
        if (RenderSettings.fog && RenderSettings.fogMode == FogMode.ExponentialSquared) RenderSettings.fogDensity = 1.4f / weite;
    }

    void TonAnwenden() => AudioListener.volume = stumm ? 0f : lautstaerke;

    void Update()
    {
        var k = Keyboard.current;
        if (k == null || laedt || global::Tasten.Schreibt) return;
        if (warten != null)
        {
            foreach (var t in k.allKeys)
            {
                if (t == null || !t.wasPressedThisFrame) continue;
                if (t.keyCode != Key.Escape) global::Tasten.Setze(warten.Value, t.keyCode);
                warten = null;
                break;
            }
        }
        else if (k.escapeKey.wasPressedThisFrame)
        {
            if (seite == Seite.Zu) Oeffnen(Seite.Haupt);
            else if (seite == Seite.Haupt || seite == Seite.Gesten) Schliessen();
            else seite = Seite.Haupt;
        }
        else if (global::Tasten.Gedrueckt(global::Tasten.Aktion.Gesten))
        {
            if (seite == Seite.Zu) Oeffnen(Seite.Gesten);
            else if (seite == Seite.Gesten) Schliessen();
        }
        if (seite != Seite.Zu) Time.timeScale = 0f;
    }

    void LateUpdate()
    {
        KameraAnpassen();
        if (seite == Seite.Zu) return;
        Time.timeScale = 0f;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    void Oeffnen(Seite s)
    {
        if (Time.timeScale <= 0f || FindFirstObjectByType<PlayerMovement>() == null) return;
        seite = s;
        rollen = Vector2.zero;
        vorherigeZeit = 1f;
        vorherigeSperre = Cursor.lockState;
        vorherigSichtbar = Cursor.visible;
        warGesperrt = InteraktionsZone.GlobalGesperrt;
        InteraktionsZone.GlobalGesperrt = true;
        Time.timeScale = 0f;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    public void Schliessen()
    {
        if (seite == Seite.Zu) return;
        seite = Seite.Zu;
        warten = null;
        PlayerPrefs.Save();
        Time.timeScale = vorherigeZeit;
        InteraktionsZone.GlobalGesperrt = warGesperrt;
        Cursor.lockState = vorherigeSperre;
        Cursor.visible = vorherigSichtbar;
    }

    public void Neustart()
    {
        Schliessen();
        StartCoroutine(NeuLaden());
    }

    IEnumerator NeuLaden()
    {
        laedt = true;
        var namen = new List<string>();
        for (int i = 0; i < SceneManager.sceneCount; i++)
        {
            var s = SceneManager.GetSceneAt(i);
            if (s.isLoaded && s.buildIndex >= 0) namen.Add(s.name);
        }
        namen.Remove("TEST SCENE");
        InteraktionsZone.GlobalGesperrt = false;
        Inventar.Neu();
        SpielStand.Neu();
        Time.timeScale = 0f;
        var alte = new List<Scene>();
        for (int i = 0; i < SceneManager.sceneCount; i++) alte.Add(SceneManager.GetSceneAt(i));
        var leer = SceneManager.CreateScene("Neustart" + Time.frameCount);
        SceneManager.SetActiveScene(leer);
        foreach (var s in alte)
            if (s.isLoaded) yield return SceneManager.UnloadSceneAsync(s);
        yield return null;
        Time.timeScale = 1f;
        yield return SceneManager.LoadSceneAsync("TEST SCENE", LoadSceneMode.Additive);
        Time.timeScale = 0f;
        SceneManager.SetActiveScene(SceneManager.GetSceneByName("TEST SCENE"));
        foreach (var n in namen) yield return SceneManager.LoadSceneAsync(n, LoadSceneMode.Additive);
        yield return SceneManager.UnloadSceneAsync(leer);
        yield return null;
        Time.timeScale = 1f;
        laedt = false;
    }

    public void Beenden()
    {
        PlayerPrefs.Save();
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    void Stile(float s)
    {
        if (titel == null)
        {
            titel = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
            text = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleLeft };
            knopf = new GUIStyle(GUI.skin.button);
            feld = new GUIStyle(GUI.skin.box);
            mitte = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
            mitte.normal.textColor = new Color(1f, 0.85f, 0.4f);
            titel.normal.textColor = Color.white;
            text.normal.textColor = Color.white;
        }
        titel.fontSize = Mathf.RoundToInt(40f * s);
        text.fontSize = Mathf.RoundToInt(22f * s);
        knopf.fontSize = Mathf.RoundToInt(22f * s);
        mitte.fontSize = Mathf.RoundToInt(22f * s);
    }

    bool Knopf(Rect r, string name, bool gewaehlt = false)
    {
        var alt = GUI.backgroundColor;
        if (gewaehlt) GUI.backgroundColor = new Color(1f, 0.75f, 0.25f);
        bool gedrueckt = GUI.Button(r, name, knopf);
        GUI.backgroundColor = alt;
        return gedrueckt;
    }

    void OnGUI()
    {
        if (laedt)
        {
            float l = Screen.height / 1080f;
            Stile(l);
            GUI.color = Color.black;
            GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture);
            GUI.color = Color.white;
            GUI.Label(new Rect(0, 0, Screen.width, Screen.height), "Neue Runde wird geladen ...", titel);
            return;
        }
        if (seite == Seite.Zu) return;
        GUI.depth = -100;
        float s = Screen.height / 1080f;
        Stile(s);
        var alt = GUI.color;
        GUI.color = new Color(0f, 0f, 0f, 0.75f);
        GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture);
        GUI.color = alt;

        float breit = (seite == Seite.Haupt ? 460f : 1000f) * s;
        float x = (Screen.width - breit) / 2f;
        float y = 90f * s;
        string kopf = seite == Seite.Haupt ? "Pause" : seite == Seite.Gesten ? "Animationen" : "Einstellungen";
        GUI.Label(new Rect(x, y, breit, 60f * s), kopf, titel);
        y += 90f * s;

        if (seite == Seite.Haupt)
        {
            string mission = Geschichte.MissionsText;
            if (mission != null)
            {
                var feldRect = new Rect(x - 130f * s, y - 16f * s, breit + 260f * s, 52f * s);
                GUI.Box(feldRect, GUIContent.none, feld);
                GUI.Label(feldRect, mission, mitte);
                y += 56f * s;
            }
            if (Knopf(new Rect(x, y, breit, 62f * s), "Spiel fortsetzen")) Schliessen();
            y += 76f * s;
            if (Werte.Instanz != null)
            {
                if (Knopf(new Rect(x, y, breit, 62f * s), Werte.Instanz.Punkte > 0 ? "Charakter (" + Werte.Instanz.Punkte + " Punkte frei)" : "Charakter"))
                {
                    Schliessen();
                    Werte.Instanz.Oeffnen();
                }
                y += 76f * s;
            }
            if (Knopf(new Rect(x, y, breit, 62f * s), Karte.NebelAn ? "Karte: nur Erkundetes zeigen" : "Karte: alles zeigen")) Karte.NebelAn = !Karte.NebelAn;
            y += 76f * s;
            if (Knopf(new Rect(x, y, breit, 62f * s), "Einstellungen")) seite = Seite.Ton;
            y += 76f * s;
            if (Knopf(new Rect(x, y, breit, 62f * s), "Neustart (Runde neu starten)")) Neustart();
            y += 76f * s;
            if (Knopf(new Rect(x, y, breit, 62f * s), "Spiel beenden")) Beenden();
            if (Geschichte.Instanz != null && Geschichte.Instanz.Aktuell != Geschichte.Schritt.Ende)
                if (Knopf(new Rect(Screen.width - 380f * s, Screen.height - 90f * s, 340f * s, 54f * s), "Test: Mission überspringen"))
                {
                    Schliessen();
                    Geschichte.Instanz.Ueberspringen();
                }
            return;
        }
        if (seite == Seite.Gesten)
        {
            Gesten(x, y, breit, s);
            return;
        }

        string[] reiter = { "Ton", "Grafik", "Tastenbelegung", "Spiel" };
        for (int i = 0; i < reiter.Length; i++)
            if (Knopf(new Rect(x + i * breit / 4f, y, breit / 4f - 8f * s, 56f * s), reiter[i], (int)seite == (int)Seite.Ton + i)) { seite = Seite.Ton + i; warten = null; }
        y += 90f * s;

        if (seite == Seite.Ton) TonSeite(x, y, breit, s);
        else if (seite == Seite.Grafik) GrafikSeite(x, y, breit, s);
        else if (seite == Seite.Tasten) TastenSeite(x, y, breit, s);
        else if (seite == Seite.Spiel) SpielSeite(x, y, breit, s);
        if (Knopf(new Rect(x, Screen.height - 100f * s, 260f * s, 60f * s), "Zurück")) { seite = Seite.Haupt; warten = null; }
    }

    float Regler(float x, float y, float b, float s, string name, float wert, float von, float bis, string anzeige)
    {
        GUI.Label(new Rect(x, y, 380f * s, 40f * s), name, text);
        float neu = GUI.HorizontalSlider(new Rect(x + 400f * s, y + 15f * s, b - 540f * s, 30f * s), wert, von, bis);
        GUI.Label(new Rect(x + b - 120f * s, y, 120f * s, 40f * s), anzeige, text);
        return neu;
    }

    void TonSeite(float x, float y, float b, float s)
    {
        float neu = Regler(x, y, b, s, "Gesamtlautstärke", lautstaerke, 0f, 1f, Mathf.RoundToInt(lautstaerke * 100f) + " %");
        if (!Mathf.Approximately(neu, lautstaerke))
        {
            lautstaerke = neu;
            PlayerPrefs.SetFloat("Ton_Laut", neu);
            TonAnwenden();
        }
        GUI.Label(new Rect(x, y + 70f * s, 380f * s, 50f * s), "Ton", text);
        if (Knopf(new Rect(x + 400f * s, y + 70f * s, 200f * s, 50f * s), stumm ? "Aus" : "An", !stumm))
        {
            stumm = !stumm;
            PlayerPrefs.SetInt("Ton_Stumm", stumm ? 1 : 0);
            TonAnwenden();
        }
    }

    void GrafikSeite(float x, float y, float b, float s)
    {
        GUI.Label(new Rect(x, y, 380f * s, 50f * s), "Leistung", text);
        float w = (b - 400f * s) / stufenNamen.Length;
        for (int i = 0; i < stufenNamen.Length; i++)
            if (Knopf(new Rect(x + 400f * s + i * w, y, w - 6f * s, 50f * s), stufenNamen[i], leistung == i))
            {
                Leistungsstufe(i);
                PlayerPrefs.SetInt("Leistung", i);
            }
        y += 70f * s;
        GUI.Label(new Rect(x, y, 380f * s, 50f * s), "Bildschirm", text);
        if (Knopf(new Rect(x + 400f * s, y, 220f * s, 50f * s), "Vollbild", Screen.fullScreen)) Screen.fullScreenMode = FullScreenMode.FullScreenWindow;
        if (Knopf(new Rect(x + 630f * s, y, 220f * s, 50f * s), "Fenster", !Screen.fullScreen)) Screen.fullScreenMode = FullScreenMode.Windowed;
        y += 70f * s;
        GUI.Label(new Rect(x, y, 380f * s, 50f * s), "Auflösung", text);
        int[,] groessen = { { 1280, 720 }, { 1600, 900 }, { 1920, 1080 }, { 2560, 1440 } };
        for (int i = 0; i < 4; i++)
            if (Knopf(new Rect(x + 400f * s + i * 150f * s, y, 144f * s, 50f * s), groessen[i, 0] + "x" + groessen[i, 1], Screen.width == groessen[i, 0] && Screen.height == groessen[i, 1]))
                Screen.SetResolution(groessen[i, 0], groessen[i, 1], Screen.fullScreenMode);
        y += 70f * s;
        GUI.Label(new Rect(x, y, 380f * s, 50f * s), "VSync", text);
        bool sync = QualitySettings.vSyncCount > 0;
        if (Knopf(new Rect(x + 400f * s, y, 200f * s, 50f * s), sync ? "An" : "Aus", sync))
        {
            QualitySettings.vSyncCount = sync ? 0 : 1;
            PlayerPrefs.SetInt("Grafik_VSync", QualitySettings.vSyncCount);
        }
        y += 70f * s;
        GUI.Label(new Rect(x, y, 380f * s, 50f * s), "Bilder pro Sekunde", text);
        int[] grenzen = { 30, 60, 120, -1 };
        for (int i = 0; i < grenzen.Length; i++)
            if (Knopf(new Rect(x + 400f * s + i * 150f * s, y, 144f * s, 50f * s), grenzen[i] < 0 ? "Frei" : grenzen[i].ToString(), Application.targetFrameRate == grenzen[i]))
            {
                Application.targetFrameRate = grenzen[i];
                PlayerPrefs.SetInt("Grafik_Bilder", grenzen[i]);
            }
        y += 70f * s;
        float neu = Regler(x, y, b, s, "Kameraabstand", sichtfeld, 0.6f, 2f, Mathf.RoundToInt(sichtfeld * 100f) + " %");
        if (!Mathf.Approximately(neu, sichtfeld))
        {
            sichtfeld = neu;
            PlayerPrefs.SetFloat("Sichtfeld", neu);
        }
    }

    void TastenSeite(float x, float y, float b, float s)
    {
        var namen = global::Tasten.Namen;
        int je = (namen.Length + 1) / 2;
        for (int i = 0; i < namen.Length; i++)
        {
            float sx = x + (i / je) * b / 2f;
            float sy = y + (i % je) * 56f * s;
            var a = (global::Tasten.Aktion)i;
            GUI.Label(new Rect(sx, sy, 270f * s, 48f * s), namen[i], text);
            if (Knopf(new Rect(sx + 280f * s, sy, 180f * s, 48f * s), warten == a ? "Taste drücken" : global::Tasten.Anzeige(a), warten == a)) warten = a;
        }
        float unten = y + je * 56f * s + 10f * s;
        GUI.Label(new Rect(x, unten, b, 40f * s), "Fest: linke Maustaste Angriff, rechte Maustaste Schild (mit Rüstung), ESC Menü", text);
        if (Knopf(new Rect(x + b - 300f * s, unten + 46f * s, 300f * s, 50f * s), "Standardtasten")) global::Tasten.Zuruecksetzen();
    }

    void SpielSeite(float x, float y, float b, float s)
    {
        float neu = Regler(x, y, b, s, "Mausempfindlichkeit", maus, 0.2f, 3f, Mathf.RoundToInt(maus * 100f) + " %");
        if (!Mathf.Approximately(neu, maus))
        {
            maus = neu;
            PlayerPrefs.SetFloat("Maus", neu);
        }
        var leben = FindFirstObjectByType<SpielerLeben>();
        if (leben == null) return;
        GUI.Label(new Rect(x, y + 70f * s, 380f * s, 50f * s), "Unsterblich", text);
        if (Knopf(new Rect(x + 400f * s, y + 70f * s, 200f * s, 50f * s), leben.unsterblich ? "An" : "Aus", leben.unsterblich)) leben.unsterblich = !leben.unsterblich;
    }

    void Gesten(float x, float y, float b, float s)
    {
        var a = FindFirstObjectByType<SpielerAnimationen>();
        if (a == null || a.gesten == null) return;
        var gruppen = new List<string>();
        foreach (var g in a.gesten)
            if (!string.IsNullOrEmpty(g.gruppe) && !gruppen.Contains(g.gruppe)) gruppen.Add(g.gruppe);
        float hoch = 0f;
        foreach (var gr in gruppen)
        {
            int n = 0;
            foreach (var g in a.gesten) if (g.gruppe == gr) n++;
            hoch += 44f * s + Mathf.Ceil(n / 4f) * 46f * s + 8f * s;
        }
        var sicht = new Rect(x, y, b + 24f * s, Screen.height - y - 40f * s);
        rollen = GUI.BeginScrollView(sicht, rollen, new Rect(0, 0, b, hoch));
        float zy = 0f;
        foreach (var gr in gruppen)
        {
            GUI.Label(new Rect(0, zy, b, 40f * s), gr, text);
            zy += 44f * s;
            int i = 0;
            foreach (var g in a.gesten)
            {
                if (g.gruppe != gr) continue;
                if (Knopf(new Rect((i % 4) * b / 4f, zy + (i / 4) * 46f * s, b / 4f - 6f * s, 42f * s), g.titel))
                {
                    Schliessen();
                    a.Spiele(g);
                }
                i++;
            }
            zy += Mathf.Ceil(i / 4f) * 46f * s + 8f * s;
        }
        GUI.EndScrollView();
    }
}
