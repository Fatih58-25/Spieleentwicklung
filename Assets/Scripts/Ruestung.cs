using UnityEngine;

[RequireComponent(typeof(PlayerFaehigkeiten))]
public class Ruestung : MonoBehaviour
{
    public GameObject angelegt;

    [Header("Umhang")]
    public Transform umhang;
    public Transform brust;
    public Vector3 umhangVersatz;
    public Quaternion brustBasis = Quaternion.identity;
    [Range(0f, 1f)] public float umhangFolgt = 0.35f;

    [Header("Schilde")]
    public Transform[] schilde;
    public Transform[] unterarme;
    public Vector3[] armOrte;
    public Quaternion[] armDrehungen;
    public float armMass = 0.55f;
    public float blockMass = 1.05f;

    [Header("Schwert auf dem Ruecken")]
    public Vector3 rueckenVersatz;

    public const float Verbesserung = 1.25f;
    public const string Kennung = "Ruestung";

    public bool Angelegt { get; private set; }

    PlayerFaehigkeiten faehigkeiten;
    float block;
    Vector3 rueckenRuhe;

    void Awake()
    {
        faehigkeiten = GetComponent<PlayerFaehigkeiten>();
        if (faehigkeiten.rueckenHalter != null) rueckenRuhe = faehigkeiten.rueckenHalter.localPosition;
        Setzen(false);
    }

    public void Setzen(bool an)
    {
        if (an != Angelegt) Verstaerken(an ? Verbesserung : 1f);
        Angelegt = an;
        if (an && Application.isPlaying && !Inventar.Hat(Kennung))
            Inventar.Hinzufuegen(Kennung, "Titanrüstung", "Schwere Rüstung mit zwei Armschilden. Mit ihr bist du stärker und kannst blocken.", GegenstandArt.Ruestung, null);
        if (angelegt != null) angelegt.SetActive(an);
        if (faehigkeiten.rueckenHalter != null) faehigkeiten.rueckenHalter.localPosition = rueckenRuhe + (an ? rueckenVersatz : Vector3.zero);
    }

    void Verstaerken(float faktor)
    {
        var bewegung = GetComponent<PlayerMovement>();
        if (bewegung != null) bewegung.staerke = faktor;
        var animator = GetComponent<Animator>();
        if (animator != null) animator.speed = faktor;
        var leben = GetComponent<SpielerLeben>();
        if (leben != null) leben.Staerken(faktor);
    }

    void LateUpdate()
    {
        if (!Angelegt) return;
        if (umhang != null && brust != null)
        {
            var abweichung = Quaternion.Inverse(transform.rotation) * brust.rotation * Quaternion.Inverse(brustBasis);
            var dreh = transform.rotation * Quaternion.Slerp(Quaternion.identity, abweichung, umhangFolgt);
            umhang.SetPositionAndRotation(brust.position + dreh * umhangVersatz, dreh);
        }

        block = Mathf.MoveTowards(block, faehigkeiten.SchildOben ? 1f : 0f, Time.deltaTime * 6f);
        float t = Mathf.SmoothStep(0f, 1f, block);
        for (int i = 0; i < schilde.Length; i++)
        {
            float seite = i == 0 ? -1f : 1f;
            var armOrt = unterarme[i].TransformPoint(armOrte[i]);
            var armDreh = unterarme[i].rotation * armDrehungen[i];
            var vorn = transform.position + transform.forward * 0.65f + transform.right * (seite * 0.43f) + Vector3.up * 1.05f;
            var vornDreh = Quaternion.LookRotation(Vector3.Cross(transform.forward, Vector3.up), Vector3.up);
            schilde[i].SetPositionAndRotation(Vector3.Lerp(armOrt, vorn, t), Quaternion.Slerp(armDreh, vornDreh, t));
            schilde[i].localScale = Vector3.one * Mathf.Lerp(armMass, blockMass, t);
        }
    }
}
