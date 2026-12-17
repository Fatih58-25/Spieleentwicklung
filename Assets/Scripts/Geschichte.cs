using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

public class Geschichte : MonoBehaviour
{
    public enum Schritt { Aufwachen, Tuer, Besuch, FolgeKai, Treffen, ErstSchlafen, Treffpunkt, Heimweg, KaiStirbt, Trauer, Klopfen, Kiste, Ring, Gefuehl, Buccaneer, Sparring, Schluessel, Belohnung, Ende }

    static readonly string[] missionen =
    {
        "Aufwachen", "Öffne die Tür", "Rede mit Kai", "Folge Kai", "Hör den Rebellen zu", "Geh nach Hause und schlaf",
        "Geh zum Treffpunkt (X auf der Karte)", "Geh nach Hause", "Sprich mit Kai", "Geh ins Haus und ruh dich aus",
        "Sieh an der Tür nach", "Geh zur Stelle mit dem roten X", "Zieh den Ring an (Inventar)", "Folge deinem Gefühl",
        "Sprich mit den Fremden", "Besiege Tenzin im Sparring", "Finde die zwei Schlüssel und kehre ins Lager zurück", "Nimm die Rüstung",
        "Finde die Zentrale unter der Stadt (Karte)"
    };

    const string Ich = "Du";
    const string MeisterName = "Tenzin";
    const string FrauName = "Sela";
    const string SchmiedName = "Meister Orm";
    public const string TorSchluessel = "Schluessel_Tor";
    public const string ComputerSchluessel = "Schluessel_B";
    public const float StumpfFaktor = 0.5f;

    public static bool SchwertStumpf => Instanz != null && !Instanz.FreiesSpiel && Instanz.schwertStumpf;

    [Header("Haus")]
    public Freund kai;
    public NpcFigur kaiFigur;
    public Haustuer ausgang;
    public Transform kopfkissen;
    public Transform aufstehplatz;
    public Transform vorDerTuer;
    public Transform tuerPunkt;
    public Transform angel;
    public Transform[] tuerTeile;
    public GameObject tageslicht;
    public StoryZone tuerZone;

    [Header("Rundgang")]
    public Vector3[] weg;
    public int[] stationen;
    [TextArea(2, 4)]
    public string[] stationTexte;
    public Vector3[] stationBlicke;

    [Header("Rebellen")]
    public GameObject rebellenGruppe;
    public Schlacht schlacht;
    public Transform falk;
    public NpcFigur mira;
    public NpcFigur tarek;

    [Header("Orte")]
    public Transform treffpunkt;
    public GameObject umschlag;
    public StoryZone umschlagZone;
    public GameObject truhe;
    public Animator truheAnimator;
    public StoryZone truheZone;
    public GameObject truheInhalt;
    public GameObject buccaneerGruppe;
    public NpcFigur rurik;
    public NpcFigur sela;
    public NpcFigur schmied;
    public GameObject repo;
    public Sparring sparring;
    public StoryZone sparringZone;
    public StoryZone redeZone;
    public RuestungsStaender staender;
    public GameObject hologrammVorlage;
    public Motorrad motorrad;

    [Header("Kartenzeichen")]
    public KartenZiel zielMetro;
    public KartenZiel zielTreffpunkt;
    public KartenZiel zielKreuz;
    public KartenZiel zielGefuehl;

    [Header("Material")]
    public Texture2D skizze;
    public GameObject blut;
    public Material lache;
    public Material stumpf;
    public Material[] kaiNormal;
    public Material[] kaiBlutig;

    public static Geschichte Instanz { get; private set; }
    public static bool ImFilm => Instanz != null && Instanz.imFilm;

    public static bool DarfSchlafen
    {
        get
        {
            if (Instanz == null) return true;
            var s = Instanz.schritt;
            return s == Schritt.ErstSchlafen || s == Schritt.Treffpunkt || s == Schritt.Trauer || s >= Schritt.Kiste && s != Schritt.Sparring;
        }
    }

    public static string MissionsText
    {
        get
        {
            if (Instanz == null) return null;
            var zentrale = Anlage.Ziel;
            if (zentrale != null) return "Mission: " + zentrale;
            return Instanz.FreiesSpiel ? null : "Tag " + Instanz.Tag + "  ·  Mission: " + Instanz.Mission;
        }
    }

    public Schritt Aktuell => schritt;
    public int Tag { get; private set; } = 1;
    public string Mission => missionen[(int)schritt];
    public bool Bereit { get; private set; }
    public bool Waehlt => waehlt;
    public bool FreiesSpiel { get; private set; }
    public Gespraech Reden => gespraech;

    Schritt schritt;
    bool schwertStumpf;
    bool schluesselHinweis;
    float beileidAb;
    int truheStufe;
    bool waehlt;
    int wahl;
    Gespraech gespraech;
    Transform spieler;
    CharacterController spielerKoerper;
    PlayerMovement bewegung;
    PlayerFaehigkeiten faehigkeiten;
    SpielerAnimationen animationen;
    SpielerLeben leben;
    Ruestung ruestung;
    Animator spielerAnimator;
    TPSCamera tps;
    Camera cam;
    Verletzt verletzt;

    bool imFilm;
    bool kameraFilm;
    bool ich;
    float ichDreh, ichNeig;
    Vector3 filmOrt;
    Quaternion filmDreh;
    float filmTempo = 6f;
    readonly List<Renderer> versteckt = new List<Renderer>();

    float dunkel;
    float lider;
    float blendung;
    float gefuehl;
    bool zeigtSkizze;
    bool zeigtBrief;
    bool hologrammWunsch;
    bool holoLaeuft;
    int holoWahl;
    int figurWahl;
    int mengeWahl;
    int welt;
    bool baut;
    bool nameFertig;
    string eingabe = "";
    float overlaySeit;
    bool overlayZu;
    Vector2 rollen;
    float bannerBis;
    string banner = "";

    int wegIndex, station;
    bool unterwegs, wartet;
    float stationBis, rufAb, festSeit;
    Vector3 festOrt;
    float klopfAb;
    bool laeuftSzene;
    Texture2D dreieck;
    Texture2D rand;
    GUIStyle bannerStil, briefStil, briefTitel, knopf;
    Vector3 rurikOrt, selaOrt;
    Quaternion rurikDreh, selaDreh;

    public const string BriefTitelText = "Ein Brief von Opa";
    public static string BriefText =>
        SpielerWahl.Je("Mein Junge, mein geliebter Enkel ", "Mein Kind, meine geliebte Enkelin ") + SpielerWahl.Name + ",\n\n" +
        "wenn du diesen Brief liest, bin ich wahrscheinlich gestorben. Verzeih mir, dass ich dir das alles nicht selbst erzählen konnte.\n\n" +
        "Ich habe dich aufwachsen sehen und jeden Tag überlegt, ob ich dir die Wahrheit sagen soll. Solange du nichts wusstest, haben dich die Maschinen für " + SpielerWahl.Je("einen gewöhnlichen Jungen", "ein gewöhnliches Mädchen") + " gehalten. Dein Nichtwissen war dein Schutz, und mein Schweigen war meine Angst.\n\n" +
        "Als die Maschinen die Stadt übernahmen, habe ich gekämpft. Ich habe Freunde verloren, gute Menschen, die an mich geglaubt haben. Jahrelang habe ich mich versteckt und auf jemanden gewartet, der stärker ist als ich.\n\n" +
        "Dieses Schwert hat mich durch viele Nächte begleitet. Jetzt gehört es dir.\n\n" +
        "In der Kiste liegt außerdem ein alter Schlüssel. Er öffnet die Tore der Stadt. Hinter diesen Toren steht der Supercomputer, der alle Maschinen kontrolliert. Du musst ihn finden und abschalten, dann sind die Maschinen machtlos.\n\n" +
        "Hör mir gut zu: Du bist kein gewöhnlicher Mensch. Vielleicht hast du es schon immer gewusst, vielleicht war es dir auch nicht bewusst, aber du bist " + SpielerWahl.Je("der letzte Nachfahre", "die letzte Nachfahrin") + " eines besonderen Volkes. Wir sind Lunaria und besitzen übermenschliche Kräfte. Der Ring kanalisiert die Kräfte, die in dir schlummern, und mit diesen Kräften kannst du die Menschheit endlich aus der Tyrannei der Maschinen befreien.\n\n" +
        "Ich habe es leider nicht geschafft.\n\n" +
        "Dein Opa";

    void Awake()
    {
        Instanz = this;
        gespraech = gameObject.AddComponent<Gespraech>();
    }

    void OnEnable()
    {
        HausUebergang.Ausgeschlafen += Ausgeschlafen;
        Rebell.Gefallen += Beileid;
    }

    void OnDisable()
    {
        HausUebergang.Ausgeschlafen -= Ausgeschlafen;
        Rebell.Gefallen -= Beileid;
    }

    void OnDestroy()
    {
        if (Instanz == this) Instanz = null;
    }

    IEnumerator Start()
    {
        dunkel = 1f;
        Karte.Freigeschaltet = false;
        Karte.NebelZuruecksetzen();
        foreach (var z in new[] { zielMetro, zielTreffpunkt, zielKreuz, zielGefuehl })
            if (z != null) z.enabled = false;
        yield return null;
        while (FindFirstObjectByType<WeltLader>() != null) yield return null;
        GameObject figur = null;
        while (figur == null)
        {
            figur = GameObject.FindGameObjectWithTag("Player");
            yield return null;
        }
        spieler = figur.transform;
        spielerKoerper = figur.GetComponent<CharacterController>();
        bewegung = figur.GetComponent<PlayerMovement>();
        faehigkeiten = figur.GetComponent<PlayerFaehigkeiten>();
        animationen = figur.GetComponent<SpielerAnimationen>();
        leben = figur.GetComponent<SpielerLeben>();
        ruestung = figur.GetComponent<Ruestung>();
        spielerAnimator = figur.GetComponent<Animator>();
        cam = Camera.main;
        tps = cam != null ? cam.GetComponent<TPSCamera>() : null;

        faehigkeiten.Ausruesten("");
        kai.gesteuert = true;
        verletzt = kaiFigur.gameObject.AddComponent<Verletzt>();
        verletzt.figur = kaiFigur;
        verletzt.enabled = false;
        if (buccaneerGruppe != null) buccaneerGruppe.SetActive(false);
        if (truhe != null) truhe.SetActive(false);
        umschlag.SetActive(false);
        tageslicht.SetActive(false);
        if (staender != null)
        {
            staender.gesperrt = true;
            staender.gameObject.SetActive(false);
        }
        if (motorrad != null)
        {
            motorrad.Frei = false;
            motorrad.gameObject.SetActive(false);
        }
        rurikOrt = rurik.transform.position;
        rurikDreh = rurik.transform.rotation;
        selaOrt = sela.transform.position;
        selaDreh = sela.transform.rotation;
        tuerZone.Aktion = () => Wechsle(Schritt.Besuch);
        umschlagZone.Aktion = () => StartCoroutine(Umschlag());
        truheZone.Aktion = TruheBenutzen;
        sparringZone.Aktion = SparringStarten;
        if (redeZone != null) redeZone.Aktion = () => StartCoroutine(SchluesselHinweise());
        yield return Auswaehlen();
        Bereit = true;
        if (FreiesSpiel) FreiStarten();
        else Wechsle(Schritt.Aufwachen);
    }

    IEnumerator Auswaehlen()
    {
        waehlt = true;
        wahl = 0;
        figurWahl = 0;
        mengeWahl = 0;
        welt = 0;
        baut = false;
        bool mitStadt = Menschenstadt.Vorhanden;
        nameFertig = false;
        eingabe = SpielerWahl.Gespeichert;
        var frau = bewegung.GetComponent<FrauFigur>();
        InteraktionsZone.GlobalGesperrt = true;
        Time.timeScale = 0f;
        bool bewegungWarAn = bewegung.enabled;
        bool kameraWarAn = tps != null && tps.enabled;
        bool faehigkeitenWarAn = faehigkeiten.enabled;
        bool animationenWarAn = animationen != null && animationen.enabled;
        bewegung.enabled = false;
        faehigkeiten.enabled = false;
        if (animationen != null) animationen.enabled = false;
        if (tps != null) tps.enabled = false;
        while (wahl == 0)
        {
            Time.timeScale = 0f;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            var k = Keyboard.current;
            int taste = 0;
            if (k != null && (k.digit1Key.wasPressedThisFrame || k.numpad1Key.wasPressedThisFrame)) taste = 1;
            else if (k != null && (k.digit2Key.wasPressedThisFrame || k.numpad2Key.wasPressedThisFrame)) taste = 2;
            else if (k != null && (k.digit3Key.wasPressedThisFrame || k.numpad3Key.wasPressedThisFrame)) taste = 3;
            Tasten.Schreibt = true;
            if (k != null && k.escapeKey.wasPressedThisFrame) Zurueck();
            else if (frau != null && figurWahl == 0)
            {
                if (taste == 1 || taste == 2) figurWahl = taste;
            }
            else if (!nameFertig)
            {
                if (k != null && (k.enterKey.wasPressedThisFrame || k.numpadEnterKey.wasPressedThisFrame)) NameBestaetigen();
            }
            else if (mitStadt && welt == 0) welt = taste < 3 ? taste : 0;
            else if (mengeWahl == 0) mengeWahl = taste;
            else if (taste == 1 || taste == 2) wahl = taste;
            yield return null;
        }
        Tasten.Schreibt = false;
        Menge.Stufe = mengeWahl - 1;
        foreach (var v in FindObjectsByType<WaechterVerwaltung>(FindObjectsSortMode.None)) v.Anpassen();
        foreach (var v in FindObjectsByType<BewohnerVerwaltung>(FindObjectsSortMode.None)) v.Anpassen();
        if (welt == 2)
        {
            baut = true;
            yield return null;
            yield return null;
            var stadt = Menschenstadt.Bauen();
            if (stadt != null) stadt.Uebernehmen();
            yield return null;
            baut = false;
            Time.timeScale = 0f;
        }
        FreiesSpiel = wahl == 2;
        waehlt = false;
        faehigkeiten.enabled = faehigkeitenWarAn;
        if (animationen != null) animationen.enabled = animationenWarAn;
        if (SpielerWahl.Weiblich && frau != null) frau.Anlegen();
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
        bewegung.enabled = bewegungWarAn;
        if (tps != null) tps.enabled = kameraWarAn;
        InteraktionsZone.GlobalGesperrt = false;
        Time.timeScale = 1f;
        yield return null;
    }

    void FreiStarten()
    {
        schritt = Schritt.Ende;
        dunkel = 0f;
        Karte.Freigeschaltet = true;
        if (zielMetro != null) zielMetro.enabled = true;
        tuerZone.Aktiv = umschlagZone.Aktiv = truheZone.Aktiv = sparringZone.Aktiv = false;
        if (redeZone != null) redeZone.Aktiv = false;
        if (ausgang != null) ausgang.gameObject.SetActive(true);
        kai.gesteuert = false;
        Inventar.Hinzufuegen("Ring", "Ring der Lunaria", "Der Ring deines Volkes. Er kanalisiert deine Kräfte (+20 %).", GegenstandArt.Ring, null);
        Inventar.Hinzufuegen("Schwert", "Schwert des Opas", "Die Klinge, die dein Opa getragen hat.", GegenstandArt.Waffe, null);
        Inventar.Hinzufuegen("OpaBrief", "Brief von Opa", "Der letzte Brief deines Opas.", GegenstandArt.Brief, null, BriefTitelText, BriefText);
        string name, beschreibung;
        Inventar.StandardInfo("Schluessel_A", out name, out beschreibung);
        Inventar.Hinzufuegen("Schluessel_A", name, beschreibung, GegenstandArt.Schluessel, null);
        Inventar.StandardInfo(TorSchluessel, out name, out beschreibung);
        Inventar.Hinzufuegen(TorSchluessel, name, beschreibung, GegenstandArt.Schluessel, null);
        SchluesselWissen();
        SpielStand.Setze("SchluesselOrt");
        faehigkeiten.Ausruesten("Schwert");
        LagerZeigen();
        if (staender != null) staender.gesperrt = false;
        if (motorrad != null) motorrad.Frei = true;
        gespraech.Zuruf("", "Freies Spielen: Die Stadt gehört dir. Rüstung und Motorrad warten bei den Buccaneers, die Karte öffnest du mit [M].", 8f);
    }

    void AuswahlZeichnen()
    {
        GUI.depth = -90;
        float s = Screen.height / 1080f;
        Flaeche(new Rect(0f, 0f, Screen.width, Screen.height), new Color(0.02f, 0.03f, 0.05f));
        var kopf = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontSize = Mathf.RoundToInt(54f * s), fontStyle = FontStyle.Bold };
        kopf.normal.textColor = new Color(1f, 0.85f, 0.4f);
        var zeile = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontSize = Mathf.RoundToInt(24f * s), wordWrap = true };
        zeile.normal.textColor = new Color(0.75f, 0.8f, 0.88f);
        var taste = new GUIStyle(GUI.skin.button) { fontSize = Mathf.RoundToInt(32f * s), fontStyle = FontStyle.Bold };
        float breit = 620f * s;
        float x = (Screen.width - breit) / 2f;
        float y = Screen.height * 0.22f;
        var frau = bewegung != null ? bewegung.GetComponent<FrauFigur>() : null;
        if (frau != null && figurWahl == 0)
        {
            FigurZeichnen(frau, s, kopf, taste);
            return;
        }
        if (!nameFertig)
        {
            NameZeichnen(s, x, y, breit, kopf, zeile, taste);
            return;
        }
        if (baut)
        {
            GUI.Label(new Rect(0f, Screen.height * 0.42f, Screen.width, 80f * s), "Die Stadt wird gebaut ...", kopf);
            return;
        }
        if (welt == 0 && Menschenstadt.Vorhanden)
        {
            GUI.Label(new Rect(x - 200f * s, y, breit + 400f * s, 80f * s), "Wo willst du leben?", kopf);
            y += 140f * s;
            if (GUI.Button(new Rect(x, y, breit, 90f * s), "[1]  Die Slums", taste)) welt = 1;
            GUI.Label(new Rect(x - 100f * s, y + 94f * s, breit + 200f * s, 40f * s), "Die Welt wie bisher", zeile);
            y += 180f * s;
            if (GUI.Button(new Rect(x, y, breit, 90f * s), "[2]  Menschliche Stadt", taste)) welt = 2;
            GUI.Label(new Rect(x - 100f * s, y + 94f * s, breit + 200f * s, 40f * s), "Gassen, Plätze und Häuser, so weit man sieht", zeile);
            ZurueckKnopf(x, y + 170f * s, breit, s, taste);
            return;
        }
        if (mengeWahl == 0)
        {
            MengeZeichnen(s, x, y, breit, kopf, zeile, taste);
            return;
        }
        GUI.Label(new Rect(x - 200f * s, y, breit + 400f * s, 80f * s), "Wie willst du spielen?", kopf);
        y += 140f * s;
        if (GUI.Button(new Rect(x, y, breit, 90f * s), "[1]  Story Mode", taste)) wahl = 1;
        GUI.Label(new Rect(x, y + 94f * s, breit, 40f * s), "Die Geschichte von Anfang an", zeile);
        y += 180f * s;
        if (GUI.Button(new Rect(x, y, breit, 90f * s), "[2]  Freies Spielen", taste)) wahl = 2;
        GUI.Label(new Rect(x, y + 94f * s, breit, 40f * s), "Alles offen, keine Missionen", zeile);
        ZurueckKnopf(x, y + 170f * s, breit, s, taste);
    }

    void MengeZeichnen(float s, float x, float y, float breit, GUIStyle kopf, GUIStyle zeile, GUIStyle taste)
    {
        GUI.Label(new Rect(x - 300f * s, y, breit + 600f * s, 80f * s), "Wie viele Menschen und Roboter?", kopf);
        y += 120f * s;
        string[] namen = { "Viel", "Mittel", "Wenig" };
        string[] zusatz = { "Volle Straßen, für starke PCs", "Für normale PCs", "Für schwache PCs" };
        var alt = GUI.backgroundColor;
        for (int i = 0; i < namen.Length; i++)
        {
            GUI.backgroundColor = Menge.Stufe == i ? new Color(1f, 0.75f, 0.25f) : alt;
            if (GUI.Button(new Rect(x, y, breit, 90f * s), "[" + (i + 1) + "]  " + namen[i], taste)) mengeWahl = i + 1;
            GUI.backgroundColor = alt;
            GUI.Label(new Rect(x - 100f * s, y + 92f * s, breit + 200f * s, 40f * s), zusatz[i], zeile);
            y += 160f * s;
        }
        ZurueckKnopf(x, y, breit, s, taste);
    }

    void ZurueckKnopf(float x, float y, float breit, float s, GUIStyle taste)
    {
        if (GUI.Button(new Rect(x + breit * 0.2f, y, breit * 0.6f, 64f * s), "[Esc]  Zurück", taste)) Zurueck();
    }

    void Zurueck()
    {
        if (!nameFertig)
        {
            if (bewegung != null && bewegung.GetComponent<FrauFigur>() != null) figurWahl = 0;
        }
        else if (mengeWahl != 0) mengeWahl = 0;
        else if (Menschenstadt.Vorhanden && welt != 0) welt = 0;
        else nameFertig = false;
    }

    void FigurZeichnen(FrauFigur frau, float s, GUIStyle kopf, GUIStyle taste)
    {
        GUI.Label(new Rect(0f, 90f * s, Screen.width, 80f * s), "Wen willst du spielen?", kopf);
        float breit = 440f * s, hoch = 660f * s, luecke = 90f * s;
        float x = Screen.width / 2f - breit - luecke / 2f;
        float y = 210f * s;
        for (int i = 0; i < 2; i++)
        {
            var feld = new Rect(x + i * (breit + luecke), y, breit, hoch);
            Flaeche(feld, new Color(0.09f, 0.11f, 0.16f));
            var bild = i == 0 ? frau.bildMann : frau.bildFrau;
            if (bild != null) GUI.DrawTexture(feld, bild, ScaleMode.ScaleToFit);
            bool geklickt = GUI.Button(feld, GUIContent.none, GUIStyle.none);
            if (GUI.Button(new Rect(feld.x, feld.yMax + 16f * s, breit, 80f * s), i == 0 ? "[1]  Mann" : "[2]  Frau", taste) || geklickt) figurWahl = i + 1;
        }
    }

    void NameZeichnen(float s, float x, float y, float breit, GUIStyle kopf, GUIStyle zeile, GUIStyle taste)
    {
        SpielerWahl.Weiblich = figurWahl == 2;
        var e = Event.current;
        if (e.type == EventType.KeyDown && (e.keyCode == KeyCode.Return || e.keyCode == KeyCode.KeypadEnter || e.character == '\n'))
        {
            e.Use();
            NameBestaetigen();
            return;
        }
        GUI.Label(new Rect(x - 200f * s, y, breit + 400f * s, 80f * s), "Wie heißt du?", kopf);
        y += 140f * s;
        var feld = new GUIStyle(GUI.skin.textField) { alignment = TextAnchor.MiddleCenter, fontSize = Mathf.RoundToInt(40f * s), fontStyle = FontStyle.Bold };
        GUI.SetNextControlName("name");
        eingabe = GUI.TextField(new Rect(x, y, breit, 90f * s), eingabe, SpielerWahl.Laenge, feld);
        GUI.FocusControl("name");
        GUI.Label(new Rect(x, y + 100f * s, breit, 40f * s), "So werden dich alle ansprechen", zeile);
        y += 190f * s;
        if (GUI.Button(new Rect(x, y, breit, 90f * s), "[Enter]  Weiter", taste)) NameBestaetigen();
        if (bewegung != null && bewegung.GetComponent<FrauFigur>() != null) ZurueckKnopf(x, y + 110f * s, breit, s, taste);
    }

    void NameBestaetigen()
    {
        if (nameFertig) return;
        SpielerWahl.Weiblich = figurWahl == 2;
        SpielerWahl.Benennen(eingabe);
        nameFertig = true;
    }

    public void Wechsle(Schritt neu)
    {
        schritt = neu;
        if (neu != Schritt.Aufwachen && neu != Schritt.Besuch && neu != Schritt.Treffen && neu != Schritt.KaiStirbt && neu != Schritt.Buccaneer)
        {
            banner = "Neue Mission: " + Mission;
            bannerBis = Time.time + 4f;
        }
        tuerZone.Aktiv = neu == Schritt.Tuer;
        umschlagZone.Aktiv = neu == Schritt.Klopfen;
        truheZone.Aktiv = neu == Schritt.Kiste;
        if (neu == Schritt.Kiste)
        {
            truheStufe = 0;
            truheZone.aufforderung = "Kiste öffnen";
        }
        sparringZone.Aktiv = neu == Schritt.Sparring;
        if (redeZone != null) redeZone.Aktiv = neu == Schritt.Schluessel;
        if (ausgang != null) ausgang.gameObject.SetActive(neu != Schritt.Aufwachen && neu != Schritt.Tuer && neu != Schritt.Besuch && neu != Schritt.Klopfen);

        switch (neu)
        {
            case Schritt.Aufwachen:
                StartCoroutine(Aufwachen());
                break;
            case Schritt.Tuer:
                klopfAb = Time.time + 5f;
                break;
            case Schritt.Besuch:
                StartCoroutine(Besuch());
                break;
            case Schritt.FolgeKai:
                KaiNachDraussen();
                wegIndex = 0;
                station = 0;
                unterwegs = false;
                wartet = false;
                stationBis = 0f;
                break;
            case Schritt.Treffen:
                StartCoroutine(Treffen());
                break;
            case Schritt.ErstSchlafen:
                Zeichen(zielKreuz: false, treff: true);
                Weiser("Zuhause");
                break;
            case Schritt.Treffpunkt:
                Weiser(zielTreffpunkt.titel);
                break;
            case Schritt.Heimweg:
                Zeichen(false, false);
                Weiser("Zuhause");
                KaiVerletztHinstellen();
                break;
            case Schritt.KaiStirbt:
                StartCoroutine(Abschied());
                break;
            case Schritt.Trauer:
                Weiser("Zuhause");
                break;
            case Schritt.Klopfen:
                umschlag.SetActive(true);
                klopfAb = Time.time + 1.5f;
                Weiser("");
                break;
            case Schritt.Kiste:
                umschlag.SetActive(false);
                truhe.SetActive(true);
                zielKreuz.enabled = true;
                Weiser(zielKreuz.titel);
                break;
            case Schritt.Ring:
                zielKreuz.enabled = false;
                Weiser("");
                break;
            case Schritt.Gefuehl:
                LagerZeigen();
                zielGefuehl.enabled = true;
                Weiser(zielGefuehl.titel);
                StartCoroutine(Fuehlen());
                break;
            case Schritt.Buccaneer:
                LagerZeigen();
                zielGefuehl.enabled = false;
                Weiser("");
                StartCoroutine(Fremde());
                break;
            case Schritt.Sparring:
                LagerZeigen();
                break;
            case Schritt.Schluessel:
                LagerZeigen();
                schluesselHinweis = false;
                break;
            case Schritt.Belohnung:
                LagerZeigen();
                schwertStumpf = false;
                staender.gesperrt = false;
                break;
            case Schritt.Ende:
                LagerZeigen();
                Weiser("Zentrale");
                schwertStumpf = false;
                motorrad.Frei = true;
                break;
        }
    }

    void SchluesselWissen()
    {
        SpielStand.Setze("SchluesselWissen");
        Inventar.Beschreiben("Schluessel_A", "Opas Schlüssel", "Opas Schlüssel. Er öffnet nicht das Tor der Stadt, sondern dient dazu, einen der beiden Computer abzuschalten.");
    }

    void SchluesselGeben()
    {
        string name, beschreibung;
        foreach (var id in new[] { TorSchluessel, ComputerSchluessel })
        {
            Inventar.StandardInfo(id, out name, out beschreibung);
            Inventar.Hinzufuegen(id, name, beschreibung, GegenstandArt.Schluessel, null);
        }
    }

    void Abschliessen()
    {
        var jetzt = schritt;
        if (jetzt > Schritt.Tuer && jetzt != Schritt.Besuch && jetzt < Schritt.Ende && Werte.Instanz != null) Werte.Instanz.Gib(110);
        switch (jetzt)
        {
            case Schritt.Treffen:
                GegenstandStange();
                Karte.Freigeschaltet = true;
                if (zielMetro != null) zielMetro.enabled = true;
                zielTreffpunkt.enabled = true;
                break;
            case Schritt.Klopfen:
                Inventar.HinzufuegenBild("Skizze", "Skizze der Stadt", "Eine Skizze der Stadt mit einem roten X. Sie lag vor deiner Tür.", skizze);
                break;
            case Schritt.Kiste:
                Inventar.Hinzufuegen("OpaBrief", "Brief von Opa", "Der letzte Brief deines Opas.", GegenstandArt.Brief, null, BriefTitelText, BriefText);
                Inventar.Hinzufuegen("Ring", "Ring der Lunaria", "Der Ring deines Volkes. Er kanalisiert deine Kräfte (+20 %).", GegenstandArt.Ring, null);
                Inventar.Hinzufuegen("Schwert", "Schwert des Opas", "Die Klinge, die dein Opa getragen hat.", GegenstandArt.Waffe, null);
                string name, beschreibung;
                Inventar.StandardInfo("Schluessel_A", out name, out beschreibung);
                Inventar.Hinzufuegen("Schluessel_A", name, beschreibung, GegenstandArt.Schluessel, null);
                faehigkeiten.Ausruesten("Schwert");
                schwertStumpf = true;
                if (truheInhalt != null) truheInhalt.SetActive(false);
                break;
        }
        Wechsle(jetzt + 1);
    }

    void GegenstandStange()
    {
        Inventar.Hinzufuegen("Eisenstange", "Eisenstange", "Eine schwere Eisenstange. Besser als nichts.", GegenstandArt.Waffe, null);
        faehigkeiten.Ausruesten("Eisenstange");
    }

    void Zeichen(bool zielKreuz, bool treff)
    {
        this.zielKreuz.enabled = zielKreuz;
        zielTreffpunkt.enabled = treff;
    }

    void Weiser(string titel)
    {
        Karte.ZielSetzen(titel);
    }

    void LagerZeigen()
    {
        buccaneerGruppe.SetActive(true);
        if (staender != null) staender.gameObject.SetActive(FreiesSpiel || schritt >= Schritt.Belohnung);
        if (motorrad != null) motorrad.gameObject.SetActive(true);
    }

    void Ausgeschlafen()
    {
        if (!Bereit) return;
        Tag++;
        banner = "Tag " + Tag;
        bannerBis = Time.time + 3.5f;
        if (schritt == Schritt.ErstSchlafen)
        {
            rebellenGruppe.SetActive(false);
            kaiFigur.gameObject.SetActive(false);
            Abschliessen();
        }
        else if (schritt == Schritt.Trauer)
        {
            KaiEntfernen();
            Abschliessen();
        }
        StartCoroutine(TagBanner());
    }

    IEnumerator TagBanner()
    {
        yield return new WaitForSeconds(3f);
        banner = "Tag " + Tag + "  ·  " + Mission;
        bannerBis = Time.time + 3.5f;
    }

    void KaiEntfernen()
    {
        verletzt.Heilen();
        kaiFigur.gameObject.SetActive(false);
    }

    void KaiNachDraussen()
    {
        kaiFigur.gameObject.SetActive(true);
        kaiFigur.Stelle(AufBoden(vorDerTuer.position + vorDerTuer.forward * 1.6f), Quaternion.LookRotation(vorDerTuer.forward));
    }

    void KaiVerletztHinstellen()
    {
        kaiFigur.gameObject.SetActive(true);
        kaiFigur.Aufstehen();
        var ort = AufBoden(vorDerTuer.position + vorDerTuer.forward * 2.4f);
        kaiFigur.Stelle(ort, Quaternion.LookRotation(vorDerTuer.forward));
        verletzt.enabled = true;
        verletzt.Verwunden(kaiBlutig, blut, lache, stumpf);
    }

    static Vector3 AufBoden(Vector3 p)
    {
        if (p.y < 400f && Physics.Raycast(p + Vector3.up * 2.5f, Vector3.down, out var h, 8f, ~(1 << 2), QueryTriggerInteraction.Ignore)) p.y = h.point.y + 0.05f;
        return p;
    }

    void Versetzen(Vector3 ort, Vector3 blickZu)
    {
        if (motorrad != null && motorrad.Besetzt) motorrad.Absteigen();
        var d = blickZu - ort;
        d.y = 0f;
        var dreh = d.sqrMagnitude > 0.01f ? Quaternion.LookRotation(d) : spieler.rotation;
        InteraktionsZone.AlleVerlassen();
        spielerKoerper.enabled = false;
        spieler.SetPositionAndRotation(ort, dreh);
        spielerKoerper.enabled = true;
        bewegung.FallStoppen();
        var befreien = spieler.GetComponent<Befreien>();
        if (befreien != null) befreien.Ortswechsel(ort.y > 400f ? ort : (Vector3?)null);
        if (tps != null) tps.Springen(dreh.eulerAngles.y);
    }

    void Verstecken(bool an)
    {
        if (an)
        {
            foreach (var r in spieler.GetComponentsInChildren<Renderer>())
            {
                if (!r.enabled) continue;
                r.enabled = false;
                versteckt.Add(r);
            }
        }
        else
        {
            foreach (var r in versteckt)
                if (r != null) r.enabled = true;
            versteckt.Clear();
        }
    }

    void Sperren(bool an)
    {
        imFilm = an;
        InteraktionsZone.GlobalGesperrt = an;
        bewegung.gesperrt = an;
        if (faehigkeiten != null) faehigkeiten.enabled = !an;
        if (animationen != null) animationen.enabled = !an;
        if (an)
        {
            if (spielerAnimator.isActiveAndEnabled) spielerAnimator.SetFloat("Speed", 0f);
        }
    }

    void FilmStart(bool mitKamera)
    {
        if (motorrad != null && motorrad.Besetzt) motorrad.Absteigen();
        if (faehigkeiten != null) faehigkeiten.Schleichen(false);
        Sperren(true);
        kameraFilm = mitKamera;
        if (!mitKamera) return;
        filmOrt = cam.transform.position;
        filmDreh = cam.transform.rotation;
        if (tps != null) tps.enabled = false;
        if (!ich) Verstecken(true);
    }

    void FilmEnde()
    {
        if (!imFilm) return;
        Sperren(false);
        if (kameraFilm && !ich)
        {
            Verstecken(false);
            if (tps != null)
            {
                tps.enabled = true;
                tps.Springen(spieler.eulerAngles.y);
            }
        }
        kameraFilm = false;
    }

    void IchAn(float dreh)
    {
        ichDreh = dreh;
        ichNeig = 5f;
        if (ich) return;
        ich = true;
        if (tps != null) tps.enabled = false;
        if (versteckt.Count == 0) Verstecken(true);
    }

    void IchAus()
    {
        if (!ich) return;
        ich = false;
        Verstecken(false);
        if (tps != null)
        {
            tps.enabled = true;
            tps.Springen(spieler.eulerAngles.y);
        }
    }

    void Rahme(Vector3 kopf, bool sofort = false)
    {
        var zu = spieler.position + Vector3.up * 1.65f - kopf;
        zu.y = 0f;
        if (zu.sqrMagnitude < 0.01f) zu = Vector3.forward;
        float weite = Mathf.Clamp(zu.magnitude, 1.5f, 2.2f);
        zu.Normalize();
        var seite = Vector3.Cross(Vector3.up, zu);
        var ort = kopf + zu * weite + seite * 0.25f + Vector3.up * 0.08f;
        var d = ort - kopf;
        if (Physics.Raycast(kopf, d.normalized, out var h, d.magnitude, ~(1 << 2), QueryTriggerInteraction.Ignore) && !h.transform.IsChildOf(spieler)) ort = kopf + d.normalized * Mathf.Max(0.5f, h.distance - 0.15f);
        filmOrt = ort;
        filmDreh = Quaternion.LookRotation(kopf - Vector3.up * 0.1f - ort);
        if (sofort) cam.transform.SetPositionAndRotation(filmOrt, filmDreh);
    }

    IEnumerator Sagt(NpcFigur wer, string name, string text)
    {
        if (wer != null)
        {
            wer.Blicke(spieler.position);
            wer.Rede(Mathf.Clamp(text.Length * 0.06f, 1.5f, 6f));
            Rahme(wer.Kopf);
        }
        yield return gespraech.Sage(name, text);
    }

    IEnumerator Aufwachen()
    {
        yield return null;
        var zurTuer = tuerPunkt.position - aufstehplatz.position;
        zurTuer.y = 0f;
        Versetzen(aufstehplatz.position, tuerPunkt.position);
        kaiFigur.Stelle(AufBoden(vorDerTuer.position + vorDerTuer.forward * 1.6f), vorDerTuer.rotation);
        FilmStart(true);
        var kopf = kopfkissen.position + Vector3.up * 0.22f;
        var fuss = kopfkissen.forward;
        var liegen = Quaternion.LookRotation(Vector3.up * 2.4f + fuss, fuss);
        filmTempo = 0f;
        filmOrt = kopf;
        filmDreh = liegen;
        cam.transform.SetPositionAndRotation(kopf, liegen);
        float naheAlt = cam.nearClipPlane;
        cam.nearClipPlane = 0.05f;
        lider = 1f;
        dunkel = 0f;
        yield return new WaitForSeconds(1.2f);
        Klopfen(0.3f);
        gespraech.Zuruf("", "* klopf, klopf *", 2f);
        yield return new WaitForSeconds(2.4f);
        Klopfen(0.45f);
        gespraech.Zuruf("", "* klopf, klopf, klopf *", 2.2f);
        yield return new WaitForSeconds(1.6f);
        yield return Lid(0.5f, 0.7f);
        yield return Lid(1f, 0.3f);
        yield return new WaitForSeconds(0.25f);
        yield return Lid(0.3f, 0.6f);
        yield return Lid(0.85f, 0.2f);
        yield return Lid(0f, 1.3f);
        yield return new WaitForSeconds(0.6f);
        var sitzOrt = kopf + fuss * 0.45f + Vector3.up * 0.55f;
        var sitzDreh = Quaternion.LookRotation(fuss - Vector3.up * 0.15f);
        yield return Fahrt(sitzOrt, sitzDreh, 1.9f);
        yield return new WaitForSeconds(0.5f);
        var stehOrt = aufstehplatz.position + Vector3.up * 1.62f;
        yield return Fahrt(stehOrt, Quaternion.LookRotation(zurTuer), 1.8f);
        cam.nearClipPlane = naheAlt;
        filmTempo = 6f;
        ich = true;
        ichDreh = Quaternion.LookRotation(zurTuer).eulerAngles.y;
        ichNeig = 0f;
        if (versteckt.Count == 0) Verstecken(true);
        FilmEnde();
        gespraech.Zuruf(Ich, "Wer klopft denn da? Ich sollte die Tür öffnen.", 4f);
        Wechsle(Schritt.Tuer);
    }

    IEnumerator Lid(float ziel, float dauer)
    {
        float von = lider;
        for (float t = 0f; t < dauer; t += Time.deltaTime)
        {
            lider = Mathf.Lerp(von, ziel, Mathf.SmoothStep(0f, 1f, t / dauer));
            yield return null;
        }
        lider = ziel;
    }

    IEnumerator Fahrt(Vector3 ort, Quaternion dreh, float dauer)
    {
        var von = cam.transform.position;
        var vonDreh = cam.transform.rotation;
        for (float t = 0f; t < dauer; t += Time.deltaTime)
        {
            float p = Mathf.SmoothStep(0f, 1f, t / dauer);
            filmOrt = Vector3.Lerp(von, ort, p);
            filmDreh = Quaternion.Slerp(vonDreh, dreh, p);
            yield return null;
        }
        filmOrt = ort;
        filmDreh = dreh;
    }

    IEnumerator Schwarz(float ziel, float dauer)
    {
        float von = dunkel;
        for (float t = 0f; t < dauer; t += Time.deltaTime)
        {
            dunkel = Mathf.Lerp(von, ziel, t / dauer);
            yield return null;
        }
        dunkel = ziel;
    }

    void Klopfen(float laut)
    {
        if (Klang.Alle != null) Klang.Spiele(Klang.Alle.klopfen, laut);
    }

    IEnumerator Tuerflugel(float winkel, float dauer)
    {
        var start = new Vector3[tuerTeile.Length];
        var dreh = new Quaternion[tuerTeile.Length];
        for (int i = 0; i < tuerTeile.Length; i++)
        {
            start[i] = tuerTeile[i].position;
            dreh[i] = tuerTeile[i].rotation;
        }
        for (float t = 0f; t < dauer; t += Time.deltaTime)
        {
            Schwenken(start, dreh, winkel * Mathf.SmoothStep(0f, 1f, t / dauer));
            yield return null;
        }
        Schwenken(start, dreh, winkel);
    }

    void Schwenken(Vector3[] start, Quaternion[] dreh, float grad)
    {
        var q = Quaternion.AngleAxis(grad, Vector3.up);
        for (int i = 0; i < tuerTeile.Length; i++) tuerTeile[i].SetPositionAndRotation(angel.position + q * (start[i] - angel.position), q * dreh[i]);
    }

    IEnumerator Besuch()
    {
        var rein = tuerPunkt.forward;
        var boden = new Vector3(tuerPunkt.position.x, aufstehplatz.position.y, tuerPunkt.position.z);
        FilmStart(true);
        ich = false;
        bannerBis = 0f;
        gespraech.Abbrechen();
        Versetzen(boden + rein * 3.1f, boden);
        yield return Schwarz(1f, 0.25f);
        kaiFigur.gameObject.SetActive(false);
        Rahme(boden + rein * 0.6f + Vector3.up * 1.6f, true);
        tageslicht.SetActive(true);
        Klang.Tuer();
        yield return Schwarz(0f, 0.35f);
        var zurTuer = tuerTeile[0].GetComponent<Renderer>().bounds.center - angel.position;
        zurTuer.y = 0f;
        float auf = Mathf.Sign(Vector3.SignedAngle(zurTuer, rein, Vector3.up)) * 100f;
        yield return Tuerflugel(auf, 0.9f);
        for (float t = 0f; t < 0.18f; t += Time.deltaTime)
        {
            blendung = t / 0.18f;
            yield return null;
        }
        kaiFigur.gameObject.SetActive(true);
        kaiFigur.Stelle(boden + rein * 0.05f, Quaternion.LookRotation(rein));
        Rahme(boden + rein * 0.9f + Vector3.up * 1.6f, true);
        for (float t = 0f; t < 0.5f; t += Time.deltaTime)
        {
            blendung = 1f - t / 0.5f;
            yield return null;
        }
        blendung = 0f;
        kaiFigur.GeheZu(boden + rein * 1.35f, 1.4f);
        float bis = Time.time + 2.5f;
        while (!kaiFigur.Angekommen && Time.time < bis)
        {
            Rahme(kaiFigur.Kopf);
            yield return null;
        }
        yield return Sagt(kaiFigur, "Kai", "Na endlich, {name}! Ich klopfe seit einer Ewigkeit.");
        kaiFigur.Lache(3.2f);
        yield return Sagt(kaiFigur, "Kai", "Hahaha! Sieh dich an, {name}! Du hast geschlafen wie ein Stein. Es ist schon Mittag!");
        yield return gespraech.Sage(Ich, "Ich hatte einen merkwürdigen Traum.");
        yield return Sagt(kaiFigur, "Kai", "Ach ja? Wovon hast du geträumt?");
        yield return gespraech.Sage(Ich, "Ach, nicht so wichtig. Aber warum bist du hier?");
        yield return Sagt(kaiFigur, "Kai", "Hast du es etwa vergessen? Heute treffen wir uns mit den anderen. Du weißt schon, warum.");
        yield return Sagt(kaiFigur, "Kai", "Mach dich bereit und folg mir.");
        kaiFigur.GeheZu(boden + rein * 0.35f, 1.6f);
        bis = Time.time + 1.8f;
        while (!kaiFigur.Angekommen && Time.time < bis) yield return null;
        yield return Schwarz(1f, 0.3f);
        KaiNachDraussen();
        yield return Tuerflugel(-auf, 0.05f);
        tageslicht.SetActive(false);
        FilmEnde();
        IchAn(Quaternion.LookRotation(-rein).eulerAngles.y);
        Wechsle(Schritt.FolgeKai);
        yield return Schwarz(0f, 0.3f);
    }

    void Rundgang()
    {
        if (spieler.position.y > 400f || weg == null || weg.Length == 0) return;
        var zu = spieler.position - kaiFigur.transform.position;
        zu.y = 0f;
        float abstand = zu.magnitude;
        if (!unterwegs)
        {
            if (abstand > 40f) return;
            unterwegs = true;
            gespraech.Zuruf("Kai", "Komm, {name}, hier lang. Bleib dicht bei mir.", 4f);
            festSeit = Time.time;
            festOrt = kaiFigur.transform.position;
        }
        if (abstand > 40f) wartet = true;
        else if (abstand < 30f) wartet = false;
        if (wartet)
        {
            kaiFigur.Bleib();
            kaiFigur.Blicke(spieler.position);
            festSeit = Time.time;
            if (Time.time >= rufAb)
            {
                rufAb = Time.time + 7f;
                gespraech.Zuruf("Kai", "Komm schon, {name}! Ich warte hier auf dich.", 3f);
            }
            return;
        }
        if (Time.time < stationBis)
        {
            kaiFigur.Bleib();
            festSeit = Time.time;
            return;
        }
        if (wegIndex >= weg.Length)
        {
            kaiFigur.Bleib();
            kaiFigur.Blicke(spieler.position);
            if (abstand < 7f) Wechsle(Schritt.Treffen);
            return;
        }
        var ziel = weg[wegIndex];
        var rest = ziel - kaiFigur.transform.position;
        rest.y = 0f;
        if (rest.magnitude < 0.6f)
        {
            if (station < stationen.Length && wegIndex >= stationen[station])
            {
                if (abstand > 14f)
                {
                    kaiFigur.Bleib();
                    kaiFigur.Blicke(spieler.position);
                    festSeit = Time.time;
                    return;
                }
                stationBis = Time.time + 5.5f;
                kaiFigur.Blicke(stationBlicke[station]);
                kaiFigur.Rede(5f);
                gespraech.Zuruf("Kai", stationTexte[station], 6.5f);
                station++;
            }
            wegIndex++;
            return;
        }
        kaiFigur.GeheZu(ziel, abstand < 5f ? 6.5f : 5.2f);
        if (Time.time - festSeit < 1.5f) return;
        var gegangen = kaiFigur.transform.position - festOrt;
        gegangen.y = 0f;
        if (gegangen.magnitude < 0.8f) kaiFigur.Stelle(ziel + Vector3.up * 0.1f, kaiFigur.transform.rotation);
        festSeit = Time.time;
        festOrt = kaiFigur.transform.position;
    }

    IEnumerator Treffen()
    {
        FilmStart(true);
        var mitte = rebellenGruppe.transform.position;
        kaiFigur.Bleib();
        yield return Sagt(mira, "Mira", "Da seid ihr ja, Kai und {name}. Kommt ran, wir haben nicht viel Zeit.");
        yield return Sagt(tarek, "Tarek", "Letzte Woche haben die Maschinen wieder drei von uns geholt. So geht es nicht weiter.");
        yield return Sagt(mira, "Mira", "Darum schlagen wir zurück. Der Kampf gegen die Roboter ist morgen.");
        if (falk != null)
        {
            var falkKopf = falk.position + Vector3.up * 1.62f;
            filmOrt = falkKopf + falk.forward * 1.15f + falk.right * 0.7f + Vector3.up * 0.1f;
            filmDreh = Quaternion.LookRotation(falkKopf - Vector3.up * 0.15f - filmOrt);
            yield return gespraech.Sage("Falk", "Du bist also {name}. Meine Leute und ich stehen morgen mit euch da draußen. Wir haben Gewehre und genug Wut.");
        }
        yield return gespraech.Sage(Ich, "Morgen schon? Und wo?");
        yield return Sagt(mira, "Mira", "Wir sammeln uns draußen vor dem Südtor. Wer mitkämpft, ist morgen dort.");
        yield return Sagt(kaiFigur, "Kai", "{name}, du hast noch nichts, womit du dich wehren kannst. Hier, nimm die.");
        GegenstandStange();
        yield return Sagt(kaiFigur, "Kai", "Eine Eisenstange. Nicht schön, aber sie tut weh. Mit [" + Tasten.Anzeige(Tasten.Aktion.Schwert) + "] ziehst du sie, mit der linken Maustaste schlägst du zu.");
        Rahme(kaiFigur.Kopf);
        yield return gespraech.Waehle("Kai", "Sag mal, hast du schon die neuen Karten?", "Nein");
        yield return gespraech.Sage(Ich, "Nein, noch nicht.");
        yield return Sagt(kaiFigur, "Kai", "Dann nimm meine. Klar siehst du darauf nur, wo du schon gewesen bist. Den Rest kannst du auf der Karte ein- und ausblenden.");
        yield return Sagt(kaiFigur, "Kai", "Den Treffpunkt habe ich dir mit einem X markiert. Sieh nach mit [" + Tasten.Anzeige(Tasten.Aktion.Karte) + "].");
        yield return Sagt(mira, "Mira", "Geh nach Hause und schlaf dich aus, {name}. Morgen wird ein harter Tag.");
        FilmEnde();
        Abschliessen();
    }

    IEnumerator Niemand()
    {
        laeuftSzene = true;
        FilmStart(schlacht != null);
        yield return gespraech.Sage(Ich, "Hier ist niemand ...");
        yield return gespraech.Sage(Ich, "Keine Mira, kein Tarek, kein Kai. Bin ich zu früh? Oder zu spät?");
        if (schlacht != null)
        {
            yield return gespraech.Sage(Ich, "Warte ... das sind Schüsse!");
            yield return schlacht.Ablauf(gespraech, (ort, blick) =>
            {
                filmOrt = ort;
                filmDreh = Quaternion.LookRotation(blick - ort);
                cam.transform.SetPositionAndRotation(filmOrt, filmDreh);
            });
            yield return gespraech.Sage(Ich, "Falk und seine Leute ... sie hatten keine Chance. Wieder so viele Seelen, die von uns gegangen sind.");
        }
        yield return gespraech.Sage(Ich, "Ich gehe besser nach Hause.");
        FilmEnde();
        laeuftSzene = false;
        Abschliessen();
    }

    IEnumerator Abschied()
    {
        FilmStart(true);
        kaiFigur.Blicke(spieler.position);
        Rahme(kaiFigur.Kopf);
        yield return gespraech.Sage(Ich, "Kai?! Was ist passiert? Du blutest ... dein Arm!");
        yield return Sagt(kaiFigur, "Kai", "{name} ... wo warst du so lange?");
        yield return Sagt(kaiFigur, "Kai", "Wir hätten deine Hilfe gebrauchen können ... wir waren absolut chancenlos.");
        kaiFigur.Sterben();
        for (float t = 0f; t < 2.6f; t += Time.deltaTime)
        {
            Rahme(kaiFigur.transform.position + Vector3.up * Mathf.Lerp(1.4f, 0.35f, t / 1.4f));
            yield return null;
        }
        yield return gespraech.Sage(Ich, "Kai? Kai! Nein ... nein, nein, nein!");
        yield return Schwarz(1f, 1.2f);
        yield return new WaitForSeconds(0.8f);
        FilmEnde();
        Abschliessen();
        yield return Schwarz(0f, 1.2f);
        yield return new WaitForSeconds(0.6f);
        gespraech.Zuruf(Ich, "Verdammt, die verdammten Roboter! Wäre ich doch nur stark genug, gegen sie anzukämpfen.", 6f);
    }

    IEnumerator Umschlag()
    {
        umschlagZone.Aktiv = false;
        FilmStart(false);
        umschlag.SetActive(false);
        zeigtSkizze = true;
        overlaySeit = Time.unscaledTime;
        overlayZu = false;
        while (!overlayZu) yield return null;
        zeigtSkizze = false;
        yield return gespraech.Sage(Ich, "Niemand zu sehen. Nur dieser Umschlag.");
        yield return gespraech.Sage(Ich, "Eine Skizze der Stadt ... mit einem roten X. Wer hat mir das unter die Tür gelegt?");
        FilmEnde();
        Abschliessen();
    }

    void TruheBenutzen()
    {
        if (truheStufe == 0) StartCoroutine(Truhe());
        else StartCoroutine(Nehmen());
    }

    IEnumerator Nehmen()
    {
        int stufe = truheStufe;
        truheZone.Aktiv = false;
        yield return null;
        if (stufe == 1)
        {
            Inventar.Hinzufuegen("Ring", "Ring der Lunaria", "Der Ring deines Volkes. Er kanalisiert deine Kräfte (+20 %).", GegenstandArt.Ring, null);
            Herausnehmen("Ring");
            gespraech.Zuruf(Ich, "Ein Ring ... er fühlt sich warm an.", 3f);
        }
        else if (stufe == 2)
        {
            Inventar.Hinzufuegen("Schwert", "Schwert des Opas", "Die Klinge, die dein Opa getragen hat.", GegenstandArt.Waffe, null);
            faehigkeiten.Ausruesten("Schwert");
            schwertStumpf = true;
            Herausnehmen("Schwert");
            gespraech.Zuruf(Ich, "Opas Schwert ... Die Klinge ist völlig stumpf. Ob mir das im Kampf überhaupt etwas bringt?", 6f);
        }
        else if (stufe == 3)
        {
            Inventar.Hinzufuegen("OpaBrief", "Brief von Opa", "Der letzte Brief deines Opas.", GegenstandArt.Brief, null, BriefTitelText, BriefText);
            Herausnehmen("Brief");
            yield return BriefZeigen();
        }
        else
        {
            string name, beschreibung;
            Inventar.StandardInfo("Schluessel_A", out name, out beschreibung);
            Inventar.Hinzufuegen("Schluessel_A", name, beschreibung, GegenstandArt.Schluessel, null);
            Herausnehmen("Schluessel");
            Abschliessen();
            gespraech.Zuruf(Ich, "Opa ... Ich sollte den Ring anziehen. [" + Tasten.Anzeige(Tasten.Aktion.Inventar) + "] öffnet das Inventar.", 7f);
            yield break;
        }
        truheStufe = stufe + 1;
        truheZone.aufforderung = truheStufe == 2 ? "Schwert nehmen" : truheStufe == 3 ? "Brief nehmen" : "Schlüssel nehmen";
        truheZone.Aktiv = true;
    }

    void Herausnehmen(string teil)
    {
        if (truheInhalt == null) return;
        foreach (Transform kind in truheInhalt.transform)
            if (kind.name.Contains(teil)) kind.gameObject.SetActive(false);
    }

    IEnumerator BriefZeigen()
    {
        FilmStart(false);
        zeigtBrief = true;
        rollen = Vector2.zero;
        overlaySeit = Time.unscaledTime;
        overlayZu = false;
        var sperre = Cursor.lockState;
        while (!overlayZu)
        {
            if (Time.timeScale > 0f)
            {
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
            }
            yield return null;
        }
        Cursor.lockState = sperre;
        Cursor.visible = false;
        zeigtBrief = false;
        FilmEnde();
        if (hologrammWunsch)
        {
            hologrammWunsch = false;
            yield return Hologramm();
        }
    }

    public void SzeneStarten()
    {
        FilmStart(true);
    }

    public void SzeneBlick(Vector3 ort, Vector3 ziel, bool sofort)
    {
        filmOrt = ort;
        filmDreh = Quaternion.LookRotation(ziel - ort);
        if (sofort && cam != null) cam.transform.SetPositionAndRotation(filmOrt, filmDreh);
    }

    public void SzeneBeenden()
    {
        FilmEnde();
    }

    public bool HologrammMoeglich => Bereit && hologrammVorlage != null && !imFilm && !laeuftSzene;

    public void HologrammAnsehen()
    {
        if (HologrammMoeglich) StartCoroutine(HologrammAllein());
    }

    IEnumerator HologrammAllein()
    {
        laeuftSzene = true;
        yield return Hologramm();
        laeuftSzene = false;
    }

    IEnumerator Hologramm()
    {
        if (hologrammVorlage == null) yield break;
        var vorn = spieler.forward;
        vorn.y = 0f;
        vorn.Normalize();
        foreach (float w in new[] { 0f, 45f, -45f, 90f, -90f, 135f, -135f, 180f })
        {
            var richtung = Quaternion.Euler(0f, w, 0f) * vorn;
            if (Physics.Raycast(spieler.position + Vector3.up * 1.1f, richtung, 3f, ~(1 << 2), QueryTriggerInteraction.Ignore)) continue;
            vorn = richtung;
            break;
        }
        var ort = spieler.position + vorn * 2.2f;
        if (Physics.Raycast(ort + Vector3.up * 1.5f, Vector3.down, out var boden, 4f, ~(1 << 2), QueryTriggerInteraction.Ignore)) ort.y = boden.point.y;
        var geraet = Instantiate(hologrammVorlage, ort, Quaternion.LookRotation(-vorn));
        geraet.SetActive(true);
        var bild = geraet.GetComponent<BriefHologramm>();
        FilmStart(true);
        var blick = ort + Vector3.up * 1.45f;
        var platz = ort - vorn * 2.5f + Vector3.Cross(Vector3.up, vorn) * 0.8f + Vector3.up * 1.95f;
        var hin = platz - blick;
        if (Physics.Raycast(blick + hin.normalized * 0.8f, hin.normalized, out var wand, hin.magnitude - 0.8f, ~(1 << 2), QueryTriggerInteraction.Ignore) && !wand.transform.IsChildOf(spieler))
            platz = blick + hin.normalized * (0.65f + wand.distance);
        SzeneBlick(platz, blick, true);
        var sperre = Cursor.lockState;
        bool zeigerAn = Cursor.visible;
        holoWahl = 0;
        holoLaeuft = true;
        for (float t = 0f; t < 1.2f && holoWahl == 0; t += Time.deltaTime)
        {
            HoloTasten();
            yield return null;
        }
        foreach (var teil in BriefTeile())
        {
            if (holoWahl != 0) break;
            var satz = gespraech.Sage("Opa (Hologramm)", teil);
            while (holoWahl == 0)
            {
                HoloTasten();
                if (holoWahl != 0 || !satz.MoveNext()) break;
                yield return satz.Current;
            }
        }
        gespraech.Abbrechen();
        holoLaeuft = false;
        Cursor.lockState = sperre;
        Cursor.visible = zeigerAn;
        bild.aufbau = 0f;
        yield return new WaitForSeconds(holoWahl == 0 ? 1.2f : 0.35f);
        Destroy(geraet);
        FilmEnde();
        if (holoWahl == 1) yield return BriefZeigen();
    }

    static Rect HoloKnopf(int nr)
    {
        float s = Screen.height / 1080f;
        return new Rect(Screen.width - 340f * s, (40f + nr * 76f) * s, 300f * s, 62f * s);
    }

    void HoloTasten()
    {
        if (Time.timeScale <= 0f) return;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        var k = Keyboard.current;
        var m = Mouse.current;
        var ort = m != null ? m.position.ReadValue() : Vector2.zero;
        ort.y = Screen.height - ort.y;
        bool klick = m != null && m.leftButton.wasPressedThisFrame;
        if (k != null && k.bKey.wasPressedThisFrame || klick && HoloKnopf(0).Contains(ort)) holoWahl = 1;
        else if (k != null && k.xKey.wasPressedThisFrame || klick && HoloKnopf(1).Contains(ort)) holoWahl = 2;
    }

    static List<string> BriefTeile()
    {
        var teile = new List<string>();
        foreach (var absatz in BriefText.Split(new[] { "\n\n" }, System.StringSplitOptions.RemoveEmptyEntries))
        {
            var stueck = "";
            foreach (var satz in System.Text.RegularExpressions.Regex.Split(absatz, @"(?<=[.!?])\s+"))
            {
                if (stueck.Length > 0 && stueck.Length + satz.Length > 170)
                {
                    teile.Add(stueck);
                    stueck = "";
                }
                stueck = stueck.Length == 0 ? satz : stueck + " " + satz;
            }
            if (stueck.Length > 0) teile.Add(stueck);
        }
        return teile;
    }

    IEnumerator Truhe()
    {
        truheZone.Aktiv = false;
        FilmStart(false);
        if (truheAnimator != null)
        {
            truheAnimator.fireEvents = false;
            truheAnimator.SetBool("IsOpen", true);
        }
        yield return new WaitForSeconds(1.6f);
        yield return gespraech.Sage(Ich, "Das ist ... Opas Kiste. Darin liegen ein Ring, ein Schwert und ein Brief. Und ganz unten ein alter Schlüssel.");
        FilmEnde();
        truheStufe = 1;
        truheZone.aufforderung = "Ring nehmen";
        truheZone.Aktiv = true;
    }

    IEnumerator Fuehlen()
    {
        yield return new WaitForSeconds(1.5f);
        gespraech.Zuruf("", "Ein Gefühl zieht dich fort. Du weißt nicht warum, aber du musst dorthin.", 6f);
        for (float t = 0f; t < 7f; t += Time.deltaTime)
        {
            gefuehl = Mathf.Sin(t / 7f * Mathf.PI) * (0.65f + 0.35f * Mathf.Sin(t * 5f));
            yield return null;
        }
        gefuehl = 0f;
    }

    IEnumerator Fremde()
    {
        FilmStart(true);
        yield return Sagt(rurik, MeisterName, "Halt! Dieser Ring an deiner Hand ... woher hast du ihn?");
        yield return Schwarz(1f, 0.9f);
        gespraech.Zuruf("", "Du erzählst ihnen von deinem Opa, dem Brief und den Lunaria ...", 3.2f);
        yield return new WaitForSeconds(3.4f);
        Rahme(sela.Kopf, true);
        yield return Schwarz(0f, 0.9f);
        yield return gespraech.Sage(Ich, "Ich heiße {name}. Woher kennt ihr den Ring?");
        yield return Sagt(sela, FrauName, "Wir sind aus dem Volk der Buccaneers. Unsere Vorfahren waren einst sehr eng mit den euren vertraut.");
        if (schmied != null)
        {
            yield return Sagt(rurik, MeisterName, "Dort hinten am Amboss arbeitet unser Schmied, Meister Orm. Er ist der Dritte in unserem Bund.");
            yield return Sagt(schmied, SchmiedName, "Willkommen, {name}. Verzeih, wenn ich nicht aufstehe: Das Eisen wird nicht von allein heiß.");
        }
        if (repo != null)
        {
            Rahme(repo.transform.position + Vector3.up * 0.55f);
            yield return gespraech.Sage(Ich, "Was macht die Maschine hier?");
            sela.Blicke(spieler.position);
            sela.Rede(6f);
            yield return gespraech.Sage(FrauName, "Keine Panik, der ist harmlos. Den haben wir mit neuer Technologie und alter Schmiedekunst friedlich hergestellt. Maschinen sind nicht automatisch böse, sie werden böse gemacht.");
        }
        yield return Sagt(rurik, MeisterName, "Außerdem haben wir eine Rüstung, die dich noch stärker macht.");
        yield return Sagt(sela, FrauName, "Sie wurde aus modernen Materialien geschmiedet, aber nach der alten Schmiedekunst der Buccaneers.");
        yield return Sagt(rurik, MeisterName, "Aber vorher musst du mich besiegen, {name}.");
        Rahme(rurik.Kopf);
        yield return gespraech.Waehle(MeisterName, "Bist du bereit für ein Sparring?", "Ich bin bereit", "Noch nicht");
        bool sofort = gespraech.Wahl == 0;
        FilmEnde();
        Abschliessen();
        if (sofort) SparringStarten();
        else gespraech.Zuruf(MeisterName, "Dann komm zu mir, wenn du so weit bist, {name}.", 4f);
    }

    void SparringStarten()
    {
        if (sparring.Laeuft) return;
        sparringZone.Aktiv = false;
        InteraktionsZone.AlleVerlassen();
        sela.GeheZu(selaOrt + (selaOrt - rurikOrt).normalized * 2.5f, 2f);
        gespraech.Zuruf(MeisterName, "Zeig, was in dir steckt, {name}!", 2.5f);
        sparring.Beginnen(spieler.gameObject, gewonnen => StartCoroutine(SparringEnde(gewonnen)));
    }

    IEnumerator SparringEnde(bool gewonnen)
    {
        yield return new WaitForSeconds(1.2f);
        FilmStart(true);
        if (gewonnen)
        {
            rurik.Aufstehen();
            yield return Sagt(rurik, MeisterName, "Genug! Gut gekämpft, {name}. Darf ich einen Blick auf dein Schwert werfen?");
            gespraech.Zuruf("", "Du reichst ihm das Schwert deines Opas ...", 2.6f);
            yield return new WaitForSeconds(2.8f);
            yield return Sagt(rurik, MeisterName, "Hm ... die Klinge ist stumpf. Damit richtest du gegen die Maschinen nur wenig aus.");
            yield return Sagt(rurik, MeisterName, "Aber keine Sorge: Unser Schmied ist ein Meister seines Fachs. Er macht dir das Schwert wieder scharf und fertigt dir außerdem eine Rüstung an.");
            yield return gespraech.Sage(Ich, "Danke. Mein Opa hat mir auch einen Brief hinterlassen und diesen Schlüssel. Er soll die Tore der Stadt öffnen. Dahinter soll der Supercomputer stehen, der die Maschinen kontrolliert.");
            Rahme(rurik.Kopf);
            yield return Sagt(rurik, MeisterName, "Dein Opa, der alte Haudegen, hatte ihn also doch all die Jahre ... Aber was er nicht wusste: Man braucht insgesamt drei Schlüssel.");
            yield return Sagt(rurik, MeisterName, "Das habe ich über die Jahre bei den vielen Versuchen der verzweifelten Rebellionen mitbekommen.");
            yield return Sagt(rurik, MeisterName, "Dein Schlüssel öffnet nicht das Tor. Er ist dafür da, einen der Computer abzuschalten.");
            yield return Sagt(rurik, MeisterName, "Soweit ich weiß, braucht man drei: einen, der die Tore öffnet, und zwei, um die beiden Computer abzuschalten.");
            yield return Sagt(rurik, MeisterName, "Die anderen beiden sollen irgendwo hier in den Slums liegen. Einer davon in der Metro. Und jetzt, wo der dritte endlich aufgetaucht ist, besteht wieder Hoffnung.");
            yield return Sagt(rurik, MeisterName, "Finde die Schlüssel und komm zu uns zurück. Bis dahin sind dein Schwert und deine Rüstung fertig. Wenn du wissen willst, wo du suchen musst, sprich mich noch einmal an.");
            SchluesselWissen();
        }
        else yield return Sagt(rurik, MeisterName, "Du bist noch nicht so weit, {name}. Ruh dich kurz aus und versuch es noch einmal.");
        if (leben != null) leben.Ausruhen();
        FilmEnde();
        sparring.Weglegen();
        rurik.Stelle(rurikOrt, rurikDreh);
        rurik.Spiele("Laufen", 0f);
        sela.Stelle(selaOrt, selaDreh);
        if (gewonnen) Abschliessen();
        else sparringZone.Aktiv = true;
    }

    IEnumerator SchluesselHinweise()
    {
        laeuftSzene = true;
        redeZone.Aktiv = false;
        FilmStart(true);
        if (!SpielStand.Hat("SchluesselOrt"))
        {
            yield return Sagt(rurik, MeisterName, "Du willst wissen, wo du suchen sollst, {name}? Hör gut zu.");
            yield return Sagt(rurik, MeisterName, "Den Torschlüssel hat vor Jahren ein Rebell auf der Flucht in der alten Metrostation verloren. Dort unten liegt er noch immer.");
            yield return Sagt(rurik, MeisterName, "Der zweite Computerschlüssel soll in einer alten Scheune am Rand der Slums versteckt sein.");
            yield return Sagt(rurik, MeisterName, "Genau weiß ich es nicht. Ich habe dir beide Gegenden auf deiner Karte eingekreist. Irgendwo darin musst du suchen.");
            SpielStand.Setze("SchluesselOrt");
            gespraech.Zuruf("", "Die Suchgebiete sind jetzt auf deiner Karte markiert. Öffne sie mit [M].", 5f);
        }
        else yield return Sagt(rurik, MeisterName, "Die Suchgebiete sind auf deiner Karte eingekreist: der Torschlüssel in der alten Metro, der zweite Schlüssel in der alten Scheune.");
        FilmEnde();
        laeuftSzene = false;
        if (schritt == Schritt.Schluessel) redeZone.Aktiv = true;
    }

    bool gratuliert, begruesst;

    void Gratulation()
    {
        if (imFilm || laeuftSzene || rurik == null) return;
        var ort = rurik.transform.position;
        if (!Nah(ort, 40f)) { begruesst = false; return; }
        if (begruesst || !Nah(ort, 7f) || buccaneerGruppe == null || !buccaneerGruppe.activeInHierarchy) return;
        begruesst = true;
        if (!gratuliert) StartCoroutine(Glueckwunsch());
        else gespraech.Zuruf(MeisterName, "Dein Opa wäre stolz auf dich. Habt vielen Dank, {name}!", 5f);
    }

    IEnumerator Glueckwunsch()
    {
        gratuliert = true;
        laeuftSzene = true;
        FilmStart(true);
        rurik.Blicke(spieler.position);
        sela.Blicke(spieler.position);
        yield return Sagt(rurik, MeisterName, "{name}! Du hast es wirklich geschafft. Die Maschinen stehen still.");
        sela.Lache(3f);
        yield return Sagt(sela, FrauName, "Alle Buccaneers feiern mit dir. Herzlichen Glückwunsch!");
        yield return Sagt(rurik, MeisterName, "Dein Opa wäre stolz auf dich.");
        rurik.Lache(3f);
        yield return Sagt(rurik, MeisterName, "Habt vielen Dank, {name}!");
        FilmEnde();
        laeuftSzene = false;
    }

    IEnumerator Rueckkehr()
    {
        laeuftSzene = true;
        FilmStart(true);
        yield return Sagt(rurik, MeisterName, "{name}, du bist zurück! Und du hast beide Schlüssel gefunden ...");
        yield return gespraech.Sage(Ich, "Den Torschlüssel aus der Metro und den zweiten Computerschlüssel. Zusammen mit dem von Opa sind es jetzt alle drei.");
        if (schmied != null) yield return Sagt(schmied, SchmiedName, "Dann wird es Zeit, dass ich mein Versprechen halte. Hier ist dein Schwert, scharf wie am ersten Tag.");
        else yield return Sagt(rurik, MeisterName, "Dann wird es Zeit: Dein Schwert ist wieder scharf.");
        schwertStumpf = false;
        gespraech.Zuruf("", "Das Schwert deines Opas ist wieder scharf: voller Schaden.", 4f);
        if (staender != null) staender.gameObject.SetActive(true);
        yield return Sagt(sela, FrauName, "Und deine Rüstung steht dort drüben für dich bereit.");
        FilmEnde();
        laeuftSzene = false;
        Abschliessen();
    }

    IEnumerator Maschine()
    {
        laeuftSzene = true;
        yield return new WaitForSeconds(2f);
        FilmStart(true);
        yield return Sagt(sela, FrauName, "Und die Maschine da gehört jetzt auch dir, {name}. Zu Fuß kommst du nicht weit.");
        yield return Sagt(rurik, MeisterName, "Die Rechner stehen in der Zentrale unter der Stadt. Den Eingang habe ich dir auf der Karte markiert.");
        FilmEnde();
        laeuftSzene = false;
        Abschliessen();
    }

    void Beileid(Vector3 ort)
    {
        if (!Bereit || imFilm || Time.time < beileidAb || cam == null) return;
        var d = ort - spieler.position;
        if (d.sqrMagnitude > 45f * 45f) return;
        var v = cam.WorldToViewportPoint(ort + Vector3.up);
        if (v.z <= 0f || v.x < 0f || v.x > 1f || v.y < 0f || v.y > 1f) return;
        beileidAb = Time.time + 25f;
        gespraech.Zuruf(Ich, "Wieder eine arme Seele, die von uns gegangen ist ...", 5f);
    }

    public void Ueberspringen()
    {
        if (!Bereit) return;
        StopAllCoroutines();
        gespraech.Abbrechen();
        sparring.Abbrechen();
        dunkel = lider = gefuehl = blendung = 0f;
        zeigtBrief = zeigtSkizze = false;
        laeuftSzene = false;
        filmTempo = 6f;
        if (imFilm) FilmEnde();
        tageslicht.SetActive(false);
        switch (schritt)
        {
            case Schritt.Aufwachen:
                Versetzen(aufstehplatz.position, tuerPunkt.position);
                IchAn(spieler.eulerAngles.y);
                Wechsle(Schritt.Tuer);
                break;
            case Schritt.Tuer:
            case Schritt.Besuch:
                IchAus();
                Versetzen(AufBoden(vorDerTuer.position), vorDerTuer.position + vorDerTuer.forward * 5f);
                Wechsle(Schritt.FolgeKai);
                break;
            case Schritt.FolgeKai:
                IchAus();
                var ende = weg[weg.Length - 1];
                kaiFigur.Stelle(ende + Vector3.up * 0.1f, kaiFigur.transform.rotation);
                Versetzen(AufBoden(ende + (weg[Mathf.Max(0, weg.Length - 3)] - ende).normalized * 3f), ende);
                Wechsle(Schritt.Treffen);
                break;
            case Schritt.ErstSchlafen:
            case Schritt.Trauer:
                Ausgeschlafen();
                break;
            case Schritt.Treffpunkt:
                Versetzen(AufBoden(treffpunkt.position), treffpunkt.position + Vector3.forward);
                Abschliessen();
                break;
            case Schritt.Heimweg:
                Versetzen(AufBoden(vorDerTuer.position + vorDerTuer.forward * 6f), vorDerTuer.position);
                Wechsle(Schritt.KaiStirbt);
                break;
            case Schritt.KaiStirbt:
                kaiFigur.Sterben();
                Abschliessen();
                break;
            case Schritt.Kiste:
                Versetzen(AufBoden(truhe.transform.position - truhe.transform.forward * 1.6f), truhe.transform.position);
                Abschliessen();
                break;
            case Schritt.Ring:
                var rt = spieler.GetComponent<RingTraeger>();
                if (rt != null) rt.RingAnlegen();
                break;
            case Schritt.Gefuehl:
                Versetzen(AufBoden(rurikOrt + rurik.transform.forward * 3f), rurikOrt);
                Wechsle(Schritt.Buccaneer);
                break;
            case Schritt.Sparring:
                SchluesselWissen();
                Abschliessen();
                break;
            case Schritt.Schluessel:
                SchluesselGeben();
                Versetzen(AufBoden(rurikOrt + rurik.transform.forward * 3f), rurikOrt);
                break;
            case Schritt.Belohnung:
                ruestung.Setzen(true);
                break;
            case Schritt.Ende:
                break;
            default:
                Abschliessen();
                break;
        }
    }

    bool Nah(Vector3 ort, float weite)
    {
        var d = spieler.position - ort;
        if (Mathf.Abs(d.y) > 6f) return false;
        d.y = 0f;
        return d.sqrMagnitude < weite * weite;
    }

    void Update()
    {
        var k = Keyboard.current;
        if ((zeigtSkizze || zeigtBrief) && Time.timeScale > 0f && Time.unscaledTime - overlaySeit > 0.6f && k != null)
        {
            if (Tasten.Gedrueckt(Tasten.Aktion.Interagieren) || k.spaceKey.wasPressedThisFrame || zeigtSkizze && Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame) overlayZu = true;
        }
        if (!Bereit || Time.timeScale <= 0f) return;
        if (Anlage.Stillgelegt) Gratulation();
        if (ich && !imFilm)
        {
            if (spieler.position.y < 400f) IchAus();
            else if (Mouse.current != null)
            {
                var m = Mouse.current.delta.ReadValue() * ((tps != null ? tps.mouseSensitivity : 0.1f) * PlayerPrefs.GetFloat("Maus", 1f));
                ichDreh += m.x;
                ichNeig = Mathf.Clamp(ichNeig - m.y, -70f, 70f);
            }
        }
        if (imFilm || laeuftSzene || HausUebergang.Laeuft) return;

        switch (schritt)
        {
            case Schritt.Tuer:
                if (Time.time >= klopfAb)
                {
                    klopfAb = Time.time + 8f;
                    Klopfen(0.5f);
                }
                break;
            case Schritt.FolgeKai:
                Rundgang();
                break;
            case Schritt.Treffpunkt:
                if (Nah(treffpunkt.position, 8f)) StartCoroutine(Niemand());
                break;
            case Schritt.Heimweg:
                if (Nah(kaiFigur.transform.position, 4.5f)) Wechsle(Schritt.KaiStirbt);
                break;
            case Schritt.Klopfen:
                if (Time.time >= klopfAb && spieler.position.y > 400f)
                {
                    klopfAb = Time.time + 7f;
                    Klopfen(0.5f);
                }
                break;
            case Schritt.Ring:
                if (RingTraeger.HatRing)
                {
                    gespraech.Zuruf("", "Der Ring wird warm. Deine Kräfte erwachen: alle Werte +20 %.", 5f);
                    Abschliessen();
                }
                break;
            case Schritt.Gefuehl:
                if (Nah(rurik.transform.position, 6f)) Wechsle(Schritt.Buccaneer);
                break;
            case Schritt.Sparring:
                if (sparring.Laeuft && !Nah(rurikOrt, 28f))
                {
                    sparring.Abbrechen();
                    rurik.Stelle(rurikOrt, rurikDreh);
                    sela.Stelle(selaOrt, selaDreh);
                    sparringZone.Aktiv = true;
                    gespraech.Zuruf(MeisterName, "Wegrennen zählt nicht, {name}. Komm zurück, wenn du so weit bist.", 4f);
                }
                break;
            case Schritt.Schluessel:
                if (Inventar.Hat(TorSchluessel) && Inventar.Hat(ComputerSchluessel))
                {
                    if (!schluesselHinweis)
                    {
                        schluesselHinweis = true;
                        gespraech.Zuruf("", "Du hast beide Schlüssel. Kehre zu den Buccaneers ins Lager zurück.", 5f);
                    }
                    if (Nah(rurikOrt, 9f)) StartCoroutine(Rueckkehr());
                }
                break;
            case Schritt.Belohnung:
                if (Inventar.Hat(Ruestung.Kennung))
                {
                    gespraech.Zuruf("", "Rüstung angelegt: noch einmal +25 %.", 3f);
                    StartCoroutine(Maschine());
                }
                break;
        }
    }

    void LateUpdate()
    {
        if (!Bereit || cam == null) return;
        if (imFilm && kameraFilm)
        {
            float t = filmTempo <= 0f ? 1f : 1f - Mathf.Exp(-filmTempo * Time.deltaTime);
            cam.transform.SetPositionAndRotation(Vector3.Lerp(cam.transform.position, filmOrt, t), Quaternion.Slerp(cam.transform.rotation, filmDreh, t));
        }
        else if (ich && Time.timeScale > 0f)
        {
            cam.transform.SetPositionAndRotation(spieler.position + Vector3.up * 1.62f, Quaternion.Euler(ichNeig, ichDreh, 0f));
        }
    }

    static void Flaeche(Rect r, Color farbe)
    {
        var alt = GUI.color;
        GUI.color = farbe;
        GUI.DrawTexture(r, Texture2D.whiteTexture);
        GUI.color = alt;
    }

    void Bilder()
    {
        if (dreieck != null) return;
        dreieck = new Texture2D(32, 32, TextureFormat.RGBA32, false);
        var px = new Color[32 * 32];
        for (int y = 0; y < 32; y++)
            for (int x = 0; x < 32; x++)
                px[y * 32 + x] = Mathf.Abs(x - 15.5f) <= y * 0.5f ? Color.white : new Color(1f, 1f, 1f, 0f);
        dreieck.SetPixels(px);
        dreieck.Apply();
        rand = new Texture2D(64, 64, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        var p2 = new Color[64 * 64];
        for (int y = 0; y < 64; y++)
            for (int x = 0; x < 64; x++)
            {
                float d = new Vector2((x - 31.5f) / 31.5f, (y - 31.5f) / 31.5f).magnitude;
                p2[y * 64 + x] = new Color(1f, 1f, 1f, Mathf.Clamp01((d - 0.55f) / 0.7f));
            }
        rand.SetPixels(p2);
        rand.Apply();
    }

    void Stile(float s)
    {
        if (bannerStil == null)
        {
            bannerStil = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
            briefStil = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.UpperLeft, wordWrap = true };
            briefTitel = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
            knopf = new GUIStyle(GUI.skin.button) { fontStyle = FontStyle.Bold };
        }
        bannerStil.fontSize = Mathf.RoundToInt(30f * s);
        briefStil.fontSize = Mathf.RoundToInt(24f * s);
        briefTitel.fontSize = Mathf.RoundToInt(34f * s);
        knopf.fontSize = Mathf.RoundToInt(24f * s);
        briefStil.normal.textColor = new Color(0.2f, 0.12f, 0.06f);
        briefStil.hover.textColor = briefStil.normal.textColor;
        briefTitel.normal.textColor = new Color(0.25f, 0.15f, 0.08f);
        briefTitel.hover.textColor = briefTitel.normal.textColor;
    }

    void Dreieck(Vector3 welt)
    {
        var v = cam.WorldToScreenPoint(welt);
        var p = new Vector2(v.x, Screen.height - v.y);
        if (v.z < 0f) p = new Vector2(Screen.width - p.x, Screen.height - 150f);
        float s = Screen.height / 1080f;
        p.x = Mathf.Clamp(p.x, 40f * s, Screen.width - 40f * s);
        p.y = Mathf.Clamp(p.y, 80f * s, Screen.height - 150f * s);
        p.y += Mathf.Sin(Time.time * 4f) * 4f * s;
        var alt = GUI.color;
        GUI.color = Color.black;
        GUI.DrawTexture(new Rect(p.x - 21f * s, p.y - 32f * s, 42f * s, 34f * s), dreieck);
        GUI.color = new Color(1f, 0.8f, 0.15f);
        GUI.DrawTexture(new Rect(p.x - 15f * s, p.y - 29f * s, 30f * s, 26f * s), dreieck);
        GUI.color = alt;
    }

    void OnGUI()
    {
        if (waehlt)
        {
            AuswahlZeichnen();
            return;
        }
        if (!Bereit)
        {
            if (dunkel > 0f) Flaeche(new Rect(0f, 0f, Screen.width, Screen.height), Color.black);
            return;
        }
        GUI.depth = -40;
        float s = Screen.height / 1080f;
        Stile(s);
        Bilder();
        float b = Screen.width, h = Screen.height;
        if (gefuehl > 0f)
        {
            var alt = GUI.color;
            GUI.color = new Color(0.45f, 0.75f, 1f, gefuehl);
            GUI.DrawTexture(new Rect(0f, 0f, b, h), rand);
            GUI.color = alt;
        }
        if (lider > 0f)
        {
            float zu = h * 0.5f * lider;
            Flaeche(new Rect(0f, 0f, b, zu + 1f), Color.black);
            Flaeche(new Rect(0f, h - zu - 1f, b, zu + 2f), Color.black);
            Flaeche(new Rect(0f, 0f, b, h), new Color(0f, 0f, 0f, lider * 0.55f));
        }
        if (dunkel > 0f) Flaeche(new Rect(0f, 0f, b, h), new Color(0f, 0f, 0f, dunkel));
        if (blendung > 0f) Flaeche(new Rect(0f, 0f, b, h), new Color(1f, 0.97f, 0.9f, blendung));

        if (zeigtSkizze && skizze != null)
        {
            Flaeche(new Rect(0f, 0f, b, h), new Color(0f, 0f, 0f, 0.8f));
            float g = Mathf.Min(h * 0.82f, b * 0.82f);
            GUI.DrawTexture(new Rect((b - g) / 2f, (h - g) / 2f - 20f * s, g, g), skizze, ScaleMode.ScaleToFit);
            bannerStil.normal.textColor = Color.white;
            GUI.Label(new Rect(0f, h - 60f * s, b, 40f * s), "[" + Tasten.Anzeige(Tasten.Aktion.Interagieren) + "] / Klick: einstecken", bannerStil);
        }
        if (zeigtBrief)
        {
            Flaeche(new Rect(0f, 0f, b, h), new Color(0f, 0f, 0f, 0.8f));
            float bb = Mathf.Min(1000f * s, b - 40f), bh = h * 0.9f;
            var blatt = new Rect((b - bb) / 2f, (h - bh) / 2f, bb, bh);
            Flaeche(blatt, new Color(0.93f, 0.86f, 0.7f, 1f));
            GUI.Label(new Rect(blatt.x, blatt.y + 14f * s, bb, 46f * s), BriefTitelText, briefTitel);
            var sicht = new Rect(blatt.x + 44f * s, blatt.y + 70f * s, bb - 70f * s, bh - 150f * s);
            float breit = sicht.width - 30f * s;
            float hoch = briefStil.CalcHeight(new GUIContent(BriefText), breit);
            rollen = GUI.BeginScrollView(sicht, rollen, new Rect(0f, 0f, breit, hoch));
            GUI.Label(new Rect(0f, 0f, breit, hoch), BriefText, briefStil);
            GUI.EndScrollView();
            bool holo = hologrammVorlage != null;
            if (GUI.Button(new Rect(blatt.center.x - (holo ? 340f : 150f) * s, blatt.yMax - 66f * s, 300f * s, 50f * s), "Brief einstecken [" + Tasten.Anzeige(Tasten.Aktion.Interagieren) + "]", knopf)) overlayZu = true;
            if (holo && GUI.Button(new Rect(blatt.center.x + 40f * s, blatt.yMax - 66f * s, 300f * s, 50f * s), "Hologramm ansehen", knopf))
            {
                hologrammWunsch = true;
                overlayZu = true;
            }
        }

        if (Time.timeScale <= 0f) return;
        if (holoLaeuft)
        {
            GUI.Button(HoloKnopf(0), "[B]  Brief lesen", knopf);
            GUI.Button(HoloKnopf(1), "[X]  Überspringen", knopf);
        }
        if (Time.time < bannerBis && !zeigtBrief && !zeigtSkizze)
        {
            var r = new Rect(0f, 118f * s, b, 46f * s);
            bannerStil.normal.textColor = Color.black;
            GUI.Label(new Rect(r.x + 2f, r.y + 2f, r.width, r.height), banner, bannerStil);
            bannerStil.normal.textColor = new Color(1f, 0.85f, 0.4f);
            GUI.Label(r, banner, bannerStil);
        }
        if (schritt == Schritt.FolgeKai && !imFilm && spieler.position.y < 400f && kaiFigur.gameObject.activeInHierarchy) Dreieck(kaiFigur.transform.position + Vector3.up * 2.45f);
    }
}
