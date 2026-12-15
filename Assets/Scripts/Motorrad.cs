using UnityEngine;

[DefaultExecutionOrder(-50)]
[RequireComponent(typeof(CharacterController))]
public class Motorrad : InteraktionsZone
{
    public const string SitzZustand = "Motorrad";

    public Transform karosse;
    public Vector3 sattel = new Vector3(0f, 0.8f, -0.22f);
    public Vector3 griffLinks = new Vector3(-0.31f, 1.03f, 0.27f);
    public Vector3 griffRechts = new Vector3(0.32f, 1.08f, 0.43f);
    public Vector3 fussLinks = new Vector3(-0.27f, 0.48f, 0.35f);
    public Vector3 fussRechts = new Vector3(0.27f, 0.48f, 0.35f);
    public float standNeigung = 9f;
    public float vorbeugen = 32f;
    public float hoechstTempo = 17f;
    public float schubTempo = 26f;
    public float beschleunigung = 9f;
    public float lenkung = 85f;

    CharacterController koerper;
    Transform fahrer;
    CharacterController fahrerKoerper;
    Animator fahrerAnimator;
    PlayerMovement bewegung;
    MonoBehaviour[] abgeschaltet;
    AudioSource einmal, leerlauf, schnell;
    float tempo;
    float fallen;
    float neigung;
    float seit;
    bool wurzel;
    float stand;
    Transform huefte, rumpf, nacken;
    readonly Transform[] glieder = new Transform[12];
    Renderer[] umhang;
    AnimatorCullingMode sichtbarkeit;

    public bool Frei { get; set; }
    public bool Besetzt => fahrer != null;
    public float Tempo => tempo;

    protected override void Awake()
    {
        base.Awake();
        koerper = GetComponent<CharacterController>();
        stand = standNeigung;
    }

    void Start()
    {
        foreach (var sicht in FindObjectsByType<TPSCamera>(FindObjectsSortMode.None)) sicht.collisionLayers &= ~(1 << 2);
        var k = Klang.Alle;
        if (k == null) return;
        einmal = Klang.Quelle(gameObject, 0.8f, 1f, 40f);
        leerlauf = Klang.Quelle(gameObject, 0f, 1f, 40f);
        leerlauf.clip = k.motorradLeerlauf;
        leerlauf.loop = true;
        schnell = Klang.Quelle(gameObject, 0f, 1f, 50f);
        schnell.clip = k.motorradSchnell;
        schnell.loop = true;
    }

    protected override string HinweisText()
    {
        return "[" + Tasten.Anzeige(Tasten.Aktion.Interagieren) + "] Motorrad fahren";
    }

    protected override bool KannInteragieren()
    {
        return Frei && !Besetzt && !HausUebergang.Laeuft;
    }

    protected override void Interagieren()
    {
        var figur = GameObject.FindGameObjectWithTag(spielerTag);
        if (figur != null) Aufsteigen(figur);
    }

    public void Aufsteigen(GameObject figur)
    {
        if (Besetzt) return;
        fahrer = figur.transform;
        fahrerKoerper = figur.GetComponent<CharacterController>();
        fahrerAnimator = figur.GetComponent<Animator>();
        bewegung = figur.GetComponent<PlayerMovement>();
        var faehigkeiten = figur.GetComponent<PlayerFaehigkeiten>();
        if (faehigkeiten != null)
        {
            faehigkeiten.Schleichen(false);
            faehigkeiten.SchwertSetzen(false);
        }
        abgeschaltet = new MonoBehaviour[] { bewegung, faehigkeiten, figur.GetComponent<SpielerAnimationen>() };
        if (bewegung != null) bewegung.gesperrt = true;
        foreach (var m in abgeschaltet)
            if (m != null) m.enabled = false;
        wurzel = fahrerAnimator.applyRootMotion;
        fahrerAnimator.applyRootMotion = false;
        fahrerAnimator.SetFloat("Speed", 0f);
        fahrerAnimator.SetBool("Grounded", true);
        int hash = Animator.StringToHash(SitzZustand);
        if (fahrerAnimator.HasState(0, hash)) fahrerAnimator.CrossFadeInFixedTime(hash, 0.15f, 0, 0f);
        fahrerKoerper.enabled = false;
        KnochenSuchen();
        sichtbarkeit = fahrerAnimator.cullingMode;
        fahrerAnimator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        var ruestung = figur.GetComponent<Ruestung>();
        umhang = ruestung != null && ruestung.umhang != null ? ruestung.umhang.GetComponentsInChildren<Renderer>(true) : new Renderer[0];
        foreach (var r in umhang) r.enabled = false;
        seit = Time.time;
        tempo = 0f;
        Verlassen();
        if (einmal != null && Klang.Alle.motorradStart != null) einmal.PlayOneShot(Klang.Alle.motorradStart);
        Meldung("[W] Gas  [S] Bremsen  [A/D] Lenken  [Umschalt] Schub  [" + Tasten.Anzeige(Tasten.Aktion.Interagieren) + "] Absteigen", 5f);
    }

    public void Absteigen()
    {
        if (!Besetzt) return;
        Vector3 ort = transform.position + Vector3.up * 0.1f;
        foreach (var weg in new[] { -transform.right * 1.2f, transform.right * 1.2f, -transform.forward * 1.8f, transform.forward * 1.8f })
        {
            var p = transform.position + weg;
            if (Physics.CheckCapsule(p + Vector3.up * 0.5f, p + Vector3.up * 1.6f, 0.3f, ~(1 << 2), QueryTriggerInteraction.Ignore)) continue;
            if (Physics.Linecast(transform.position + Vector3.up, p + Vector3.up, ~(1 << 2), QueryTriggerInteraction.Ignore)) continue;
            ort = p + Vector3.up * 0.1f;
            break;
        }
        fahrer.SetPositionAndRotation(ort, Quaternion.Euler(0f, transform.eulerAngles.y, 0f));
        fahrerKoerper.enabled = true;
        fahrerAnimator.cullingMode = sichtbarkeit;
        foreach (var r in umhang)
            if (r != null) r.enabled = true;
        fahrerAnimator.applyRootMotion = wurzel;
        if (bewegung != null) fahrerAnimator.Play(bewegung.locomotionState, 0, 0f);
        foreach (var m in abgeschaltet)
            if (m != null) m.enabled = true;
        if (bewegung != null)
        {
            bewegung.gesperrt = false;
            bewegung.FallStoppen();
        }
        fahrer = null;
        tempo = 0f;
    }

    protected override void Update()
    {
        base.Update();
        float dt = Time.deltaTime;
        if (dt <= 0f) return;
        float gas = 0f, lenk = 0f;
        bool schub = false;
        if (Besetzt)
        {
            if (Time.time - seit > 0.4f && Tasten.Gedrueckt(Tasten.Aktion.Interagieren))
            {
                Absteigen();
                return;
            }
            if (Tasten.Gehalten(Tasten.Aktion.Vor)) gas += 1f;
            if (Tasten.Gehalten(Tasten.Aktion.Zurueck)) gas -= 1f;
            if (Tasten.Gehalten(Tasten.Aktion.Rechts)) lenk += 1f;
            if (Tasten.Gehalten(Tasten.Aktion.Links)) lenk -= 1f;
            schub = Tasten.Gehalten(Tasten.Aktion.Rennen);
        }

        float soll = gas > 0f ? (schub ? schubTempo : hoechstTempo) : gas < 0f ? -4f : 0f;
        float rate = gas < 0f && tempo > 0f ? beschleunigung * 2.5f : gas == 0f ? beschleunigung * 0.6f : beschleunigung;
        tempo = Mathf.MoveTowards(tempo, soll, rate * dt);

        float kraft = Mathf.Clamp01(Mathf.Abs(tempo) / 4f);
        transform.Rotate(0f, lenk * lenkung * kraft * Mathf.Sign(tempo) * dt, 0f);
        fallen = koerper.isGrounded ? 3f : fallen + 22f * dt;
        var vorher = transform.position;
        if (Besetzt || !koerper.isGrounded) koerper.Move((transform.forward * tempo + Vector3.down * fallen) * dt);
        var weg = transform.position - vorher;
        weg.y = 0f;
        if (Mathf.Abs(tempo) > 3f && weg.magnitude / dt < Mathf.Abs(tempo) * 0.4f) tempo *= 1f - Mathf.Min(1f, 6f * dt);

        neigung = Mathf.MoveTowards(neigung, -lenk * 24f * Mathf.Clamp01(tempo / hoechstTempo), 80f * dt);
        stand = Mathf.MoveTowards(stand, Besetzt ? 0f : standNeigung, 40f * dt);
        if (karosse != null) karosse.localRotation = Quaternion.Euler(0f, 0f, neigung + stand);

        if (leerlauf != null && leerlauf.clip != null && schnell.clip != null)
        {
            if (Besetzt && !leerlauf.isPlaying) { leerlauf.Play(); schnell.Play(); }
            if (!Besetzt && leerlauf.isPlaying) { leerlauf.Stop(); schnell.Stop(); }
            float anteil = Mathf.Clamp01(Mathf.Abs(tempo) / hoechstTempo);
            float anlauf = Mathf.Clamp01((Time.time - seit - 0.8f) / 0.6f);
            leerlauf.volume = 0.55f * (1f - anteil) * anlauf;
            schnell.volume = 0.7f * anteil;
            schnell.pitch = 0.8f + 0.45f * Mathf.Clamp01(Mathf.Abs(tempo) / schubTempo);
        }
    }

    void KnochenSuchen()
    {
        huefte = fahrerAnimator.GetBoneTransform(HumanBodyBones.Hips);
        rumpf = fahrerAnimator.GetBoneTransform(HumanBodyBones.Spine);
        nacken = fahrerAnimator.GetBoneTransform(HumanBodyBones.Neck);
        var namen = new[]
        {
            HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand,
            HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand,
            HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftLowerLeg, HumanBodyBones.LeftFoot,
            HumanBodyBones.RightUpperLeg, HumanBodyBones.RightLowerLeg, HumanBodyBones.RightFoot
        };
        for (int i = 0; i < namen.Length; i++) glieder[i] = fahrerAnimator.GetBoneTransform(namen[i]);
    }

    void LateUpdate()
    {
        if (!Besetzt || Time.deltaTime <= 0f || karosse == null) return;
        var dreh = karosse.rotation;
        fahrer.SetPositionAndRotation(karosse.position, dreh);
        if (huefte == null) return;
        var rechts = dreh * Vector3.right;
        if (rumpf != null) rumpf.rotation = Quaternion.AngleAxis(vorbeugen, rechts) * rumpf.rotation;
        if (nacken != null) nacken.rotation = Quaternion.AngleAxis(-vorbeugen * 0.7f, rechts) * nacken.rotation;
        fahrer.position += karosse.TransformPoint(sattel) - huefte.position;

        for (int i = 0; i < 4; i++)
        {
            var a = glieder[i * 3];
            var b = glieder[i * 3 + 1];
            var c = glieder[i * 3 + 2];
            if (a == null || b == null || c == null) continue;
            bool arm = i < 2;
            float seite = i % 2 == 0 ? -1f : 1f;
            var ziel = karosse.TransformPoint(arm ? (seite < 0f ? griffLinks : griffRechts) : (seite < 0f ? fussLinks : fussRechts));
            if (arm) ziel += (a.position - ziel).normalized * 0.07f;
            var pol = a.position + dreh * (arm ? new Vector3(seite * 0.8f, -1f, -0.3f) : new Vector3(seite * 0.35f, 0.6f, 1f));
            Beugen(a, b, c, ziel, pol);
        }
    }

    static void Beugen(Transform a, Transform b, Transform c, Vector3 ziel, Vector3 pol)
    {
        float oben = Vector3.Distance(a.position, b.position);
        float unten = Vector3.Distance(b.position, c.position);
        var zu = ziel - a.position;
        float weit = Mathf.Clamp(zu.magnitude, Mathf.Abs(oben - unten) + 0.01f, (oben + unten) * 0.999f);
        var richtung = zu.normalized;
        var quer = Vector3.ProjectOnPlane(pol - a.position, richtung).normalized;
        float cos = Mathf.Clamp((oben * oben + weit * weit - unten * unten) / (2f * oben * weit), -1f, 1f);
        var gelenk = a.position + richtung * (oben * cos) + quer * (oben * Mathf.Sqrt(1f - cos * cos));
        a.rotation = Quaternion.FromToRotation(b.position - a.position, gelenk - a.position) * a.rotation;
        b.rotation = Quaternion.FromToRotation(c.position - b.position, a.position + richtung * weit - b.position) * b.rotation;
    }
}
