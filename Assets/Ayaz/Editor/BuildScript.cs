using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Ayaz.EditorTools
{
    // Called by GameCI (buildMethod). Sets up URP, materials, the animator, character prefabs and the scene from code, then builds.
    public static class BuildScript
    {
        const string ScenePath = "Assets/Scenes/Main.unity";
        const string Art = "Assets/Ayaz/Art/";
        const string Res = "Assets/Ayaz/Resources/";

        static string Arg(string name, string fallback)
        {
            var args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
                if (args[i] == name) return args[i + 1];
            return fallback;
        }

        static void Dir(string p) { Directory.CreateDirectory(p); }

        // ---------------- URP ----------------
        static void SetupURP()
        {
            Dir("Assets/Ayaz/Settings");
            var rd = ScriptableObject.CreateInstance<UniversalRendererData>();
            var ppd = AssetDatabase.LoadAssetAtPath<PostProcessData>("Packages/com.unity.render-pipelines.universal/Runtime/Data/PostProcessData.asset");
            if (ppd != null) rd.postProcessData = ppd;
            AssetDatabase.CreateAsset(rd, "Assets/Ayaz/Settings/AyazRenderer.asset");
            var pa = UniversalRenderPipelineAsset.Create(rd);
            AssetDatabase.CreateAsset(pa, "Assets/Ayaz/Settings/AyazURP.asset");
            var so = new SerializedObject(pa);
            void SetB(string n, bool v) { var p = so.FindProperty(n); if (p != null) p.boolValue = v; }
            void SetI(string n, int v) { var p = so.FindProperty(n); if (p != null) p.intValue = v; }
            void SetF(string n, float v) { var p = so.FindProperty(n); if (p != null) p.floatValue = v; }
            SetB("m_SupportsHDR", true);
            SetI("m_MSAA", 2);
            SetF("m_ShadowDistance", 45f);
            SetB("m_MainLightShadowsSupported", true);
            SetI("m_MainLightShadowmapResolution", 2048);
            SetI("m_AdditionalLightsRenderingMode", 1);
            SetI("m_AdditionalLightsPerObjectLimit", 8);
            SetB("m_AdditionalLightShadowsSupported", true);
            SetI("m_AdditionalLightsShadowmapResolution", 2048);
            SetB("m_SoftShadowsSupported", true);
            so.ApplyModifiedPropertiesWithoutUndo();
            GraphicsSettings.defaultRenderPipeline = pa;
            int cur = QualitySettings.GetQualityLevel();
            for (int i = 0; i < QualitySettings.names.Length; i++)
            {
                QualitySettings.SetQualityLevel(i, false);
                QualitySettings.renderPipeline = pa;
            }
            QualitySettings.SetQualityLevel(cur, false);
            EditorUtility.SetDirty(pa);
        }

        static void SetupVolume()
        {
            var prof = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(prof, Res + "NoirProfile.asset");
            var tm = prof.Add<Tonemapping>(true); tm.mode.Override(TonemappingMode.ACES);
            var ca = prof.Add<ColorAdjustments>(true); ca.saturation.Override(-45f); ca.contrast.Override(18f); ca.postExposure.Override(0.75f);
            var bl = prof.Add<Bloom>(true); bl.intensity.Override(0.7f); bl.threshold.Override(1.05f); bl.scatter.Override(0.6f);
            var vg = prof.Add<Vignette>(true); vg.intensity.Override(0.36f); vg.smoothness.Override(0.45f);
            var fg = prof.Add<FilmGrain>(true); fg.intensity.Override(0.22f);
            var wb = prof.Add<WhiteBalance>(true); wb.temperature.Override(8f);
            foreach (var c in prof.components) AssetDatabase.AddObjectToAsset(c, prof);
            EditorUtility.SetDirty(prof);
        }

        // ---------------- materials ----------------
        static Shader Lit => Shader.Find("Universal Render Pipeline/Lit");

        static Material MakeMat(string name, string baseTex, string normalTex, Color tint, float smooth = 0.25f)
        {
            var m = new Material(Lit);
            if (baseTex != null)
            {
                var t = AssetDatabase.LoadAssetAtPath<Texture2D>(baseTex);
                if (t != null) m.SetTexture("_BaseMap", t);
            }
            if (normalTex != null)
            {
                var n = AssetDatabase.LoadAssetAtPath<Texture2D>(normalTex);
                if (n != null) { m.SetTexture("_BumpMap", n); m.EnableKeyword("_NORMALMAP"); }
            }
            m.SetColor("_BaseColor", tint);
            m.SetFloat("_Smoothness", smooth);
            AssetDatabase.CreateAsset(m, Res + "Mats/" + name + ".mat");
            return m;
        }

        static void SetupEnvMats()
        {
            Dir(Res + "Mats");
            MakeMat("Flat", null, null, Color.white, 0.3f);
            var em = new Material(Lit); em.SetColor("_BaseColor", Color.white); em.EnableKeyword("_EMISSION");
            em.SetColor("_EmissionColor", Color.white * 2f); em.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            AssetDatabase.CreateAsset(em, Res + "Mats/Emissive.mat");
            var tr = new Material(Lit); tr.SetFloat("_Surface", 1f); tr.SetFloat("_Blend", 0f);
            tr.SetOverrideTag("RenderType", "Transparent"); tr.renderQueue = 3000;
            tr.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha); tr.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            tr.SetFloat("_ZWrite", 0f); tr.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            tr.SetColor("_BaseColor", new Color(1, 1, 1, 0.5f));
            AssetDatabase.CreateAsset(tr, Res + "Mats/Transparent.mat");
            string E(string n) => Art + "Env/" + n;
            MakeMat("Tiles", E("interior_tiles_diff.jpg"), E("interior_tiles_nor.jpg"), new Color(0.92f, 0.95f, 0.9f), 0.45f);
            MakeMat("Floor", E("worn_tile_floor_diff.jpg"), E("worn_tile_floor_nor.jpg"), new Color(0.95f, 0.92f, 0.86f), 0.35f);
            MakeMat("Brick", E("brick_wall_02_diff.jpg"), E("brick_wall_02_nor.jpg"), new Color(0.8f, 0.68f, 0.6f), 0.15f);
            MakeMat("Plaster", E("painted_plaster_wall_diff.jpg"), E("painted_plaster_wall_nor.jpg"), new Color(0.6f, 0.58f, 0.52f), 0.2f);
            MakeMat("Wood", E("dark_wooden_planks_diff.jpg"), E("dark_wooden_planks_nor.jpg"), new Color(1f, 0.85f, 0.7f), 0.3f);
        }

        // ---------------- animator ----------------
        static Dictionary<string, AnimationClip> clips = new Dictionary<string, AnimationClip>();

        static void LoadClips(string path)
        {
            foreach (var o in AssetDatabase.LoadAllAssetsAtPath(path))
            {
                var c = o as AnimationClip;
                if (c == null || c.name.StartsWith("__preview")) continue;
                string n = c.name; int bar = n.LastIndexOf('|'); if (bar >= 0) n = n.Substring(bar + 1);
                clips[n] = c;
            }
        }

        static AnimationClip Clip(params string[] names)
        {
            foreach (var n in names) if (clips.TryGetValue(n, out var c)) return c;
            foreach (var n in names) foreach (var kv in clips) if (kv.Key.Contains(n)) return kv.Value;
            Debug.LogWarning("AYAZ missing clip " + string.Join("/", names));
            return clips.Values.FirstOrDefault();
        }

        static AvatarMask UpperMask()
        {
            var m = new AvatarMask();
            for (int i = 0; i < (int)AvatarMaskBodyPart.LastBodyPart; i++) m.SetHumanoidBodyPartActive((AvatarMaskBodyPart)i, false);
            m.SetHumanoidBodyPartActive(AvatarMaskBodyPart.Body, true);
            m.SetHumanoidBodyPartActive(AvatarMaskBodyPart.Head, true);
            m.SetHumanoidBodyPartActive(AvatarMaskBodyPart.LeftArm, true);
            m.SetHumanoidBodyPartActive(AvatarMaskBodyPart.RightArm, true);
            m.SetHumanoidBodyPartActive(AvatarMaskBodyPart.LeftFingers, true);
            m.SetHumanoidBodyPartActive(AvatarMaskBodyPart.RightFingers, true);
            AssetDatabase.CreateAsset(m, Res + "UpperBody.mask");
            return m;
        }

        static AnimatorController BuildAnimator()
        {
            LoadClips(Art + "Anim/UAL1_Standard.fbx");
            LoadClips(Art + "Anim/UAL2_Standard.fbx");
            Debug.Log("AYAZ clips: " + string.Join(", ", clips.Keys.OrderBy(k => k)));
            var ctrl = AnimatorController.CreateAnimatorControllerAtPath(Res + "Ayaz.controller");
            ctrl.AddParameter("Speed", AnimatorControllerParameterType.Float);
            ctrl.AddParameter("Dead", AnimatorControllerParameterType.Bool);
            ctrl.AddParameter("Crouch", AnimatorControllerParameterType.Bool);
            ctrl.AddParameter("Fire", AnimatorControllerParameterType.Trigger);
            ctrl.AddParameter("Reload", AnimatorControllerParameterType.Trigger);
            ctrl.AddParameter("Dive", AnimatorControllerParameterType.Trigger);
            ctrl.AddParameter("Aiming", AnimatorControllerParameterType.Bool);
            var sm = ctrl.layers[0].stateMachine;
            var loco = ctrl.CreateBlendTreeInController("Loco", out BlendTree tree, 0);
            tree.blendType = BlendTreeType.Simple1D; tree.blendParameter = "Speed"; tree.useAutomaticThresholds = false;
            tree.AddChild(Clip("Idle_Loop", "Idle"), 0f);
            tree.AddChild(Clip("Walk_Loop", "Walk"), 1.6f);
            tree.AddChild(Clip("Jog_Fwd_Loop", "Jog_Fwd"), 3.6f);
            tree.AddChild(Clip("Sprint_Loop", "Sprint"), 6f);
            sm.defaultState = loco;
            var crouch = sm.AddState("Crouch"); crouch.motion = Clip("Crouch_Idle_Loop", "Crouch_Idle");
            var t1 = loco.AddTransition(crouch); t1.AddCondition(AnimatorConditionMode.If, 0, "Crouch"); t1.duration = 0.15f; t1.hasExitTime = false;
            var t2 = crouch.AddTransition(loco); t2.AddCondition(AnimatorConditionMode.IfNot, 0, "Crouch"); t2.duration = 0.15f; t2.hasExitTime = false;
            var dive = sm.AddState("Dive"); dive.motion = Clip("Roll", "Dive");
            var td = sm.AddAnyStateTransition(dive); td.AddCondition(AnimatorConditionMode.If, 0, "Dive"); td.duration = 0.08f; td.canTransitionToSelf = false;
            var tdb = dive.AddTransition(loco); tdb.hasExitTime = true; tdb.exitTime = 0.9f; tdb.duration = 0.15f;
            var death = sm.AddState("Death"); death.motion = Clip("Death01", "Death");
            var tx = sm.AddAnyStateTransition(death); tx.AddCondition(AnimatorConditionMode.If, 0, "Dead"); tx.duration = 0.1f; tx.canTransitionToSelf = false;

            ctrl.AddLayer("Aim");
            var layers = ctrl.layers;
            layers[1].avatarMask = UpperMask();
            layers[1].defaultWeight = 1f;
            layers[1].blendingMode = AnimatorLayerBlendingMode.Override;
            ctrl.layers = layers;
            var asm = ctrl.layers[1].stateMachine;
            var hold = asm.AddState("Hold"); hold.motion = Clip("Pistol_Idle_Loop", "Pistol_Idle");
            var aim = asm.AddState("Aim"); aim.motion = Clip("Pistol_Aim_Neutral", "Pistol_Idle_Loop");
            asm.defaultState = hold;
            var ha = hold.AddTransition(aim); ha.AddCondition(AnimatorConditionMode.If, 0, "Aiming"); ha.duration = 0.12f; ha.hasExitTime = false;
            var ah = aim.AddTransition(hold); ah.AddCondition(AnimatorConditionMode.IfNot, 0, "Aiming"); ah.duration = 0.25f; ah.hasExitTime = false;
            var shoot = asm.AddState("Shoot"); shoot.motion = Clip("Pistol_Shoot");
            var ts = aim.AddTransition(shoot); ts.AddCondition(AnimatorConditionMode.If, 0, "Fire"); ts.duration = 0.02f; ts.hasExitTime = false;
            var tb = shoot.AddTransition(aim); tb.hasExitTime = true; tb.exitTime = 0.6f; tb.duration = 0.08f;
            var rel = asm.AddState("Reload"); rel.motion = Clip("Pistol_Reload");
            var tr = asm.AddAnyStateTransition(rel); tr.AddCondition(AnimatorConditionMode.If, 0, "Reload"); tr.duration = 0.05f; tr.canTransitionToSelf = false;
            var trb = rel.AddTransition(aim); trb.hasExitTime = true; trb.exitTime = 0.95f; trb.duration = 0.1f;
            EditorUtility.SetDirty(ctrl);
            return ctrl;
        }

        // ---------------- characters ----------------
        static Material skinMat, hairMat, eyeMat;
        static Dictionary<string, Material> outfitMats = new Dictionary<string, Material>();

        static Material OutfitMat(string kind, Color tint)
        {
            string key = kind + ColorUtility.ToHtmlStringRGB(tint);
            if (outfitMats.TryGetValue(key, out var m)) return m;
            string tex = kind == "Ranger" ? "T_Ranger" : "T_Peasant";
            m = MakeMat("Outfit_" + key, Art + "Textures/" + tex + "_BaseColor.png", Art + "Textures/" + tex + "_Normal.png", tint, 0.3f);
            outfitMats[key] = m;
            return m;
        }

        static Transform FindDeep(Transform t, string name)
        {
            if (t.name == name) return t;
            foreach (Transform c in t) { var r = FindDeep(c, name); if (r != null) return r; }
            return null;
        }

        // Keep only the head/neck of the base body so it never pokes through clothes.
        static Mesh TrimBody(Mesh src, float keepFrac)
        {
            var b = src.bounds; float cut = b.min.y + b.size.y * keepFrac;
            var v = src.vertices;
            var m = UnityEngine.Object.Instantiate(src);
            for (int s = 0; s < src.subMeshCount; s++)
            {
                var tri = src.GetTriangles(s); var keep = new List<int>();
                for (int i = 0; i < tri.Length; i += 3)
                    if (v[tri[i]].y > cut || v[tri[i + 1]].y > cut || v[tri[i + 2]].y > cut) { keep.Add(tri[i]); keep.Add(tri[i + 1]); keep.Add(tri[i + 2]); }
                m.SetTriangles(keep, s);
            }
            m.name = src.name + "_head";
            return m;
        }

        static void AttachPart(GameObject root, string fbx, Func<string, Material> mat, string[] skipMeshes)
        {
            var src = AssetDatabase.LoadAssetAtPath<GameObject>(Art + "Characters/" + fbx + ".fbx");
            if (src == null) { Debug.LogWarning("AYAZ missing part " + fbx); return; }
            var inst = UnityEngine.Object.Instantiate(src);
            foreach (var smr in inst.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (skipMeshes != null && skipMeshes.Any(s => smr.name.Contains(s))) continue;
                var bones = new Transform[smr.bones.Length];
                bool ok = true;
                for (int i = 0; i < bones.Length; i++)
                {
                    bones[i] = smr.bones[i] == null ? null : FindDeep(root.transform, smr.bones[i].name);
                    if (smr.bones[i] != null && bones[i] == null) ok = false;
                }
                if (!ok) { Debug.LogWarning("AYAZ bone mismatch in " + fbx + "/" + smr.name); continue; }
                var go = new GameObject(smr.name); go.transform.SetParent(root.transform, false);
                var n = go.AddComponent<SkinnedMeshRenderer>();
                n.sharedMesh = smr.sharedMesh; n.bones = bones;
                n.rootBone = smr.rootBone == null ? null : FindDeep(root.transform, smr.rootBone.name);
                var mats = smr.sharedMaterials.Select(x => mat(x == null ? "" : x.name)).ToArray();
                n.sharedMaterials = mats;
                n.updateWhenOffscreen = true;
            }
            UnityEngine.Object.DestroyImmediate(inst);
        }

        static void BuildCharacter(string id, bool female, string outfit, Color outfitTint, string hair, Color hairTint, string brows, bool beard, AnimatorController ctrl)
        {
            var baseFbx = AssetDatabase.LoadAssetAtPath<GameObject>(Art + "Characters/" + (female ? "Superhero_Female_FullBody" : "Superhero_Male_FullBody") + ".fbx");
            var root = (GameObject)UnityEngine.Object.Instantiate(baseFbx);
            root.name = id;
            var anim = root.GetComponent<Animator>();
            if (anim == null) anim = root.AddComponent<Animator>();
            anim.runtimeAnimatorController = ctrl;
            anim.applyRootMotion = false;
            anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            var hairM = new Material(hairMat) { color = hairTint }; hairM.SetColor("_BaseColor", hairTint);
            AssetDatabase.CreateAsset(hairM, Res + "Mats/Hair_" + id + ".mat");
            Material Pick(string n)
            {
                if (n.Contains("Ranger")) return OutfitMat("Ranger", outfitTint);
                if (n.Contains("Peasant")) return OutfitMat("Peasant", outfitTint);
                if (n.Contains("Hair") || n.Contains("Brow")) return hairM;
                if (n.Contains("Eye")) return eyeMat;
                return skinMat;
            }
            // base body: keep head only, re-skin with our materials
            foreach (var smr in root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                var trimmed = TrimBody(smr.sharedMesh, female ? 0.84f : 0.855f);
                AssetDatabase.CreateAsset(trimmed, Res + "Chars/" + id + "_" + smr.name + "_head.asset");
                smr.sharedMesh = trimmed;
                smr.sharedMaterials = smr.sharedMaterials.Select(x => Pick(x == null ? "" : x.name)).ToArray();
                smr.updateWhenOffscreen = true;
            }
            AttachPart(root, outfit, Pick, new[] { "Hood", "Pauldron", "Acc_" });
            if (hair != null) AttachPart(root, hair, Pick, null);
            if (beard) AttachPart(root, "Hair_Beard", Pick, null);
            if (brows != null) AttachPart(root, brows, Pick, null);
            PrefabUtility.SaveAsPrefabAsset(root, Res + "Chars/" + id + ".prefab");
            UnityEngine.Object.DestroyImmediate(root);
        }

        static void BuildCharacters(AnimatorController ctrl)
        {
            Dir(Res + "Chars");
            skinMat = MakeMat("Skin", Art + "Textures/T_Superhero_Male_Dark.png", null, new Color(0.95f, 0.82f, 0.72f), 0.35f);
            hairMat = MakeMat("Hair", Art + "Textures/T_Hair_1_BaseColor.png", null, Color.white, 0.25f);
            eyeMat = MakeMat("Eye", null, null, new Color(0.08f, 0.06f, 0.05f), 0.8f);
            BuildCharacter("ayaz", false, "Male_Peasant", new Color(0.42f, 0.5f, 0.72f), "Hair_SimpleParted", new Color(0.14f, 0.1f, 0.08f), "Eyebrows_Regular", true, ctrl);
            BuildCharacter("thug", false, "Male_Peasant", new Color(0.55f, 0.5f, 0.45f), "Hair_Buzzed", new Color(0.12f, 0.1f, 0.09f), "Eyebrows_Regular", false, ctrl);
            BuildCharacter("heavy", false, "Male_Ranger", new Color(0.5f, 0.42f, 0.36f), "Hair_Buzzed", new Color(0.2f, 0.18f, 0.16f), "Eyebrows_Regular", true, ctrl);
            BuildCharacter("selim", false, "Male_Ranger", new Color(0.5f, 0.45f, 0.38f), "Hair_SimpleParted", new Color(0.4f, 0.38f, 0.36f), "Eyebrows_Regular", true, ctrl);
            // weapons as prefabs with URP material
            var gunMat = MakeMat("Gun", null, null, new Color(0.12f, 0.12f, 0.13f), 0.6f);
            foreach (var w in new[] { "Pistol_1", "Shotgun_1" })
            {
                var src = AssetDatabase.LoadAssetAtPath<GameObject>(Art + "Weapons/" + w + ".fbx");
                if (src == null) continue;
                var g = (GameObject)UnityEngine.Object.Instantiate(src);
                foreach (var r in g.GetComponentsInChildren<Renderer>()) r.sharedMaterials = r.sharedMaterials.Select(_ => gunMat).ToArray();
                PrefabUtility.SaveAsPrefabAsset(g, Res + "Chars/" + w + ".prefab");
                UnityEngine.Object.DestroyImmediate(g);
            }
        }

        // ---------------- scene + build ----------------
        public static void PrepareAll()
        {
            Dir("Assets/Scenes");
            AssetDatabase.Refresh();
            SetupURP();
            SetupVolume();
            SetupEnvMats();
            var ctrl = BuildAnimator();
            BuildCharacters(ctrl);
            AssetDatabase.SaveAssets();

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            new GameObject("Game").AddComponent<Ayaz.Game>();
            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
            PlayerSettings.companyName = "Mr. Anduv!";
            PlayerSettings.productName = "Ayaz";
            PlayerSettings.SetApplicationIdentifier(UnityEditor.Build.NamedBuildTarget.Android, "com.mranduv.ayaz");
            PlayerSettings.SetApplicationIdentifier(UnityEditor.Build.NamedBuildTarget.iOS, "com.mranduv.ayaz");
            PlayerSettings.colorSpace = ColorSpace.Linear;
            AssetDatabase.SaveAssets();
        }

        public static void BuildWebGL()
        {
            PrepareAll();
            PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Disabled;
            PlayerSettings.WebGL.decompressionFallback = false;
            PlayerSettings.WebGL.dataCaching = false;
            PlayerSettings.WebGL.memorySize = 512;
            string path = Arg("-customBuildPath", "build/WebGL/Ayaz");
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { ScenePath },
                locationPathName = path,
                target = BuildTarget.WebGL,
                options = BuildOptions.None
            });
            Debug.Log("AYAZ BUILD RESULT: " + report.summary.result + " size=" + report.summary.totalSize);
            if (report.summary.result != UnityEditor.Build.Reporting.BuildResult.Succeeded)
                EditorApplication.Exit(1);
        }
    }
}
