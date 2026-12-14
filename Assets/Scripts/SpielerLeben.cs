using System.Collections;
using UnityEngine;

public class SpielerLeben : MonoBehaviour, IDamageable
{
    public float maxLeben = 100000f;
    public bool unsterblich = true;
    public float erholung = 2500f;
    public float blockSchutz = 0.9f;

    public float Leben { get; private set; }
    public bool Tot { get; private set; }
    public float Anteil => Mathf.Clamp01(Leben / maxLeben);
    public Animator HitAnimator => animator;

    Animator animator;
    PlayerFaehigkeiten faehigkeiten;
    SpielerAnimationen animationen;
    CharacterController controller;
    Vector3 start;
    Quaternion startDreh;
    float letzterTreffer;
    float reaktionAb;
    float staerke = 1f;
    GUIStyle stil;

    void Awake()
    {
        Leben = maxLeben;
        animator = GetComponent<Animator>();
        faehigkeiten = GetComponent<PlayerFaehigkeiten>();
        animationen = GetComponent<SpielerAnimationen>();
        controller = GetComponent<CharacterController>();
    }

    void Start()
    {
        start = transform.position;
        startDreh = transform.rotation;
    }

    public void Staerken(float faktor)
    {
        float mal = faktor / staerke;
        staerke = faktor;
        maxLeben *= mal;
        erholung *= mal;
        Leben *= mal;
    }

    void Update()
    {
        if (!Tot && Time.time - letzterTreffer > 4f) Leben = Mathf.Min(maxLeben, Leben + erholung * Time.deltaTime);
    }

    public void Ausruhen()
    {
        if (!Tot) Leben = maxLeben;
    }

    public bool TakeHit(HitInfo hit)
    {
        if (Tot) return false;
        bool geblockt = faehigkeiten != null && faehigkeiten.Blockt;
        Leben -= hit.damage * (geblockt ? (1f - blockSchutz) / staerke : 1f);
        if (unsterblich) Leben = Mathf.Max(1f, Leben);
        letzterTreffer = Time.time;
        if (Leben <= 0f) StartCoroutine(Sterben());
        else if (!geblockt && animationen != null && Time.time >= reaktionAb)
        {
            reaktionAb = Time.time + 1.2f;
            animationen.Treffer();
        }
        return true;
    }

    IEnumerator Sterben()
    {
        Tot = true;
        if (animationen != null) animationen.Tod();
        yield return new WaitForSeconds(4.5f);
        if (controller != null) controller.enabled = false;
        transform.SetPositionAndRotation(start, startDreh);
        if (controller != null) controller.enabled = true;
        Leben = maxLeben;
        Tot = false;
        if (animationen != null) animationen.Wiederbeleben();
    }

    void OnGUI()
    {
        if (Time.timeScale <= 0f) return;
        float s = Screen.height / 1080f;
        var rahmen = new Rect(30f * s, Screen.height - 58f * s, 380f * s, 24f * s);
        var alt = GUI.color;
        GUI.color = new Color(0f, 0f, 0f, 0.6f);
        GUI.DrawTexture(rahmen, Texture2D.whiteTexture);
        GUI.color = Color.Lerp(new Color(0.85f, 0.15f, 0.1f), new Color(0.2f, 0.75f, 0.3f), Anteil);
        GUI.DrawTexture(new Rect(rahmen.x + 2f, rahmen.y + 2f, (rahmen.width - 4f) * Anteil, rahmen.height - 4f), Texture2D.whiteTexture);
        GUI.color = alt;
        if (stil == null) stil = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
        stil.fontSize = Mathf.RoundToInt(16f * s);
        stil.normal.textColor = Color.white;
        GUI.Label(rahmen, Mathf.CeilToInt(Leben) + " / " + Mathf.CeilToInt(maxLeben), stil);
    }
}
