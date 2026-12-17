using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(CharacterController))]
public class Freund : InteraktionsZone
{
    public string vorname = "Kai";
    public Animator animator;
    public Transform drinnenPlatz;
    public Transform vorDerTuer;

    static readonly int TempoWert = Animator.StringToHash("Tempo");
    static readonly int RedenWert = Animator.StringToHash("Reden");

    readonly List<Vector3> spur = new List<Vector3>();
    CharacterController koerper;
    CharacterController spielerKoerper;
    Transform spieler;
    Renderer[] teile;
    GUIStyle namenStil;
    bool begruesst;
    bool sichtbar = true;
    float fallen;
    float fest;
    float redetBis;

    [HideInInspector] public bool gesteuert;

    public bool Folgt { get; private set; }

    protected override void Awake()
    {
        base.Awake();
        koerper = GetComponent<CharacterController>();
        teile = GetComponentsInChildren<Renderer>(true);
    }

    void Start()
    {
        foreach (var sicht in FindObjectsByType<TPSCamera>(FindObjectsSortMode.None)) sicht.collisionLayers &= ~(1 << 2);
    }

    bool SpielerDa()
    {
        if (spieler != null) return true;
        var s = GameObject.FindGameObjectWithTag(spielerTag);
        if (s == null) return false;
        spieler = s.transform;
        spielerKoerper = s.GetComponent<CharacterController>();
        if (spielerKoerper != null) Physics.IgnoreCollision(koerper, spielerKoerper, true);
        return true;
    }

    protected override string HinweisText()
    {
        string taste = "[" + Tasten.Anzeige(Tasten.Aktion.Interagieren) + "] ";
        if (!begruesst) return taste + "Mit " + vorname + " reden";
        return taste + vorname + (Folgt ? ": hier warten" : ": komm mit");
    }

    protected override bool KannInteragieren()
    {
        return !HausUebergang.Laeuft && !gesteuert;
    }

    protected override void Interagieren()
    {
        redetBis = Time.time + 2.5f;
        if (!begruesst)
        {
            begruesst = true;
            Meldung(vorname + ": Hey " + SpielerWahl.Name + ", schön dich zu sehen! Drück nochmal " + Tasten.Anzeige(Tasten.Aktion.Interagieren) + ", dann komme ich mit.", 3.5f);
            return;
        }
        Folgt = !Folgt;
        spur.Clear();
        fest = 0f;
        Meldung(Folgt ? vorname + ": Klar, " + SpielerWahl.Name + ", ich bleibe bei dir!" : vorname + ": Alles klar, ich warte hier.", 3f);
    }

    protected override void Update()
    {
        base.Update();
        float dt = Time.deltaTime;
        if (dt <= 0f || !SpielerDa()) return;

        bool drinnen = transform.position.y > 400f;
        bool spielerDrinnen = spieler.position.y > 400f;
        Zeigen(!drinnen || spielerDrinnen);
        if (gesteuert) return;

        if (Folgt && !HausUebergang.Laeuft && drinnen != spielerDrinnen)
        {
            if (spielerDrinnen && drinnenPlatz != null) Versetzen(drinnenPlatz.position);
            else if (!spielerDrinnen && vorDerTuer != null) Versetzen(vorDerTuer.position - vorDerTuer.right * 2.4f + vorDerTuer.forward * 0.7f);
            return;
        }

        var zumSpieler = spieler.position - transform.position;
        float hoehe = Mathf.Abs(zumSpieler.y);
        zumSpieler.y = 0f;
        float abstand = zumSpieler.magnitude;

        var richtung = Vector3.zero;
        float tempo = 0f;
        if (Folgt && !HausUebergang.Laeuft)
        {
            Merken();
            if (abstand > 2.6f || hoehe > 1.5f)
            {
                var punkt = Naechstes();
                var d = punkt - transform.position;
                d.y = 0f;
                richtung = d.normalized;
                tempo = abstand > 9f ? 10f : abstand > 4f ? 6.5f : 2.2f;
            }
        }

        fallen = koerper.isGrounded ? 2f : fallen + 20f * dt;
        var vorher = transform.position;
        koerper.Move((richtung * tempo + Vector3.down * fallen) * dt);
        var weg = transform.position - vorher;
        weg.y = 0f;
        float echt = weg.magnitude / dt;

        var vorne = richtung;
        if (vorne == Vector3.zero && abstand < 6f && hoehe < 3f) vorne = zumSpieler;
        if (vorne.sqrMagnitude > 0.01f) transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(vorne), 540f * dt);

        if (animator != null)
        {
            animator.SetFloat(TempoWert, echt, 0.12f, dt);
            animator.SetBool(RedenWert, Time.time < redetBis);
        }

        if (!Folgt || HausUebergang.Laeuft) return;
        fest = tempo > 0f && echt < tempo * 0.25f ? fest + dt : 0f;
        bool boden = spielerKoerper == null || spielerKoerper.isGrounded;
        if (transform.position.y < -15f || (boden && (abstand > 40f || hoehe > 4f || fest > 1.2f))) Nachholen();
    }

    void Merken()
    {
        if (spur.Count == 0 || (spur[spur.Count - 1] - spieler.position).sqrMagnitude > 0.5f) spur.Add(spieler.position);
        if (spur.Count > 120) spur.RemoveAt(0);
    }

    Vector3 Naechstes()
    {
        var von = transform.position + Vector3.up * 1.1f;
        var nach = spieler.position + Vector3.up * 1.1f;
        bool frei = !Physics.Linecast(von, nach, out var treffer, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) || treffer.transform == spieler;
        if (frei)
        {
            spur.Clear();
            return spieler.position;
        }
        while (spur.Count > 1)
        {
            var d = spur[0] - transform.position;
            d.y = 0f;
            if (d.sqrMagnitude > 0.5f) break;
            spur.RemoveAt(0);
        }
        return spur.Count > 0 ? spur[0] : spieler.position;
    }

    void Nachholen()
    {
        foreach (var seite in new[] { -spieler.forward * 2.2f, spieler.right * 2f, -spieler.right * 2f, -spieler.forward * 1.2f })
        {
            var oben = spieler.position + seite + Vector3.up * 1.5f;
            if (Physics.Linecast(spieler.position + Vector3.up * 1.5f, oben, out var wand, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) && wand.transform != spieler) continue;
            if (!Physics.Raycast(oben, Vector3.down, out var boden, 4f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) continue;
            Versetzen(boden.point + Vector3.up * 0.05f);
            return;
        }
        Versetzen(spieler.position);
    }

    void Versetzen(Vector3 ort)
    {
        Verlassen();
        koerper.enabled = false;
        transform.position = ort;
        koerper.enabled = true;
        if (spielerKoerper != null) Physics.IgnoreCollision(koerper, spielerKoerper, true);
        spur.Clear();
        fest = 0f;
        fallen = 0f;
    }

    void Zeigen(bool an)
    {
        if (an == sichtbar) return;
        sichtbar = an;
        foreach (var t in teile) t.enabled = an;
    }

    protected override void OnGUI()
    {
        base.OnGUI();
        if (gesteuert) return;
        if (GlobalGesperrt || HausUebergang.Laeuft || !sichtbar) return;
        var cam = Camera.main;
        if (cam == null) return;
        var v = cam.WorldToScreenPoint(transform.position + Vector3.up * 2.15f);
        if (v.z <= 0f || v.z > 25f) return;
        if (namenStil == null) namenStil = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontSize = 20, fontStyle = FontStyle.Bold };
        var r = new Rect(v.x - 100f, Screen.height - v.y - 14f, 200f, 28f);
        namenStil.normal.textColor = Color.black;
        GUI.Label(new Rect(r.x + 2f, r.y + 2f, r.width, r.height), vorname, namenStil);
        namenStil.normal.textColor = new Color(0.45f, 1f, 0.55f);
        GUI.Label(r, vorname, namenStil);
    }
}
