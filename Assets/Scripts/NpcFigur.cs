using UnityEngine;

public class NpcFigur : MonoBehaviour
{
    public string rufname;
    public Color namensFarbe = Color.white;
    public Animator animator;
    public bool drehen = true;
    public float kopfHoehe = 1.6f;

    CharacterController koerper;
    Transform kopf;
    Vector3 ziel;
    Vector3 blick;
    bool laeuft;
    bool blickt;
    float tempo;
    float redetBis;
    float lachtBis;
    float fallen;
    bool tot;
    GUIStyle stil;

    public bool Angekommen => !laeuft;
    public bool Tot => tot;
    public Vector3 Kopf => kopf != null ? kopf.position : transform.position + Vector3.up * kopfHoehe;

    void Awake()
    {
        koerper = GetComponent<CharacterController>();
        if (animator == null) animator = GetComponentInChildren<Animator>();
        if (animator != null && animator.isHuman) kopf = animator.GetBoneTransform(HumanBodyBones.Head);
    }

    public void GeheZu(Vector3 ort, float schnell)
    {
        ziel = ort;
        tempo = schnell;
        laeuft = true;
        blickt = false;
    }

    public void Bleib()
    {
        laeuft = false;
    }

    public void Blicke(Vector3 ort)
    {
        blick = ort;
        blickt = true;
    }

    public void Stelle(Vector3 ort, Quaternion drehung)
    {
        if (koerper == null) koerper = GetComponent<CharacterController>();
        bool an = koerper != null && koerper.enabled;
        if (an) koerper.enabled = false;
        transform.SetPositionAndRotation(ort, drehung);
        if (an) koerper.enabled = true;
        laeuft = false;
        blickt = false;
        fallen = 0f;
    }

    public void Rede(float sekunden)
    {
        redetBis = Time.time + sekunden;
    }

    public void Lache(float sekunden)
    {
        lachtBis = Time.time + sekunden;
        Rede(sekunden);
    }

    public void Spiele(string zustand, float blende = 0.15f)
    {
        if (animator == null || !animator.isActiveAndEnabled) return;
        int hash = Animator.StringToHash(zustand);
        if (animator.HasState(0, hash)) animator.CrossFadeInFixedTime(hash, blende, 0, 0f);
    }

    public void Sterben()
    {
        tot = true;
        laeuft = false;
        blickt = false;
        redetBis = 0f;
        lachtBis = 0f;
        Spiele("Tod", 0.2f);
    }

    public void Aufstehen()
    {
        tot = false;
        Spiele("Laufen", 0f);
    }

    void Update()
    {
        float dt = Time.deltaTime;
        if (dt <= 0f) return;
        Vector3 richtung = Vector3.zero;
        if (laeuft)
        {
            var d = ziel - transform.position;
            d.y = 0f;
            if (d.magnitude < 0.35f) laeuft = false;
            else richtung = d.normalized;
        }
        var vorher = transform.position;
        if (koerper != null && koerper.enabled)
        {
            fallen = koerper.isGrounded ? 2f : fallen + 20f * dt;
            koerper.Move((richtung * tempo + Vector3.down * fallen) * dt);
        }
        else if (laeuft) transform.position = Vector3.MoveTowards(transform.position, new Vector3(ziel.x, transform.position.y, ziel.z), tempo * dt);
        var weg = transform.position - vorher;
        weg.y = 0f;

        var vorne = richtung;
        if (vorne == Vector3.zero && blickt) vorne = blick - transform.position;
        vorne.y = 0f;
        if (!tot && drehen && vorne.sqrMagnitude > 0.01f) transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(vorne), 420f * dt);

        if (animator == null || !animator.isActiveAndEnabled) return;
        animator.SetFloat("Tempo", weg.magnitude / dt, 0.12f, dt);
        animator.SetBool("Reden", !tot && Time.time < redetBis);
    }

    void LateUpdate()
    {
        if (tot || kopf == null || Time.time >= lachtBis) return;
        float w = Time.time * 16f;
        kopf.rotation = Quaternion.AngleAxis(-14f + Mathf.Sin(w) * 9f, transform.right) * kopf.rotation;
    }

    void OnGUI()
    {
        if (string.IsNullOrEmpty(rufname) || tot || Time.timeScale <= 0f || Geschichte.ImFilm) return;
        var cam = Camera.main;
        if (cam == null) return;
        var v = cam.WorldToScreenPoint(transform.position + Vector3.up * (kopfHoehe + 0.55f));
        if (v.z <= 0f || v.z > 20f) return;
        if (stil == null) stil = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontSize = 20, fontStyle = FontStyle.Bold };
        var r = new Rect(v.x - 100f, Screen.height - v.y - 14f, 200f, 28f);
        stil.normal.textColor = Color.black;
        GUI.Label(new Rect(r.x + 2f, r.y + 2f, r.width, r.height), rufname, stil);
        stil.normal.textColor = namensFarbe;
        GUI.Label(r, rufname, stil);
    }
}
