#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static partial class SlumBauen
{
    const string NpcOrdner = "Assets/Spiel/NPC";
    const string Casuals = "Assets/npc_casual_set_00/";
    const string Handwerker = "Assets/Bubba_The_Handyman/URP/";
    const string BubbaPfad = "Assets/Leicht/Bubba_leicht.fbx";
    const string Gesten = "Assets/#Animation/Rokoko_Free_Mocap_FBX_263/Rokoko Studio Legacy Mocap (older)/Movement/Idle_Conversation_Loop_HUMANIK_769_segment-2.fbx";

    [MenuItem("Spiel/12 Slum-Bewohner neu setzen")]
    public static void BewohnerNeu()
    {
        if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        var szene = EditorSceneManager.OpenScene(SzenenPfad, OpenSceneMode.Single);
        zufall = new System.Random(11);
        var wurzel = szene.GetRootGameObjects().First(g => g.name == "Slum").transform;
        foreach (var name in new[] { "Bewohner", "Roboter" })
        {
            var alt = wurzel.Find(name);
            if (alt != null) Object.DestroyImmediate(alt.gameObject);
        }
        var netz = Object.FindFirstObjectByType<WegNetz>();
        if (netz == null) throw new System.Exception("Wegenetz fehlt, bitte den Slum neu bauen.");
        Besiedeln(netz.transform.parent, netz);
        EditorSceneManager.SaveScene(szene);
    }

    static AnimationClip Clip(string pfad) => AssetDatabase.LoadAllAssetsAtPath(pfad).OfType<AnimationClip>().First(c => !c.name.StartsWith("__preview"));

    static void Menschlich(string pfad, bool schleife)
    {
        var importer = (ModelImporter)AssetImporter.GetAtPath(pfad);
        bool neu = importer.animationType != ModelImporterAnimationType.Human;
        if (neu)
        {
            importer.animationType = ModelImporterAnimationType.Human;
            importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
        }
        if (schleife && (neu || importer.clipAnimations.Length == 0 || !importer.clipAnimations[0].loopTime))
        {
            var clips = importer.defaultClipAnimations;
            foreach (var c in clips)
            {
                c.loopTime = true;
                c.lockRootRotation = c.lockRootHeightY = c.lockRootPositionXZ = true;
                c.keepOriginalOrientation = c.keepOriginalPositionY = true;
            }
            importer.clipAnimations = clips;
            neu = true;
        }
        if (neu) importer.SaveAndReimport();
    }

    static AnimatorController Steuerung(string name, AnimationClip stehen, AnimationClip[] gehen, AnimationClip[] reden, AnimationClip schlag, AnimationClip treffer, AnimationClip tod)
    {
        string pfad = NpcOrdner + "/" + name + ".controller";
        AssetDatabase.DeleteAsset(pfad);
        var c = AnimatorController.CreateAnimatorControllerAtPath(pfad);
        c.AddParameter("Tempo", AnimatorControllerParameterType.Float);
        c.AddParameter("Reden", AnimatorControllerParameterType.Bool);
        c.AddParameter("Versatz", AnimatorControllerParameterType.Float);
        c.AddParameter("Art", AnimatorControllerParameterType.Int);
        c.AddParameter("Gang", AnimatorControllerParameterType.Int);
        var automat = c.layers[0].stateMachine;

        AnimatorState Zustand(string titel, AnimationClip clip)
        {
            var z = automat.AddState(titel);
            z.motion = clip;
            z.cycleOffsetParameterActive = true;
            z.cycleOffsetParameter = "Versatz";
            return z;
        }
        var s = Zustand("Stehen", stehen);
        var g = gehen.Select((clip, i) => Zustand("Gehen" + i, clip)).ToArray();
        var r = reden.Select((clip, i) => Zustand("Reden" + i, clip)).ToArray();
        Zustand("Schlag", schlag).cycleOffsetParameterActive = false;
        Zustand("Treffer", treffer).cycleOffsetParameterActive = false;
        Zustand("Tod", tod).cycleOffsetParameterActive = false;
        automat.defaultState = s;

        void Wechsel(AnimatorState von, AnimatorState nach, params (AnimatorConditionMode art, float wert, string name)[] wenn)
        {
            var t = von.AddTransition(nach);
            t.hasExitTime = false;
            t.duration = 0.25f;
            foreach (var w in wenn) t.AddCondition(w.art, w.wert, w.name);
        }
        for (int i = 0; i < g.Length; i++)
        {
            Wechsel(s, g[i], (AnimatorConditionMode.Greater, 0.5f, "Tempo"), (AnimatorConditionMode.Equals, i, "Gang"));
            foreach (var rede in r) Wechsel(rede, g[i], (AnimatorConditionMode.Greater, 0.5f, "Tempo"), (AnimatorConditionMode.Equals, i, "Gang"));
            Wechsel(g[i], s, (AnimatorConditionMode.Less, 0.5f, "Tempo"));
        }
        for (int i = 0; i < r.Length; i++)
        {
            Wechsel(s, r[i], (AnimatorConditionMode.If, 0f, "Reden"), (AnimatorConditionMode.Less, 0.5f, "Tempo"), (AnimatorConditionMode.Equals, i, "Art"));
            Wechsel(r[i], s, (AnimatorConditionMode.IfNot, 0f, "Reden"));
        }
        return c;
    }

    class Sorte
    {
        public GameObject vorlage;
        public bool frau;
        public System.Action<GameObject> anziehen;
    }

    static List<Sorte> BubbaSorten()
    {
        Menschlich(BubbaPfad, false);
        var modell = AssetDatabase.LoadAssetAtPath<GameObject>(BubbaPfad);
        var liste = new List<Sorte>();
        for (int i = 1; i <= 5; i++)
        {
            var muster = AssetDatabase.LoadAssetAtPath<GameObject>(Handwerker + "Prefabs/Handyman_ver_" + i + ".prefab");
            var an = muster.GetComponentsInChildren<SkinnedMeshRenderer>(false).Where(r => r.enabled).ToDictionary(r => r.name, r => r.sharedMaterials);
            liste.Add(new Sorte
            {
                vorlage = modell,
                anziehen = go =>
                {
                    foreach (var r in go.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                    {
                        if (!an.TryGetValue(r.name, out var stoffe)) { Object.DestroyImmediate(r.gameObject); continue; }
                        r.sharedMaterials = Enumerable.Range(0, r.sharedMesh.subMeshCount).Select(k => stoffe[Mathf.Min(k, stoffe.Length - 1)]).ToArray();
                    }
                }
            });
        }
        return liste;
    }

    static List<Sorte> CasualSorten()
    {
        var liste = new List<Sorte>();
        foreach (var koerper in new[] { "01m", "01f", "02m", "02f" })
            for (int i = 1; i <= 3; i++)
            {
                var vorlage = AssetDatabase.LoadAssetAtPath<GameObject>(Casuals + "Prefabs/npc_csl_00_character_" + koerper + "_0" + i + ".prefab");
                if (vorlage == null) continue;
                liste.Add(new Sorte
                {
                    vorlage = vorlage,
                    frau = koerper.EndsWith("f"),
                    anziehen = go =>
                    {
                        foreach (var r in go.GetComponentsInChildren<Renderer>(true))
                            r.sharedMaterials = r.sharedMaterials.Select(m =>
                            {
                                if (m == null) return m;
                                var urp = AssetDatabase.LoadAssetAtPath<Material>(Casuals + "MaterialsUPR/" + m.name + ".mat");
                                return urp != null ? urp : m;
                            }).ToArray();
                    }
                });
            }
        return liste;
    }

    static Bewohner Figur(Sorte sorte, AnimatorController steuerung, Transform eltern, string name)
    {
        var go = (GameObject)PrefabUtility.InstantiatePrefab(sorte.vorlage, eltern.gameObject.scene);
        PrefabUtility.UnpackPrefabInstance(go, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
        sorte.anziehen(go);
        var huelle = new GameObject(name);
        huelle.transform.SetParent(eltern, false);
        go.transform.SetParent(huelle.transform, false);
        go.transform.localPosition = Vector3.zero;
        go.transform.localRotation = Quaternion.identity;
        float hoehe = Grenzen(go).size.y;
        if (hoehe < 1.5f || hoehe > 2.1f) go.transform.localScale *= 1.75f / hoehe;

        var animator = go.GetComponentInChildren<Animator>();
        if (animator == null) animator = go.AddComponent<Animator>();
        if (animator.avatar == null) animator.avatar = AssetDatabase.LoadAllAssetsAtPath(AssetDatabase.GetAssetPath(sorte.vorlage)).OfType<Avatar>().FirstOrDefault();
        if (animator.avatar == null || !animator.avatar.isValid || !animator.avatar.isHuman) throw new System.Exception("Kein Humanoid-Avatar: " + sorte.vorlage.name);
        animator.runtimeAnimatorController = steuerung;
        animator.applyRootMotion = false;
        animator.cullingMode = AnimatorCullingMode.CullCompletely;

        foreach (var k in huelle.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(k);
        foreach (var k in huelle.GetComponentsInChildren<Rigidbody>(true)) Object.DestroyImmediate(k);
        var kapsel = huelle.AddComponent<CapsuleCollider>();
        kapsel.center = new Vector3(0f, 0.9f, 0f);
        kapsel.radius = 0.24f;
        kapsel.height = 1.8f;
        huelle.layer = 2;

        var bewohner = huelle.AddComponent<Bewohner>();
        bewohner.animator = animator;
        bewohner.tempo = Zahl(1.15f, 1.45f);
        bewohner.spur = Zahl(-0.8f, 0.8f);
        double art = zufall.NextDouble();
        bewohner.gang = art < 0.7 ? 0 : art < 0.9 ? 1 : 2;
        return bewohner;
    }

    static WegNetz Wege(Transform halter)
    {
        Physics.SyncTransforms();
        var punkte = new List<Vector3>();
        var halbe = new List<float>();
        var linie = new List<int>();
        var kanten = new List<HashSet<int>>();

        bool Offen(Vector3 a, Vector3 b)
        {
            var d = b - a;
            float weite = d.magnitude;
            if (weite < 0.01f) return true;
            var von = a + Vector3.up * 1.1f;
            return !Physics.CheckSphere(von, 0.3f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                && !Physics.SphereCast(von, 0.3f, d / weite, out _, weite, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        }
        void Verbinden(int a, int b)
        {
            kanten[a].Add(b);
            kanten[b].Add(a);
        }

        var wege = new List<(List<Vector2> punkte, float halb)>(linien);
        float tor = TorWinkel * Mathf.Deg2Rad;
        var torweg = new List<Vector2>();
        for (float r = 1085f; r < WerkInnen - 6f; r += 10f) torweg.Add(Polar(tor, r));
        wege.Add((torweg, 5f));

        for (int l = 0; l < wege.Count; l++)
        {
            int davor = -1;
            var roh = wege[l].punkte;
            for (int i = 0; i < roh.Count; i++)
            {
                int teile = i + 1 < roh.Count ? Mathf.Max(1, Mathf.CeilToInt(Vector2.Distance(roh[i], roh[i + 1]) / 9f)) : 1;
                for (int k = 0; k < teile; k++)
                {
                    var p = i + 1 < roh.Count ? Vector2.Lerp(roh[i], roh[i + 1], k / (float)teile) : roh[i];
                    if (ImWerk(p, 3f) || (p - new Vector2(Mitte.x, Mitte.z)).magnitude < Innen + 2f) { davor = -1; continue; }
                    var ort = new Vector3(p.x, BodenHoehe + 0.04f, p.y);
                    punkte.Add(ort);
                    halbe.Add(wege[l].halb);
                    linie.Add(l);
                    kanten.Add(new HashSet<int>());
                    int neu = punkte.Count - 1;
                    if (davor >= 0 && Offen(punkte[davor], ort)) Verbinden(davor, neu);
                    davor = neu;
                }
            }
        }

        var raster = new Raster<int>();
        for (int i = 0; i < punkte.Count; i++) raster.Rein(i, new Vector2(punkte[i].x, punkte[i].z), new Vector2(punkte[i].x, punkte[i].z));
        for (int i = 0; i < punkte.Count; i++)
        {
            var je = new Dictionary<int, (float d, int knoten)>();
            var p = new Vector2(punkte[i].x, punkte[i].z);
            raster.Irgendeins(p, 14f, j =>
            {
                if (linie[j] == linie[i]) return false;
                float d = Vector3.Distance(punkte[i], punkte[j]);
                if (d > Mathf.Min(13f, halbe[i] + halbe[j] + 5f)) return false;
                if (!je.TryGetValue(linie[j], out var best) || d < best.d) je[linie[j]] = (d, j);
                return false;
            });
            foreach (var v in je.Values)
                if (Offen(punkte[i], punkte[v.knoten])) Verbinden(i, v.knoten);
        }

        var gruppe = Enumerable.Repeat(-1, punkte.Count).ToArray();
        var groessen = new List<int>();
        var stapel = new Stack<int>();
        for (int i = 0; i < punkte.Count; i++)
        {
            if (gruppe[i] >= 0) continue;
            int nummer = groessen.Count, anzahl = 0;
            stapel.Push(i);
            gruppe[i] = nummer;
            while (stapel.Count > 0)
            {
                int k = stapel.Pop();
                anzahl++;
                foreach (int j in kanten[k])
                    if (gruppe[j] < 0) { gruppe[j] = nummer; stapel.Push(j); }
            }
            groessen.Add(anzahl);
        }
        int haupt = groessen.IndexOf(groessen.Max());
        var nummern = Enumerable.Repeat(-1, punkte.Count).ToArray();
        var behalten = new List<int>();
        for (int i = 0; i < punkte.Count; i++)
            if (gruppe[i] == haupt) { nummern[i] = behalten.Count; behalten.Add(i); }

        var go = new GameObject("Wegenetz");
        go.transform.SetParent(halter, false);
        var netz = go.AddComponent<WegNetz>();
        netz.punkte = behalten.Select(i => punkte[i]).ToArray();
        netz.anfang = new int[behalten.Count + 1];
        var nachbarn = new List<int>();
        for (int i = 0; i < behalten.Count; i++)
        {
            netz.anfang[i] = nachbarn.Count;
            nachbarn.AddRange(kanten[behalten[i]].Select(j => nummern[j]).OrderBy(j => j));
        }
        netz.anfang[behalten.Count] = nachbarn.Count;
        netz.nachbarn = nachbarn.ToArray();
        Debug.Log("Spiel: Wegenetz " + behalten.Count + " von " + punkte.Count + " Punkten verbunden.");
        return netz;
    }

    static void Besiedeln(Transform wurzel, WegNetz netz)
    {
        OrdnerSicherstellen(NpcOrdner);
        const string kevin = "Assets/Kevin Iglesias/Human Animations/Animations/";
        string redenPfad = NpcOrdner + "/Reden.fbx";
        if (!File.Exists(redenPfad)) AssetDatabase.CopyAsset(Gesten, redenPfad);
        Menschlich(redenPfad, true);
        var reden = new[] { Clip(redenPfad), KampfEinrichten.Ual2("Idle_TalkingPhone_Loop"), KampfEinrichten.Ual2("Idle_FoldArms_Loop"), KampfEinrichten.Datei("Laughs_mixamo", true), KampfEinrichten.Datei("Shrugging_mixamo", true) };
        var gaenge = new[] { KampfEinrichten.Datei("walk-2loop-379004", true), KampfEinrichten.Ual2("Walk_Carry_Loop") };
        var schlag = KampfEinrichten.Ual1("Punch_Cross");
        var treffer = KampfEinrichten.Ual1("Hit_Chest");
        var tod = KampfEinrichten.Ual1("Death01");

        var maenner = new AnimatorController[3];
        var frauen = new AnimatorController[3];
        for (int i = 0; i < 3; i++)
        {
            maenner[i] = Steuerung("Mann_" + i, Clip(kevin + "Male/Idles/HumanM@Idle0" + (i + 1) + ".fbx"), new[] { Clip(kevin + "Male/Movement/Walk/HumanM@Walk01_Forward.fbx"), gaenge[0], gaenge[1] }, reden, schlag, treffer, tod);
            frauen[i] = Steuerung("Frau_" + i, Clip(kevin + "Female/Idles/HumanF@Idle0" + (i + 1) + ".fbx"), new[] { Clip(kevin + "Female/Movement/Walk/HumanF@Walk01_Forward.fbx"), gaenge[0], gaenge[1] }, reden, schlag, treffer, tod);
        }
        var bubbas = BubbaSorten();
        var casuals = CasualSorten();

        var halter = new GameObject("Bewohner").transform;
        halter.SetParent(wurzel, false);
        var verwaltung = halter.gameObject.AddComponent<BewohnerVerwaltung>();
        verwaltung.netz = netz;

        List<Sorte> Mischung(int gesamt, int bubbaZahl)
        {
            var liste = new List<Sorte>();
            for (int i = 0; i < gesamt; i++) liste.Add(i < bubbaZahl ? bubbas[i % bubbas.Count] : casuals[(i - bubbaZahl) % casuals.Count]);
            return liste.OrderBy(_ => zufall.Next()).ToList();
        }
        AnimatorController Fuer(Sorte s) => (s.frau ? frauen : maenner)[zufall.Next(3)];

        var arbeiterHalter = new GameObject("Arbeiter").transform;
        arbeiterHalter.SetParent(halter, false);
        var sortenArbeit = Mischung(40, 28);
        verwaltung.arbeiter = sortenArbeit.Select((s, i) => Figur(s, Fuer(s), arbeiterHalter, "Arbeiter_" + (i + 1))).ToArray();

        float tor = TorWinkel * Mathf.Deg2Rad;
        var torPunkt = Polar(tor, WerkInnen);
        var aus = new Vector3(Mathf.Sin(tor), 0f, Mathf.Cos(tor));
        verwaltung.tor = new Vector3(torPunkt.x, BodenHoehe + 0.04f, torPunkt.y);
        verwaltung.torInnen = verwaltung.tor + aus * 16f;
        verwaltung.schlangeRichtung = -aus;

        var torNah = Enumerable.Range(0, netz.punkte.Length)
            .Where(i => { float d = Vector3.Distance(netz.punkte[i], verwaltung.tor); return d > 60f && d < 190f; })
            .OrderBy(_ => zufall.Next()).Take(16).ToList();
        verwaltung.heime = torNah.Select(i => netz.punkte[i]).ToArray();

        var leuteHalter = new GameObject("Stadtleute").transform;
        leuteHalter.SetParent(halter, false);
        var sorten = Mischung(72, 22);
        var groessen = new[] { 3, 4, 2, 5, 3, 4, 3, 2, 4, 3, 5, 2, 3, 4, 3, 4, 3, 2, 4, 3, 2, 3 };
        var orte = new List<Vector2>();
        foreach (float winkel in new[] { 0f, 90f, 180f, 270f })
            foreach (float r in new[] { 985f, 1110f })
                orte.Add(Polar((winkel + Zahl(-4f, 4f)) * Mathf.Deg2Rad, r));
        while (orte.Count < groessen.Length) orte.Add(Polar(Zahl(0f, Mathf.PI * 2f), Zahl(970f, 1350f)));

        var gruppen = new List<BewohnerVerwaltung.Gruppe>();
        int nummer = 0;
        for (int g = 0; g < groessen.Length && nummer < sorten.Count; g++)
        {
            var ort = netz.punkte[netz.Naechster(new Vector3(orte[g].x, 0f, orte[g].y))];
            var leute = new List<Bewohner>();
            for (int i = 0; i < groessen[g] && nummer < sorten.Count; i++, nummer++)
            {
                var f = Figur(sorten[nummer], Fuer(sorten[nummer]), leuteHalter, "Einwohner_" + (nummer + 1));
                var p = ort + Quaternion.Euler(0f, i * 360f / groessen[g], 0f) * Vector3.forward * (0.7f + groessen[g] * 0.12f);
                f.transform.SetPositionAndRotation(p, Quaternion.LookRotation(ort - p));
                leute.Add(f);
            }
            gruppen.Add(new BewohnerVerwaltung.Gruppe { leute = leute.ToArray() });
        }
        verwaltung.gruppen = gruppen.ToArray();

        var rebellenHalter = new GameObject("Rebellen").transform;
        rebellenHalter.SetParent(halter, false);
        var rebellen = Mischung(9, 4).Select((s, i) =>
        {
            var f = Figur(s, Fuer(s), rebellenHalter, "Rebell_" + (i + 1));
            f.gang = 0;
            f.transform.position = netz.punkte[torNah[i % torNah.Count]];
            var r = f.gameObject.AddComponent<Rebell>();
            r.figur = f;
            return r;
        }).ToArray();
        KampfEinrichten.Roboter(halter.parent, netz, false, rebellen);

        for (int i = 0; i < verwaltung.arbeiter.Length; i++)
            verwaltung.arbeiter[i].transform.SetPositionAndRotation(verwaltung.tor - aus * (1.5f + i * verwaltung.abstand), Quaternion.LookRotation(aus));
        Debug.Log("Spiel: " + verwaltung.arbeiter.Length + " Arbeiter, " + nummer + " Einwohner in " + gruppen.Count + " Gruppen, " + torNah.Count + " Wohnorte.");
    }
}
#endif
