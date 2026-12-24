using System.Collections;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace Scrunch
{
    public enum State { Title, Playing, Finishing, Paused, Won, Lost }

    /// <summary>Owns the run: builds the level, holds the state, decides win and lose.</summary>
    public class Game : MonoBehaviour
    {
        public static Game I { get; private set; }
        public static int Level => Levels.Prototype > 0 ? Mathf.Min(Save.D.level, Levels.Prototype) : Save.D.level;
        static bool skipTitle;

        [Header("Materials")] public Material toon; public Material groundMat, particle, ring, text, textOutline;
        [Header("Scene")] public CinemachineCamera cam; public CinemachineImpulseSource impulse; public Light key;
        [Header("Rules")] [Tooltip("Share of a layer to clear before the next one unlocks.")] [Range(.8f, 1)] public float cleanGoal = .97f;
        [Tooltip("Longest time away that drones earn for, in hours.")] public float offlineHours = 4;

        [System.NonSerialized] public Fx fx; [System.NonSerialized] public Sfx sfx; [System.NonSerialized] public UI ui;
        [System.NonSerialized] public TrashField field; [System.NonSerialized] public Ground ground; [System.NonSerialized] public PlayerBot player;
        [System.NonSerialized] public Depot depot; [System.NonSerialized] public Raids raids;
        public LevelDef Def { get; private set; }
        public Theme Theme { get; private set; }
        public State State { get; private set; } = State.Title;
        public float Half => Def.halfSize;
        public Vector3 Home => HomeFor(Def);
        public static Vector3 HomeFor(LevelDef d) => new(0, 0, -d.halfSize + 3.2f);
        public bool Cleaned { get; private set; }
        public double EarnedHere { get; private set; }
        public float PlayTime { get; private set; }

        CinemachineFollow follow; State beforePause; float slowT, slowScale = 1, camK; Transform arrow; Vector2 dragFrom; bool dragging; bool winning;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] static void ResetStatics() { skipTitle = false; I = null; }

        void Awake()
        {
            I = this;
            Application.targetFrameRate = 60;
            Def = Levels.Get(Level);
            Theme = Theme.Get(Def.place, Def.water);
            Light();
            T Make<T>(string n) where T : Component { var g = new GameObject(n); return g.AddComponent<T>(); }
            sfx = Make<Sfx>("Sound"); sfx.Build(Theme.MusicPitch);
            fx = Make<Fx>("Effects"); fx.Build(impulse);
            raids = Make<Raids>("Raids");
            ground = Make<Ground>("Ground"); ground.Build(Def, Theme);
            field = Make<TrashField>("Trash"); field.Build(Def, Theme, ground);
            depot = Make<Depot>("Recycler"); depot.transform.position = Home; depot.Build();
            ground.Paint(Home + Vector3.forward, 4.2f);
            player = Make<PlayerBot>("Gobb"); player.transform.position = Home + Vector3.forward * 3.2f; player.transform.rotation = Quaternion.Euler(0, 138, 0); player.Build();
            arrow = new MeshKit().Box(new(0, 0, .1f), new(.16f, .1f, .5f), Palette.Sun.A(.35f)).Cyl(new(0, 0, .52f), .26f, .01f, .36f, Palette.Sun.A(.35f), new(90, 0, 0), 4).Spawn("Guide arrow", null).transform;
            arrow.gameObject.SetActive(false);
            follow = cam.GetComponent<CinemachineFollow>(); cam.Follow = player.transform;
            ui = Make<UI>("UI"); ui.Build();
            Upgrades.Changed += SyncDrones; SyncDrones();
            Services.Start();
        }
        void OnDestroy() { Upgrades.Changed -= SyncDrones; Time.timeScale = 1; }
        void Start()
        {
            PlaceCamera(1000);
            if (skipTitle) Play(); else ui.ShowTitle(OfflinePay());
        }
        int drones;
        void SyncDrones() { while (drones < Upgrades.L(Up.Drones)) { var d = new GameObject("Drone").AddComponent<Drone>(); d.transform.position = Home + new Vector3(drones - 2, 1.7f, 2); d.Build(drones++); } }

        void Light()
        {
            key.color = Theme.Key; key.intensity = 1.25f; key.transform.rotation = Quaternion.Euler(46, -38, 0); key.shadows = LightShadows.Soft; key.shadowStrength = .8f;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = Theme.AmbSky; RenderSettings.ambientEquatorColor = Theme.AmbMid; RenderSettings.ambientGroundColor = Theme.AmbGround;
            RenderSettings.fog = true; RenderSettings.fogMode = FogMode.Linear; RenderSettings.fogColor = Theme.Fog; RenderSettings.fogStartDistance = 26; RenderSettings.fogEndDistance = 75;
            Camera.main.clearFlags = CameraClearFlags.SolidColor; Camera.main.backgroundColor = Theme.Fog;
            DynamicGI.UpdateEnvironment();
        }

        double OfflinePay()
        {
            if (Save.D.lastSeen == 0 || Upgrades.L(Up.Drones) == 0) return 0;
            double min = (System.DateTime.UtcNow - new System.DateTime(Save.D.lastSeen)).TotalMinutes;
            if (min < 3) return 0;
            return System.Math.Round(System.Math.Min(min, offlineHours * 60) * 4 * Upgrades.L(Up.Drones) * Upgrades.Value * Levels.Pay(Level));
        }

        public void Play()
        {
            if (State != State.Title) return;
            State = State.Playing;
            ui.ShowHud(); if (!ui.IntroduceTool(field.Layer)) ui.LevelIntro();
            Services.LevelStart(Level);
        }
        public void Earn(double c) { Save.D.coins += c; EarnedHere += c; if (Save.D.tutorial == 1) Save.D.tutorial = 2; }
        /// <summary>Names of the three sorting layers and the tool each one needs.</summary>
        public static readonly string[] LayerNames = { "IRON", "PLASTIC", "GUNK" }, ToolNames = { "MAGNET", "VACUUM", "SCRUBBER" };
        public static readonly Color[] LayerColors = { Palette.Steel, Palette.Sky, Palette.Mint };
        public void OnLayer(int l)
        {
            player.SetTool(l);
            if (!ui.IntroduceTool(l)) ui.Banner(ToolNames[l] + "!", "Now collect the " + LayerNames[l].ToLower(), LayerColors[l]);
            sfx.Play("sting", .9f, 1 + l * .12f); fx.Shake(.4f); fx.Confetti(player.transform.position + Vector3.up);
        }
        public void OnPuck() { if (Save.D.tutorial == 0 && player.PuckCount >= 4) Save.D.tutorial = 1; }
        public void Pause(bool on)
        {
            if (on && (State == State.Playing || State == State.Finishing)) { beforePause = State; State = State.Paused; }
            else if (!on && State == State.Paused) State = beforePause;
        }
        public void Slow(float scale, float secs) { slowScale = scale; slowT = secs; }

        void Update()
        {
            slowT -= Time.unscaledDeltaTime;
            Time.timeScale = State == State.Paused ? 0 : slowT > 0 ? slowScale : 1;
            if (State == State.Playing)
            {
                PlayTime += Time.deltaTime;
                if (!Cleaned && field.Done && !raids.Active) StartCoroutine(FinishCleaning());
            }
            ReadInput();
            Guide();
        }
        void LateUpdate() => PlaceCamera(Time.unscaledDeltaTime);

        void PlaceCamera(float dt)
        {
            bool title = State == State.Title;
            camK = dt > 10 ? (title ? 0 : 1) : Mathf.MoveTowards(camK, title ? 0 : 1, dt / 1.1f);
            float k = Mathf.SmoothStep(0, 1, camK), a = Time.unscaledTime * .09f, far = 1 + (player.Reach - 2.3f) * .11f + (raids.Boss ? .18f : 0);
            Vector3 close = new Vector3(4.2f + Mathf.Sin(a * 3) * .7f, 2.2f, -3.6f), wide = new Vector3(0, 15.5f, -10.5f) * far;
            follow.FollowOffset = Vector3.Lerp(follow.FollowOffset, Vector3.Lerp(close, wide, k), dt > 10 ? 1 : Mathf.Clamp01(dt * 5));
            Vector3 look = Vector3.Lerp(new Vector3(0, 1.1f, 0), new Vector3(0, 0, .8f), k);
            cam.transform.rotation = Quaternion.LookRotation(look - follow.FollowOffset);
        }

        void ReadInput()
        {
            Vector2 v = Vector2.zero;
            var kb = Keyboard.current;
            if (kb != null)
            {
                if (kb.wKey.isPressed || kb.upArrowKey.isPressed) v.y++; if (kb.sKey.isPressed || kb.downArrowKey.isPressed) v.y--;
                if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) v.x++; if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) v.x--;
                if (kb.escapeKey.wasPressedThisFrame) ui.Back();
            }
            var pad = Gamepad.current;
            if (pad != null) { v += pad.leftStick.ReadValue(); if (pad.startButton.wasPressedThisFrame) ui.Back(); }
            var p = Pointer.current;
            if (p != null)
            {
                Vector2 at = p.position.ReadValue();
                if (p.press.wasPressedThisFrame) { dragging = !ui.Over(at); dragFrom = at; }
                if (!p.press.isPressed) dragging = false;
                if (dragging)
                {
                    float R = Screen.height * .07f; Vector2 d = at - dragFrom;
                    if (d.magnitude > R) dragFrom = at - d.normalized * R; // stick follows the thumb
                    v = Vector2.ClampMagnitude(d / R, 1);
                    if (v.magnitude < .12f) v = Vector2.zero;
                }
            }
            ui.Stick(dragging && State == State.Playing, dragFrom, v);
            if (State == State.Playing || State == State.Finishing) player.Input = Vector2.ClampMagnitude(v, 1);
        }

        void Guide()
        {
            Vector3 to = default; bool show = false; Vector3 p = player.transform.position;
            if (State == State.Playing && !player.Dead)
            {
                var e = raids.Closest(p, 100);
                if (e && (e.transform.position - p).magnitude > 6) { to = e.transform.position; show = true; }
                else if (!e && (player.Full || (Save.D.tutorial == 1 && player.PuckCount > 1))) { to = depot.transform.position; show = (to - p).magnitude > Depot.SellRadius; }
                else if (!e && !Cleaned && field.Nearest(p, out to)) show = (to - p).magnitude > player.Reach + .8f;
            }
            if (arrow.gameObject.activeSelf != show) arrow.gameObject.SetActive(show);
            if (!show) return;
            Vector3 d = to - p; d.y = 0; d.Normalize();
            arrow.position = p + d * (1.7f + Mathf.Sin(Time.time * 7) * .18f) + Vector3.up * .5f; arrow.rotation = Quaternion.LookRotation(d); arrow.localScale = Vector3.one * 1.25f;
        }

        IEnumerator FinishCleaning()
        {
            Cleaned = true; State = State.Finishing;
            field.TakeEverything(player);
            sfx.Play("sting"); fx.Shake(.5f);
            StartCoroutine(ground.CleanWave(player.transform.position, 1.6f));
            ui.Banner("SPOTLESS!", Def.title + " is clean", Palette.Mint);
            for (int i = 0; i < 4; i++) { yield return new WaitForSeconds(.45f); fx.Confetti(player.transform.position + Quaternion.Euler(0, i * 90, 0) * Vector3.forward * 2.5f); }
            yield return new WaitForSeconds(.4f);
            if (Def.boss) { State = State.Playing; raids.StartBoss(); }
            else Win();
        }
        public void BossDown() { if (!winning) StartCoroutine(BossEnd()); }
        IEnumerator BossEnd()
        {
            winning = true; State = State.Finishing;
            Slow(.18f, 1.1f); fx.Shake(1.2f);
            ui.Banner(Def.bossName.ToUpper() + " SCRAPPED", "Help yourself to the parts", Palette.Sun);
            yield return new WaitForSeconds(1.4f);
            field.TakeEverything(player);
            yield return new WaitForSeconds(1.9f);
            Win();
        }

        public int Stars => 1 + (depot.Hp >= depot.MaxHp * .6f ? 1 : 0) + (player.KnockOuts == 0 ? 1 : 0);
        void Win()
        {
            if (State == State.Won) return;
            State = State.Won;
            int done = Level, stars = Stars;
            double bonus = System.Math.Round((50 + 30 * stars + player.CashOut() * Upgrades.Value) * Levels.Pay(done)); Earn(bonus);
            Save.SetStars(done, stars);
            Services.LevelWin(done);
            sfx.Play("sting", 1, 1.12f); sfx.Suction(0, 1);
            if (Save.D.vibrate) Buzz();
            ui.ShowWin(done, stars, EarnedHere);
            Save.D.level = done + 1; Save.Write();
        }
        public void Lose()
        {
            if (State != State.Playing) return;
            State = State.Lost;
            Slow(.25f, .8f); sfx.Play("lose"); sfx.Suction(0, 1);
            if (Save.D.vibrate) Buzz();
            Services.LevelFail(Level); Save.Write();
            ui.ShowLose();
        }
        public static void Buzz()
        {
#if UNITY_IOS || UNITY_ANDROID
            if (!Application.isEditor) Handheld.Vibrate();
#endif
        }
        /// <summary>Loads the current level again; after a win that is the next one.</summary>
        public void Reload(bool title = false) { skipTitle = !title; Save.Write(); ui.FadeOut(() => SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex)); }

        void OnApplicationPause(bool p) { if (p) { Save.Write(); if (ui) ui.AutoPause(); } }
        void OnApplicationQuit() => Save.Write();
    }
}
