using System.IO;
using Unity.Cinemachine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Scrunch.EditorTools
{
    /// <summary>Rebuilds the game scene, materials and any missing level assets. Existing levels are never overwritten.</summary>
    public static class ScrunchSetup
    {
        const string Root = "Assets/Game/";

        [MenuItem("Scrunch/Rebuild Scene")]
        public static void Run()
        {
            Directory.CreateDirectory(Root + "Materials"); Directory.CreateDirectory(Root + "Resources/Levels"); Directory.CreateDirectory(Root + "Scenes");
            AssetDatabase.Refresh();
            var toon = Mat("Toon", "Scrunch/Toon"); toon.enableInstancing = true;
            var ground = Mat("Ground", "Scrunch/Ground"); var part = Mat("Particle", "Scrunch/Particle"); var ring = Mat("Ring", "Scrunch/Particle"); ring.SetFloat("_Soft", 1);
            MakeLevels();

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var camGo = new GameObject("Main Camera") { tag = "MainCamera" }; var cam = camGo.AddComponent<Camera>(); cam.allowHDR = true; cam.farClipPlane = 120; camGo.AddComponent<AudioListener>();
            var data = cam.GetUniversalAdditionalCameraData(); data.renderPostProcessing = true; camGo.AddComponent<CinemachineBrain>();
            var v = new GameObject("Follow Camera").AddComponent<CinemachineCamera>(); var lens = v.Lens; lens.FieldOfView = 46; lens.FarClipPlane = 120; v.Lens = lens;
            var f = v.gameObject.AddComponent<CinemachineFollow>(); f.TrackerSettings.BindingMode = Unity.Cinemachine.TargetTracking.BindingMode.WorldSpace; f.TrackerSettings.PositionDamping = new Vector3(.35f, .35f, .35f); f.FollowOffset = new Vector3(0, 15.5f, -10.5f);
            var li = v.gameObject.AddComponent<CinemachineImpulseListener>(); li.ChannelMask = 1; li.Gain = 1; li.ApplyAfter = CinemachineCore.Stage.Noise;
            var key = new GameObject("Sun").AddComponent<Light>(); key.type = LightType.Directional; key.shadows = LightShadows.Soft;
            var vol = new GameObject("Post Processing").AddComponent<Volume>(); vol.isGlobal = true; vol.sharedProfile = Profile();
            var gameGo = new GameObject("Game"); var src = gameGo.AddComponent<CinemachineImpulseSource>();
            src.ImpulseDefinition = new CinemachineImpulseDefinition { ImpulseChannel = 1, ImpulseShape = CinemachineImpulseDefinition.ImpulseShapes.Bump, ImpulseDuration = .22f, ImpulseType = CinemachineImpulseDefinition.ImpulseTypes.Uniform, DissipationDistance = 100, DissipationRate = .25f, PropagationSpeed = 343, CustomImpulseShape = new AnimationCurve() };
            var g = gameGo.AddComponent<Game>(); g.toon = toon; g.groundMat = ground; g.particle = part; g.ring = ring; g.cam = v; g.impulse = src; g.key = key;
            g.text = FontMat("Text", 0); g.textOutline = FontMat("Text Outline", .26f);
            EditorSceneManager.SaveScene(scene, Root + "Scenes/Scrunch.unity");
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(Root + "Scenes/Scrunch.unity", true) };

            foreach (var guid in AssetDatabase.FindAssets("t:UniversalRenderPipelineAsset"))
            {
                var rp = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(AssetDatabase.GUIDToAssetPath(guid));
                rp.supportsHDR = true; rp.shadowDistance = 42; rp.msaaSampleCount = 4; rp.shadowCascadeCount = 1; EditorUtility.SetDirty(rp);
                var so = new SerializedObject(rp); so.FindProperty("m_MainLightShadowmapResolution").intValue = 2048; so.FindProperty("m_SoftShadowsSupported").boolValue = true; so.FindProperty("m_RenderScale").floatValue = 1; so.ApplyModifiedPropertiesWithoutUndo();
            }
            PlayerSettings.productName = "Scrunch";
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.Portrait;
            PlayerSettings.defaultScreenWidth = 540; PlayerSettings.defaultScreenHeight = 960; PlayerSettings.fullScreenMode = FullScreenMode.Windowed; PlayerSettings.resizableWindow = true;
            AssetDatabase.SaveAssets();
        }

        static Material Mat(string n, string shader)
        {
            string p = Root + "Materials/" + n + ".mat"; var m = AssetDatabase.LoadAssetAtPath<Material>(p);
            if (!m) { m = new Material(Shader.Find(shader)); AssetDatabase.CreateAsset(m, p); }
            EditorUtility.SetDirty(m); return m;
        }
        /// <summary>Text presets: a slightly fattened face, optionally with a thick ink outline.</summary>
        static Material FontMat(string n, float outline)
        {
            string p = Root + "Materials/" + n + ".mat"; var m = AssetDatabase.LoadAssetAtPath<Material>(p);
            if (!m) { m = new Material(TMPro.TMP_Settings.defaultFontAsset.material); AssetDatabase.CreateAsset(m, p); }
            m.SetFloat("_FaceDilate", outline > 0 ? .32f : .12f); m.SetFloat("_OutlineWidth", outline); m.SetColor("_OutlineColor", Palette.Ink);
            if (outline > 0) m.EnableKeyword("OUTLINE_ON");
            EditorUtility.SetDirty(m); return m;
        }
        static VolumeProfile Profile()
        {
            string p = Root + "Materials/Look.asset"; var v = AssetDatabase.LoadAssetAtPath<VolumeProfile>(p);
            if (v) return v;
            v = ScriptableObject.CreateInstance<VolumeProfile>(); AssetDatabase.CreateAsset(v, p);
            T Add<T>() where T : VolumeComponent { var c = v.Add<T>(true); c.name = typeof(T).Name; AssetDatabase.AddObjectToAsset(c, v); return c; }
            Add<Tonemapping>().mode.value = TonemappingMode.Neutral;
            var b = Add<Bloom>(); b.intensity.value = .35f; b.threshold.value = 1.1f; b.scatter.value = .6f;
            var vg = Add<Vignette>(); vg.intensity.value = .2f; vg.color.value = Palette.Ink;
            var ca = Add<ColorAdjustments>(); ca.saturation.value = 10; ca.contrast.value = 8;
            EditorUtility.SetDirty(v); return v;
        }

        static Raid R(float at, int c, int b = 0, int z = 0) => new() { atProgress = at, crabs = c, bruisers = b, zappers = z };
        static void MakeLevels()
        {
            L(1, "Sunny Cove", Place.Earth, false, 9.5f, 660, 0, 4, "Gobb's first day. Eat trash, press pucks, sell them.").firstLayer = 2;
            L(2, "Picnic Park", Place.Earth, false, 11, 1040, 5, 6, "Big junk takes longer. Keep it in the ring until it bursts.", R(.5f, 3)).firstLayer = 1;
            L(3, "Murky Lagoon", Place.Earth, true, 11.5f, 1240, 4, 5, "Pump the sludge out and the water turns blue again.", R(.35f, 4), R(.72f, 6, 0, 2));
            L(4, "Rust Yard", Place.Earth, false, 12.5f, 1610, 14, 8, "Fridges, cars and raiders who think they own them.", R(.3f, 8), R(.65f, 6, 3));
            L(5, "Oil Harbor", Place.Earth, true, 13, 1790, 9, 7, "Baron Clank runs this harbor. Not for long.", R(.3f, 8, 2), R(.68f, 8, 2, 3)).boss = true;
            L(6, "Crater Camp", Place.Moon, false, 13, 1840, 10, 8, "Low gravity, high piles.", R(.3f, 9, 0, 3), R(.65f, 8, 5));
            L(7, "Satellite Graveyard", Place.Moon, false, 14, 2190, 18, 9, "Everything that ever stopped answering landed here.", R(.25f, 9, 3), R(.5f, 8, 2, 6), R(.78f, 12, 3, 2));
            L(8, "Red Dunes", Place.Mars, false, 14.5f, 2480, 14, 12, "First stop on Mars: a very big sandbox.", R(.25f, 11, 3, 2), R(.5f, 9, 5, 3), R(.8f, 15, 3, 3));
            L(9, "Frozen Canal", Place.Mars, true, 14.5f, 2540, 12, 8, "Ancient water under a modern mess.", R(.25f, 12, 3, 3), R(.5f, 11, 5, 5), R(.8f, 15, 5, 5));
            var x = L(10, "Fort Clank", Place.Mars, false, 15.5f, 3030, 20, 13, "The Baron rebuilt himself. Return the favor.", R(.2f, 12, 5, 3), R(.45f, 12, 5, 6), R(.75f, 18, 6, 5)); x.boss = true; x.bossName = "Baron Clank Mk II"; EditorUtility.SetDirty(x);
        }
        static LevelDef L(int n, string t, Place p, bool water, float half, int small, int big, int heaps, string intro, params Raid[] raids)
        {
            string path = Root + $"Resources/Levels/Level {n:00}.asset"; var d = AssetDatabase.LoadAssetAtPath<LevelDef>(path);
            if (d) return d;
            d = ScriptableObject.CreateInstance<LevelDef>(); d.title = t; d.place = p; d.water = water; d.halfSize = half; d.smallTrash = small; d.bigTrash = big; d.heaps = heaps; d.intro = intro; d.raids = raids; d.seed = n * 101;
            AssetDatabase.CreateAsset(d, path); EditorUtility.SetDirty(d); return d;
        }
    }
}
