#if UNITY_EDITOR
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class FaehigkeitenEinrichten
{
    const string Ual1 = "Assets/#Animation/Universal Animation Library[Standard]/Universal Animation Library[Standard]/Unity/UAL1_Standard.fbx";
    const string Ual2 = "Assets/#Animation/Universal Animation Library 2[Standard]/Universal Animation Library 2[Standard]/Unity/UAL2_Standard.fbx";
    const string ControllerPfad = "Assets/Starter Assets/Runtime/ThirdPersonController/Character/Animations/StarterAssetsThirdPerson.controller";
    const string MaskePfad = "Assets/Animators/Oberkoerper.mask";
    const string SchwertOrdner = "Assets/the-majestic-sword-of-golden-blood-game-ready/source/resault/Sword";
    const string Ordner = "Assets/Spiel/Ausruestung";
    const string FaustNetz = "Assets/Player/Faust/Mesh_Faust.asset";

    [MenuItem("Spiel/10 Spieler-Faehigkeiten einrichten")]
    public static void Einrichten()
    {
        Humanoid(Ual1);
        Humanoid(Ual2);
        Animator();
        Spieler();
    }

    public static void Batch()
    {
        EditorSceneManager.OpenScene("Assets/Scenes/TEST SCENE.unity", OpenSceneMode.Single);
        Einrichten();
        EditorSceneManager.SaveScene(UnityEngine.SceneManagement.SceneManager.GetActiveScene());
        AssetDatabase.SaveAssets();
    }

    static void Humanoid(string pfad)
    {
        var imp = (ModelImporter)AssetImporter.GetAtPath(pfad);
        if (imp.animationType == ModelImporterAnimationType.Human && imp.clipAnimations.Length > 0) return;
        imp.animationType = ModelImporterAnimationType.Human;
        imp.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
        imp.SaveAndReimport();
        var clips = imp.defaultClipAnimations;
        foreach (var c in clips)
        {
            c.loopTime = c.name.EndsWith("_Loop");
            c.lockRootRotation = true;
            c.keepOriginalOrientation = false;
            c.lockRootHeightY = true;
            c.keepOriginalPositionY = true;
            c.lockRootPositionXZ = true;
            c.keepOriginalPositionXZ = true;
        }
        imp.clipAnimations = clips;
        imp.SaveAndReimport();
    }

    static AnimationClip Clip(string pfad, string name)
    {
        var clip = AssetDatabase.LoadAllAssetsAtPath(pfad).OfType<AnimationClip>()
            .FirstOrDefault(c => !c.name.StartsWith("__preview__") && (c.name == name || c.name.EndsWith("|" + name)));
        if (clip == null) throw new System.Exception("Clip fehlt: " + name + " in " + pfad);
        return clip;
    }

    static AnimatorState Zustand(AnimatorStateMachine sm, string name)
    {
        var s = sm.states.Select(x => x.state).FirstOrDefault(x => x.name == name);
        return s != null ? s : sm.AddState(name);
    }

    static void Animator()
    {
        var c = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPfad);
        var basis = c.layers[0].stateMachine;

        if (!basis.states.Any(x => x.state.name == PlayerFaehigkeiten.SchleichState))
        {
            c.CreateBlendTreeInController(PlayerFaehigkeiten.SchleichState, out BlendTree baum, 0);
            baum.blendType = BlendTreeType.Simple1D;
            baum.blendParameter = "Speed";
            baum.useAutomaticThresholds = false;
            baum.AddChild(Clip(Ual1, "Crouch_Idle_Loop"), 0f);
            baum.AddChild(Clip(Ual1, "Crouch_Fwd_Loop"), 2f);
        }

        var klettern = Zustand(basis, PlayerFaehigkeiten.KletterState);
        klettern.motion = Clip(Ual2, "ClimbUp_1m");
        klettern.speed = ((AnimationClip)klettern.motion).length / 0.9f;
        var schlag = Zustand(basis, "SchwerSchlag");
        schlag.motion = Clip(Ual2, "Sword_Dash");

        var maske = AssetDatabase.LoadAssetAtPath<AvatarMask>(MaskePfad);
        if (maske == null)
        {
            maske = new AvatarMask();
            for (int i = 0; i < (int)AvatarMaskBodyPart.LastBodyPart; i++)
            {
                var teil = (AvatarMaskBodyPart)i;
                maske.SetHumanoidBodyPartActive(teil, teil == AvatarMaskBodyPart.Body || teil == AvatarMaskBodyPart.Head
                    || teil == AvatarMaskBodyPart.LeftArm || teil == AvatarMaskBodyPart.RightArm
                    || teil == AvatarMaskBodyPart.LeftFingers || teil == AvatarMaskBodyPart.RightFingers);
            }
            AssetDatabase.CreateAsset(maske, MaskePfad);
        }

        if (!c.layers.Any(l => l.name == PlayerFaehigkeiten.SchildEbene)) c.AddLayer(PlayerFaehigkeiten.SchildEbene);
        var ebenen = c.layers;
        int nr = System.Array.FindIndex(ebenen, l => l.name == PlayerFaehigkeiten.SchildEbene);
        ebenen[nr].avatarMask = maske;
        ebenen[nr].defaultWeight = 0f;
        c.layers = ebenen;

        var oben = c.layers[nr].stateMachine;
        var leer = Zustand(oben, "Leer");
        oben.defaultState = leer;
        Zustand(oben, PlayerFaehigkeiten.SchildState).motion = Clip(Ual2, "Idle_Shield_Loop");
        Zustand(oben, PlayerFaehigkeiten.SchildStossState).motion = Clip(Ual2, "Shield_OneShot");
        EditorUtility.SetDirty(c);
        AssetDatabase.SaveAssets();
    }

    static void OrdnerSicherstellen(string pfad)
    {
        if (AssetDatabase.IsValidFolder(pfad)) return;
        int i = pfad.LastIndexOf('/');
        OrdnerSicherstellen(pfad.Substring(0, i));
        AssetDatabase.CreateFolder(pfad.Substring(0, i), pfad.Substring(i + 1));
    }

    static Transform Neu(string name, Transform eltern)
    {
        var alt = eltern.Find(name);
        if (alt != null) Object.DestroyImmediate(alt.gameObject);
        var go = new GameObject(name);
        go.transform.SetParent(eltern, false);
        return go.transform;
    }

    static void WeltSetzen(Transform t, Vector3 pos, Quaternion rot)
    {
        t.position = pos;
        t.rotation = rot;
        var s = t.parent.lossyScale;
        t.localScale = new Vector3(1f / s.x, 1f / s.y, 1f / s.z);
    }

    static Material SchwertMaterial()
    {
        OrdnerSicherstellen(Ordner);
        string pfad = Ordner + "/Schwert.mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(pfad);
        if (mat == null)
        {
            mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            AssetDatabase.CreateAsset(mat, pfad);
        }
        string t = SchwertOrdner + "/Textures/DefaultMaterial_";
        var normal = AssetImporter.GetAtPath(t + "Normal_OpenGL.png") as TextureImporter;
        if (normal != null && normal.textureType != TextureImporterType.NormalMap)
        {
            normal.textureType = TextureImporterType.NormalMap;
            normal.SaveAndReimport();
        }
        mat.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(t + "Base_color.png"));
        mat.SetTexture("_MetallicGlossMap", AssetDatabase.LoadAssetAtPath<Texture2D>(t + "Metallic.png"));
        mat.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>(t + "Normal_OpenGL.png"));
        mat.SetTexture("_OcclusionMap", AssetDatabase.LoadAssetAtPath<Texture2D>(t + "Mixed_AO.png"));
        mat.EnableKeyword("_METALLICSPECGLOSSMAP");
        mat.EnableKeyword("_NORMALMAP");
        mat.EnableKeyword("_OCCLUSIONMAP");
        mat.SetFloat("_Smoothness", 0.6f);
        EditorUtility.SetDirty(mat);
        return mat;
    }

    static void Achsen(GameObject modell, out Vector3 mitte, out Quaternion rahmen)
    {
        var orte = new List<Vector3>();
        var flaechen = new List<float>();
        foreach (var f in modell.GetComponentsInChildren<MeshFilter>())
        {
            var v = f.sharedMesh.vertices.Select(f.transform.TransformPoint).ToArray();
            var d = f.sharedMesh.triangles;
            for (int i = 0; i < d.Length; i += 3)
            {
                orte.Add((v[d[i]] + v[d[i + 1]] + v[d[i + 2]]) / 3f);
                flaechen.Add(Vector3.Cross(v[d[i + 1]] - v[d[i]], v[d[i + 2]] - v[d[i]]).magnitude);
            }
        }
        float summe = flaechen.Sum();
        var m = Vector3.zero;
        for (int i = 0; i < orte.Count; i++) m += orte[i] * (flaechen[i] / summe);
        Vector3 Haupt(Vector3 ohne)
        {
            var a = new Vector3(0.6f, 0.7f, 0.4f);
            for (int k = 0; k < 60; k++)
            {
                var n = Vector3.zero;
                for (int i = 0; i < orte.Count; i++)
                {
                    var d = orte[i] - m;
                    d -= ohne * Vector3.Dot(d, ohne);
                    n += d * (Vector3.Dot(d, a) * flaechen[i] / summe);
                }
                a = n.normalized;
            }
            return a;
        }
        var lang = Haupt(Vector3.zero);
        var quer = Vector3.ProjectOnPlane(Haupt(lang), lang).normalized;
        mitte = m;
        rahmen = Quaternion.LookRotation(Vector3.Cross(quer, lang), lang);
    }

    static Transform Schwert(Transform eltern, float laenge)
    {
        var wurzel = Neu("Schwert", eltern);
        var vorlage = AssetDatabase.LoadAssetAtPath<GameObject>(SchwertOrdner + "/ChrisSword.fbx");
        var modell = Object.Instantiate(vorlage);
        modell.name = "Modell";
        foreach (var c in modell.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(c);
        var mat = SchwertMaterial();
        foreach (var r in modell.GetComponentsInChildren<Renderer>())
            r.sharedMaterials = r.sharedMaterials.Select(_ => mat).ToArray();

        var punkte = new List<Vector3>();
        foreach (var f in modell.GetComponentsInChildren<MeshFilter>())
            foreach (var v in f.sharedMesh.vertices) punkte.Add(f.transform.TransformPoint(v));
        foreach (var s in modell.GetComponentsInChildren<SkinnedMeshRenderer>())
            foreach (var v in s.sharedMesh.vertices) punkte.Add(s.transform.TransformPoint(v));

        Achsen(modell, out Vector3 schwerpunkt, out Quaternion rahmen);
        var zurueck = Quaternion.Inverse(rahmen);
        for (int i = 0; i < punkte.Count; i++) punkte[i] = zurueck * (punkte[i] - schwerpunkt);

        var b = new Bounds(punkte[0], Vector3.zero);
        foreach (var p in punkte) b.Encapsulate(p);
        const int lang = 1;
        int q1 = (lang + 1) % 3, q2 = (lang + 2) % 3;
        const int N = 60;
        var min1 = Enumerable.Repeat(float.MaxValue, N).ToArray();
        var max1 = Enumerable.Repeat(float.MinValue, N).ToArray();
        var min2 = Enumerable.Repeat(float.MaxValue, N).ToArray();
        var max2 = Enumerable.Repeat(float.MinValue, N).ToArray();
        foreach (var p in punkte)
        {
            int k = Mathf.Clamp((int)((p[lang] - b.min[lang]) / b.size[lang] * N), 0, N - 1);
            min1[k] = Mathf.Min(min1[k], p[q1]); max1[k] = Mathf.Max(max1[k], p[q1]);
            min2[k] = Mathf.Min(min2[k], p[q2]); max2[k] = Mathf.Max(max2[k], p[q2]);
        }
        int parier = 0;
        float weit = -1f, w1 = 0f, w2 = 0f;
        for (int k = 0; k < N; k++)
        {
            if (max1[k] < min1[k]) continue;
            float a = max1[k] - min1[k], c = max2[k] - min2[k];
            if (Mathf.Max(a, c) > weit) { weit = Mathf.Max(a, c); parier = k; w1 = a; w2 = c; }
        }
        bool unten = parier < N / 2;
        float parierOrt = b.min[lang] + b.size[lang] * (parier + 0.5f) / N;
        float knauf = unten ? b.min[lang] : b.max[lang];
        float spitze = unten ? b.max[lang] : b.min[lang];

        var klinge = Vector3.zero; klinge[lang] = Mathf.Sign(spitze - knauf);
        var breit = Vector3.zero; breit[w1 >= w2 ? q1 : q2] = 1f;
        var griff = b.center; griff[lang] = Mathf.Lerp(parierOrt, knauf, 0.55f);
        int mitteKlinge = Mathf.Clamp((int)((Mathf.Lerp(parierOrt, spitze, 0.5f) - b.min[lang]) / b.size[lang] * N), 0, N - 1);
        griff[q1] = (min1[mitteKlinge] + max1[mitteKlinge]) * 0.5f;
        griff[q2] = (min2[mitteKlinge] + max2[mitteKlinge]) * 0.5f;

        var drehung = Quaternion.Inverse(Quaternion.LookRotation(Vector3.Cross(breit, klinge), klinge));
        float faktor = laenge / b.size[lang];
        var versatz = zurueck * (modell.transform.position - schwerpunkt);
        var lage = zurueck * modell.transform.rotation;
        modell.transform.SetParent(wurzel, false);
        modell.transform.localPosition = drehung * ((versatz - griff) * faktor);
        modell.transform.localRotation = drehung * lage;
        modell.transform.localScale = modell.transform.localScale * faktor;

        var basis = Neu("KlingeUnten", wurzel);
        basis.localPosition = Vector3.up * Mathf.Abs(parierOrt - griff[lang]) * faktor;
        var oben = Neu("KlingeSpitze", wurzel);
        oben.localPosition = Vector3.up * Mathf.Abs(spitze - griff[lang]) * faktor;
        return wurzel;
    }

    static GameObject Schild(Transform spieler)
    {
        OrdnerSicherstellen(Ordner);
        string netzPfad = Ordner + "/Energieschild.asset";
        var netz = AssetDatabase.LoadAssetAtPath<Mesh>(netzPfad);
        if (netz == null)
        {
            netz = new Mesh { name = "Energieschild" };
            var v = new List<Vector3> { new Vector3(0f, 0f, 0.07f) };
            var farben = new List<Color> { new Color(0.2f, 0.85f, 1f, 0.12f) };
            var tris = new List<int>();
            float[] radien = { 0.4f, 0.43f, 0.47f };
            var toene = new[] { new Color(0.2f, 0.85f, 1f, 0.3f), new Color(0.75f, 1f, 1f, 0.95f), new Color(0.75f, 1f, 1f, 0.95f) };
            for (int ring = 0; ring < 3; ring++)
                for (int i = 0; i < 6; i++)
                {
                    float w = i * Mathf.PI / 3f + Mathf.PI / 6f;
                    v.Add(new Vector3(Mathf.Cos(w) * radien[ring], Mathf.Sin(w) * radien[ring] * 1.15f, ring == 0 ? 0.02f : 0f));
                    farben.Add(toene[ring]);
                }
            for (int i = 0; i < 6; i++)
            {
                int j = (i + 1) % 6;
                tris.AddRange(new[] { 0, 1 + j, 1 + i });
                tris.AddRange(new[] { 7 + i, 7 + j, 13 + i, 13 + i, 7 + j, 13 + j });
            }
            netz.SetVertices(v);
            netz.SetColors(farben);
            netz.SetTriangles(tris, 0);
            netz.RecalculateBounds();
            AssetDatabase.CreateAsset(netz, netzPfad);
        }
        string matPfad = Ordner + "/Energieschild.mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(matPfad);
        if (mat == null)
        {
            mat = new Material(Shader.Find("Sprites/Default"));
            AssetDatabase.CreateAsset(mat, matPfad);
        }
        var t = Neu("Energieschild", spieler);
        WeltSetzen(t, spieler.position + spieler.forward * 0.55f + Vector3.up * 1.1f, spieler.rotation);
        t.gameObject.AddComponent<MeshFilter>().sharedMesh = netz;
        var mr = t.gameObject.AddComponent<MeshRenderer>();
        mr.sharedMaterial = mat;
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        t.gameObject.SetActive(false);
        return t.gameObject;
    }

    static void FaustEinstellen(HandFaust faust, Animator animator)
    {
        var hand = animator.GetBoneTransform(HumanBodyBones.RightHand);
        if (hand.name.StartsWith("mixamorig"))
        {
            faust.faustNetz = AssetDatabase.LoadAssetAtPath<Mesh>(FaustNetz);
            return;
        }
        var t = animator.transform;
        var teile = new[]
        {
            HumanBodyBones.RightIndexProximal, HumanBodyBones.RightIndexIntermediate, HumanBodyBones.RightIndexDistal,
            HumanBodyBones.RightMiddleProximal, HumanBodyBones.RightMiddleIntermediate, HumanBodyBones.RightMiddleDistal,
            HumanBodyBones.RightRingProximal, HumanBodyBones.RightRingIntermediate, HumanBodyBones.RightRingDistal,
            HumanBodyBones.RightLittleProximal, HumanBodyBones.RightLittleIntermediate, HumanBodyBones.RightLittleDistal
        };
        var winkel = new[] { 65f, 80f, 55f };
        faust.faustNetz = null;
        faust.neueKnochen = new HandFaust.NeuerKnochen[0];
        faust.handName = hand.name;
        faust.fingerKette = teile.Select(b => animator.GetBoneTransform(b).name).ToArray();
        faust.fingerWinkel = teile.Select((b, i) => winkel[i % 3]).ToArray();
        var zeige = animator.GetBoneTransform(HumanBodyBones.RightIndexProximal);
        var klein = animator.GetBoneTransform(HumanBodyBones.RightLittleProximal);
        faust.fingerAchse = hand.InverseTransformDirection((klein.position - zeige.position).normalized);
        var d1 = animator.GetBoneTransform(HumanBodyBones.RightThumbProximal);
        var d2 = animator.GetBoneTransform(HumanBodyBones.RightThumbIntermediate);
        var d3 = animator.GetBoneTransform(HumanBodyBones.RightThumbDistal);
        faust.daumenKette = new[] { d1.name, d2.name, d3.name };
        var richtung = (d2.position - d1.position).normalized;
        var nach = (-t.up - t.forward * 0.6f).normalized;
        faust.daumenAchse = hand.InverseTransformDirection(Vector3.Cross(richtung, nach).normalized);
        faust.daumenWinkel = new[] { 20f, 30f, 30f };
    }

    static void Spieler()
    {
        var spieler = GameObject.FindGameObjectWithTag("Player");
        if (spieler == null) throw new System.Exception("Kein Objekt mit dem Tag Player in der Szene.");
        var animator = spieler.GetComponent<Animator>();
        var t = spieler.transform;
        var hand = animator.GetBoneTransform(HumanBodyBones.RightHand);
        var finger = animator.GetBoneTransform(HumanBodyBones.RightIndexProximal);
        var brust = animator.GetBoneTransform(HumanBodyBones.UpperChest);
        if (brust == null) brust = animator.GetBoneTransform(HumanBodyBones.Chest);

        var handHalter = Neu("SchwertHalter", hand);
        Vector3 griff = finger != null ? Vector3.Lerp(hand.position, finger.position, 0.8f) : hand.position + t.right * 0.08f;
        WeltSetzen(handHalter, griff - t.up * 0.03f, Quaternion.LookRotation(t.up, t.forward));

        var ruecken = Neu("RueckenHalter", brust);
        Vector3 hinten = brust.position + t.up * 0.3f + t.right * 0.2f - t.forward * 0.2f;
        WeltSetzen(ruecken, hinten, Quaternion.LookRotation(-t.forward, (-t.right * 0.42f - t.up).normalized));

        foreach (var alt in spieler.GetComponentsInChildren<SwordHitbox>(true)) Object.DestroyImmediate(alt.gameObject);
        var schwert = Schwert(ruecken, 1.55f);
        var treffer = schwert.gameObject.AddComponent<SwordHitbox>();
        treffer.player = spieler.GetComponent<PlayerMovement>();
        treffer.bladeBase = schwert.Find("KlingeUnten");
        treffer.bladeTip = schwert.Find("KlingeSpitze");
        treffer.radius = 0.18f;

        var faust = spieler.GetComponent<HandFaust>();
        if (faust == null) faust = spieler.AddComponent<HandFaust>();
        FaustEinstellen(faust, animator);

        var f = spieler.GetComponent<PlayerFaehigkeiten>();
        if (f == null) f = spieler.AddComponent<PlayerFaehigkeiten>();
        f.schwert = schwert;
        f.handHalter = handHalter;
        f.rueckenHalter = ruecken;
        f.schild = Schild(t);
        EditorUtility.SetDirty(f);
        EditorUtility.SetDirty(faust);
        EditorSceneManager.MarkAllScenesDirty();
        Debug.Log("Spiel: Faehigkeiten auf " + spieler.name + " eingerichtet (C schleichen, 1 Schwert, R schwerer Schlag, rechte Maustaste Schild, Leertaste klettern).");
    }
}
#endif
