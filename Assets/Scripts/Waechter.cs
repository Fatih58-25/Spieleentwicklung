using System.Collections.Generic;
using UnityEngine;

public class Waechter : MonoBehaviour
{
    public Animator animator;
    public EnemyHitReceiver leben;
    public LineRenderer strahl;
    public float sichtweite = 35f;
    public float gehTempo = 2f;
    public float laufTempo = 6.5f;
    public float nahBereich = 2.6f;
    public float fernBereich = 20f;
    public float nahSchaden = 450f;
    public float fernSchaden = 180f;
    public bool schiesst = true;
    public float waffenHoehe = 1.4f;
    public float schlagDauer = 1.1f;
    public float schussDauer = 0.9f;
    public RoboterWaffe waffe;
    public Lichtschwert lichtschwert;
    public int schlagVarianten = 1;
    public Vector2 schlagPause = new Vector2(0.6f, 1.6f);

    [HideInInspector] public WegNetz netz;
    [HideInInspector] public bool immerFeindlich;

    readonly List<Vector3> weg = new List<Vector3>();
    static readonly RaycastHit[] treffer = new RaycastHit[16];

    Renderer[] teile;
    Transform ziel;
    Rebell opfer;
    SpielerLeben held;
    int schritt;
    float wutBis;
    float pause;
    float sperre;
    float wirkung;
    bool fernAngriff;
    float wegNeu;
    float boden;
    float bodenPause;
    float strahlAus;
    bool sichtbar = true;
    bool tot;
    string zustand = "";

    bool marschiert;
    Vector3 marschZiel;
    public bool Marschiert => marschiert;
    public bool Tot => tot;
    public bool Wuetend => Time.time < wutBis;
    public bool Sichtbar => sichtbar;
    public Rebell Opfer => opfer;

    void Awake()
    {
        teile = GetComponentsInChildren<Renderer>(true);
        boden = transform.position.y;
        if (strahl != null) strahl.enabled = false;
    }

    void Start()
    {
        if (leben == null) return;
        leben.onHit.AddListener(Getroffen);
        leben.onDeath.AddListener(Gefallen);
    }

    void Getroffen()
    {
        if (tot || (leben != null && leben.IsDead)) return;
        Reizen(30f);
        sperre = Mathf.Max(sperre, Time.time + 0.35f);
        Spiele("Treffer", 0.08f, true);
        foreach (var w in transform.parent.GetComponentsInChildren<Waechter>())
            if (w != this && !w.tot && (w.transform.position - transform.position).sqrMagnitude < 400f) w.Reizen(20f);
    }

    public void Reizen(float dauer)
    {
        wutBis = Mathf.Max(wutBis, Time.time + dauer);
        opfer = null;
    }

    public void Beruhigen()
    {
        wutBis = 0f;
        opfer = null;
        ziel = null;
        if (strahl != null) strahl.enabled = false;
    }

    public void Angreifen(Rebell r)
    {
        if (tot || Wuetend) return;
        opfer = r;
    }

    void Gefallen()
    {
        tot = true;
        if (strahl != null) strahl.enabled = false;
        if (animator != null) animator.speed = 1f;
        Spiele("Tod", 0.1f, true);
        foreach (var k in GetComponentsInChildren<Collider>()) k.enabled = false;
    }

    public void Zeigen(bool an)
    {
        if (an == sichtbar) return;
        if (leben != null && leben.Liegt) return;
        sichtbar = an;
        foreach (var r in teile)
            if (r != null && r != strahl) r.enabled = an;
        if (animator != null) animator.enabled = an;
        if (!an && strahl != null) strahl.enabled = false;
        zustand = "";
    }

    public void Marschieren(Vector3 ziel)
    {
        marschZiel = ziel;
        marschiert = true;
        boden = transform.position.y;
        weg.Clear();
        schritt = 0;
        if (netz != null && Menschenstadt.Aktiv != null) netz.Weg(netz.Naechster(transform.position), netz.Naechster(ziel), weg);
    }

    void Marsch(float dt)
    {
        if (Wuetend) { marschiert = false; return; }
        if (leben != null && leben.IsBusy) return;
        var d = marschZiel - transform.position;
        d.y = 0f;
        if (d.magnitude < 4f)
        {
            marschiert = false;
            Versetzen(new Vector3(marschZiel.x, boden, marschZiel.z));
            return;
        }
        while (schritt < weg.Count && Flach(weg[schritt], transform.position) < 1.5f) schritt++;
        var punkt = schritt < weg.Count ? weg[schritt] : marschZiel;
        var bis = punkt - transform.position;
        bis.y = 0f;
        Drehen(punkt, dt);
        float tempo = sichtbar ? laufTempo : 16f;
        transform.position += bis.normalized * Mathf.Min(tempo * dt, bis.magnitude);
        if (sichtbar) Spiele("Laufen");
    }

    public void Versetzen(Vector3 ort)
    {
        marschiert = false;
        transform.position = ort;
        boden = ort.y;
        weg.Clear();
        schritt = 0;
        pause = 0f;
    }

    void Spiele(string name, float blende = 0.2f, bool neu = false)
    {
        if (animator == null || !animator.isActiveAndEnabled || (!neu && zustand == name)) return;
        zustand = name;
        animator.CrossFadeInFixedTime(name, blende, 0, neu ? 0f : Random.value);
    }

    public void Schritt(float dt, SpielerLeben spieler)
    {
        if (strahl != null && strahl.enabled && Time.time > strahlAus) strahl.enabled = false;
        if (Anlage.Stillgelegt)
        {
            if (animator != null) animator.speed = 0f;
            return;
        }
        if (marschiert && !tot) { Marsch(dt); return; }
        if (tot || !sichtbar) return;
        held = spieler;
        if (leben != null && leben.IsBusy) return;

        ziel = null;
        if (opfer != null && (!opfer.Lebt)) opfer = null;
        if (spieler != null && !spieler.Tot)
        {
            float weite = Vector3.Distance(transform.position, spieler.transform.position);
            float sicht = sichtweite * (PlayerFaehigkeiten.Schleicht ? 0.4f : 1f);
            bool sieht = weite < sicht && Frei(spieler.transform);
            if (immerFeindlich && sieht && !Friedenszone.Gilt(transform.position) && Friedenszone.InDerStadt(spieler.transform.position)) wutBis = Mathf.Max(wutBis, Time.time + 6f);
            else if (Wuetend && sieht) wutBis = Mathf.Max(wutBis, Time.time + 6f);
            if (Wuetend && weite < sichtweite * 1.8f) ziel = spieler.transform;
        }
        if (ziel == null && opfer != null) ziel = opfer.transform;

        if (wirkung > 0f && Time.time >= wirkung)
        {
            wirkung = 0f;
            Wirken();
        }
        if (Time.time < sperre)
        {
            if (ziel != null) Drehen(ziel.position, dt);
            return;
        }

        if (ziel == null) Streife(dt);
        else Kampf(dt);
        Bodenhalten(dt);
    }

    void Kampf(float dt)
    {
        var zu = ziel.position - transform.position;
        float weite = new Vector2(zu.x, zu.z).magnitude;
        bool frei = Frei(ziel);
        if (weite <= nahBereich && Mathf.Abs(zu.y) < 3f)
        {
            Drehen(ziel.position, dt);
            Angriff(false, "Schlag", schlagDauer);
            return;
        }
        bool gegenSpieler = opfer == null || ziel != opfer.transform;
        if (gegenSpieler && schiesst && weite <= fernBereich && frei && Time.time >= pause)
        {
            Drehen(ziel.position, 1f);
            Angriff(true, "Schuss", schussDauer);
            return;
        }
        if (gegenSpieler && schiesst && weite <= fernBereich * 0.55f && frei)
        {
            Drehen(ziel.position, dt);
            Spiele("Stehen");
            return;
        }
        if (frei)
        {
            weg.Clear();
            Lauf(ziel.position, laufTempo, dt);
        }
        else
        {
            if (Time.time >= wegNeu && netz != null)
            {
                wegNeu = Time.time + 1.5f;
                netz.Weg(netz.Naechster(transform.position), netz.Naechster(ziel.position), weg);
                schritt = weg.Count > 1 ? 1 : 0;
            }
            Folgen(laufTempo, dt);
        }
    }

    void Angriff(bool fern, string name, float dauer)
    {
        if (Time.time < pause) { Spiele("Stehen"); return; }
        fernAngriff = fern;
        sperre = Time.time + dauer;
        wirkung = Time.time + dauer * 0.45f;
        pause = Time.time + dauer + (fern ? Random.Range(0.6f, 1.6f) : Random.Range(schlagPause.x, schlagPause.y));
        if (!fern && schlagVarianten > 1) name += Random.Range(1, schlagVarianten + 1);
        if (!fern && lichtschwert != null) lichtschwert.Schwingen(dauer * 0.8f);
        Spiele(name, 0.1f, true);
    }

    void Wirken()
    {
        if (ziel == null) return;
        var mitte = ziel.position + Vector3.up * 1.1f;
        float weite = Vector3.Distance(transform.position, ziel.position);
        if (fernAngriff)
        {
            if (!Frei(ziel)) return;
            if (waffe != null) waffe.Salve(ziel);
            else if (strahl != null)
            {
                strahl.SetPosition(0, transform.position + Vector3.up * waffenHoehe + transform.forward * 0.7f);
                strahl.SetPosition(1, mitte + Random.insideUnitSphere * 0.25f);
                strahl.enabled = true;
                strahlAus = Time.time + 0.12f;
            }
        }
        else
        {
            if (waffe != null) waffe.Schlag();
            if (weite > nahBereich + 1f) return;
        }

        if (opfer != null && ziel == opfer.transform)
        {
            opfer.Getroffen();
            if (!opfer.Lebt) opfer = null;
        }
        else if (held != null && ziel == held.transform)
        {
            var richtung = (ziel.position - transform.position).normalized;
            held.TakeHit(new HitInfo
            {
                damage = fernAngriff ? fernSchaden : nahSchaden,
                point = mitte,
                normal = -richtung,
                direction = richtung,
                attacker = gameObject
            });
        }
    }

    void Streife(float dt)
    {
        if (netz == null) { Spiele("Stehen"); return; }
        if (schritt >= weg.Count)
        {
            if (Time.time < pause) { Spiele("Stehen"); return; }
            int nach = netz.ImRing(transform.position, 25f, 90f);
            if (nach >= 0 && netz.Weg(netz.Naechster(transform.position), nach, weg)) schritt = weg.Count > 1 ? 1 : 0;
            else weg.Clear();
            pause = Time.time + Random.Range(1f, 4f);
            return;
        }
        Folgen(gehTempo, dt);
    }

    void Folgen(float tempo, float dt)
    {
        while (schritt < weg.Count && Flach(weg[schritt], transform.position) < 0.5f) schritt++;
        if (schritt >= weg.Count) { Spiele("Stehen"); return; }
        Lauf(weg[schritt], tempo, dt);
    }

    static float Flach(Vector3 a, Vector3 b) => new Vector2(a.x - b.x, a.z - b.z).magnitude;

    void Lauf(Vector3 punkt, float tempo, float dt)
    {
        var d = punkt - transform.position;
        d.y = 0f;
        if (d.sqrMagnitude < 0.01f) return;
        Drehen(punkt, dt);
        var vor = d.normalized;
        float los = Mathf.Min(tempo * dt, d.magnitude);
        if (Versperrt(vor, los + 0.6f))
        {
            schritt++;
            wegNeu = 0f;
            Spiele("Stehen");
            return;
        }
        transform.position += vor * los;
        Spiele(tempo > gehTempo + 1f ? "Laufen" : "Gehen");
    }

    bool Versperrt(Vector3 richtung, float weite)
    {
        int n = Physics.RaycastNonAlloc(transform.position + Vector3.up * 1f, richtung, treffer, weite, ~(1 << 2), QueryTriggerInteraction.Ignore);
        for (int i = 0; i < n; i++)
        {
            var k = treffer[i].collider;
            if (k.transform.IsChildOf(transform) || k is CharacterController || k.GetComponentInParent<Waechter>() != null) continue;
            return true;
        }
        return false;
    }

    bool Frei(Transform anderes)
    {
        var von = transform.position + Vector3.up * 1.5f;
        var d = anderes.position + Vector3.up * 1.2f - von;
        int n = Physics.RaycastNonAlloc(von, d.normalized, treffer, d.magnitude, ~(1 << 2), QueryTriggerInteraction.Ignore);
        for (int i = 0; i < n; i++)
        {
            var k = treffer[i].collider;
            if (k.transform.IsChildOf(transform) || k.transform.IsChildOf(anderes) || k.GetComponentInParent<Waechter>() != null) continue;
            return false;
        }
        return true;
    }

    void Drehen(Vector3 punkt, float dt)
    {
        var d = punkt - transform.position;
        d.y = 0f;
        if (d.sqrMagnitude > 0.01f) transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(d), 420f * dt);
    }

    void Bodenhalten(float dt)
    {
        bodenPause -= dt;
        if (bodenPause <= 0f)
        {
            bodenPause = 0.2f;
            int n = Physics.RaycastNonAlloc(transform.position + Vector3.up * 1.2f, Vector3.down, treffer, 6f, ~(1 << 2), QueryTriggerInteraction.Ignore);
            float beste = float.MinValue;
            for (int i = 0; i < n; i++)
            {
                var k = treffer[i].collider;
                if (k.transform.IsChildOf(transform) || k is CharacterController || k.GetComponentInParent<Waechter>() != null) continue;
                beste = Mathf.Max(beste, treffer[i].point.y);
            }
            if (beste > float.MinValue) boden = beste;
        }
        var p = transform.position;
        p.y = Mathf.MoveTowards(p.y, boden, 6f * dt);
        transform.position = p;
    }
}
