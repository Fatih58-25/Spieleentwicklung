using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class Anlage : MonoBehaviour
{
    public const string KartenKennung = "Schluesselkarte";

    public static Anlage Instanz { get; private set; }
    public static bool Stillgelegt { get; private set; }

    public Transform raum;
    public Transform roboterEltern;
    public KartenZiel ziel;

    [Header("Tueren")]
    public AnlageTuer tuerRechner1;
    public AnlageTuer tuerRechner2;
    public AnlageTuer tuerNord;
    public AnlageTuer[] fernTueren;
    public AnlageTuer[] fernRiegel;
    public float bodenY;

    [Header("Rechner und Kerne")]
    public StoryZone[] rechner;
    public Transform[] kern;
    public Transform[] kamera;
    public Transform[] kernRaum;
    public Transform[] kernDreh;
    public Renderer[] kernBild1;
    public Renderer[] kernBild2;
    public Light[] kernLicht1;
    public Light[] kernLicht2;

    [Header("Endboss")]
    public GameObject endbossVorlage;
    public Transform bossOrt;
    public GameObject karteVorlage;
    public StoryZone meisterZone;
    public Transform meisterOrt;
    public Transform meisterKamera;
    public Light[] meisterLicht;

    [Header("Roboter")]
    public GameObject[] vorlagen;
    public Transform[] wachPlaetze;
    public int[] wachArten;
    public Transform[] baender;
    public Transform fabrikRaum;
    public float bauZeit = 16f;
    public int hoechstensGebaut = 3;

    readonly List<Waechter> wachen = new List<Waechter>();
    readonly List<Waechter> gebaut = new List<Waechter>();
    readonly bool[] aus = new bool[2];
    bool schluesselAWeg, schluesselBWeg;
    bool kernGesagt, fabrikGesagt, nordGemeldet;
    bool bossGesprochen, bossBesiegt, kaempft;
    bool laeuft;
    bool kameraNah;
    float abstand, versatz;
    Waechter boss;
    Transform spieler;
    SpielerLeben held;
    float naechsterBau;
    int gebautZahl;
    Vector3 sicher;
    bool hatSicher;
    CameraClearFlags himmel;
    Color grund;
    bool gaengeBesetzt, lagerBestueckt, lagerSiebenBestueckt;

    public bool Drinnen { get; private set; }
    public bool RechnerAus(int i) => aus[i];
    public bool BeideAus => aus[0] && aus[1];
    public bool BossBesiegt => bossBesiegt;
    public Waechter Boss => boss;
    public int Wachen => wachen.Count + gebaut.Count;
    public bool Beschaeftigt => laeuft;
    public bool Betreten { get; private set; }

    public static string Ziel
    {
        get
        {
            var a = Instanz;
            if (a == null || !a.Betreten) return null;
            if (Stillgelegt) return "Die Maschinen stehen still";
            if (!a.BeideAus) return "Schalte die beiden Rechner ab (" + ((a.aus[0] ? 1 : 0) + (a.aus[1] ? 1 : 0)) + "/2)";
            if (!a.bossBesiegt) return a.bossGesprochen ? "Besiege den Wächter im Norden" : "Sieh im Norden der Zentrale nach";
            return "Schalte den Zentralrechner ab";
        }
    }

    void Awake()
    {
        Instanz = this;
        Stillgelegt = false;
    }

    void OnDestroy()
    {
        if (Instanz == this) Instanz = null;
    }

    void Start()
    {
        for (int i = 0; i < rechner.Length; i++)
        {
            int nr = i;
            rechner[i].Aktiv = true;
            rechner[i].Aktion = () => RechnerBenutzen(nr);
        }
        meisterZone.Aktiv = true;
        meisterZone.Aktion = MeisterBenutzen;
        tuerNord.Sperre = () => BeideAus ? null : "Diese Tür ist versiegelt. Sie rührt sich nicht.";
        foreach (var t in fernRiegel) t.Sperre = () => "Die Tür ist von dieser Seite verriegelt.";
        for (int i = 0; i < wachPlaetze.Length; i++)
        {
            var w = Aufstellen(vorlagen[wachArten[i]], wachPlaetze[i].position, wachPlaetze[i].rotation);
            if (w != null) wachen.Add(w);
        }
        boss = Aufstellen(endbossVorlage, bossOrt.position, bossOrt.rotation);
        if (boss != null && boss.leben != null) boss.leben.onDeath.AddListener(BossGefallen);
    }

    Waechter Aufstellen(GameObject vorlage, Vector3 ort, Quaternion dreh)
    {
        if (vorlage == null) return null;
        var go = Instantiate(vorlage, ort, dreh, roboterEltern);
        go.name = vorlage.name + "_" + (++gebautZahl);
        go.SetActive(true);
        return go.GetComponent<Waechter>();
    }

    bool SpielerFinden()
    {
        if (spieler != null) return true;
        var go = GameObject.FindGameObjectWithTag("Player");
        if (go == null) return false;
        spieler = go.transform;
        held = go.GetComponent<SpielerLeben>();
        return true;
    }

    void Update()
    {
        if (ziel != null)
        {
            var g = Geschichte.Instanz;
            ziel.enabled = g == null || g.FreiesSpiel || g.Aktuell == Geschichte.Schritt.Ende;
        }
        if (!SpielerFinden()) return;
        Drinnen = raum.gameObject.activeInHierarchy && spieler.position.y > 1000f;
        NaheKamera(Drinnen);
        Bestuecken();
        if (!Drinnen)
        {
            if (raum.gameObject.activeSelf && !TuerBlende.Laeuft && spieler.position.y < 400f) raum.gameObject.SetActive(false);
            return;
        }
        Betreten = true;
        if (Time.timeScale <= 0f) return;
        float dt = Time.deltaTime;
        Auffangen();
        for (int i = 0; i < fernTueren.Length; i++)
            if (fernTueren[i].Offen && fernRiegel[i].gameObject.activeSelf) fernRiegel[i].gameObject.SetActive(false);

        if (!Stillgelegt)
            for (int i = 0; i < kernDreh.Length; i++)
                if (kernDreh[i] != null && !aus[i]) kernDreh[i].Rotate(Vector3.up, 40f * dt, Space.World);

        Saetze();
        if (Stillgelegt)
        {
            Fuehren(wachen, dt);
            Fuehren(gebaut, dt);
            return;
        }
        if (laeuft || (Geschichte.Instanz != null && Geschichte.ImFilm)) return;
        Fuehren(wachen, dt);
        Fuehren(gebaut, dt);
        Bauen();
        BossFuehren(dt);
    }

    void Bestuecken()
    {
        if (spieler.position.y < 1000f || raum.parent == null) return;
        var sieben = raum.parent.Find("Raum_Lager7");
        if (!lagerSiebenBestueckt && sieben != null && sieben.gameObject.activeInHierarchy)
        {
            lagerSiebenBestueckt = true;
            var frei = new List<Transform>();
            foreach (Transform t in sieben)
                if (t.name.StartsWith("Lager7_") && !t.name.EndsWith("Licht")) frei.Add(t);
            Abstellen(sieben, frei, Menge.Von(14));
        }
        if (!Drinnen) return;
        var halle = raum.Find("Lager_Zentrale");
        if (!lagerBestueckt && halle != null)
        {
            lagerBestueckt = true;
            var frei = new List<Transform>();
            foreach (var t in raum.GetComponentsInChildren<AnlageTuer>(true)) frei.Add(t.transform);
            Abstellen(halle, frei, Menge.Von(10));
        }
        if (!gaengeBesetzt)
        {
            gaengeBesetzt = true;
            GaengeBesetzen();
        }
    }

    void Abstellen(Transform halle, List<Transform> frei, int anzahl)
    {
        var teile = halle.GetComponentsInChildren<Renderer>();
        if (teile.Length == 0 || vorlagen.Length == 0) return;
        var grenzen = teile[0].bounds;
        foreach (var r in teile) grenzen.Encapsulate(r.bounds);
        Physics.SyncTransforms();
        const int alles = ~(1 << 2);
        var seiten = new[] { Vector3.forward, Vector3.back, Vector3.left, Vector3.right };
        var orte = new List<KeyValuePair<Vector3, Vector3>>();
        for (float x = grenzen.min.x + 2f; x < grenzen.max.x - 2f; x += 2.2f)
            for (float z = grenzen.min.z + 2f; z < grenzen.max.z - 2f; z += 2.2f)
            {
                if (!Physics.Raycast(new Vector3(x, bodenY + 3f, z), Vector3.down, out var boden, 4f, alles, QueryTriggerInteraction.Ignore) || Mathf.Abs(boden.point.y - bodenY) > 0.35f) continue;
                if (Physics.CheckBox(boden.point + Vector3.up * 1.8f, new Vector3(1.7f, 1.4f, 1.7f), Quaternion.identity, alles, QueryTriggerInteraction.Ignore)) continue;
                var ort = boden.point;
                if (frei.Exists(t => new Vector2(t.position.x - ort.x, t.position.z - ort.z).sqrMagnitude < 49f)) continue;
                var blick = Vector3.zero;
                float wand = 6f;
                foreach (var seite in seiten)
                    if (Physics.Raycast(ort + Vector3.up * 1.2f, seite, out var treffer, wand, alles, QueryTriggerInteraction.Ignore))
                    {
                        wand = treffer.distance;
                        blick = -seite;
                    }
                if (blick != Vector3.zero) orte.Add(new KeyValuePair<Vector3, Vector3>(ort, blick));
            }
        var zufall = new System.Random(7);
        for (int i = orte.Count - 1; i > 0; i--)
        {
            int k = zufall.Next(i + 1);
            (orte[i], orte[k]) = (orte[k], orte[i]);
        }
        var belegt = new List<Vector3>();
        foreach (var o in orte)
        {
            if (belegt.Count >= anzahl) break;
            if (belegt.Exists(p => (p - o.Key).sqrMagnitude < 25f)) continue;
            Abgestellt(vorlagen[belegt.Count % vorlagen.Length], halle, o.Key, Quaternion.LookRotation(o.Value));
            belegt.Add(o.Key);
        }
    }

    static void Abgestellt(GameObject vorlage, Transform eltern, Vector3 ort, Quaternion dreh)
    {
        var halter = new GameObject("Abstellen");
        halter.SetActive(false);
        var roboter = Instantiate(vorlage, halter.transform);
        var mech = roboter.GetComponent<MechGang>();
        if (mech != null && mech.gang != null) mech.gang.localRotation = Quaternion.Euler(16f, 0f, 0f) * mech.gang.localRotation;
        foreach (var art in new[] { typeof(Waechter), typeof(MechGang), typeof(RoboterWaffe), typeof(EnemyHitReceiver) })
            foreach (var teil in roboter.GetComponentsInChildren(art, true)) DestroyImmediate(teil);
        roboter.name = "Abgestellt_" + vorlage.name;
        roboter.transform.SetParent(eltern, false);
        roboter.transform.SetPositionAndRotation(ort, dreh);
        roboter.SetActive(true);
        var formen = System.Array.FindAll(roboter.GetComponentsInChildren<Renderer>(), r => r is MeshRenderer || r is SkinnedMeshRenderer);
        float unten = EnemyHitReceiver.TiefsterPunkt(formen);
        if (formen.Length > 0) roboter.transform.position += Vector3.up * (ort.y - unten);
        Destroy(halter);
    }

    void GaengeBesetzen()
    {
        var plan = Resources.Load<ZentralePlan>("ZentralePlan");
        if (plan == null || plan.wachen == null || vorlagen.Length == 0) return;
        GameObject trooper = null;
        foreach (var v in FindObjectsByType<WaechterVerwaltung>(FindObjectsSortMode.None))
            if (v.immerFeindlich) trooper = v.Vorlage("Trooper");
        for (int i = 0; i < plan.wachen.Length; i++)
        {
            if (!Menge.Behalten(i)) continue;
            var w = Aufstellen(trooper != null && i % 3 != 2 ? trooper : vorlagen[0], plan.wachen[i], Quaternion.Euler(0f, i * 97f, 0f));
            if (w == null) continue;
            w.netz = null;
            w.immerFeindlich = false;
            wachen.Add(w);
        }
    }

    void Auffangen()
    {
        if (TuerBlende.Laeuft) return;
        var cc = spieler.GetComponent<CharacterController>();
        if (cc == null) return;
        if (cc.isGrounded && spieler.position.y > bodenY - 0.4f)
        {
            bool dach = spieler.position.y > bodenY + 2.5f && !Physics.Raycast(spieler.position + Vector3.up * 1.9f, Vector3.up, 80f, ~(1 << 2), QueryTriggerInteraction.Ignore);
            if (!dach)
            {
                sicher = spieler.position;
                hatSicher = true;
                return;
            }
        }
        else if (spieler.position.y > bodenY - 2.2f) return;
        if (!hatSicher) return;
        cc.enabled = false;
        spieler.position = sicher + Vector3.up * 0.2f;
        Physics.SyncTransforms();
        cc.enabled = true;
        var bewegung = spieler.GetComponent<PlayerMovement>();
        if (bewegung != null) bewegung.FallStoppen();
    }

    void NaheKamera(bool an)
    {
        if (an == kameraNah) return;
        var tps = Camera.main != null ? Camera.main.GetComponent<TPSCamera>() : null;
        if (tps == null) return;
        kameraNah = an;
        var bild = Camera.main;
        if (an)
        {
            himmel = bild.clearFlags;
            grund = bild.backgroundColor;
            bild.clearFlags = CameraClearFlags.SolidColor;
            bild.backgroundColor = Color.black;
            hatSicher = false;
            abstand = tps.distance;
            versatz = tps.cameraXOffset;
            tps.distance = Mathf.Min(abstand, 2.6f);
            tps.cameraXOffset = Mathf.Min(versatz, 0.25f);
        }
        else
        {
            bild.clearFlags = himmel;
            bild.backgroundColor = grund;
            tps.distance = abstand;
            tps.cameraXOffset = versatz;
        }
    }

    void Saetze()
    {
        if (Geschichte.Instanz == null || laeuft) return;
        var reden = Geschichte.Instanz.Reden;
        if (!kernGesagt)
            foreach (var k in kernRaum)
                if (Nah(k.position, 4.5f))
                {
                    kernGesagt = true;
                    reden.Zuruf("Du", "Das ist also der Kern, ich frage mich, woher die Energie dafür kommt.", 6f);
                    break;
                }
        if (!fabrikGesagt && !Stillgelegt && Nah(fabrikRaum.position, 5f))
        {
            fabrikGesagt = true;
            reden.Zuruf("Du", "Hier werden die Roboter gebaut ... deshalb kommen sie immer wieder.", 6f);
        }
    }

    bool Nah(Vector3 ort, float weite)
    {
        var d = spieler.position - ort;
        return Mathf.Abs(d.y) < 4f && d.x * d.x + d.z * d.z < weite * weite;
    }

    bool Sieht(Waechter w, float weite)
    {
        var von = w.transform.position + Vector3.up * 1.6f;
        var hin = spieler.position + Vector3.up * 1.2f - von;
        if (hin.magnitude > weite) return false;
        foreach (var h in Physics.RaycastAll(von, hin.normalized, hin.magnitude, ~(1 << 2), QueryTriggerInteraction.Ignore))
        {
            var t = h.collider.transform;
            if (t.IsChildOf(spieler) || t.GetComponentInParent<Waechter>() != null) continue;
            return false;
        }
        return true;
    }

    void Fuehren(List<Waechter> liste, float dt)
    {
        for (int i = liste.Count - 1; i >= 0; i--)
        {
            var w = liste[i];
            if (w == null || w.Tot)
            {
                liste.RemoveAt(i);
                continue;
            }
            if (held != null && !held.Tot && Sieht(w, 13f)) w.Reizen(4f);
            w.Schritt(dt, held);
        }
    }

    void Bauen()
    {
        if (Time.time < naechsterBau || gebaut.Count >= hoechstensGebaut) return;
        naechsterBau = Time.time + bauZeit;
        var platz = baender[Random.Range(0, baender.Length)];
        if (Nah(platz.position, 3f)) return;
        foreach (var w in gebaut)
            if (w != null && (w.transform.position - platz.position).sqrMagnitude < 6f) return;
        StartCoroutine(Entstehen(vorlagen[Random.Range(0, vorlagen.Length)], platz));
    }

    IEnumerator Entstehen(GameObject vorlage, Transform platz)
    {
        var w = Aufstellen(vorlage, platz.position, platz.rotation);
        if (w == null) yield break;
        var ziel = w.transform.localScale;
        for (float t = 0f; t < 1f; t += Time.deltaTime / 3f)
        {
            if (w == null) break;
            w.transform.localScale = new Vector3(ziel.x, ziel.y * Mathf.Max(0.04f, t), ziel.z);
            yield return null;
        }
        if (w == null) yield break;
        w.transform.localScale = ziel;
        gebaut.Add(w);
    }

    void BossFuehren(float dt)
    {
        if (boss == null || bossBesiegt || held == null) return;
        if (!bossGesprochen)
        {
            if (BeideAus && Nah(bossOrt.position, 24f)) StartCoroutine(BossGespraech());
            return;
        }
        if (held.Tot)
        {
            kaempft = false;
            boss.Versetzen(bossOrt.position);
            return;
        }
        if (!kaempft && Nah(bossOrt.position, 24f)) kaempft = true;
        if (!kaempft) return;
        boss.Reizen(5f);
        boss.Schritt(dt, held);
    }

    IEnumerator BossGespraech()
    {
        laeuft = true;
        bossGesprochen = true;
        const string er = "Wächter";
        var g = Geschichte.Instanz;
        if (g != null)
        {
            var kopf = boss.transform.position + Vector3.up * 3f;
            var hin = spieler.position - boss.transform.position;
            hin.y = 0f;
            var seite = Vector3.Cross(Vector3.up, hin.normalized);
            g.SzeneStarten();
            g.SzeneBlick(kopf + hin.normalized * 8f + seite * 2f, kopf, true);
            boss.transform.rotation = Quaternion.LookRotation(hin);
            yield return g.Reden.Sage(er, "{name}. Du hast die beiden Rechner abgeschaltet. Und du glaubst, damit sei es vorbei?");
            yield return g.Reden.Sage("Du", "Die Kerne sind aus. Warum laufen die Maschinen noch?");
            yield return g.Reden.Sage(er, "Weil diese beiden nur die Kraft lieferten, nicht den Befehl. Es gibt noch einen Rechner, von dem niemand weiß.");
            g.SzeneBlick(meisterKamera.position, meisterOrt.position, true);
            yield return g.Reden.Sage(er, "Er steuert alles. Abschalten kann ihn nur eine Schlüsselkarte, und die trage ich in mir.");
            g.SzeneBlick(kopf + hin.normalized * 8f - seite * 2f, kopf, true);
            yield return g.Reden.Sage("Du", "Dann hole ich sie mir.");
            yield return g.Reden.Sage(er, "Versuch es.");
            g.SzeneBeenden();
        }
        kaempft = true;
        laeuft = false;
    }

    void BossGefallen()
    {
        bossBesiegt = true;
        var ort = boss.transform.position;
        if (Physics.Raycast(ort + Vector3.up * 2f, Vector3.down, out var h, 8f, ~(1 << 2), QueryTriggerInteraction.Ignore) && h.collider.GetComponentInParent<Waechter>() == null) ort = h.point;
        else ort.y = bossOrt.position.y;
        var karte = Instantiate(karteVorlage, roboterEltern, true);
        karte.transform.position = ort;
        karte.SetActive(true);
        if (Geschichte.Instanz != null) Geschichte.Instanz.Reden.Zuruf("", "Der Wächter hat eine Schlüsselkarte fallen lassen.", 5f);
    }

    void RechnerBenutzen(int nr)
    {
        if (laeuft || aus[nr]) return;
        string schluessel = null;
        var erst = nr == 0 ? "Schluessel_A" : Geschichte.ComputerSchluessel;
        var sonst = nr == 0 ? Geschichte.ComputerSchluessel : "Schluessel_A";
        foreach (var id in new[] { erst, sonst })
        {
            bool weg = id == "Schluessel_A" ? schluesselAWeg : schluesselBWeg;
            if (!weg && Inventar.Hat(id)) { schluessel = id; break; }
        }
        if (schluessel == null)
        {
            if (Geschichte.Instanz != null) Geschichte.Instanz.Reden.Zuruf("Du", "Hier muss ein Schlüssel hinein. Ich habe keinen passenden mehr.", 4f);
            return;
        }
        if (schluessel == "Schluessel_A") schluesselAWeg = true;
        else schluesselBWeg = true;
        StartCoroutine(Abschalten(nr));
    }

    IEnumerator Abschalten(int nr)
    {
        laeuft = true;
        aus[nr] = true;
        rechner[nr].Aktiv = false;
        var g = Geschichte.Instanz;
        if (g != null)
        {
            g.SzeneStarten();
            yield return g.Reden.Sage("Du", "Der Schlüssel passt. Der Rechner fährt herunter ...");
            g.SzeneBlick(kamera[nr].position, kern[nr].position, true);
        }
        var bild = nr == 0 ? kernBild1 : kernBild2;
        var licht = nr == 0 ? kernLicht1 : kernLicht2;
        var stoffe = new List<Material>();
        var farben = new List<Color>();
        var glut = new List<Color>();
        foreach (var r in bild)
            foreach (var m in r.materials)
            {
                if (!m.name.StartsWith("KERN")) continue;
                stoffe.Add(m);
                farben.Add(m.HasProperty("_BaseColor") ? m.GetColor("_BaseColor") : Color.white);
                glut.Add(m.HasProperty("_EmissionColor") ? m.GetColor("_EmissionColor") : Color.black);
            }
        var staerken = new float[licht.Length];
        for (int i = 0; i < licht.Length; i++) staerken[i] = licht[i].intensity;
        var dreh = kernDreh[nr];
        yield return new WaitForSeconds(0.8f);
        for (float t = 0f; t < 1f; t += Time.deltaTime / 3.5f)
        {
            float an = 1f - t;
            if (t > 0.25f && t < 0.75f && Random.value < 0.25f) an *= 0.3f;
            Daempfen(stoffe, farben, glut, licht, staerken, an);
            if (dreh != null) dreh.Rotate(Vector3.up, 240f * (1f - t) * Time.deltaTime, Space.World);
            yield return null;
        }
        Daempfen(stoffe, farben, glut, licht, staerken, 0f);
        yield return new WaitForSeconds(1.2f);
        if (g != null) g.SzeneBeenden();
        laeuft = false;
        if (BeideAus && !nordGemeldet && g != null)
        {
            nordGemeldet = true;
            yield return new WaitForSeconds(2f);
            g.Reden.Zuruf("Du", "Beide Rechner sind aus ... aber es passiert nichts. Die Maschinen laufen weiter?", 5f);
            yield return new WaitForSeconds(5.5f);
            g.Reden.Zuruf("", "Irgendwo im Norden der Zentrale hat sich eine Versiegelung gelöst.", 5f);
        }
    }

    static void Daempfen(List<Material> stoffe, List<Color> farben, List<Color> glut, Light[] licht, float[] staerken, float an)
    {
        for (int i = 0; i < stoffe.Count; i++)
        {
            var f = farben[i] * Mathf.Lerp(0.3f, 1f, an);
            f.a = farben[i].a;
            if (stoffe[i].HasProperty("_BaseColor")) stoffe[i].SetColor("_BaseColor", f);
            if (stoffe[i].HasProperty("_EmissionColor")) stoffe[i].SetColor("_EmissionColor", glut[i] * an);
        }
        for (int i = 0; i < licht.Length; i++) licht[i].intensity = staerken[i] * an;
    }

    void MeisterBenutzen()
    {
        if (laeuft || Stillgelegt) return;
        var g = Geschichte.Instanz;
        if (!Inventar.Hat(KartenKennung))
        {
            if (g != null) g.Reden.Zuruf("Du", bossBesiegt ? "Ich brauche zuerst die Schlüsselkarte vom Boden." : "Ohne Schlüsselkarte geht hier nichts.", 4f);
            return;
        }
        StartCoroutine(Ende());
    }

    IEnumerator Ende()
    {
        laeuft = true;
        meisterZone.Aktiv = false;
        var g = Geschichte.Instanz;
        if (g != null)
        {
            g.SzeneStarten();
            g.SzeneBlick(meisterKamera.position, meisterOrt.position, true);
            yield return g.Reden.Sage("Du", "Die Karte passt. Das war es für euch.");
        }
        var staerken = new float[meisterLicht.Length];
        for (int i = 0; i < meisterLicht.Length; i++) staerken[i] = meisterLicht[i].intensity;
        for (float t = 0f; t < 1f; t += Time.deltaTime / 3f)
        {
            for (int i = 0; i < meisterLicht.Length; i++)
            {
                meisterLicht[i].color = Color.Lerp(meisterLicht[i].color, new Color(1f, 0.15f, 0.1f), Time.deltaTime * 3f);
                meisterLicht[i].intensity = staerken[i] * Mathf.Lerp(1f, 0.45f, t) * (Random.value < 0.15f ? 0.4f : 1f);
            }
            yield return null;
        }
        Stillgelegt = true;
        SpielStand.Setze("Zentrale_Aus");
        Volk.Feiern();
        for (int i = 0; i < meisterLicht.Length; i++) meisterLicht[i].intensity = staerken[i] * 0.4f;
        yield return new WaitForSeconds(1.5f);
        if (g != null)
        {
            yield return g.Reden.Sage("Du", "Es ist vorbei. Die Maschinen stehen still, und niemand baut mehr neue.");
            yield return g.Reden.Sage("Du", "Opa ... wir haben es geschafft.");
            g.SzeneBeenden();
            g.Reden.Zuruf("", "Die Herstellung ist gestoppt. Alle Roboter sind abgeschaltet.", 7f);
        }
        laeuft = false;
    }
}
