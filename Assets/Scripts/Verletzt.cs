using System.Collections.Generic;
using UnityEngine;

public class Verletzt : MonoBehaviour
{
    public NpcFigur figur;

    readonly Dictionary<Renderer, Material[]> vorher = new Dictionary<Renderer, Material[]>();
    Transform arm;
    Transform schulter;
    Vector3 armMass = Vector3.one;
    GameObject stumpfTeil;
    GameObject lacheTeil;
    GameObject spritzer;
    float naechsterSpritzer;
    float lacheGroesse;
    bool wund;

    public bool Wund => wund;

    public void Verwunden(Material[] blutig, GameObject blut, Material lache, Material stumpf)
    {
        if (wund) return;
        wund = true;
        var animator = figur.animator;
        if (animator != null && animator.isHuman)
        {
            arm = animator.GetBoneTransform(HumanBodyBones.LeftUpperArm);
            schulter = animator.GetBoneTransform(HumanBodyBones.LeftShoulder);
        }
        if (arm != null) armMass = arm.localScale;

        if (blutig != null)
        {
            foreach (var r in figur.GetComponentsInChildren<Renderer>(true))
            {
                var alte = r.sharedMaterials;
                var neue = (Material[])alte.Clone();
                bool anders = false;
                for (int i = 0; i < alte.Length; i++)
                {
                    if (alte[i] == null) continue;
                    foreach (var m in blutig)
                    {
                        if (m == null || m.name != alte[i].name + "_Blut") continue;
                        neue[i] = m;
                        anders = true;
                    }
                }
                if (!anders) continue;
                vorher[r] = alte;
                r.sharedMaterials = neue;
            }
        }

        if (arm != null)
        {
            stumpfTeil = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Destroy(stumpfTeil.GetComponent<Collider>());
            stumpfTeil.name = "Stumpf";
            stumpfTeil.GetComponent<Renderer>().sharedMaterial = stumpf;
            stumpfTeil.transform.localScale = new Vector3(0.11f, 0.11f, 0.11f);
        }
        if (blut != null)
        {
            spritzer = Instantiate(blut);
            spritzer.transform.localScale = Vector3.one * 0.6f;
            spritzer.SetActive(false);
        }
        lacheTeil = GameObject.CreatePrimitive(PrimitiveType.Quad);
        Destroy(lacheTeil.GetComponent<Collider>());
        lacheTeil.name = "Blutlache";
        lacheTeil.GetComponent<Renderer>().sharedMaterial = lache;
        lacheTeil.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        lacheGroesse = 0.5f;
    }

    public void Heilen()
    {
        if (!wund) return;
        wund = false;
        foreach (var paar in vorher)
            if (paar.Key != null) paar.Key.sharedMaterials = paar.Value;
        vorher.Clear();
        if (arm != null) arm.localScale = armMass;
        if (stumpfTeil != null) Destroy(stumpfTeil);
        if (lacheTeil != null) Destroy(lacheTeil);
        if (spritzer != null) Destroy(spritzer);
        enabled = false;
    }

    void OnDisable()
    {
        if (stumpfTeil != null) stumpfTeil.SetActive(false);
        if (lacheTeil != null) lacheTeil.SetActive(false);
        if (spritzer != null) spritzer.SetActive(false);
    }

    void OnEnable()
    {
        if (stumpfTeil != null) stumpfTeil.SetActive(true);
        if (lacheTeil != null) lacheTeil.SetActive(true);
    }

    void LateUpdate()
    {
        if (!wund) return;
        if (arm != null)
        {
            arm.localScale = Vector3.one * 0.001f;
            if (stumpfTeil != null) stumpfTeil.transform.position = schulter != null ? Vector3.Lerp(schulter.position, arm.position, 0.85f) : arm.position;
        }
        if (spritzer != null && arm != null && Time.time >= naechsterSpritzer)
        {
            naechsterSpritzer = Time.time + (figur.Tot ? 3.5f : 1.3f);
            spritzer.transform.SetPositionAndRotation(arm.position, Quaternion.LookRotation(-transform.right + Vector3.down * 0.4f));
            spritzer.SetActive(false);
            spritzer.SetActive(true);
            foreach (var p in spritzer.GetComponentsInChildren<ParticleSystem>()) p.Play();
        }
        if (lacheTeil != null)
        {
            lacheGroesse = Mathf.MoveTowards(lacheGroesse, figur.Tot ? 2.4f : 1.1f, Time.deltaTime * 0.25f);
            var ort = figur.Tot && arm != null ? new Vector3(figur.Kopf.x, transform.position.y, figur.Kopf.z) * 0.5f + transform.position * 0.5f : transform.position;
            ort.y = transform.position.y + 0.015f;
            lacheTeil.transform.SetPositionAndRotation(ort, Quaternion.Euler(90f, 0f, 0f));
            lacheTeil.transform.localScale = new Vector3(lacheGroesse, lacheGroesse, 1f);
        }
    }
}
