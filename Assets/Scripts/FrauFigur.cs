using System.Collections.Generic;
using UnityEngine;

[DefaultExecutionOrder(10000)]
public class FrauFigur : MonoBehaviour
{
    public GameObject vorlage;
    public Texture2D bildMann;
    public Texture2D bildFrau;

    Animator animator;
    HumanPoseHandler von, zu;
    HumanPose pose;

    public bool Angelegt => zu != null;

    public void Anlegen()
    {
        if (Angelegt || vorlage == null) return;
        animator = GetComponent<Animator>();
        var knochen = Knochen();
        var koerper = Instantiate(vorlage, transform);
        koerper.name = "Frau";
        koerper.transform.localPosition = Vector3.zero;
        koerper.transform.localRotation = Quaternion.identity;
        var fremd = koerper.GetComponent<Animator>();
        fremd.enabled = false;
        von = new HumanPoseHandler(animator.avatar, transform);
        zu = new HumanPoseHandler(fremd.avatar, koerper.transform);
        animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        Uebertragen();
        Umhaengen(fremd, knochen);
        foreach (Transform kind in transform)
            if (kind.GetComponent<SkinnedMeshRenderer>() != null) kind.gameObject.SetActive(false);
    }

    HashSet<Transform> Knochen()
    {
        var alle = new HashSet<Transform>();
        foreach (var netz in GetComponentsInChildren<SkinnedMeshRenderer>(true))
            foreach (var bein in netz.bones)
                for (var t = bein; t != null && t != transform; t = t.parent) alle.Add(t);
        return alle;
    }

    void Umhaengen(Animator fremd, HashSet<Transform> knochen)
    {
        var menschlich = new Dictionary<Transform, HumanBodyBones>();
        for (var b = HumanBodyBones.Hips; b < HumanBodyBones.LastBone; b++)
        {
            var t = animator.GetBoneTransform(b);
            if (t != null) menschlich[t] = b;
        }
        var faehigkeiten = GetComponent<PlayerFaehigkeiten>();
        var ruestung = GetComponent<Ruestung>();
        var ruecken = faehigkeiten != null ? faehigkeiten.rueckenHalter : null;
        var versatz = Vector3.zero;
        if (ruestung != null && ruecken != null) versatz = ruecken.parent.TransformVector(ruestung.rueckenVersatz);

        var anhang = new List<Transform>();
        foreach (var t in GetComponentsInChildren<Transform>(true))
        {
            if (t == transform || knochen.Contains(t) || t.parent == null || !knochen.Contains(t.parent)) continue;
            bool halter = faehigkeiten != null && (t == faehigkeiten.handHalter || t == faehigkeiten.rueckenHalter);
            if (halter || t.GetComponentInChildren<Renderer>(true) != null) anhang.Add(t);
        }

        foreach (var ding in anhang)
        {
            var p = ding.parent;
            while (p != transform && !menschlich.ContainsKey(p)) p = p.parent;
            if (p == transform) continue;
            var ziel = fremd.GetBoneTransform(menschlich[p]);
            if (ziel == null) continue;
            var ort = ziel.position + (ding.position - p.position);
            var dreh = ding.rotation;
            ding.SetParent(ziel, true);
            ding.SetPositionAndRotation(ort, dreh);
        }

        if (ruestung != null && ruecken != null) ruestung.RueckenNeu(ruecken.parent.InverseTransformVector(versatz));
    }

    void Uebertragen()
    {
        von.GetHumanPose(ref pose);
        float mass = animator.humanScale;
        pose.bodyPosition = transform.InverseTransformPoint(pose.bodyPosition * mass) / mass;
        pose.bodyRotation = Quaternion.Inverse(transform.rotation) * pose.bodyRotation;
        zu.SetHumanPose(ref pose);
    }

    void LateUpdate()
    {
        if (Angelegt) Uebertragen();
    }

    void OnDestroy()
    {
        von?.Dispose();
        zu?.Dispose();
    }
}
