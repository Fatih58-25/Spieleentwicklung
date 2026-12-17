using SwitchbackGames.BulletTracers;
using UnityEngine;

public class RoboterWaffe : MonoBehaviour
{
    public bool selbststaendig;
    public bool rundum;
    public Transform muendung;
    public Transform gewehr;
    public float reichweite = 24f;
    public float schaden = 60f;
    public int schuesseProSalve = 5;
    public float takt = 0.1f;
    public Vector2 pause = new Vector2(1.4f, 3f);
    public AudioClip[] schussKlang;
    public AudioClip[] schlagKlang;
    public GameObject muendungsfeuer;
    public GameObject leuchtspur;
    public GameObject einschlag;

    public int Schuesse { get; private set; }
    public int Schlaege { get; private set; }

    static readonly RaycastHit[] puffer = new RaycastHit[24];

    AudioSource quelle;
    Light blitz;
    Animator figur;
    Transform schulter, ellbogen, rechteHand, linkeHand;
    EnemyHitReceiver leben;
    MaschinenPatrouille patrouille;
    SpielerLeben held;
    Transform ziel;
    int offen;
    float naechsterSchuss;
    float naechsteSalve;
    float suche;
    float zieltBis;
    float anschlag;
    bool greiftAn;
    float gereiztBis;

    public bool Gereizt => Time.time < gereiztBis;

    public void Reizen(float dauer)
    {
        gereiztBis = Mathf.Max(gereiztBis, Time.time + dauer);
    }

    public void Beruhigen()
    {
        gereiztBis = 0f;
        greiftAn = false;
        offen = 0;
        ziel = null;
        if (patrouille != null) patrouille.pausiert = false;
    }

    void Getroffen()
    {
        Reizen(30f);
        foreach (var w in FindObjectsByType<RoboterWaffe>(FindObjectsSortMode.None))
            if (w != this && (w.transform.position - transform.position).sqrMagnitude < 400f) w.Reizen(20f);
    }

    void Start()
    {
        leben = GetComponent<EnemyHitReceiver>();
        patrouille = GetComponent<MaschinenPatrouille>();
        figur = GetComponentInChildren<Animator>();
        if (leben != null) leben.onHit.AddListener(Getroffen);
        if (figur != null && figur.isHuman)
        {
            schulter = figur.GetBoneTransform(HumanBodyBones.RightUpperArm);
            ellbogen = figur.GetBoneTransform(HumanBodyBones.RightLowerArm);
            rechteHand = figur.GetBoneTransform(HumanBodyBones.RightHand);
            linkeHand = figur.GetBoneTransform(HumanBodyBones.LeftHand);
        }
        quelle = gameObject.AddComponent<AudioSource>();
        quelle.playOnAwake = false;
        quelle.spatialBlend = 1f;
        quelle.rolloffMode = AudioRolloffMode.Linear;
        quelle.minDistance = 5f;
        quelle.maxDistance = 90f;
        quelle.dopplerLevel = 0f;
        if (muendung != null)
        {
            blitz = muendung.GetComponent<Light>();
            if (blitz == null) blitz = muendung.gameObject.AddComponent<Light>();
            blitz.type = LightType.Point;
            blitz.color = new Color(1f, 0.75f, 0.4f);
            blitz.range = 6f;
            blitz.intensity = 0f;
        }
        naechsteSalve = Time.time + Random.Range(0.6f, 1.6f);
    }

    public void Salve(Transform auf)
    {
        ziel = auf;
        offen = schuesseProSalve;
        naechsterSchuss = Time.time;
        zieltBis = Time.time + schuesseProSalve * takt + 0.5f;
    }

    public void Schlag()
    {
        if (quelle == null || schlagKlang == null || schlagKlang.Length == 0) return;
        Schlaege++;
        quelle.pitch = Random.Range(0.75f, 0.9f);
        quelle.PlayOneShot(schlagKlang[Random.Range(0, schlagKlang.Length)], 0.8f);
    }

    Vector3 Zielpunkt => ziel.position + Vector3.up * 1.2f;

    void Update()
    {
        if (blitz != null) blitz.intensity = Mathf.MoveTowards(blitz.intensity, 0f, Time.deltaTime * 60f);
        if (Anlage.Stillgelegt || leben != null && leben.IsDead) return;
        if (selbststaendig) Angreifen();
        if (offen > 0 && ziel != null && Time.time >= naechsterSchuss)
        {
            offen--;
            naechsterSchuss = Time.time + takt;
            Schuss();
        }
    }

    void Angreifen()
    {
        if (held == null && Time.time >= suche)
        {
            suche = Time.time + 1f;
            held = FindFirstObjectByType<SpielerLeben>();
        }
        float weite = reichweite * (PlayerFaehigkeiten.Schleicht ? 0.4f : 1f);
        greiftAn = held != null && !held.Tot && (held.transform.position - transform.position).sqrMagnitude < weite * weite
            && (Gereizt || (!Friedenszone.Gilt(transform.position) && Friedenszone.InDerStadt(held.transform.position))) && Frei(held.transform);
        if (greiftAn && Gereizt) Reizen(6f);
        bool benommen = leben != null && leben.IsStaggered;
        if (patrouille != null) patrouille.pausiert = greiftAn || benommen;
        if (!greiftAn || benommen)
        {
            offen = 0;
            return;
        }
        ziel = held.transform;
        zieltBis = Time.time + 0.5f;
        Vector3 hin = ziel.position - transform.position;
        hin.y = 0f;
        if (hin.sqrMagnitude < 0.01f) return;
        transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(hin), 220f * Time.deltaTime);
        if (rundum && TryGetComponent(out CityDronePatrol flug)) flug.PauseMovement(0.3f);
        if (Time.time < naechsteSalve || (!rundum && Vector3.Angle(transform.forward, hin) > 15f)) return;
        naechsteSalve = Time.time + Random.Range(pause.x, pause.y);
        Salve(ziel);
    }

    bool Eigenes(Transform t)
    {
        return t.IsChildOf(transform) || (ziel != null && t.IsChildOf(ziel));
    }

    bool Frei(Transform wer)
    {
        Vector3 von = transform.position + Vector3.up * 1.4f;
        Vector3 hin = wer.position + Vector3.up * 1.2f - von;
        int n = Physics.RaycastNonAlloc(von, hin.normalized, puffer, hin.magnitude, ~(1 << 2), QueryTriggerInteraction.Ignore);
        for (int i = 0; i < n; i++)
        {
            var t = puffer[i].collider.transform;
            if (t.IsChildOf(transform) || t.IsChildOf(wer) || t.GetComponentInParent<EnemyHitReceiver>() != null) continue;
            return false;
        }
        return true;
    }

    void Schuss()
    {
        if (muendung == null) return;
        Schuesse++;
        if (schussKlang != null && schussKlang.Length > 0)
        {
            quelle.pitch = Random.Range(0.97f, 1.03f);
            quelle.PlayOneShot(schussKlang[Random.Range(0, schussKlang.Length)], 0.7f);
        }

        Vector3 brust = Zielpunkt;
        Vector3 ab = muendung.position;
        bool trifft = Random.value < Mathf.Clamp(0.7f - Vector3.Distance(ab, brust) * 0.02f, 0.2f, 0.65f);
        Vector3 ende = brust + Random.insideUnitSphere * 0.15f;
        if (!trifft)
        {
            Vector3 richtung = (brust - ab).normalized;
            richtung = Quaternion.AngleAxis(Random.Range(1.5f, 5f) * (Random.value < 0.5f ? -1f : 1f), Vector3.up) * richtung;
            ende = ab + richtung * 120f;
            int n = Physics.RaycastNonAlloc(ab, richtung, puffer, 120f, ~(1 << 2), QueryTriggerInteraction.Ignore);
            float beste = float.MaxValue;
            for (int i = 0; i < n; i++)
            {
                if (Eigenes(puffer[i].collider.transform) || puffer[i].distance >= beste) continue;
                beste = puffer[i].distance;
                ende = puffer[i].point;
            }
            if (beste < float.MaxValue && einschlag != null)
                Destroy(Instantiate(einschlag, ende, Quaternion.LookRotation(-richtung)), 6f);
        }
        else if (selbststaendig && held != null && ziel == held.transform)
        {
            var richtung = (brust - ab).normalized;
            held.TakeHit(new HitInfo { damage = schaden, point = brust, normal = -richtung, direction = richtung, attacker = gameObject });
        }

        muendung.rotation = Quaternion.LookRotation(ende - ab);
        if (muendungsfeuer != null)
        {
            var feuer = Instantiate(muendungsfeuer, ab, muendung.rotation, muendung);
            foreach (var teil in feuer.GetComponentsInChildren<ParticleSystem>()) teil.Play(false);
            Destroy(feuer, 0.6f);
        }
        if (leuchtspur != null && Camera.main != null)
        {
            var spur = Instantiate(leuchtspur, ab, Quaternion.identity);
            var bahn = spur.GetComponent<VisualTracer>();
            if (bahn != null) bahn.Initialize(muendung, ende, Camera.main);
            Destroy(spur, 3f);
        }
        if (blitz != null) blitz.intensity = 4f;
    }

    void LateUpdate()
    {
        if (gewehr == null || rechteHand == null) return;
        bool zielt = ziel != null && Time.time < zieltBis;
        anschlag = Mathf.MoveTowards(anschlag, zielt ? 1f : 0f, Time.deltaTime * 4f);
        if (selbststaendig && anschlag > 0.01f && ziel != null)
        {
            Vector3 zumZiel = (Zielpunkt - schulter.position).normalized;
            Vector3 haengt = (rechteHand.position - schulter.position).normalized;
            Vector3 arm = Vector3.Slerp(haengt, zumZiel, Mathf.SmoothStep(0f, 1f, anschlag)).normalized;
            Richten(schulter, ellbogen, arm);
            Richten(ellbogen, rechteHand, arm);
        }

        Vector3 trage = transform.forward * 0.6f - Vector3.up * 0.8f;
        Vector3 zwischen = linkeHand.position - rechteHand.position;
        if (zwischen.magnitude > 0.08f && zwischen.magnitude < 0.55f && Vector3.Dot(zwischen.normalized, transform.forward) > 0.2f) trage = zwischen;
        Vector3 vor = trage.normalized;
        if (zielt) vor = Vector3.Slerp(vor, (Zielpunkt - rechteHand.position).normalized, anschlag).normalized;
        gewehr.SetPositionAndRotation(rechteHand.position + vor * 0.06f, Quaternion.LookRotation(vor, Vector3.up));
    }

    static void Richten(Transform knochen, Transform ende, Vector3 richtung)
    {
        knochen.rotation = Quaternion.FromToRotation(ende.position - knochen.position, richtung) * knochen.rotation;
    }
}
