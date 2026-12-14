#if UNITY_EDITOR
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class RuestungEinrichten
{
    const string Modell = "Assets/Ruestung/TitanRuestung.glb";
    const string Netze = "Assets/Ruestung/Netze";
    const string Visier = "mvm_force_shield_blue";
    const float Rumpf = 0.105f;
    const float Bein = 0.108f;
    const float Arm = 0.084f;

    struct Passung
    {
        public HumanBodyBones knochen;
        public Vector3 von;
        public Vector3 nach;
        public Quaternion dreh;
        public float mass;
        public Vector3 Ort(Vector3 p) => nach + dreh * ((p - von) * mass);
    }

    static Animator animator;
    static Transform spieler;
    static Transform[] armorKnochen;

    [MenuItem("Spiel/13 Ruestung einrichten")]
    public static void Einrichten()
    {
        var go = GameObject.FindGameObjectWithTag("Player");
        spieler = go.transform;
        animator = go.GetComponent<Animator>();
        if (!AssetDatabase.IsValidFolder(Netze)) AssetDatabase.CreateFolder("Assets/Ruestung", "Netze");

        var ruestung = go.GetComponent<Ruestung>();
        if (ruestung == null) ruestung = go.AddComponent<Ruestung>();
        var wurzel = Neu("Ruestung", spieler);

        var vorlage = AssetDatabase.LoadAssetAtPath<GameObject>(Modell);
        var quelle = Object.Instantiate(vorlage, Vector3.zero, vorlage.transform.rotation);
        armorKnochen = quelle.GetComponentsInChildren<Transform>(true);
        var alle = quelle.GetComponentsInChildren<SkinnedMeshRenderer>();

        var schilde = new Transform[2];
        var unterarme = new Transform[2];
        var armOrte = new Vector3[2];
        var armDrehungen = new Quaternion[2];
        var brust = Knochen(HumanBodyBones.UpperChest, HumanBodyBones.Chest);
        int nr = 0;

        foreach (var r in alle)
        {
            var mat = r.sharedMaterial;
            if (mat.name == Visier) continue;
            var punkte = Welt(r, out Vector3[] normalen);
            string haupt = Haupt(r);
            nr++;
            if (haupt.StartsWith("Shield_"))
            {
                int i = haupt.StartsWith("Shield_L") ? 0 : 1;
                var arm = animator.GetBoneTransform(i == 0 ? HumanBodyBones.LeftLowerArm : HumanBodyBones.RightLowerArm);
                var hand = animator.GetBoneTransform(i == 0 ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand);
                var b = Grenzen(punkte);
                var lokal = punkte.Select(p => (p - b.center) / b.size.y).ToArray();
                var s = Ding("Schild_" + (i == 0 ? "Links" : "Rechts"), wurzel, Netz(r.sharedMesh, "Schild_" + i, lokal, normalen), r.sharedMaterials);
                var laengs = (hand.position - arm.position).normalized;
                var aussen = Vector3.ProjectOnPlane(spieler.up, laengs).normalized;
                var ort = Vector3.Lerp(arm.position, hand.position, 0.55f) + aussen * 0.1f;
                var dreh = Quaternion.LookRotation(Vector3.Cross(aussen, laengs), laengs);
                s.SetPositionAndRotation(ort, dreh);
                s.localScale = Vector3.one * 0.55f;
                schilde[i] = s;
                unterarme[i] = arm;
                armOrte[i] = arm.InverseTransformPoint(ort);
                armDrehungen[i] = Quaternion.Inverse(arm.rotation) * dreh;
            }
            else if (mat.name == "cape")
            {
                var p = Passen(Finden("Spine4"), HumanBodyBones.UpperChest, Rumpf, Quaternion.identity);
                var neu = punkte.Select(p.Ort).ToArray();
                var b = Grenzen(neu);
                var oben = new Vector3(b.center.x, b.max.y, b.center.z);
                for (int i = 0; i < neu.Length; i++) neu[i] = Quaternion.Inverse(spieler.rotation) * (neu[i] - oben);
                var lokaleNormalen = normalen.Select(n => Quaternion.Inverse(spieler.rotation) * n).ToArray();
                var u = Ding("Umhang", wurzel, Netz(r.sharedMesh, "Umhang", neu, lokaleNormalen), r.sharedMaterials);
                u.SetPositionAndRotation(oben, spieler.rotation);
                ruestung.umhang = u;
                ruestung.brust = brust;
                ruestung.umhangVersatz = Quaternion.Inverse(spieler.rotation) * (oben - brust.position);
                ruestung.brustBasis = Quaternion.Inverse(spieler.rotation) * brust.rotation;
            }
            else Anpassen(r, punkte, normalen, wurzel, "Teil_" + nr);
        }
        Object.DestroyImmediate(quelle);

        ruestung.angelegt = wurzel.gameObject;
        var halter = go.GetComponent<PlayerFaehigkeiten>().rueckenHalter;
        ruestung.rueckenVersatz = halter.parent.InverseTransformVector(-spieler.forward * 0.17f);
        ruestung.schilde = schilde;
        ruestung.unterarme = unterarme;
        ruestung.armOrte = armOrte;
        ruestung.armDrehungen = armDrehungen;
        wurzel.gameObject.SetActive(false);
        EditorUtility.SetDirty(ruestung);
        Staender(ruestung, vorlage);
        EditorSceneManager.MarkAllScenesDirty();
        AssetDatabase.SaveAssets();
        Debug.Log("Spiel: Ruestung eingerichtet.");
    }

    public static void Batch()
    {
        EditorSceneManager.OpenScene("Assets/Scenes/TEST SCENE.unity", OpenSceneMode.Single);
        Einrichten();
        EditorSceneManager.SaveScene(UnityEngine.SceneManagement.SceneManager.GetActiveScene());
    }

    static Transform Neu(string name, Transform eltern)
    {
        var alt = eltern.Find(name);
        if (alt != null) Object.DestroyImmediate(alt.gameObject);
        var go = new GameObject(name);
        go.transform.SetParent(eltern, false);
        return go.transform;
    }

    static Transform Ding(string name, Transform eltern, Mesh netz, Material[] stoffe)
    {
        var t = Neu(name, eltern);
        t.gameObject.AddComponent<MeshFilter>().sharedMesh = netz;
        t.gameObject.AddComponent<MeshRenderer>().sharedMaterials = stoffe;
        return t;
    }

    static Transform Knochen(HumanBodyBones erst, HumanBodyBones sonst)
    {
        var t = animator.GetBoneTransform(erst);
        return t != null ? t : animator.GetBoneTransform(sonst);
    }

    static Transform Finden(string teil, string seite = null)
    {
        return armorKnochen.First(t => t.name.Contains("Bip01_") && t.name.Contains((seite == null ? "" : "_" + seite + "_") + teil));
    }

    static Passung Passen(Transform armor, HumanBodyBones ziel, float mass, Quaternion dreh)
    {
        var t = Knochen(ziel, ziel == HumanBodyBones.UpperChest ? HumanBodyBones.Chest : ziel);
        return new Passung { knochen = ziel, von = armor.position, nach = t.position, dreh = dreh, mass = mass };
    }

    static Passung Zuordnen(Transform knochen)
    {
        for (var t = knochen; t != null; t = t.parent)
        {
            string n = t.name;
            var m = Regex.Match(n, "Bip01_([LR])_");
            if (!m.Success) m = Regex.Match(n, "_([LR])_\\d+$");
            string s = m.Success ? m.Groups[1].Value : "L";
            bool links = s == "L";
            if (n.StartsWith("Fist") || n.Contains("_Hand_") || n.Contains("Forearm"))
            {
                var elle = Finden("Forearm", s);
                var hand = Finden("Hand", s);
                var zielArm = animator.GetBoneTransform(links ? HumanBodyBones.LeftLowerArm : HumanBodyBones.RightLowerArm);
                var zielHand = animator.GetBoneTransform(links ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand);
                var innen = links ? Vector3.right : Vector3.left;
                var dreh = Quaternion.LookRotation((zielHand.position - zielArm.position).normalized, -spieler.up)
                    * Quaternion.Inverse(Quaternion.LookRotation((hand.position - elle.position).normalized, innen));
                var ziel = n.Contains("Forearm")
                    ? (links ? HumanBodyBones.LeftLowerArm : HumanBodyBones.RightLowerArm)
                    : (links ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand);
                return new Passung { knochen = ziel, von = hand.position, nach = zielHand.position, dreh = dreh, mass = Arm };
            }
            if (n.Contains("Foot") || n.Contains("Toe"))
                return Passen(Finden("Foot", s), links ? HumanBodyBones.LeftFoot : HumanBodyBones.RightFoot, Bein, spieler.rotation);
            if (n.Contains("Calf"))
                return Passen(Finden("Calf", s), links ? HumanBodyBones.LeftLowerLeg : HumanBodyBones.RightLowerLeg, Bein, spieler.rotation);
            if (n.Contains("Thigh"))
                return Passen(Finden("Thigh", s), links ? HumanBodyBones.LeftUpperLeg : HumanBodyBones.RightUpperLeg, Bein, spieler.rotation);
            if (n.Contains("Bip01_Pelvis"))
                return Passen(t, HumanBodyBones.Hips, Rumpf, spieler.rotation);
            if (n.Contains("Spine") || n.Contains("Clavicle") || n.Contains("Head") || n.Contains("Shoulder"))
                break;
        }
        return Passen(Finden("Spine4"), HumanBodyBones.UpperChest, Rumpf, spieler.rotation);
    }

    static Vector3[] Welt(SkinnedMeshRenderer r, out Vector3[] normalen)
    {
        var m = new Mesh();
        r.BakeMesh(m, true);
        var t = r.transform;
        normalen = m.normals.Select(n => t.TransformDirection(n)).ToArray();
        var v = m.vertices.Select(p => t.TransformPoint(p)).ToArray();
        Object.DestroyImmediate(m);
        return v;
    }

    static Bounds Grenzen(Vector3[] p)
    {
        var b = new Bounds(p[0], Vector3.zero);
        foreach (var q in p) b.Encapsulate(q);
        return b;
    }

    static string Haupt(SkinnedMeshRenderer r)
    {
        var summe = new float[r.bones.Length];
        foreach (var w in r.sharedMesh.boneWeights)
        {
            summe[w.boneIndex0] += w.weight0;
            summe[w.boneIndex1] += w.weight1;
            summe[w.boneIndex2] += w.weight2;
            summe[w.boneIndex3] += w.weight3;
        }
        return r.bones[System.Array.IndexOf(summe, summe.Max())].name;
    }

    static Mesh Netz(Mesh quelle, string name, Vector3[] punkte, Vector3[] normalen)
    {
        var netz = new Mesh { name = name, indexFormat = quelle.indexFormat };
        netz.vertices = punkte;
        netz.normals = normalen;
        netz.uv = quelle.uv;
        netz.subMeshCount = quelle.subMeshCount;
        for (int i = 0; i < quelle.subMeshCount; i++) netz.SetTriangles(quelle.GetTriangles(i), i);
        netz.RecalculateTangents();
        netz.RecalculateBounds();
        return Speichern(netz, name);
    }

    static Mesh Speichern(Mesh netz, string name)
    {
        string pfad = Netze + "/" + name + ".asset";
        AssetDatabase.DeleteAsset(pfad);
        AssetDatabase.CreateAsset(netz, pfad);
        return netz;
    }

    static void Anpassen(SkinnedMeshRenderer r, Vector3[] punkte, Vector3[] normalen, Transform wurzel, string name)
    {
        var passungen = r.bones.Select(Zuordnen).ToArray();
        var ziele = new List<Transform>();
        var bindungen = new List<Matrix4x4>();
        int Index(HumanBodyBones b)
        {
            var t = Knochen(b, b == HumanBodyBones.UpperChest ? HumanBodyBones.Chest : b);
            int i = ziele.IndexOf(t);
            if (i >= 0) return i;
            ziele.Add(t);
            bindungen.Add(t.worldToLocalMatrix);
            return ziele.Count - 1;
        }
        var alt = r.sharedMesh.boneWeights;
        var neu = new BoneWeight[alt.Length];
        var orte = new Vector3[punkte.Length];
        var richtungen = new Vector3[punkte.Length];
        for (int v = 0; v < punkte.Length; v++)
        {
            var w = alt[v];
            var teile = new[] { (w.boneIndex0, w.weight0), (w.boneIndex1, w.weight1), (w.boneIndex2, w.weight2), (w.boneIndex3, w.weight3) };
            var ort = Vector3.zero;
            float summe = 0f;
            var gewichte = new Dictionary<int, float>();
            foreach (var (knochen, gewicht) in teile)
            {
                if (gewicht <= 0f) continue;
                var p = passungen[knochen];
                ort += p.Ort(punkte[v]) * gewicht;
                summe += gewicht;
                int i = Index(p.knochen);
                gewichte.TryGetValue(i, out float bisher);
                gewichte[i] = bisher + gewicht;
            }
            orte[v] = ort / summe;
            richtungen[v] = passungen[w.boneIndex0].dreh * normalen[v];
            var sortiert = gewichte.OrderByDescending(g => g.Value).Take(4).ToList();
            var b = new BoneWeight();
            for (int k = 0; k < sortiert.Count; k++)
            {
                float g = sortiert[k].Value / summe;
                if (k == 0) { b.boneIndex0 = sortiert[k].Key; b.weight0 = g; }
                if (k == 1) { b.boneIndex1 = sortiert[k].Key; b.weight1 = g; }
                if (k == 2) { b.boneIndex2 = sortiert[k].Key; b.weight2 = g; }
                if (k == 3) { b.boneIndex3 = sortiert[k].Key; b.weight3 = g; }
            }
            neu[v] = b;
        }

        var t = Neu(name, wurzel);
        t.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
        var zurueck = t.worldToLocalMatrix;
        var netz = new Mesh { name = name, indexFormat = r.sharedMesh.indexFormat };
        netz.vertices = orte.Select(zurueck.MultiplyPoint3x4).ToArray();
        netz.normals = richtungen.Select(n => zurueck.MultiplyVector(n).normalized).ToArray();
        netz.uv = r.sharedMesh.uv;
        netz.subMeshCount = r.sharedMesh.subMeshCount;
        for (int i = 0; i < netz.subMeshCount; i++) netz.SetTriangles(r.sharedMesh.GetTriangles(i), i);
        netz.boneWeights = neu;
        netz.bindposes = bindungen.Select(m => m * t.localToWorldMatrix).ToArray();
        netz.RecalculateTangents();
        netz.RecalculateBounds();

        var smr = t.gameObject.AddComponent<SkinnedMeshRenderer>();
        smr.sharedMesh = Speichern(netz, name);
        smr.bones = ziele.ToArray();
        smr.rootBone = animator.GetBoneTransform(HumanBodyBones.Hips);
        smr.sharedMaterials = r.sharedMaterials;
        smr.updateWhenOffscreen = true;
    }

    static void Staender(Ruestung ruestung, GameObject vorlage)
    {
        var alt = GameObject.Find("RuestungsStaender");
        if (alt != null) Object.DestroyImmediate(alt);
        Physics.SyncTransforms();
        var truhe = GameObject.Find("Chest");
        Vector3 ort = spieler.position + spieler.forward * 4f;
        foreach (var (winkel, weit) in new[] { (35f, 4f), (-35f, 4f), (0f, 5f), (70f, 4.5f), (-70f, 4.5f), (140f, 4.5f), (-140f, 4.5f), (180f, 5f) })
        {
            var p = spieler.position + Quaternion.Euler(0f, winkel, 0f) * spieler.forward * weit;
            if (truhe != null && Vector2.Distance(new Vector2(p.x, p.z), new Vector2(truhe.transform.position.x, truhe.transform.position.z)) < 3.5f) continue;
            if (!Physics.Raycast(p + Vector3.up * 3f, Vector3.down, out var boden, 8f, ~0, QueryTriggerInteraction.Ignore)) continue;
            if (Mathf.Abs(boden.point.y - spieler.position.y) > 0.8f) continue;
            if (Physics.CheckBox(boden.point + Vector3.up * 1.2f, new Vector3(0.9f, 0.85f, 0.5f), Quaternion.LookRotation(spieler.position - p), ~0, QueryTriggerInteraction.Ignore)) continue;
            ort = boden.point;
            break;
        }

        var go = new GameObject("RuestungsStaender");
        go.transform.position = ort;
        var blick = spieler.position - ort;
        blick.y = 0f;
        go.transform.rotation = Quaternion.LookRotation(blick);
        var anzeige = Object.Instantiate(vorlage, go.transform);
        anzeige.name = "Anzeige";
        anzeige.transform.localPosition = Vector3.zero;
        anzeige.transform.localRotation = vorlage.transform.localRotation;
        anzeige.transform.localScale = Vector3.one * Rumpf;
        foreach (var r in anzeige.GetComponentsInChildren<SkinnedMeshRenderer>())
            if (r.sharedMaterial.name == Visier) r.gameObject.SetActive(false);

        var zone = go.AddComponent<SphereCollider>();
        zone.isTrigger = true;
        zone.radius = 2.2f;
        zone.center = Vector3.up;
        var staender = go.AddComponent<RuestungsStaender>();
        staender.ruestung = ruestung;
        staender.anzeige = anzeige;
        Debug.Log("Spiel: Ruestungsstaender bei " + ort.ToString("F1") + ", Abstand " + Vector3.Distance(ort, spieler.position).ToString("F1") + " m");
    }
}
#endif
