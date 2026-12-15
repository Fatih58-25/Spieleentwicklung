using System;
using UnityEngine;

[RequireComponent(typeof(NpcFigur))]
public class Sparring : MonoBehaviour, IDamageable
{
    public float maxLeben = 3000f;
    public float schadenAnteil = 0.08f;
    public float tempo = 3.6f;
    public GameObject stange;

    NpcFigur figur;
    Transform spieler;
    SpielerLeben spielerLeben;
    Action<bool> ende;
    float leben;
    float naechsterSchlag;
    float trefferZeit;
    float getroffenBis;
    int folge;
    GUIStyle stil;
    PlayerFaehigkeiten faehigkeiten;
    string vorherigeWaffe;
    bool ausgeteilt;

    public bool Laeuft { get; private set; }
    public float Anteil => Mathf.Clamp01(leben / maxLeben);
    public Animator HitAnimator => figur != null ? figur.animator : null;

    void Awake()
    {
        figur = GetComponent<NpcFigur>();
        if (stange != null) stange.SetActive(false);
    }

    public void Beginnen(GameObject gegner, Action<bool> fertig)
    {
        spieler = gegner.transform;
        spielerLeben = gegner.GetComponent<SpielerLeben>();
        if (spielerLeben != null) spielerLeben.Ausruhen();
        ende = fertig;
        leben = maxLeben;
        naechsterSchlag = Time.time + 1.5f;
        trefferZeit = 0f;
        Laeuft = true;
        Austeilen(gegner);
    }

    void Austeilen(GameObject gegner)
    {
        if (stange != null) stange.SetActive(true);
        faehigkeiten = gegner.GetComponent<PlayerFaehigkeiten>();
        if (faehigkeiten == null) return;
        if (!ausgeteilt) vorherigeWaffe = faehigkeiten.Waffe;
        ausgeteilt = true;
        faehigkeiten.Ausruesten("Eisenstange");
        faehigkeiten.SchwertSetzen(true);
        faehigkeiten.WaffeFest = true;
    }

    public void Weglegen()
    {
        if (stange != null) stange.SetActive(false);
        if (!ausgeteilt || faehigkeiten == null) return;
        ausgeteilt = false;
        faehigkeiten.WaffeFest = false;
        faehigkeiten.Ausruesten(vorherigeWaffe);
    }

    public void Abbrechen()
    {
        Laeuft = false;
        ende = null;
        Weglegen();
    }

    public bool TakeHit(HitInfo hit)
    {
        if (!Laeuft) return false;
        leben -= hit.damage;
        getroffenBis = Time.time + 0.35f;
        if (leben <= 0f)
        {
            Beenden(true);
            return true;
        }
        trefferZeit = 0f;
        naechsterSchlag = Mathf.Max(naechsterSchlag, Time.time + 0.55f);
        figur.Spiele("Treffer", 0.08f);
        return true;
    }

    void Beenden(bool gewonnen)
    {
        Laeuft = false;
        figur.Bleib();
        if (gewonnen) figur.Spiele("Knien", 0.2f);
        var f = ende;
        ende = null;
        f?.Invoke(gewonnen);
    }

    void Update()
    {
        if (!Laeuft || spieler == null || Time.deltaTime <= 0f) return;
        var zu = spieler.position - transform.position;
        zu.y = 0f;
        float abstand = zu.magnitude;
        figur.Blicke(spieler.position);

        if (trefferZeit > 0f)
        {
            figur.Bleib();
            if (Time.time < trefferZeit) return;
            trefferZeit = 0f;
            if (abstand < 2.6f && Vector3.Angle(transform.forward, zu) < 70f && spielerLeben != null)
            {
                spielerLeben.TakeHit(new HitInfo
                {
                    damage = spielerLeben.maxLeben * schadenAnteil,
                    point = spieler.position + Vector3.up,
                    direction = zu.normalized,
                    attacker = gameObject
                });
                if (spielerLeben.Anteil < 0.3f) Beenden(false);
            }
            return;
        }

        if (Time.time < getroffenBis) return;
        if (abstand > 2f) figur.GeheZu(spieler.position - zu.normalized * 1.6f, abstand > 6f ? tempo * 1.6f : tempo);
        else
        {
            figur.Bleib();
            if (Time.time < naechsterSchlag) return;
            folge = (folge + 1) % 3;
            figur.Spiele(folge == 0 ? "Hieb2" : folge == 1 ? "Hieb1" : "Hieb3", 0.1f);
            trefferZeit = Time.time + 0.5f;
            naechsterSchlag = Time.time + UnityEngine.Random.Range(1.7f, 2.5f);
        }
    }

    void OnGUI()
    {
        if (!Laeuft || Time.timeScale <= 0f) return;
        float s = Screen.height / 1080f;
        var r = new Rect(Screen.width / 2f - 300f * s, 70f * s, 600f * s, 22f * s);
        var alt = GUI.color;
        GUI.color = new Color(0f, 0f, 0f, 0.65f);
        GUI.DrawTexture(r, Texture2D.whiteTexture);
        GUI.color = new Color(0.85f, 0.25f, 0.2f);
        GUI.DrawTexture(new Rect(r.x + 2f, r.y + 2f, (r.width - 4f) * Anteil, r.height - 4f), Texture2D.whiteTexture);
        GUI.color = alt;
        if (stil == null) stil = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
        stil.fontSize = Mathf.RoundToInt(22f * s);
        stil.normal.textColor = Color.white;
        GUI.Label(new Rect(r.x, r.y - 34f * s, r.width, 30f * s), "Sparring gegen " + figur.rufname, stil);
    }
}
