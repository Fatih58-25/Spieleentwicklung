using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

public class Karte : MonoBehaviour
{
    const int Hoechstzahl = 9;
    const float Hoechstzoom = 16f;
    const string Speicher = "Wegpunkte";
    const string Zielspeicher = "Wegziel";

    static Karte instanz;

    public static bool Freigeschaltet = true;

    public static bool NebelAn
    {
        get => PlayerPrefs.GetInt("Karte_Nebel", 1) == 1;
        set
        {
            PlayerPrefs.SetInt("Karte_Nebel", value ? 1 : 0);
            if (instanz != null) instanz.neuZeichnen = true;
        }
    }

    public static void NebelZuruecksetzen()
    {
        if (instanz == null) return;
        instanz.erkundet = null;
        instanz.schonOffen = false;
        instanz.zoom = 1f;
        instanz.punkte.Clear();
        instanz.wegziel = "";
        instanz.Sichern();
    }

    public static void ZielSetzen(string titel)
    {
        if (instanz == null) return;
        instanz.wegziel = titel ?? "";
        instanz.Sichern();
    }

    public static bool Erkundet(Vector3 welt)
    {
        return instanz != null && instanz.WarDa(welt);
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Zuruecksetzen()
    {
        instanz = null;
        Freigeschaltet = true;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Starten()
    {
        if (instanz != null) return;
        var go = new GameObject("Karte");
        DontDestroyOnLoad(go);
        instanz = go.AddComponent<Karte>();
    }

    WeltkartenDaten daten;
    bool datenGeladen;
    bool offen;
    float vorherigeZeit = 1f;
    CursorLockMode vorherigeSperre;
    bool vorherigSichtbar;
    PlayerMovement spielerBewegung;
    TPSCamera kamera;
    bool bewegungWarAn;
    bool kameraWarAn;
    Transform spieler;
    GegenstandAufheben[] schluessel;
    Texture2D pfeil;
    string wegziel = "";
    float angekommenBis;
    string angekommen = "";

    readonly List<Vector3> punkte = new List<Vector3>();
    bool dreiD;
    float zoom = 1f;
    Vector2 blick = new Vector2(0.5f, 0.5f);
    Vector3 ziel;
    float drehung;
    float neigung = 50f;
    float abstand = 500f;

    Camera kartenKamera;
    RenderTexture bild;
    bool neuZeichnen;
    float lodVorher;
    bool nebelVorher;

    int maustaste = -1;
    Vector2 druckOrt;
    Vector2 letzterOrt;
    bool gezogen;

    GUIStyle titelStil;
    GUIStyle regionStil;
    GUIStyle textStil;
    GUIStyle mitteStil;
    GUIStyle ecke;

    public bool Offen => offen;
    public bool DreiD => dreiD;
    public float Zoom => zoom;
    public IReadOnlyList<Vector3> Wegpunkte => punkte;
    public string Wegziel => wegziel;

    static Rect Ansicht => new Rect(20f, 62f, Screen.width - 40f, Screen.height - 130f);
    static Rect Umschalter => new Rect(Screen.width - 220f, 14f, 200f, 38f);
    static Rect Nebelschalter => new Rect(Screen.width - 530f, 14f, 300f, 38f);
    static Rect Planschalter => new Rect(20f, 14f, 280f, 38f);

    ZentralePlan plan;
    bool planGeladen;
    bool zentrale;
    float planZoom = 1f;
    Vector2 planMitte;

    public bool ZentraleOffen => offen && zentrale;

    ZentralePlan Zentralplan
    {
        get
        {
            if (!planGeladen)
            {
                plan = Resources.Load<ZentralePlan>("ZentralePlan");
                planGeladen = true;
            }
            return plan;
        }
    }

    void Awake()
    {
        Laden();
        RenderPipelineManager.beginCameraRendering += VorDemBild;
        RenderPipelineManager.endCameraRendering += NachDemBild;
    }

    void OnDestroy()
    {
        if (offen) Schliessen();
        RenderPipelineManager.beginCameraRendering -= VorDemBild;
        RenderPipelineManager.endCameraRendering -= NachDemBild;
        if (bild != null) bild.Release();
        if (instanz == this) instanz = null;
    }

    void Update()
    {
        var k = Keyboard.current;
        Erkunden();
        if (k == null) return;
        if (global::Tasten.Gedrueckt(global::Tasten.Aktion.Karte))
        {
            if (offen) Schliessen();
            else if (!InteraktionsZone.GlobalGesperrt)
            {
                if (Freigeschaltet || Zentralplan != null) Oeffnen();
                else keineKarteBis = Time.unscaledTime + 2.5f;
            }
            return;
        }
        if (!offen) return;
        if (k.escapeKey.wasPressedThisFrame)
        {
            Schliessen();
            return;
        }
        if (k.tabKey.wasPressedThisFrame) KarteWechseln();
        if (zentrale)
        {
            PlanBedienen(k);
            return;
        }
        if (k.vKey.wasPressedThisFrame) Umschalten();
        if (k.nKey.wasPressedThisFrame) NebelAn = !NebelAn;
        if (k.fKey.wasPressedThisFrame) ZumSpieler();
        if (k.hKey.wasPressedThisFrame) NachHause();
        if (k.deleteKey.wasPressedThisFrame || k.backspaceKey.wasPressedThisFrame)
        {
            punkte.Clear();
            wegziel = "";
            Sichern();
        }
        Tasten(k);
        Maus();
        Bildpflege();
    }

    void Tasten(Keyboard k)
    {
        float x = (k.dKey.isPressed || k.rightArrowKey.isPressed ? 1f : 0f) - (k.aKey.isPressed || k.leftArrowKey.isPressed ? 1f : 0f);
        float y = (k.wKey.isPressed || k.upArrowKey.isPressed ? 1f : 0f) - (k.sKey.isPressed || k.downArrowKey.isPressed ? 1f : 0f);
        float dreh = (k.eKey.isPressed ? 1f : 0f) - (k.qKey.isPressed ? 1f : 0f);
        float dt = Time.unscaledDeltaTime;
        if (x != 0f || y != 0f) Schieben(new Vector2(x, -y) * (-700f * dt));
        if (dreiD && dreh != 0f)
        {
            drehung += dreh * 90f * dt;
            neuZeichnen = true;
        }
    }

    void Maus()
    {
        var m = Mouse.current;
        if (m == null) return;
        var roh = m.position.ReadValue();
        var ort = new Vector2(roh.x, Screen.height - roh.y);
        float rad = m.scroll.ReadValue().y;
        if (rad != 0f && Ansicht.Contains(ort)) Zoomen(rad > 0f ? 1 : -1, ort);

        if (maustaste < 0)
        {
            int neu = m.leftButton.wasPressedThisFrame ? 0 : m.rightButton.wasPressedThisFrame ? 1 : -1;
            if (neu < 0) return;
            if (neu == 0 && Planschalter.Contains(ort))
            {
                KarteWechseln();
                return;
            }
            if (neu == 0 && Umschalter.Contains(ort))
            {
                Umschalten();
                return;
            }
            if (neu == 0 && Nebelschalter.Contains(ort))
            {
                NebelAn = !NebelAn;
                return;
            }
            if (!Ansicht.Contains(ort)) return;
            maustaste = neu;
            druckOrt = letzterOrt = ort;
            gezogen = false;
            return;
        }

        var taste = maustaste == 0 ? m.leftButton : m.rightButton;
        var weg = ort - letzterOrt;
        letzterOrt = ort;
        if (!gezogen && (ort - druckOrt).sqrMagnitude > 36f) gezogen = true;
        if (gezogen)
        {
            if (maustaste == 0 || !dreiD) Schieben(weg);
            else
            {
                drehung += weg.x * 0.3f;
                neigung = Mathf.Clamp(neigung + weg.y * 0.25f, 12f, 89f);
                neuZeichnen = true;
            }
        }
        if (taste.isPressed) return;
        if (!gezogen)
        {
            if (maustaste == 0) Markieren(ort);
            else Entfernen(ort, 40f);
        }
        maustaste = -1;
    }

    void Zoomen(int richtung, Vector2 ort)
    {
        if (dreiD)
        {
            abstand = Mathf.Clamp(abstand * (richtung > 0 ? 0.82f : 1.22f), 40f, 4500f);
            neuZeichnen = true;
            return;
        }
        if (daten == null) return;
        var vorher = ZuUv(ort);
        zoom = Mathf.Clamp(zoom * (richtung > 0 ? 1.25f : 0.8f), 1f, Hoechstzoom);
        var ab = (ort - Ansicht.center) / Massstab();
        blick = new Vector2(Mathf.Clamp01(vorher.x - ab.x), Mathf.Clamp01(vorher.y + ab.y));
    }

    void Schieben(Vector2 pixel)
    {
        if (dreiD)
        {
            float je = abstand * 1.2f / Mathf.Max(1f, Ansicht.height);
            var dreh = Quaternion.Euler(0f, drehung, 0f);
            ziel -= dreh * new Vector3(pixel.x * je, 0f, -pixel.y * je);
            neuZeichnen = true;
            return;
        }
        float s = Massstab();
        blick = new Vector2(Mathf.Clamp01(blick.x - pixel.x / s), Mathf.Clamp01(blick.y + pixel.y / s));
    }

    void Umschalten()
    {
        dreiD = !dreiD;
        if (dreiD && daten != null)
        {
            if (spieler != null && Vector2.Distance(blick, new Vector2(0.5f, 0.5f)) < 0.001f && zoom <= 1f) ziel = spieler.position;
            else ziel = new Vector3(daten.ursprung.x + blick.x * daten.groesse, 0f, daten.ursprung.y + blick.y * daten.groesse);
            ziel.y = 0f;
            neuZeichnen = true;
        }
        else if (daten != null)
        {
            blick = new Vector2(Mathf.Clamp01((ziel.x - daten.ursprung.x) / daten.groesse), Mathf.Clamp01((ziel.z - daten.ursprung.y) / daten.groesse));
        }
    }

    void ZumSpieler()
    {
        if (spieler == null || daten == null) return;
        if (zoom < 3f) zoom = 3f;
        blick = new Vector2((spieler.position.x - daten.ursprung.x) / daten.groesse, (spieler.position.z - daten.ursprung.y) / daten.groesse);
        ziel = new Vector3(spieler.position.x, 0f, spieler.position.z);
        abstand = Mathf.Min(abstand, 350f);
        neuZeichnen = true;
    }

    bool AufSchirm(Vector3 welt, out Vector2 gui)
    {
        gui = Vector2.zero;
        if (dreiD)
        {
            if (kartenKamera == null) return false;
            var v = kartenKamera.WorldToViewportPoint(welt);
            if (v.z <= 0f) return false;
            gui = new Vector2(Ansicht.x + v.x * Ansicht.width, Ansicht.y + (1f - v.y) * Ansicht.height);
        }
        else
        {
            if (daten == null) return false;
            float u = (welt.x - daten.ursprung.x) / daten.groesse;
            float w = (welt.z - daten.ursprung.y) / daten.groesse;
            gui = Ansicht.center + new Vector2((u - blick.x) * Massstab(), -(w - blick.y) * Massstab());
        }
        return Ansicht.Contains(gui);
    }

    float Massstab()
    {
        return Mathf.Min(Ansicht.width, Ansicht.height) * zoom;
    }

    Vector2 ZuUv(Vector2 gui)
    {
        var ab = (gui - Ansicht.center) / Massstab();
        return new Vector2(blick.x + ab.x, blick.y - ab.y);
    }

    bool ZuWelt(Vector2 gui, out Vector3 welt)
    {
        welt = Vector3.zero;
        if (!dreiD)
        {
            if (daten == null) return false;
            var uv = ZuUv(gui);
            if (uv.x < 0f || uv.x > 1f || uv.y < 0f || uv.y > 1f) return false;
            welt = new Vector3(daten.ursprung.x + uv.x * daten.groesse, 0f, daten.ursprung.y + uv.y * daten.groesse);
            return true;
        }
        if (kartenKamera == null) return false;
        var strahl = kartenKamera.ViewportPointToRay(new Vector3((gui.x - Ansicht.x) / Ansicht.width, 1f - (gui.y - Ansicht.y) / Ansicht.height, 0f));
        float naechster = float.MaxValue;
        foreach (var h in Physics.RaycastAll(strahl, 12000f, ~0, QueryTriggerInteraction.Ignore))
        {
            if (h.distance >= naechster || h.collider.name == "Grenze") continue;
            naechster = h.distance;
            welt = h.point;
            if (welt.y > 400f) welt.y = 0f;
        }
        if (naechster < float.MaxValue) return true;
        if (!new Plane(Vector3.up, Vector3.zero).Raycast(strahl, out float d)) return false;
        welt = strahl.GetPoint(d);
        return true;
    }

    KartenZiel ZielFinden(string titel)
    {
        foreach (var z in KartenZiel.Alle)
            if (z.titel == titel) return z;
        return null;
    }

    KartenZiel ZielUnter(Vector2 ort, float umkreis)
    {
        KartenZiel beste = null;
        float naechster = umkreis;
        foreach (var z in KartenZiel.Alle)
        {
            if (!AufSchirm(z.Ort, out var p)) continue;
            float d = Vector2.Distance(p, ort);
            if (d > naechster) continue;
            naechster = d;
            beste = z;
        }
        return beste;
    }

    void Waehlen(KartenZiel z)
    {
        wegziel = wegziel == z.titel ? "" : z.titel;
        Sichern();
    }

    void NachHause()
    {
        foreach (var z in KartenZiel.Alle)
        {
            if (!z.haus) continue;
            Waehlen(z);
            return;
        }
    }

    void Markieren(Vector2 ort)
    {
        var marke = ZielUnter(ort, 22f);
        if (marke != null)
        {
            Waehlen(marke);
            return;
        }
        if (Entfernen(ort, 18f)) return;
        if (!ZuWelt(ort, out var welt)) return;
        if (punkte.Count >= Hoechstzahl) punkte.RemoveAt(0);
        punkte.Add(welt);
        Sichern();
    }

    bool Entfernen(Vector2 ort, float umkreis)
    {
        var marke = ZielUnter(ort, umkreis);
        if (marke != null && marke.titel == wegziel)
        {
            wegziel = "";
            Sichern();
            return true;
        }
        int treffer = -1;
        float naechster = umkreis;
        for (int i = 0; i < punkte.Count; i++)
        {
            if (!AufSchirm(punkte[i], out var p)) continue;
            float d = Vector2.Distance(p, ort);
            if (d > naechster) continue;
            naechster = d;
            treffer = i;
        }
        if (treffer < 0) return false;
        punkte.RemoveAt(treffer);
        Sichern();
        return true;
    }

    void Laden()
    {
        punkte.Clear();
        wegziel = PlayerPrefs.GetString(Zielspeicher, "");
        foreach (var eintrag in PlayerPrefs.GetString(Speicher, "").Split('|'))
        {
            var t = eintrag.Split(';');
            if (t.Length != 3) continue;
            if (float.TryParse(t[0], NumberStyles.Float, CultureInfo.InvariantCulture, out float x)
                && float.TryParse(t[1], NumberStyles.Float, CultureInfo.InvariantCulture, out float y)
                && float.TryParse(t[2], NumberStyles.Float, CultureInfo.InvariantCulture, out float z))
                punkte.Add(new Vector3(x, y, z));
        }
    }

    void Sichern()
    {
        var teile = punkte.ConvertAll(p => string.Format(CultureInfo.InvariantCulture, "{0:F1};{1:F1};{2:F1}", p.x, p.y, p.z));
        PlayerPrefs.SetString(Speicher, string.Join("|", teile));
        PlayerPrefs.SetString(Zielspeicher, wegziel);
        PlayerPrefs.Save();
    }

    void Bildpflege()
    {
        if (!dreiD)
        {
            if (kartenKamera != null) kartenKamera.enabled = false;
            return;
        }
        if (kartenKamera == null)
        {
            var go = new GameObject("KartenKamera3D");
            go.transform.SetParent(transform, false);
            kartenKamera = go.AddComponent<Camera>();
            kartenKamera.enabled = false;
            kartenKamera.clearFlags = CameraClearFlags.SolidColor;
            kartenKamera.backgroundColor = new Color(0.45f, 0.55f, 0.66f);
            kartenKamera.nearClipPlane = 2f;
            kartenKamera.farClipPlane = 15000f;
            kartenKamera.fieldOfView = 45f;
            var zusatz = kartenKamera.GetUniversalAdditionalCameraData();
            zusatz.renderShadows = false;
            zusatz.renderPostProcessing = false;
            neuZeichnen = true;
        }
        int b = Mathf.Max(64, Mathf.RoundToInt(Ansicht.width));
        int h = Mathf.Max(64, Mathf.RoundToInt(Ansicht.height));
        if (bild == null || bild.width != b || bild.height != h)
        {
            if (bild != null) bild.Release();
            bild = new RenderTexture(b, h, 24);
            kartenKamera.targetTexture = bild;
            neuZeichnen = true;
        }
        if (neuZeichnen)
        {
            var dreh = Quaternion.Euler(neigung, drehung, 0f);
            kartenKamera.transform.SetPositionAndRotation(ziel - dreh * Vector3.forward * abstand, dreh);
        }
        kartenKamera.enabled = neuZeichnen;
        neuZeichnen = false;
    }

    void VorDemBild(ScriptableRenderContext kontext, Camera cam)
    {
        if (cam != kartenKamera) return;
        lodVorher = QualitySettings.lodBias;
        nebelVorher = RenderSettings.fog;
        QualitySettings.lodBias = lodVorher * 8f;
        RenderSettings.fog = false;
    }

    void NachDemBild(ScriptableRenderContext kontext, Camera cam)
    {
        if (cam != kartenKamera) return;
        QualitySettings.lodBias = lodVorher;
        RenderSettings.fog = nebelVorher;
    }

    void Oeffnen()
    {
        if (!datenGeladen)
        {
            daten = Resources.Load<WeltkartenDaten>("Weltkarte");
            datenGeladen = true;
        }
        offen = true;
        maustaste = -1;
        InteraktionsZone.GlobalGesperrt = true;
        vorherigeZeit = Time.timeScale > 0f ? Time.timeScale : 1f;
        Time.timeScale = 0f;
        vorherigeSperre = Cursor.lockState;
        vorherigSichtbar = Cursor.visible;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        spielerBewegung = FindFirstObjectByType<PlayerMovement>();
        if (spielerBewegung != null)
        {
            bewegungWarAn = spielerBewegung.enabled;
            spielerBewegung.enabled = false;
        }
        kamera = FindFirstObjectByType<TPSCamera>();
        if (kamera != null)
        {
            kameraWarAn = kamera.enabled;
            kamera.enabled = false;
        }
        var s = GameObject.FindGameObjectWithTag("Player");
        spieler = s != null ? s.transform : null;
        schluessel = FindObjectsByType<GegenstandAufheben>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        if (spieler != null) ziel = new Vector3(spieler.position.x, 0f, spieler.position.z);
        if (Camera.main != null) drehung = Camera.main.transform.eulerAngles.y;
        if (NebelAn && !schonOffen && spieler != null && spieler.position.y < 400f) zoom = 5f;
        schonOffen = true;
        if (zoom > 1f) ZumSpieler();
        else blick = new Vector2(0.5f, 0.5f);
        neuZeichnen = true;
        zentrale = Zentralplan != null && (!Freigeschaltet || spieler != null && spieler.position.y > 1000f);
        PlanZuruecksetzen();
    }

    void KarteWechseln()
    {
        if (Zentralplan == null || !Freigeschaltet) return;
        zentrale = !zentrale;
        maustaste = -1;
        neuZeichnen = true;
        if (kartenKamera != null && zentrale) kartenKamera.enabled = false;
        if (zentrale) PlanZuruecksetzen();
    }

    void PlanZuruecksetzen()
    {
        planZoom = 1f;
        if (Zentralplan != null) planMitte = plan.ecke + plan.groesse * 0.5f;
    }

    float PlanMassstab() => Mathf.Min(Ansicht.width / plan.groesse.x, Ansicht.height / plan.groesse.y) * planZoom;

    void PlanBedienen(Keyboard k)
    {
        float x = (k.dKey.isPressed || k.rightArrowKey.isPressed ? 1f : 0f) - (k.aKey.isPressed || k.leftArrowKey.isPressed ? 1f : 0f);
        float y = (k.wKey.isPressed || k.upArrowKey.isPressed ? 1f : 0f) - (k.sKey.isPressed || k.downArrowKey.isPressed ? 1f : 0f);
        planMitte += new Vector2(x, y) * (600f * Time.unscaledDeltaTime / PlanMassstab());
        if (k.fKey.wasPressedThisFrame && spieler != null && spieler.position.y > 1000f)
        {
            planZoom = 3f;
            planMitte = new Vector2(spieler.position.x, spieler.position.z);
        }
        var m = Mouse.current;
        if (m == null) return;
        var roh = m.position.ReadValue();
        var ort = new Vector2(roh.x, Screen.height - roh.y);
        float rad = m.scroll.ReadValue().y;
        if (rad != 0f && Ansicht.Contains(ort)) planZoom = Mathf.Clamp(planZoom * (rad > 0f ? 1.25f : 0.8f), 1f, 8f);
        if (m.leftButton.wasPressedThisFrame)
        {
            if (Planschalter.Contains(ort))
            {
                KarteWechseln();
                return;
            }
            letzterOrt = ort;
        }
        else if (m.leftButton.isPressed)
        {
            var weg = ort - letzterOrt;
            letzterOrt = ort;
            planMitte += new Vector2(-weg.x, weg.y) / PlanMassstab();
        }
        planMitte = Vector2.Max(plan.ecke, Vector2.Min(plan.ecke + plan.groesse, planMitte));
    }

    void ZentraleZeichnen()
    {
        var ansicht = Ansicht;
        Beschriften(new Rect(0f, 12f, Screen.width, 44f), "Plan der Zentrale", titelStil, new Color(0.95f, 0.85f, 0.6f));
        Flaeche(ansicht, new Color(10f / 255f, 16f / 255f, 28f / 255f, 1f));
        float m = PlanMassstab();
        var mitte = new Vector2(ansicht.width, ansicht.height) * 0.5f;
        Vector2 Bild(float x, float z) => mitte + new Vector2((x - planMitte.x) * m, -(z - planMitte.y) * m);
        GUI.BeginGroup(ansicht);
        var oben = Bild(plan.ecke.x, plan.ecke.y + plan.groesse.y);
        if (plan.bild != null) GUI.DrawTexture(new Rect(oben.x, oben.y, plan.groesse.x * m, plan.groesse.y * m), plan.bild, ScaleMode.StretchToFill, false);
        var anlage = Anlage.Instanz;
        foreach (var o in plan.orte)
        {
            var p = Bild(o.ort.x, o.ort.z);
            var farbe = new Color(0.75f, 0.85f, 1f);
            string name = o.name;
            if (o.rechner > 0)
            {
                bool aus = Anlage.Stillgelegt || o.rechner < 3 && anlage != null && anlage.RechnerAus(o.rechner - 1);
                farbe = aus ? new Color(0.35f, 1f, 0.45f) : new Color(1f, 0.62f, 0.15f);
                if (aus) name += " (aus)";
            }
            else if (o.name == "Wächter")
            {
                farbe = new Color(1f, 0.3f, 0.25f);
                if (anlage != null && anlage.BossBesiegt) continue;
            }
            Raute(p, o.rechner > 0 ? 16f : 10f, farbe);
            Beschriften(new Rect(p.x - 150f, p.y + (o.name == "Kern" ? 10f : -36f), 300f, 24f), name, mitteStil, farbe);
        }
        bool drinnen = spieler != null && spieler.position.y > 1000f;
        if (drinnen)
        {
            var p = Bild(spieler.position.x, spieler.position.z);
            var alt = GUI.matrix;
            var farbe = GUI.color;
            GUIUtility.RotateAroundPivot(spieler.eulerAngles.y, p);
            GUI.color = Color.black;
            GUI.DrawTexture(new Rect(p.x - 17f, p.y - 17f, 34f, 34f), pfeil);
            GUI.color = new Color(0.3f, 0.9f, 1f);
            GUI.DrawTexture(new Rect(p.x - 13f, p.y - 13f, 26f, 26f), pfeil);
            GUI.color = farbe;
            GUI.matrix = alt;
        }
        GUI.EndGroup();
        Rahmen(ansicht, new Color(0.95f, 0.85f, 0.6f, 0.9f), 3f);
        float y = ansicht.yMax + 8f;
        Beschriften(new Rect(ansicht.x, y, ansicht.width, 26f), drinnen ? "Orange: Rechner läuft   Grün: abgeschaltet   Rot: Wächter mit der Schlüsselkarte" : "Du bist nicht in der Zentrale. Der Eingang ist im Hauptgebäude in der Mitte der Stadt.", textStil, Color.white);
        Beschriften(new Rect(ansicht.x, y + 28f, ansicht.width, 26f), "Mausrad: Zoom   Ziehen oder [WASD]: verschieben   [F] zu mir   [M]/[Esc] schließen", textStil, new Color(0.8f, 0.85f, 0.9f));
    }

    void SchalterZeichnen()
    {
        if (Zentralplan == null || !Freigeschaltet) return;
        Flaeche(Planschalter, new Color(0.15f, 0.18f, 0.24f, 1f));
        Rahmen(Planschalter, new Color(0.95f, 0.85f, 0.6f, 0.9f), 2f);
        Beschriften(Planschalter, zentrale ? "[Tab] Stadtkarte" : "[Tab] Plan der Zentrale", mitteStil, Color.white);
    }

    void Schliessen()
    {
        if (!offen) return;
        offen = false;
        if (kartenKamera != null) kartenKamera.enabled = false;
        InteraktionsZone.GlobalGesperrt = false;
        Time.timeScale = vorherigeZeit;
        Cursor.lockState = vorherigeSperre;
        Cursor.visible = vorherigSichtbar;
        if (spielerBewegung != null) spielerBewegung.enabled = bewegungWarAn;
        if (kamera != null) kamera.enabled = kameraWarAn;
    }

    void StileErzeugen()
    {
        if (titelStil != null) return;
        titelStil = new GUIStyle(GUI.skin.label);
        titelStil.alignment = TextAnchor.MiddleCenter;
        titelStil.fontSize = 30;
        titelStil.fontStyle = FontStyle.Bold;
        titelStil.normal.textColor = new Color(0.95f, 0.85f, 0.6f);
        regionStil = new GUIStyle(GUI.skin.label);
        regionStil.alignment = TextAnchor.MiddleCenter;
        regionStil.fontSize = 26;
        regionStil.fontStyle = FontStyle.Bold;
        textStil = new GUIStyle(GUI.skin.label);
        textStil.alignment = TextAnchor.MiddleLeft;
        textStil.fontSize = 18;
        textStil.normal.textColor = Color.white;
        mitteStil = new GUIStyle(textStil);
        mitteStil.alignment = TextAnchor.MiddleCenter;
        ecke = new GUIStyle(GUI.skin.label);
        ecke.alignment = TextAnchor.MiddleRight;
        ecke.fontSize = 18;
        ecke.normal.textColor = new Color(1f, 1f, 1f, 0.7f);
        pfeil = new Texture2D(32, 32, TextureFormat.RGBA32, false);
        var px = new Color[32 * 32];
        for (int y = 0; y < 32; y++)
        {
            for (int x = 0; x < 32; x++)
            {
                float breite = (31 - y) * 0.5f;
                bool innen = Mathf.Abs(x - 15.5f) <= breite && y >= 3;
                px[y * 32 + x] = innen ? Color.white : new Color(1f, 1f, 1f, 0f);
            }
        }
        pfeil.SetPixels(px);
        pfeil.Apply();
    }

    static void Flaeche(Rect r, Color farbe)
    {
        var alt = GUI.color;
        GUI.color = farbe;
        GUI.DrawTexture(r, Texture2D.whiteTexture);
        GUI.color = alt;
    }

    static void Rahmen(Rect r, Color farbe, float dicke)
    {
        Flaeche(new Rect(r.x, r.y, r.width, dicke), farbe);
        Flaeche(new Rect(r.x, r.yMax - dicke, r.width, dicke), farbe);
        Flaeche(new Rect(r.x, r.y, dicke, r.height), farbe);
        Flaeche(new Rect(r.xMax - dicke, r.y, dicke, r.height), farbe);
    }

    static void Linie(Rect r, Rect grenze, Color farbe)
    {
        var s = Rect.MinMaxRect(Mathf.Max(r.xMin, grenze.xMin), Mathf.Max(r.yMin, grenze.yMin), Mathf.Min(r.xMax, grenze.xMax), Mathf.Min(r.yMax, grenze.yMax));
        if (s.width > 0f && s.height > 0f) Flaeche(s, farbe);
    }

    static void Raute(Vector2 p, float groesse, Color farbe)
    {
        var alt = GUI.matrix;
        GUIUtility.RotateAroundPivot(45f, p);
        Flaeche(new Rect(p.x - groesse / 2f - 3f, p.y - groesse / 2f - 3f, groesse + 6f, groesse + 6f), Color.black);
        Flaeche(new Rect(p.x - groesse / 2f, p.y - groesse / 2f, groesse, groesse), farbe);
        GUI.matrix = alt;
    }

    void Beschriften(Rect r, string text, GUIStyle stil, Color farbe)
    {
        var alt = stil.normal.textColor;
        stil.normal.textColor = Color.black;
        GUI.Label(new Rect(r.x + 2f, r.y + 2f, r.width, r.height), text, stil);
        stil.normal.textColor = farbe;
        GUI.Label(r, text, stil);
        stil.normal.textColor = alt;
    }

    static Color Punktfarbe(int i)
    {
        return Color.HSVToRGB((0.83f + i * 0.13f) % 1f, 0.75f, 1f);
    }

    string Entfernung(Vector3 p)
    {
        if (spieler == null) return "";
        float d = Vector2.Distance(new Vector2(p.x, p.z), new Vector2(spieler.position.x, spieler.position.z));
        return d < 1000f ? Mathf.RoundToInt(d) + " m" : (d / 1000f).ToString("F1") + " km";
    }

    void OnGUI()
    {
        StileErzeugen();
        if (!offen)
        {
            if (Time.unscaledTime < keineKarteBis) Beschriften(new Rect(0f, Screen.height * 0.2f, Screen.width, 40f), "Du hast noch keine Karte.", mitteStil, Color.white);
            if (InteraktionsZone.GlobalGesperrt) return;
            Wegweiser();
            if (Freigeschaltet || Zentralplan != null) GUI.Label(new Rect(Screen.width - 260f, Screen.height - 74f, 240f, 30f), Freigeschaltet ? "[M] Karte" : "[M] Plan der Zentrale", ecke);
            return;
        }
        Flaeche(new Rect(0f, 0f, Screen.width, Screen.height), new Color(0f, 0f, 0f, 0.85f));
        SchalterZeichnen();
        if (zentrale)
        {
            ZentraleZeichnen();
            return;
        }
        Beschriften(new Rect(0f, 12f, Screen.width, 44f), dreiD ? "Weltkarte in 3D" : "Weltkarte", titelStil, new Color(0.95f, 0.85f, 0.6f));
        Flaeche(Umschalter, new Color(0.15f, 0.18f, 0.24f, 1f));
        Rahmen(Umschalter, new Color(0.95f, 0.85f, 0.6f, 0.9f), 2f);
        Beschriften(Umschalter, dreiD ? "[V] 2D-Ansicht" : "[V] 3D-Ansicht", mitteStil, Color.white);

        var ansicht = Ansicht;
        Flaeche(ansicht, new Color(0.05f, 0.07f, 0.09f, 1f));
        if (dreiD)
        {
            if (bild != null) GUI.DrawTexture(ansicht, bild, ScaleMode.StretchToFill, false);
        }
        else
        {
            if (daten == null || daten.karte == null)
            {
                Beschriften(new Rect(0f, Screen.height * 0.45f, Screen.width, 80f), "Es gibt noch keine Karte. Im Menü Spiel > Karte erstellen wählen.", mitteStil, Color.white);
                return;
            }
            Kartenbild();
        }
        NebelZeichnen();
        Rahmen(ansicht, new Color(0.95f, 0.85f, 0.6f, 0.9f), 3f);
        Flaeche(Nebelschalter, new Color(0.15f, 0.18f, 0.24f, 1f));
        Rahmen(Nebelschalter, new Color(0.95f, 0.85f, 0.6f, 0.9f), 2f);
        Beschriften(Nebelschalter, NebelAn ? "[N] Alles zeigen" : "[N] Nur Erkundetes", mitteStil, Color.white);
        Schluesselzeichen();
        Zielzeichen();
        Spielerzeichen();
        Punktezeichen();

        float y = ansicht.yMax + 8f;
        Beschriften(new Rect(ansicht.x, y, ansicht.width, 26f), dreiD
            ? "Mausrad: Zoom   Links ziehen: verschieben   Rechts ziehen oder [Q]/[E]: drehen   [F] zu mir"
            : "Mausrad: Zoom   Ziehen oder [WASD]: verschieben   [F] zu mir", textStil, Color.white);
        Beschriften(new Rect(ansicht.x, y + 28f, ansicht.width, 26f), "Linksklick: Wegpunkt (auch auf Haus oder Freund)   [H] Weg nach Hause   Rechtsklick: entfernen   [Entf] alle löschen   [M]/[Esc] schließen", textStil, new Color(0.8f, 0.85f, 0.9f));
    }

    void Kartenbild()
    {
        var ansicht = Ansicht;
        float s = Massstab();
        var ganz = new Rect(ansicht.center.x - blick.x * s, ansicht.center.y - (1f - blick.y) * s, s, s);
        var teil = Rect.MinMaxRect(Mathf.Max(ganz.xMin, ansicht.xMin), Mathf.Max(ganz.yMin, ansicht.yMin), Mathf.Min(ganz.xMax, ansicht.xMax), Mathf.Min(ganz.yMax, ansicht.yMax));
        if (teil.width <= 0f || teil.height <= 0f) return;
        var uv = new Rect((teil.x - ganz.x) / s, (ganz.yMax - teil.yMax) / s, teil.width / s, teil.height / s);
        GUI.DrawTextureWithTexCoords(teil, Menschenstadt.KartenBild != null ? Menschenstadt.KartenBild : daten.karte, uv, false);

        if (daten.regionen == null) return;
        foreach (var r in daten.regionen)
        {
            var mitte = ansicht.center + new Vector2(((r.mitte.x - daten.ursprung.x) / daten.groesse - blick.x) * s, -((r.mitte.y - daten.ursprung.y) / daten.groesse - blick.y) * s);
            var gr = r.groesse / daten.groesse * s;
            var k = new Rect(mitte.x - gr.x / 2f, mitte.y - gr.y / 2f, gr.x, gr.y);
            var farbe = new Color(r.farbe.r, r.farbe.g, r.farbe.b, 0.9f);
            Linie(new Rect(k.x, k.y, k.width, 3f), ansicht, farbe);
            Linie(new Rect(k.x, k.yMax - 3f, k.width, 3f), ansicht, farbe);
            Linie(new Rect(k.x, k.y, 3f, k.height), ansicht, farbe);
            Linie(new Rect(k.xMax - 3f, k.y, 3f, k.height), ansicht, farbe);
            if (zoom < 3f && ansicht.Contains(k.center)) Beschriften(new Rect(k.x - 100f, k.center.y - 20f, k.width + 200f, 40f), Menschenstadt.Aktiv != null && r.name == "Slums" ? "Menschenstadt" : r.name, regionStil, r.farbe);
        }
    }

    const float NebelZelle = 6f;
    const float Sichtweite = 45f;

    bool[] erkundet;
    int zellen;
    Color32[] nebelFarben;
    Texture2D nebel;
    bool nebelNeu;
    float naechsteErkundung;
    Vector3 zuletztDa;
    Texture2D nebelSchirm;
    bool schonOffen;
    float keineKarteBis;

    bool NebelBereit()
    {
        if (!datenGeladen)
        {
            daten = Resources.Load<WeltkartenDaten>("Weltkarte");
            datenGeladen = true;
        }
        if (daten == null || daten.groesse <= 0f) return false;
        if (erkundet == null)
        {
            zellen = Mathf.Clamp(Mathf.CeilToInt(daten.groesse / NebelZelle), 16, 768);
            erkundet = new bool[zellen * zellen];
            nebelFarben = new Color32[zellen * zellen];
            for (int i = 0; i < nebelFarben.Length; i++) nebelFarben[i] = new Color32(62, 64, 70, 252);
            if (nebel == null || nebel.width != zellen) nebel = new Texture2D(zellen, zellen, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            nebelNeu = true;
            zuletztDa = new Vector3(float.MaxValue, 0f, 0f);
        }
        return true;
    }

    void Erkunden()
    {
        if (Time.unscaledTime < naechsteErkundung) return;
        naechsteErkundung = Time.unscaledTime + 0.3f;
        if (spieler == null)
        {
            var s = GameObject.FindGameObjectWithTag("Player");
            if (s == null) return;
            spieler = s.transform;
        }
        var p = spieler.position;
        if (p.y > 400f || !NebelBereit()) return;
        if ((p - zuletztDa).sqrMagnitude < 9f) return;
        zuletztDa = p;
        float je = daten.groesse / zellen;
        float u = (p.x - daten.ursprung.x) / je, w = (p.z - daten.ursprung.y) / je;
        float radius = Sichtweite / je;
        for (int y = Mathf.Max(0, Mathf.FloorToInt(w - radius)); y <= Mathf.Min(zellen - 1, Mathf.CeilToInt(w + radius)); y++)
            for (int x = Mathf.Max(0, Mathf.FloorToInt(u - radius)); x <= Mathf.Min(zellen - 1, Mathf.CeilToInt(u + radius)); x++)
            {
                float d = new Vector2(x + 0.5f - u, y + 0.5f - w).magnitude;
                if (d > radius) continue;
                int i = y * zellen + x;
                erkundet[i] = true;
                byte a = (byte)(252f * Mathf.Clamp01((d - radius * 0.7f) / (radius * 0.3f)));
                if (a >= nebelFarben[i].a) continue;
                nebelFarben[i].a = a;
                nebelNeu = true;
            }
    }

    bool WarDa(Vector3 p)
    {
        if (!NebelBereit()) return true;
        float je = daten.groesse / zellen;
        int x = Mathf.FloorToInt((p.x - daten.ursprung.x) / je), y = Mathf.FloorToInt((p.z - daten.ursprung.y) / je);
        return x >= 0 && y >= 0 && x < zellen && y < zellen && erkundet[y * zellen + x];
    }

    void NebelZeichnen()
    {
        if (!NebelAn || !NebelBereit()) return;
        if (nebelNeu)
        {
            nebel.SetPixels32(nebelFarben);
            nebel.Apply();
            nebelNeu = false;
        }
        var ansicht = Ansicht;
        if (!dreiD)
        {
            float s = Massstab();
            var ganz = new Rect(ansicht.center.x - blick.x * s, ansicht.center.y - (1f - blick.y) * s, s, s);
            var teil = Rect.MinMaxRect(Mathf.Max(ganz.xMin, ansicht.xMin), Mathf.Max(ganz.yMin, ansicht.yMin), Mathf.Min(ganz.xMax, ansicht.xMax), Mathf.Min(ganz.yMax, ansicht.yMax));
            if (teil.width <= 0f || teil.height <= 0f) return;
            GUI.DrawTextureWithTexCoords(teil, nebel, new Rect((teil.x - ganz.x) / s, (ganz.yMax - teil.yMax) / s, teil.width / s, teil.height / s), true);
            return;
        }
        if (kartenKamera == null || Event.current.type != EventType.Repaint) return;
        const int B = 128, H = 72;
        if (nebelSchirm == null) nebelSchirm = new Texture2D(B, H, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        var farben = new Color32[B * H];
        float zelle = daten.groesse / zellen;
        var boden = new Plane(Vector3.up, Vector3.zero);
        for (int y = 0; y < H; y++)
            for (int x = 0; x < B; x++)
            {
                var strahl = kartenKamera.ViewportPointToRay(new Vector3((x + 0.5f) / B, (y + 0.5f) / H, 0f));
                if (!boden.Raycast(strahl, out float d)) continue;
                var p = strahl.GetPoint(d);
                int cx = Mathf.FloorToInt((p.x - daten.ursprung.x) / zelle), cy = Mathf.FloorToInt((p.z - daten.ursprung.y) / zelle);
                farben[y * B + x] = cx >= 0 && cy >= 0 && cx < zellen && cy < zellen ? nebelFarben[cy * zellen + cx] : new Color32(62, 64, 70, 252);
            }
        nebelSchirm.SetPixels32(farben);
        nebelSchirm.Apply();
        GUI.DrawTexture(ansicht, nebelSchirm, ScaleMode.StretchToFill, true);
    }

    public const float SuchRadius = 70f;

    public static Vector3 SuchMitte(GegenstandAufheben g)
    {
        float winkel = Mathf.Abs(g.gegenstandName.GetHashCode() % 360) * Mathf.Deg2Rad;
        return g.transform.position + new Vector3(Mathf.Sin(winkel), 0f, Mathf.Cos(winkel)) * SuchRadius * 0.4f;
    }

    Texture2D suchRing;

    Texture2D SuchRingBild()
    {
        if (suchRing != null) return suchRing;
        const int n = 128;
        suchRing = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        var farben = new Color32[n * n];
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float dx = x - n / 2f + 0.5f, dy = y - n / 2f + 0.5f;
                float r = Mathf.Sqrt(dx * dx + dy * dy) / (n / 2f);
                float rand = Mathf.Clamp01(1f - Mathf.Abs(r - 0.96f) / 0.035f);
                float fuell = r < 0.96f ? 0.16f : 0f;
                farben[y * n + x] = new Color(1f, 1f, 1f, Mathf.Max(rand, fuell));
            }
        suchRing.SetPixels32(farben);
        suchRing.Apply();
        return suchRing;
    }

    bool OhneRand(Vector3 welt, out Vector2 gui)
    {
        gui = Vector2.zero;
        if (dreiD)
        {
            if (kartenKamera == null) return false;
            var v = kartenKamera.WorldToViewportPoint(welt);
            if (v.z <= 0f) return false;
            gui = new Vector2(Ansicht.x + v.x * Ansicht.width, Ansicht.y + (1f - v.y) * Ansicht.height);
            return true;
        }
        if (daten == null) return false;
        float u = (welt.x - daten.ursprung.x) / daten.groesse;
        float w = (welt.z - daten.ursprung.y) / daten.groesse;
        gui = Ansicht.center + new Vector2((u - blick.x) * Massstab(), -(w - blick.y) * Massstab());
        return true;
    }

    void Schluesselzeichen()
    {
        if (!SpielStand.Hat("SchluesselOrt") || schluessel == null) return;
        foreach (var g in schluessel)
        {
            if (g == null || g.Genommen) continue;
            if (g.gegenstandName == null || !g.gegenstandName.StartsWith("Schluessel_") || Inventar.Hat(g.gegenstandName)) continue;
            var mitte = SuchMitte(g);
            if (!OhneRand(mitte, out var p) || !OhneRand(mitte + Vector3.right * SuchRadius, out var rand)) continue;
            float px = Mathf.Max(10f, Vector2.Distance(p, rand));
            var kreis = new Rect(p.x - px, p.y - px, px * 2f, px * 2f);
            if (!kreis.Overlaps(Ansicht)) continue;
            var alt = GUI.color;
            GUI.color = new Color(1f, 0.82f, 0.2f, 0.95f);
            GUI.DrawTexture(kreis, SuchRingBild());
            GUI.color = alt;
            if (!Ansicht.Contains(p)) continue;
            string text = g.gegenstandName == "Schluessel_Tor" ? "Torschlüssel (Metro)" : "Computerschlüssel (Scheune)";
            Beschriften(new Rect(p.x - 130f, p.y - 14f, 260f, 28f), text, mitteStil, new Color(1f, 0.9f, 0.4f));
        }
    }

    void Symbol(Vector2 p, KartenZiel z)
    {
        var alt = GUI.color;
        if (z.kreuz)
        {
            var matrix = GUI.matrix;
            GUIUtility.RotateAroundPivot(45f, p);
            Flaeche(new Rect(p.x - 19f, p.y - 6f, 38f, 12f), Color.black);
            Flaeche(new Rect(p.x - 6f, p.y - 19f, 12f, 38f), Color.black);
            Flaeche(new Rect(p.x - 16f, p.y - 3.5f, 32f, 7f), z.farbe);
            Flaeche(new Rect(p.x - 3.5f, p.y - 16f, 7f, 32f), z.farbe);
            GUI.matrix = matrix;
        }
        else if (z.haus)
        {
            GUI.color = Color.black;
            GUI.DrawTexture(new Rect(p.x - 18f, p.y - 20f, 36f, 22f), pfeil);
            Flaeche(new Rect(p.x - 12f, p.y - 3f, 24f, 17f), Color.black);
            GUI.color = z.farbe;
            GUI.DrawTexture(new Rect(p.x - 14f, p.y - 16f, 28f, 17f), pfeil);
            Flaeche(new Rect(p.x - 9f, p.y - 2f, 18f, 13f), z.farbe);
            Flaeche(new Rect(p.x - 3f, p.y + 2f, 6f, 9f), Color.black);
        }
        else
        {
            GUI.color = Color.black;
            GUI.DrawTexture(new Rect(p.x - 14f, p.y - 6f, 28f, 22f), pfeil);
            GUI.color = z.farbe;
            GUI.DrawTexture(new Rect(p.x - 10f, p.y - 2f, 20f, 16f), pfeil);
            Raute(new Vector2(p.x, p.y - 8f), 9f, z.farbe);
        }
        GUI.color = alt;
    }

    void Zielzeichen()
    {
        foreach (var z in KartenZiel.Alle)
        {
            if (!AufSchirm(z.Ort, out var p)) continue;
            bool gewaehlt = z.titel == wegziel;
            if (gewaehlt) Rahmen(new Rect(p.x - 23f, p.y - 25f, 46f, 46f), z.farbe, 3f);
            Symbol(p, z);
            float hoehe = z.haus ? p.y - 16f : p.y + 6f;
            Beschriften(new Rect(p.x + 26f, hoehe, 320f, 28f), z.titel + "  " + Entfernung(z.Ort) + (gewaehlt ? "  (Wegpunkt)" : ""), textStil, z.farbe);
        }
    }

    void Spielerzeichen()
    {
        if (spieler == null || !AufSchirm(spieler.position, out var p)) return;
        var alt = GUI.matrix;
        GUIUtility.RotateAroundPivot(spieler.eulerAngles.y - (dreiD ? drehung : 0f), p);
        var alteFarbe = GUI.color;
        GUI.color = Color.black;
        GUI.DrawTexture(new Rect(p.x - 17f, p.y - 17f, 34f, 34f), pfeil);
        GUI.color = new Color(0.3f, 0.9f, 1f);
        GUI.DrawTexture(new Rect(p.x - 13f, p.y - 13f, 26f, 26f), pfeil);
        GUI.color = alteFarbe;
        GUI.matrix = alt;
    }

    void Punktezeichen()
    {
        for (int i = 0; i < punkte.Count; i++)
        {
            if (!AufSchirm(punkte[i], out var p)) continue;
            var farbe = Punktfarbe(i);
            Flaeche(new Rect(p.x - 1.5f, p.y - 22f, 3f, 22f), farbe);
            Raute(new Vector2(p.x, p.y - 26f), 13f, farbe);
            Flaeche(new Rect(p.x - 4f, p.y - 3f, 8f, 6f), farbe);
            Beschriften(new Rect(p.x + 14f, p.y - 40f, 220f, 28f), (i + 1) + "  " + Entfernung(punkte[i]), textStil, farbe);
        }
    }

    void Wegweiser()
    {
        if (Time.unscaledTime < angekommenBis) Beschriften(new Rect(0f, Screen.height * 0.16f, Screen.width, 40f), angekommen, mitteStil, Color.white);
        var marke = wegziel.Length > 0 ? ZielFinden(wegziel) : null;
        if (punkte.Count == 0 && marke == null) return;
        var cam = Camera.main;
        if (cam == null) return;
        if (spieler == null)
        {
            var s = GameObject.FindGameObjectWithTag("Player");
            if (s == null) return;
            spieler = s.transform;
        }
        if (spieler.position.y > 400f) return;
        if (marke != null) Zielweiser(cam, marke);
        for (int i = 0; i < punkte.Count; i++)
        {
            var v = cam.WorldToScreenPoint(punkte[i] + Vector3.up * 3f);
            var p = new Vector2(v.x, Screen.height - v.y);
            if (v.z < 0f) p = new Vector2(Screen.width - p.x, Screen.height - 40f);
            p.x = Mathf.Clamp(p.x, 40f, Screen.width - 40f);
            p.y = Mathf.Clamp(p.y, 60f, Screen.height - 140f);
            var farbe = Punktfarbe(i);
            Raute(p, 12f, farbe);
            Beschriften(new Rect(p.x - 100f, p.y + 10f, 200f, 26f), (i + 1) + "  " + Entfernung(punkte[i]), mitteStil, farbe);
        }
    }

    void Zielweiser(Camera cam, KartenZiel z)
    {
        var ort = z.Ort;
        var d = ort - spieler.position;
        d.y = 0f;
        if (d.magnitude < 3.5f && Event.current.type == EventType.Repaint)
        {
            angekommen = "Angekommen: " + z.titel;
            angekommenBis = Time.unscaledTime + 2.5f;
            wegziel = "";
            Sichern();
            return;
        }
        var v = cam.WorldToScreenPoint(ort + Vector3.up * 3f);
        var p = new Vector2(v.x, Screen.height - v.y);
        if (v.z < 0f) p = new Vector2(Screen.width - p.x, Screen.height - 40f);
        p.x = Mathf.Clamp(p.x, 40f, Screen.width - 40f);
        p.y = Mathf.Clamp(p.y, 60f, Screen.height - 140f);
        Symbol(p, z);
        Beschriften(new Rect(p.x - 120f, p.y + 16f, 240f, 26f), z.titel + "  " + Entfernung(ort), mitteStil, z.farbe);
    }
}
