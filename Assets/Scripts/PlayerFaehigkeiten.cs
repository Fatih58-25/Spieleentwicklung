using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

[DefaultExecutionOrder(-50)]
[RequireComponent(typeof(PlayerMovement))]
public class PlayerFaehigkeiten : MonoBehaviour
{
    public const string SchleichState = "Schleichen";
    public const string KletterState = "Klettern";
    public const string SchildEbene = "Oberkoerper";
    public const string SchildState = "Schild";
    public const string SchildStossState = "SchildStoss";

    public static bool Schleicht { get; private set; }

    [Header("Schwert")]
    public Transform schwert;
    public Transform handHalter;
    public Transform rueckenHalter;
    public Transform eisenstange;

    [Header("Schild")]
    public GameObject schild;
    public float schildTempo = 0.45f;
    public float stossSchaden = 5f;
    public float stossWeg = 2.5f;

    [Header("Schleichen")]
    public float schleichTempo = 0.5f;
    public float schleichHoehe = 0.65f;
    public float kameraAbsenkung = 0.35f;

    [Header("Klettern")]
    public float kletterMin = 0.6f;
    public float kletterMax = 3.2f;
    public float kletterDauer = 0.9f;

    public bool Blockt { get; private set; }
    public bool Klettert { get; private set; }
    public bool SchwertGezogen { get; private set; }
    public string Waffe { get; private set; } = "Schwert";
    public bool WaffeFest { get; set; }
    public bool SchildOben => Blockt || Time.time < stossBis;

    PlayerMovement bewegung;
    CharacterController controller;
    Animator animator;
    TPSCamera kamera;
    Ruestung ruestung;
    int ebene = -1;
    float standHoehe;
    Vector3 standMitte;
    float kameraHoehe;
    float stossBis;
    Transform hauptSchwert;

    void Start()
    {
        bewegung = GetComponent<PlayerMovement>();
        if (GetComponent<Befreien>() == null) gameObject.AddComponent<Befreien>();
        controller = GetComponent<CharacterController>();
        animator = GetComponent<Animator>();
        ruestung = GetComponent<Ruestung>();
        ebene = animator.GetLayerIndex(SchildEbene);
        standHoehe = controller.height;
        standMitte = controller.center;
        if (Camera.main != null) kamera = Camera.main.GetComponent<TPSCamera>();
        if (kamera != null) kameraHoehe = kamera.height;
        if (schild != null) schild.SetActive(false);
        if (hauptSchwert == null) hauptSchwert = schwert;
        if (eisenstange != null && schwert != eisenstange) eisenstange.gameObject.SetActive(false);
        SchwertSetzen(false);
    }

    void OnDisable()
    {
        Schleicht = false;
    }

    void Update()
    {
        if (Klettert || Time.timeScale <= 0f) return;
        var tasten = Keyboard.current;
        var maus = Mouse.current;

        if (tasten != null)
        {
            if (Tasten.Gedrueckt(Tasten.Aktion.Schleichen)) Schleichen(!Schleicht);
            if (Tasten.Gedrueckt(Tasten.Aktion.Schwert)) SchwertSetzen(!SchwertGezogen);
            if (Tasten.Gedrueckt(Tasten.Aktion.Springen) && !bewegung.gesperrt && KletternVersuchen()) return;
            if (Schleicht && (Tasten.Gehalten(Tasten.Aktion.Rennen) || Tasten.Gedrueckt(Tasten.Aktion.Springen))) Schleichen(false);
        }

        bool blockWunsch = maus != null && maus.rightButton.isPressed && !bewegung.IsAttacking && controller.isGrounded;
        Blocken(blockWunsch);

        if (maus != null && maus.leftButton.wasPressedThisFrame)
        {
            if (Blockt) SchildStossen();
            else if (schwert != null)
            {
                if (Schleicht) Schleichen(false);
                SchwertSetzen(true);
            }
        }

        if (Tasten.Gedrueckt(Tasten.Aktion.SchwererSchlag) && schwert != null && !Blockt && controller.isGrounded)
        {
            if (Schleicht) Schleichen(false);
            SchwertSetzen(true);
            bewegung.SchwerenSchlagStarten();
        }
    }

    void LateUpdate()
    {
        bool stoss = Time.time < stossBis;
        if (ebene >= 0)
        {
            float ziel = Blockt || stoss ? 1f : 0f;
            animator.SetLayerWeight(ebene, Mathf.MoveTowards(animator.GetLayerWeight(ebene), ziel, Time.deltaTime * 8f));
        }
        if (kamera != null)
        {
            float ziel = Schleicht ? kameraHoehe - kameraAbsenkung : kameraHoehe;
            kamera.height = Mathf.MoveTowards(kamera.height, ziel, Time.deltaTime * 2f);
        }
        float tempo = 1f;
        if (Schleicht) tempo = schleichTempo;
        if (Blockt) tempo = Mathf.Min(tempo, schildTempo);
        bewegung.tempoFaktor = tempo;
        bewegung.angriffGesperrt = Blockt || stoss || schwert == null;
    }

    public void Schleichen(bool an)
    {
        if (an == Schleicht) return;
        if (an)
        {
            if (!controller.isGrounded || bewegung.IsAttacking) return;
            controller.height = standHoehe * schleichHoehe;
            controller.center = standMitte - Vector3.up * (standHoehe * (1f - schleichHoehe) * 0.5f);
            animator.CrossFadeInFixedTime(SchleichState, 0.2f, 0);
        }
        else
        {
            Vector3 fuss = Fusspunkt();
            float unten = standHoehe * schleichHoehe * 0.9f;
            if (Physics.Raycast(fuss + Vector3.up * unten, Vector3.up, standHoehe - unten, ~0, QueryTriggerInteraction.Ignore)) return;
            controller.height = standHoehe;
            controller.center = standMitte;
            animator.CrossFadeInFixedTime(bewegung.locomotionState, 0.2f, 0);
        }
        Schleicht = an;
    }

    public void Blocken(bool an)
    {
        an &= ruestung != null && ruestung.Angelegt;
        if (an && !Blockt && ebene >= 0) animator.CrossFadeInFixedTime(SchildState, 0.1f, ebene);
        Blockt = an;
    }

    public void SchildStossen()
    {
        if (Time.time < stossBis) return;
        stossBis = Time.time + 0.6f;
        if (ebene >= 0) animator.CrossFadeInFixedTime(SchildStossState, 0.05f, ebene, 0f);
        foreach (var c in Physics.OverlapSphere(transform.position + Vector3.up + transform.forward * 0.9f, 0.8f, ~0, QueryTriggerInteraction.Ignore))
        {
            if (c.transform.IsChildOf(transform)) continue;
            var ziel = c.GetComponentInParent<IDamageable>();
            if (ziel == null) continue;
            ziel.TakeHit(new HitInfo
            {
                damage = stossSchaden * bewegung.staerke * bewegung.schadenBonus,
                poiseDamage = 30f * bewegung.staerke,
                knockbackDistance = stossWeg * bewegung.staerke,
                hitStopTime = 0.05f,
                point = c.bounds.center,
                normal = -transform.forward,
                direction = transform.forward,
                attacker = gameObject
            });
            break;
        }
    }

    public void Ausruesten(string waffe)
    {
        if (hauptSchwert == null) hauptSchwert = schwert;
        SchwertSetzen(false);
        if (hauptSchwert != null) hauptSchwert.gameObject.SetActive(false);
        if (eisenstange != null) eisenstange.gameObject.SetActive(false);
        schwert = waffe == "Schwert" ? hauptSchwert : waffe == "Eisenstange" ? eisenstange : null;
        Waffe = schwert != null ? waffe : "";
        if (schwert == null) return;
        schwert.gameObject.SetActive(true);
        schwert.SetParent(rueckenHalter, false);
        schwert.localPosition = Vector3.zero;
        schwert.localRotation = Quaternion.identity;
    }

    public void SchwertSetzen(bool gezogen)
    {
        SchwertGezogen = gezogen && schwert != null;
        if (schwert == null) return;
        var halter = gezogen ? handHalter : rueckenHalter;
        if (halter == null || schwert.parent == halter) return;
        schwert.SetParent(halter, false);
        schwert.localPosition = Vector3.zero;
        schwert.localRotation = Quaternion.identity;
        var faust = GetComponent<HandFaust>();
        if (faust == null) return;
        if (gezogen) faust.Schliessen(0.15f);
        else faust.Oeffnen(0.15f);
    }

    Vector3 Fusspunkt()
    {
        return transform.TransformPoint(controller.center) - Vector3.up * (controller.height * 0.5f * transform.lossyScale.y);
    }

    public bool KletternVersuchen()
    {
        if (Klettert || bewegung.IsAttacking || Blockt) return false;
        Vector3 fuss = Fusspunkt();
        Vector3 vor = transform.forward;
        float reichweite = kletterMax * bewegung.staerke;
        RaycastHit wand = default;
        bool gefunden = false;
        for (float h = 0.45f; h <= 2.45f && !gefunden; h += 0.4f)
        {
            if (Physics.Raycast(fuss + Vector3.up * h, vor, out wand, 1f, ~0, QueryTriggerInteraction.Ignore))
                gefunden = Mathf.Abs(wand.normal.y) < 0.35f;
        }
        if (!gefunden) return false;

        Vector3 aus = wand.normal;
        aus.y = 0f;
        aus.Normalize();
        Vector3 start = wand.point - aus * (controller.radius + 0.1f);
        start.y = fuss.y + reichweite + 0.05f;
        if (!Physics.Raycast(start, Vector3.down, out RaycastHit oben, reichweite, ~0, QueryTriggerInteraction.Ignore)) return false;
        float hoehe = oben.point.y - fuss.y;
        if (hoehe < kletterMin || hoehe > reichweite || oben.normal.y < 0.7f) return false;

        controller.enabled = false;
        float r = controller.radius;
        Vector3 a = oben.point + Vector3.up * (r + 0.08f);
        Vector3 b = oben.point + Vector3.up * (standHoehe * schleichHoehe - r + 0.08f);
        if (Physics.CheckCapsule(a, b, r * 0.85f, ~0, QueryTriggerInteraction.Ignore))
        {
            controller.enabled = true;
            return false;
        }
        StartCoroutine(Kletterfahrt(oben.point, -aus, transform.position.y - fuss.y));
        return true;
    }

    IEnumerator Kletterfahrt(Vector3 ziel, Vector3 richtung, float versatz)
    {
        Klettert = true;
        if (Schleicht)
        {
            controller.height = standHoehe;
            controller.center = standMitte;
            Schleicht = false;
        }
        Blocken(false);
        bool hatteSchwert = SchwertGezogen;
        SchwertSetzen(false);
        bewegung.gesperrt = true;
        Vector3 von = transform.position;
        Vector3 hoch = new Vector3(von.x, ziel.y + versatz + 0.05f, von.z);
        Vector3 nach = ziel + Vector3.up * (versatz + 0.02f);
        transform.rotation = Quaternion.LookRotation(richtung);
        animator.SetFloat("Speed", 0f);
        bool leiter = nach.y - von.y > 2f && animator.HasState(0, Animator.StringToHash("Leiter"));
        animator.CrossFadeInFixedTime(leiter ? "Leiter" : KletterState, 0.1f, 0, 0f);
        for (float t = 0f; t < 1f; t += Time.deltaTime * bewegung.staerke / kletterDauer)
        {
            transform.position = t < 0.65f
                ? Vector3.Lerp(von, hoch, Mathf.SmoothStep(0f, 1f, t / 0.65f))
                : Vector3.Lerp(hoch, nach, Mathf.SmoothStep(0f, 1f, (t - 0.65f) / 0.35f));
            yield return null;
        }
        transform.position = nach;
        controller.enabled = true;
        animator.CrossFadeInFixedTime(bewegung.locomotionState, 0.2f, 0);
        bewegung.FallStoppen();
        bewegung.gesperrt = false;
        SchwertSetzen(hatteSchwert);
        Klettert = false;
    }
}
