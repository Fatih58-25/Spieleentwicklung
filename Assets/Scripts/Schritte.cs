using UnityEngine;

public class Schritte : MonoBehaviour
{
    public float lautstaerke = 0.35f;
    public float raum;

    AudioSource quelle;
    CharacterController koerper;
    Vector3 vorher;
    float weg;

    void Start()
    {
        koerper = GetComponent<CharacterController>();
        if (Klang.Alle == null || Klang.Alle.schritt == null || koerper == null)
        {
            enabled = false;
            return;
        }
        quelle = Klang.Quelle(gameObject, lautstaerke, raum, 25f);
        vorher = transform.position;
    }

    void LateUpdate()
    {
        float dt = Time.deltaTime;
        if (dt <= 0f) return;
        var d = transform.position - vorher;
        vorher = transform.position;
        d.y = 0f;
        float tempo = d.magnitude / dt;
        if (!koerper.enabled || !koerper.isGrounded || tempo < 0.6f || tempo > 14f)
        {
            weg = 0.8f;
            return;
        }
        weg += d.magnitude;
        if (weg < (tempo > 5.5f ? 2.3f : 1.6f)) return;
        weg = 0f;
        quelle.pitch = Random.Range(0.9f, 1.1f);
        quelle.PlayOneShot(Klang.Alle.schritt);
    }
}
