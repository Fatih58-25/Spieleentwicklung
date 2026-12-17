using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;

public class SpielerAnimationen : MonoBehaviour
{
    public const string Ebene = "Reaktion";

    [System.Serializable]
    public class Geste
    {
        public string titel;
        public string gruppe;
        public string zustand;
        public float dauer;
        public bool schleife;
        public bool beimGehen;
    }

    public Geste[] gesten;
    public Light lampe;

    PlayerMovement bewegung;
    PlayerFaehigkeiten faehigkeiten;
    SpielerLeben leben;
    CharacterController controller;
    Animator animator;
    int ebene = -1;

    Geste geste;
    float gesteEnde;
    string haltung = "";
    string aktiv = "";
    bool deckung;
    bool lampeAn;
    int sitzPhase;
    float sitzZeit;
    float reaktionBis;
    float trittTreffer;
    float trittEnde;
    float ruhtSeit;
    float steigen;
    float letzteHoehe;

    public bool Sitzt => sitzPhase > 0;
    public bool Deckung => deckung;
    public bool LampeAn => lampeAn;
    public string Aktiv => aktiv;

    void Start()
    {
        bewegung = GetComponent<PlayerMovement>();
        faehigkeiten = GetComponent<PlayerFaehigkeiten>();
        leben = GetComponent<SpielerLeben>();
        controller = GetComponent<CharacterController>();
        animator = GetComponent<Animator>();
        ebene = animator.GetLayerIndex(Ebene);
        letzteHoehe = transform.position.y;
        if (lampe != null) lampe.enabled = false;
    }

    bool Hat(string zustand) => animator.HasState(0, Animator.StringToHash(zustand));

    float Laenge(string zustand, float ersatz)
    {
        if (gesten != null)
            foreach (var g in gesten)
                if (g.zustand == zustand && g.dauer > 0.05f) return g.dauer;
        return ersatz;
    }

    void Blende(string zustand, float zeit = 0.2f)
    {
        if (!Hat(zustand)) return;
        animator.CrossFadeInFixedTime(zustand, zeit, 0, 0f);
    }

    void Zurueck()
    {
        Blende(bewegung.locomotionState);
    }

    bool Laeuft() => Tasten.Gehalten(Tasten.Aktion.Vor) || Tasten.Gehalten(Tasten.Aktion.Zurueck) || Tasten.Gehalten(Tasten.Aktion.Links) || Tasten.Gehalten(Tasten.Aktion.Rechts);

    void Update()
    {
        float dt = Time.deltaTime;
        if (dt > 0f)
        {
            float v = (transform.position.y - letzteHoehe) / dt;
            steigen = Mathf.Lerp(steigen, Mathf.Clamp(v, -8f, 8f), 8f * dt);
            letzteHoehe = transform.position.y;
        }
        if (Time.timeScale <= 0f || (leben != null && leben.Tot)) return;

        if (Tasten.Gedrueckt(Tasten.Aktion.Lampe)) LampeSetzen(!lampeAn);
        if (Tasten.Gedrueckt(Tasten.Aktion.Sitzen)) Sitzen(sitzPhase == 0);
        if (Tasten.Gedrueckt(Tasten.Aktion.Deckung)) { deckung = !deckung; haltung = ""; }

        if (sitzPhase > 0) { SitzSchritt(); return; }
        if (faehigkeiten != null && faehigkeiten.Klettert) { geste = null; aktiv = ""; return; }

        if (Tasten.Gedrueckt(Tasten.Aktion.Tritt)) Tritt();
        if (Tasten.Gedrueckt(Tasten.Aktion.Interagieren)) Benutzen();

        if (trittEnde > 0f)
        {
            if (trittTreffer > 0f && Time.time >= trittTreffer) { trittTreffer = 0f; TrittTrifft(); }
            if (Time.time >= trittEnde) { trittEnde = 0f; bewegung.gesperrt = false; Zurueck(); }
            return;
        }

        if (geste != null)
        {
            bool abbruch = Laeuft() || Tasten.Gehalten(Tasten.Aktion.Springen) || bewegung.IsAttacking;
            if (!abbruch && (geste.schleife || Time.time < gesteEnde)) return;
            geste = null;
            if (!bewegung.IsAttacking) Zurueck();
        }
        Fortbewegung();
    }

    void Fortbewegung()
    {
        bool frei = controller.isGrounded && !bewegung.IsAttacking && !PlayerFaehigkeiten.Schleicht && (faehigkeiten == null || !faehigkeiten.Blockt);
        bool geht = Laeuft();
        bool rennt = Tasten.Gehalten(Tasten.Aktion.Rennen);
        if (geht || !frei || deckung) ruhtSeit = Time.time;

        string ziel = "";
        float faktor = 1f;
        if (frei)
        {
            if (leben != null && leben.Anteil < 0.15f && !leben.unsterblich) { ziel = geht ? "S_Kriechen" : ""; faktor = 0.3f; }
            else if (deckung) { ziel = geht ? "S_Deckung" : "S_DeckungRuhe"; faktor = 0.45f; }
            else if (geht && !rennt && Eng()) { ziel = "S_Spalte"; faktor = 0.4f; }
            else if (geht && haltung != "") ziel = haltung;
            else if (geht && !rennt && steigen > 0.9f) { ziel = "S_Treppe"; faktor = 0.7f; }
            else if (!geht && Time.time - ruhtSeit > 12f) ziel = "S_Ruhe";
        }
        if (ziel != "" && !Hat(ziel)) ziel = "";
        bewegung.animationsFaktor = faktor;
        if (ziel == aktiv) return;
        aktiv = ziel;
        if (ziel != "") Blende(ziel, 0.25f);
        else if (frei) Zurueck();
    }

    bool Eng()
    {
        var von = transform.position + Vector3.up * 1.1f;
        return Physics.Raycast(von, transform.right, 0.75f, ~(1 << 2), QueryTriggerInteraction.Ignore)
            && Physics.Raycast(von, -transform.right, 0.75f, ~(1 << 2), QueryTriggerInteraction.Ignore);
    }

    public void Spiele(Geste g)
    {
        if (g == null || !Hat(g.zustand) || (leben != null && leben.Tot)) return;
        if (g.beimGehen)
        {
            haltung = haltung == g.zustand ? "" : g.zustand;
            aktiv = "";
            return;
        }
        if (sitzPhase > 0) return;
        geste = g;
        aktiv = "";
        gesteEnde = Time.time + Mathf.Max(0.3f, g.dauer);
        Blende(g.zustand);
    }

    public void Spiele(string zustand)
    {
        Spiele(new Geste { zustand = zustand, dauer = Laenge(zustand, 1.6f) });
    }

    void Benutzen()
    {
        if (Nah<ChestOpen>(3.5f)) Spiele("S_Truhe");
        else if (FindObjectsByType<Tuer>(FindObjectsSortMode.None).Any(t => !t.Leise && (t.transform.position - transform.position).sqrMagnitude < 9f)) Spiele("S_Spind");
        else if (Nah<GegenstandAufheben>(2.8f) || Nah<RingAufheben>(2.8f) || Nah<BriefLesen>(2.8f) || Nah<PaketOeffnen>(2.8f) || Nah<SchwertImStein>(3f)) Spiele("S_Aufheben");
    }

    bool Nah<T>(float weite) where T : Component
    {
        foreach (var t in FindObjectsByType<T>(FindObjectsSortMode.None))
            if ((t.transform.position - transform.position).sqrMagnitude < weite * weite) return true;
        return false;
    }

    void Tritt()
    {
        if (!controller.isGrounded || bewegung.IsAttacking || !Hat("S_Tritt")) return;
        geste = null;
        aktiv = "";
        bewegung.gesperrt = true;
        float l = Mathf.Clamp(Laenge("S_Tritt", 1f), 0.6f, 1.1f);
        trittTreffer = Time.time + l * 0.4f / bewegung.staerke;
        trittEnde = Time.time + l / bewegung.staerke;
        Blende("S_Tritt", 0.08f);
    }

    void TrittTrifft()
    {
        foreach (var c in Physics.OverlapSphere(transform.position + Vector3.up + transform.forward * 1.2f, 1.1f, ~0, QueryTriggerInteraction.Ignore))
        {
            if (c.transform.IsChildOf(transform)) continue;
            var ziel = c.GetComponentInParent<IDamageable>();
            if (ziel == null) continue;
            ziel.TakeHit(new HitInfo
            {
                damage = 150f * bewegung.staerke * bewegung.schadenBonus,
                poiseDamage = 80f * bewegung.staerke,
                knockbackDistance = 4f * bewegung.staerke,
                hitStopTime = 0.08f,
                point = c.bounds.center,
                normal = -transform.forward,
                direction = transform.forward,
                attacker = gameObject
            });
            return;
        }
    }

    public void Sitzen(bool an)
    {
        if (an)
        {
            if (sitzPhase != 0 || !controller.isGrounded || bewegung.IsAttacking || !Hat("S_HinSetzen")) return;
            geste = null;
            aktiv = "";
            deckung = false;
            bewegung.gesperrt = true;
            sitzPhase = 1;
            sitzZeit = Time.time + Mathf.Clamp(Laenge("S_HinSetzen", 1.5f), 0.8f, 4f);
            Blende("S_HinSetzen");
        }
        else if (sitzPhase == 1 || sitzPhase == 2)
        {
            sitzPhase = 3;
            sitzZeit = Time.time + Mathf.Clamp(Laenge("S_Aufstehen", 1f), 0.5f, 2.5f);
            Blende("S_Aufstehen");
        }
    }

    void SitzSchritt()
    {
        if (sitzPhase < 3 && Laeuft()) Sitzen(false);
        if (Time.time < sitzZeit) return;
        if (sitzPhase == 1)
        {
            sitzPhase = 2;
            sitzZeit = Time.time + 3f;
            Blende("S_Sitzen", 0.3f);
        }
        else if (sitzPhase == 2)
        {
            sitzZeit = Time.time + 4f;
            Blende(Gesellschaft() ? "S_SitzReden" : "S_Sitzen", 0.3f);
        }
        else
        {
            sitzPhase = 0;
            bewegung.gesperrt = false;
            Zurueck();
        }
    }

    bool Gesellschaft()
    {
        foreach (var f in FindObjectsByType<Bewohner>(FindObjectsSortMode.None))
            if ((f.transform.position - transform.position).sqrMagnitude < 16f) return true;
        return false;
    }

    public void LampeSetzen(bool an)
    {
        lampeAn = an;
        if (lampe != null) lampe.enabled = an;
        if (ebene >= 0) animator.CrossFadeInFixedTime(an ? "S_Lampe" : "Leer", 0.2f, ebene);
    }

    public void Treffer()
    {
        if (ebene < 0 || (faehigkeiten != null && faehigkeiten.Klettert)) return;
        reaktionBis = Time.time + 0.45f;
        animator.CrossFadeInFixedTime(Random.value < 0.6f ? "S_TrefferBrust" : "S_TrefferKopf", 0.08f, ebene, 0f);
    }

    public void Tod()
    {
        geste = null;
        aktiv = "";
        sitzPhase = 0;
        trittEnde = 0f;
        reaktionBis = 0f;
        bewegung.gesperrt = true;
        Blende("S_Tod", 0.1f);
    }

    public void Wiederbeleben()
    {
        float l = Mathf.Clamp(Laenge("S_AufstehenTod", 2f), 1f, 3f);
        Blende("S_AufstehenTod", 0.05f);
        sitzPhase = 3;
        sitzZeit = Time.time + l;
    }

    void LateUpdate()
    {
        if (ebene < 0) return;
        bool reagiert = Time.time < reaktionBis;
        if (!reagiert && reaktionBis > 0f)
        {
            reaktionBis = 0f;
            animator.CrossFadeInFixedTime(lampeAn ? "S_Lampe" : "Leer", 0.2f, ebene);
        }
        float ziel = reagiert ? 0.85f : lampeAn ? 0.9f : 0f;
        animator.SetLayerWeight(ebene, Mathf.MoveTowards(animator.GetLayerWeight(ebene), ziel, Time.deltaTime * 6f));
    }
}
