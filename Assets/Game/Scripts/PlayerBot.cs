using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace Scrunch
{
    /// <summary>Gobb: an upright box robot on two ball wheels. Its front door is its mouth: open to eat, shut to press, open again to toss the block onto its head.</summary>
    public class PlayerBot : MonoBehaviour, IEater
    {
        /// <summary>Seconds of eating before the mouth shuts to press, and how many blocks one press makes.</summary>
        public const float EatTime = 10; const int PerPress = 3;
        const int Rows = 5;
        const float HeadTop = 1.42f, HeadZ = .04f, Shut = .12f, Slam = .74f, Spit = .85f, DoorOpen = 112;
        struct Chunk { public Kind kind; public Vector4 col; public Vector3 slot; public float t; }
        readonly List<Chunk> chunks = new(); readonly Batch[] chunkBatch = new Batch[(int)Kind.Barrel];
        readonly Transform[] balls = new Transform[2]; Transform door, ramL, ramR; int pressN, pressUse; float slam, land, doorK, toolK, openT, twist;
        struct Puck { public float value, t; public Matter matter; public bool flip; public Vector3 pos; }
        readonly List<Puck> pucks = new();
        Transform lean, body, eyes, antenna, funnel, brush, armL, armR, buoy;
        MeshRenderer[] skins;
        MaterialPropertyBlock mpb;
        Batch[] puckBatch; Batch ringBatch;
        Vector3 vel;
        int hopper, combo, tier = -1;
        float hopperValue, pressT = -1, sinceEat = 9, budget, sellT, popT, blink, flash, squash, deadT, regenT, warnT, swirl, goldT;
        readonly List<Matter> matters = new(); Matter pressing; float leak, straining; // one entry per piece in the belly
        readonly GameObject[] tools = new GameObject[TrashField.Layers];
        int tool; float toolPop;
        /// <summary>The tool in the mouth: 0 magnet, 1 vacuum, 2 scrubber. It only collects its own layer.</summary>
        public int Tool => tool;

        public Vector3 Velocity => vel;
        public Vector3 Mouth => body.TransformPoint(new Vector3(0, .5f, .8f));
        bool Pressing => pressT >= 0;
        public float Hp { get; private set; }
        public float MaxHp => Upgrades.Health;
        public bool Dead => deadT > 0;
        public int PuckCount => pucks.Count;
        public int Hopper => hopper;
        /// <summary>How full the belly is, 0 to 1. At 1 it presses.</summary>
        public float Belly => Mathf.Clamp01(eatT / EatTime);
        float eatT;
        /// <summary>How hard Gobb is pushing, 0 to 1. Rises steeply with the first pieces: a mound of HeavyPile already gives 0.63.</summary>
        public float Load { get; private set; }
        /// <summary>Share of his speed left with a heavy mound in front, with a full stack on the head, and at the very worst.</summary>
        const float PushSpeed = .25f, StackSpeed = .55f, Slowest = .2f, HeavyPile = 14;
        /// <summary>Share of his speed Gobb has now. Both the junk he pushes and the blocks he carries slow him down.</summary>
        public float Pace => Mathf.Max(Slowest, Mathf.Lerp(1, PushSpeed, Load) * Mathf.Lerp(1, StackSpeed, (float)pucks.Count / Upgrades.Cargo));
        public bool Full => pucks.Count >= Upgrades.Cargo;
        public float Overdrive { get; private set; }
        public float OverdriveLeft { get; private set; }
        public int Combo => combo;
        public int KnockOuts { get; private set; }
        public Vector2 Input { get; set; }
        public float Reach => Upgrades.Reach * (OverdriveLeft > 0 ? 1.35f : 1);

        public void Build()
        {
            mpb = new MaterialPropertyBlock();
            Hp = MaxHp; tool = Game.I.Def.firstLayer;
            lean = new GameObject("Lean").transform; lean.SetParent(transform, false);
            body = new GameObject("Body").transform; body.SetParent(lean, false); body.localPosition = new(0, .42f, 0);
            for (int i = 0; i < 2; i++)
                balls[i] = new MeshKit().Ball(Vector3.zero, Vector3.one * .66f, Palette.Ink, 16).Ring(Vector3.zero, .325f, .03f, Palette.Sun).Ring(Vector3.zero, .325f, .03f, Palette.Cream, new(90, 0, 0)).Spawn("Ball wheel", transform, new(i == 0 ? -.42f : .42f, .33f, -.04f)).transform;
            if (Game.I.Def.water)
            {
                var f = new MeshKit(); for (int i = -1; i <= 1; i += 2) f.Box(new(i * .8f, 0, 0), new(.32f, .32f, 1.5f), Palette.White, default, .3f).Box(new(i * .8f, 0, .42f), new(.33f, .33f, .26f), Palette.Rose, default, .3f).Box(new(i * .8f, 0, -.42f), new(.33f, .33f, .26f), Palette.Rose, default, .3f);
                buoy = f.Spawn("Floats", transform, new(0, .16f, 0)).transform;
            }
            Dress();
            Upgrades.Changed += OnUpgrade;
            puckBatch = Blocks.Batches(); BuildCap();
            for (int i = 0; i < chunkBatch.Length; i++) chunkBatch[i] = new Batch(Game.I.field.MeshOf((Kind)i));
            ringBatch = new Batch(new MeshKit().Ring(Vector3.zero, 1, .012f, Color.white.A(.5f), default, 48, 4).Build("Reach ring"), false);
        }
        void OnDestroy() => Upgrades.Changed -= OnUpgrade;

        // The end of the stack: a striped lid with a warning light on the last block, and a FULL sign over it.
        Transform lid, lamp, sign; bool capped, toldFull; float capT;
        void BuildCap()
        {
            var k = new MeshKit().Box(new(0, .05f, 0), new(.8f, .1f, .64f), Palette.Rose, default, .12f);
            for (int s = -1; s <= 1; s += 2) for (int i = -1; i <= 1; i++) k.Box(new(i * .26f, .05f, s * .315f), new(.11f, .102f, .03f), Palette.White, default, .03f);
            lid = k.Cyl(new(0, .13f, 0), .15f, .13f, .07f, Palette.Ink, default, 14).Spawn("Stack end", null).transform;
            lamp = new MeshKit().Ball(new(0, .06f, 0), new(.24f, .26f, .24f), Palette.Sun.A(.15f), 14).Spawn("Lamp", lid, new(0, .16f, 0)).transform;
            var t = new GameObject("Full sign").AddComponent<TextMeshPro>(); sign = t.transform;
            t.text = "FULL!"; t.color = Palette.Rose; t.alignment = TextAlignmentOptions.Center; t.fontStyle = FontStyles.Bold; t.fontSize = 6.5f; t.rectTransform.sizeDelta = new(8, 2); t.fontSharedMaterial = Game.I.textOutline; t.sortingOrder = 11;
            lid.gameObject.SetActive(false); sign.gameObject.SetActive(false);
        }
        void DrawCap(float dt)
        {
            bool show = Full && !Dead && pucks.Count > 0 && pucks[^1].t >= 1;
            if (show != capped)
            {
                capped = show; capT = 0; lid.gameObject.SetActive(show); sign.gameObject.SetActive(show);
                if (show)
                {
                    Game.I.sfx.Play("clank", .8f, .7f); Game.I.sfx.Play("deny", .6f, 1.2f); Game.I.fx.Sparks(pucks[^1].pos + Vector3.up * .2f, Palette.Rose, 12); Game.I.fx.Shake(.2f); land = 1;
                    if (!toldFull) { toldFull = true; Game.I.ui.Banner("STACK FULL!", "Sell the blocks at the base", Palette.Rose); }
                }
            }
            if (!show) return;
            capT += dt; float s = transform.localScale.x, drop = Mathf.Clamp01(capT / .22f);
            Vector3 top = pucks[^1].pos + body.up * (Blocks.Height * s);
            lid.SetPositionAndRotation(top + Vector3.up * ((1 - drop * drop) * 1.4f), body.rotation); lid.localScale = Vector3.one * s;
            lamp.localScale = Vector3.one * (1 + .3f * Mathf.Max(0, Mathf.Sin(Time.time * 9)));
            sign.SetPositionAndRotation(top + Vector3.up * (.85f + Mathf.Sin(Time.time * 5) * .08f), Camera.main.transform.rotation);
            sign.localScale = Vector3.one * (Ease.OutBack(capT / .3f) * (1 + Mathf.Sin(Time.time * 9) * .06f));
        }
        void OnUpgrade()
        {
            if (Upgrades.Tier != tier) { Dress(); Game.I.fx.Confetti(transform.position + Vector3.up); Game.I.sfx.Play("sting"); Game.I.ui.Banner("EVOLVED!", "Body mark " + (tier + 1), Palette.Sun); }
            Hp = Mathf.Min(MaxHp, Hp + MaxHp * .25f);
            squash = 1;
        }

        static readonly Color[] Shell = { Palette.Coral, Palette.Sky, Palette.Grape, Palette.Mint, Palette.Rose };
        void Dress()
        {
            tier = Upgrades.Tier;
            for (int i = body.childCount - 1; i >= 0; i--) { body.GetChild(i).gameObject.SetActive(false); Destroy(body.GetChild(i).gameObject); }
            Color s = Shell[tier], dk = s * .75f; dk.a = 1;
            // An upright box with a hollow belly. Only the front opens.
            var k = new MeshKit().Box(new(0, .06f, 0), new(1.12f, .14f, 1f), dk)
                .Box(new(.51f, .48f, 0), new(.12f, .86f, 1f), s).Box(new(-.51f, .48f, 0), new(.12f, .86f, 1f), s)
                .Box(new(0, .48f, -.45f), new(1.12f, .86f, .12f), s).Box(new(0, .48f, -.37f), new(.92f, .74f, .06f), Palette.InkSoft, default, .02f)
                .Box(new(0, .15f, .04f), new(.92f, .05f, .84f), Palette.Ink, default, .02f)
                .Box(new(0, .89f, 0), new(1.14f, .14f, 1.02f), s, default, .1f).Box(new(0, .84f, .44f), new(.9f, .08f, .12f), Palette.Ink, default, .02f)
                .Box(new(0, .62f, -.52f), new(.6f, .08f, .04f), dk).Box(new(0, .48f, -.52f), new(.6f, .08f, .04f), dk).Box(new(0, .34f, -.52f), new(.6f, .08f, .04f), dk)
                .Cyl(new(0, .99f, HeadZ), .2f, .16f, .12f, Palette.SteelDark)
                .Box(new(0, 1.19f, HeadZ), new(.94f, .34f, .6f), s, default, .16f)
                .Box(new(0, 1.19f, HeadZ + .29f), new(.8f, .25f, .06f), Palette.Ink, default, .1f)
                .Box(new(0, HeadTop - .04f, HeadZ), new(.8f, .07f, .62f), Palette.Cream);
            for (int i = 0; i < 5; i++) k.Box(new((i - 2) * .17f, .78f, .47f), new(.12f, .1f, .07f), Palette.White, default, .06f);
            if (tier >= 1) k.Box(new(0, .1f, -.5f), new(1.2f, .16f, .1f), Palette.SteelDark);
            if (tier >= 2) k.Cyl(new(.36f, 1f, -.42f), .07f, .09f, .4f, Palette.Steel, default, 9, Palette.Ink).Cyl(new(-.36f, 1f, -.42f), .07f, .09f, .4f, Palette.Steel, default, 9, Palette.Ink);
            if (tier >= 3) k.Box(new(.5f, 1.19f, HeadZ), new(.1f, .22f, .3f), Palette.Rose).Box(new(-.5f, 1.19f, HeadZ), new(.1f, .22f, .3f), Palette.Rose);
            if (tier >= 4) for (int i = -1; i <= 1; i += 2) k.Box(new(i * .5f, .92f, .1f), new(.16f, .16f, .6f), Palette.White.A(.5f));
            // Drain holes in the sides, where the press squeezes dust and water out.
            for (int i = -1; i <= 1; i += 2) k.Cyl(new(i * .565f, .55f, .2f), .045f, .045f, .02f, Palette.Ink, new(0, 0, 90), 10).Cyl(new(i * .565f, .4f, .32f), .045f, .045f, .02f, Palette.Ink, new(0, 0, 90), 10);
            k.Spawn("Shell", body);
            // The lower jaw: hinged at the floor of the belly, teeth along its lip.
            var j = new MeshKit().Box(new(0, .31f, 0), new(.9f, .6f, .09f), Palette.Cream, default, .08f).Box(new(0, .31f, -.045f), new(.78f, .5f, .03f), Palette.InkSoft, default, .02f)
                .Box(new(0, .32f, .05f), new(.6f, .07f, .03f), dk).Box(new(0, .43f, .05f), new(.6f, .07f, .03f), dk);
            for (int i = 0; i < 4; i++) j.Box(new((i - 1.5f) * .19f, .62f, 0), new(.13f, .11f, .08f), Palette.White, default, .06f);
            for (int i = -1; i <= 1; i++) j.Cyl(new(i * .3f, .18f, .055f), .04f, .04f, .03f, Palette.Ink, new(90, 0, 0), 10);
            door = j.Spawn("Mouth", body, new(0, .12f, .47f)).transform;
            // Striped press plates that drive into both sides while the mouth is shut.
            Transform Ram(int side)
            {
                var m = new MeshKit().Cyl(new(side * -.1f, 0, 0), .09f, .09f, .24f, Palette.Steel, new(0, 0, 90), 9).Box(Vector3.zero, new(.09f, .42f, .46f), Palette.Sun, default, .06f);
                for (int i = -1; i <= 1; i++) m.Box(new(side * .01f, 0, i * .15f), new(.09f, .43f, .06f), Palette.Ink, default, .02f);
                return m.Spawn("Press plate", body, new(side * .7f, .36f, -.14f)).transform;
            }
            ramL = Ram(-1); ramR = Ram(1);
            eyes = new MeshKit().Box(new(.2f, 0, 0), new(.17f, .17f, .05f), Palette.Lime.A(0)).Box(new(-.2f, 0, 0), new(.17f, .17f, .05f), Palette.Lime.A(0)).Spawn("Eyes", body, new(0, 1.19f, HeadZ + .32f)).transform;
            funnel = new GameObject("Tool").transform; funnel.SetParent(body, false);
            for (int i = 0; i < tools.Length; i++) { tools[i] = Tools.Make(i, funnel, out var b); if (b) brush = b; }
            for (int i = 0; i < tools.Length; i++) tools[i].SetActive(i == tool);
            antenna = new MeshKit().Cyl(new(0, .14f, 0), .02f, .015f, .28f, Palette.Ink, default, 6).Ball(new(0, .32f, 0), Vector3.one * .13f, Palette.Sun.A(.4f), 9).Spawn("Antenna", body, new(.36f, HeadTop - .06f, -.2f)).transform;
            // Stubby arms with mitts.
            Transform Arm(float x) => new MeshKit().Ball(Vector3.zero, Vector3.one * .24f, Palette.Ink, 10).Cyl(new(0, 0, .2f), .07f, .09f, .3f, Palette.Steel, new(90, 0, 0), 9)
                .Box(new(0, 0, .4f), new(.2f, .2f, .16f), s).Box(new(.07f, 0, .52f), new(.06f, .16f, .14f), Palette.Sun).Box(new(-.07f, 0, .52f), new(.06f, .16f, .14f), Palette.Sun).Spawn("Arm", body, new(x, .72f, .08f)).transform;
            armL = Arm(-.66f); armR = Arm(.66f);
            skins = body.GetComponentsInChildren<MeshRenderer>(true);
            transform.localScale = Vector3.one * (1.24f + tier * .04f);
        }

        public void SetTool(int t) { tool = t; toolPop = 1; squash = 1; openT = 1.6f; for (int i = 0; i < tools.Length; i++) tools[i].SetActive(i == t); }

        public void Eat(Kind kind, float value, Vector4 col, bool golden)
        {
            if (chunks.Count < 6 + 38 * Belly) chunks.Add(new Chunk { kind = kind, col = col, slot = new Vector3(Random.Range(-.33f, .33f), Random.value, Random.value) });
            hopper++; hopperValue += value; matters.Add(Blocks.Of(kind));
            sinceEat = 0; combo++;
            squash = Mathf.Min(1, squash + .12f);
            Save.D.crushed++;
            if (OverdriveLeft <= 0 && Game.I.State == State.Playing) { Overdrive += 1f / (530 + 75 * Upgrades.L(Up.Tools)); if (Overdrive >= 1) { Overdrive = 0; OverdriveLeft = 7; Game.I.sfx.Play("sting", .8f, 1.2f); Game.I.fx.Text(transform.position + Vector3.up * 2.4f, "OVERDRIVE!", Palette.Lime, 1.5f); Game.I.fx.Shake(.4f); } }
            if (popT <= 0)
            {
                popT = .042f;
                int[] pent = { 0, 2, 4, 7, 9 };
                int n = Mathf.Min(combo / 4, 14);
                Game.I.sfx.Play(tool == 0 ? "tink" : tool == 2 ? "slurp" : "pop", tool == 0 ? .42f : .55f, Mathf.Pow(2, (pent[n % 5] + 12 * (n / 5)) / 12f) * Random.Range(.98f, 1.02f));
            }
            if (golden) { Game.I.sfx.Play("coin", 1, 1.3f); Game.I.fx.Sparks(Mouth, Palette.Sun, 16); if (goldT <= 0) { goldT = 1; Game.I.fx.Text(transform.position + Vector3.up * 2, "GOLD!", Palette.Sun, 1.4f); } }
        }

        void Update()
        {
            var g = Game.I;
            float dt = Time.deltaTime;
            popT -= dt; goldT -= dt; sinceEat += dt; warnT -= dt; swirl += dt;
            squash = Mathf.Max(0, squash - dt * 4);
            flash = Mathf.Max(0, flash - dt * 6);
            if (OverdriveLeft > 0) OverdriveLeft -= dt;
            if (sinceEat > .7f) combo = 0;
            if (deadT > 0) { deadT -= dt; if (deadT <= 0) Revive(); else { DrawPucks(dt); return; } }

            bool live = g.State == State.Playing || g.State == State.Finishing;
            // Movement
            Vector3 want = live ? new Vector3(Input.x, 0, Input.y) * Upgrades.Speed * (OverdriveLeft > 0 ? 1.2f : 1) * Pace : Vector3.zero;
            // All his strength goes into the press: he can roll over clear ground, but junk in the way stops him until it is done.
            if (Pressing && g.State == State.Playing && want.sqrMagnitude > .01f && g.field.InTheWay(transform.position, want.normalized)) want = vel = Vector3.zero;
            vel = Vector3.MoveTowards(vel, want, dt * (g.Def.water ? 22 : 38));
            Vector3 p = transform.position + vel * dt;
            float lim = g.Half - 1.25f;
            p.x = Mathf.Clamp(p.x, -lim, lim); p.z = Mathf.Clamp(p.z, -lim, lim);
            p = g.depot.Push(p);
            p.y = Mathf.Lerp(p.y, g.depot.Contains(p) ? 0 : g.field.Floor(p) * .8f, 1 - Mathf.Exp(-dt * 7)); // rides up over the grey junk
            transform.position = p;
            if (want.sqrMagnitude > .1f) transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(want), dt * 720);
            foreach (var b in balls) b.Rotate(Vector3.Cross(Vector3.up, vel) * dt * (130 + 190 * Load), Space.World); // wheels slip under load
            slam = Mathf.Max(0, slam - dt * 5); land = Mathf.Max(0, land - dt * 6);
            if (vel.sqrMagnitude > 9 && Random.value < dt * 14) g.fx.Dust(p + Vector3.up * .1f, g.Def.water ? Palette.White : g.Theme.Rim, 1);

            // Suction
            if (sinceEat < .25f && !Pressing) eatT += dt; // only time spent really eating counts
            bool room = Belly < 1 && !Pressing;
            bool sucking = false;
            if (g.State == State.Playing)
            {
                float od = (OverdriveLeft > 0 ? 2.5f : 1) * (tool == 2 ? 2 : 1); // the brush eats twice as fast
                budget = room ? Mathf.Min(budget + Upgrades.Rate * od * dt, 6 + Upgrades.Rate * .1f) : 0;
                float before = budget;
                int n = g.field.Suck(this, p + transform.forward * Reach * .4f, Reach, ref budget, Upgrades.Power * od, tool);
                sucking = n > 0 || sinceEat < .25f;
                if (tool == 2)
                {
                    // The brush wipes the slime itself, not just the lumps in it.
                    Vector3 b = p + transform.forward * 1.2f; float wide = Mathf.Max(1, Reach * (Pressing ? .2f : .3f)); // at least as wide as Gobb
                    if (g.ground.At(b + transform.forward * wide * .5f) < .5f && vel.sqrMagnitude > 1)
                    {
                        sucking = true;
                        if (Random.value < dt * 45) g.fx.Dust(b + transform.right * Random.Range(-wide, wide) + Vector3.up * .15f, Random.value < .5f ? Palette.White : Palette.Mint, 1);
                    }
                    g.ground.Paint(b, wide);
                }
                if (sucking && !Pressing) openT = .45f;
                if (Full && Belly >= 1 && warnT <= 0 && g.field.Nearest(p, out Vector3 near) && (near - p).sqrMagnitude < 6) { warnT = 1.6f; g.sfx.Play("deny", .5f); }
                if (sucking && !Pressing && Random.value < dt * 40) g.fx.Swirl(p + Quaternion.Euler(0, Random.value * 360, 0) * Vector3.forward * Reach * .8f, Mouth, OverdriveLeft > 0 ? Palette.Lime : tool == 0 ? Palette.Sky : tool == 2 ? Palette.Mint : Palette.White);
            }
            float drag = g.State == State.Playing ? 1 - Mathf.Exp(-g.field.Pile / HeavyPile) : 0;
            Load = Mathf.MoveTowards(Load, drag, dt * (drag > Load ? 7 : 2.5f));
            if (Load > .3f && vel.sqrMagnitude > 1 && Random.value < dt * 30 * Load) g.fx.Dust(p - transform.forward * .5f + transform.right * Random.Range(-.6f, .6f) + Vector3.up * .1f, g.Def.water ? Palette.White : g.Theme.Rim, 1);
            g.sfx.Suction(live ? (sucking ? 1 : .25f) : 0, (OverdriveLeft > 0 ? 1.35f : 1 + Mathf.Min(combo, 60) * .004f) * (tool == 0 ? .6f : tool == 2 ? 1.25f : 1) * (1 - .3f * Load));

            Press(dt);
            Sell(dt);
            Arms(dt);
            if (g.depot.Contains(p)) Hp = Mathf.Min(MaxHp, Hp + MaxHp * .4f * dt); // the base is safe and repairs quickly
            if (regenT > 0) regenT -= dt; else Hp = Mathf.Min(MaxHp, Hp + MaxHp * .12f * dt);

            // Body language
            float idle = Mathf.Sin(Time.time * 3.1f) * .02f, move = vel.magnitude / 6;
            Vector3 lv = transform.InverseTransformDirection(vel);
            lean.localRotation = Quaternion.Slerp(lean.localRotation, Quaternion.Euler(lv.z * 2.4f + Load * move * 14, 0, -lv.x * 3 + Mathf.Sin(Time.time * 13) * move * 3 + Mathf.Sin(Time.time * 47) * Load * 1.6f), dt * 10);
            openT -= dt;
            bool open = Pressing ? pressT > Slam + .03f : openT > 0 && Belly < 1;
            float was = doorK; doorK = Mathf.MoveTowards(doorK, open ? 1 : 0, dt * (open ? 8 : 11));
            if (was > 0 && doorK == 0) { g.sfx.Play("clack", .7f, .55f); squash = Mathf.Max(squash, .6f); }
            toolK = Mathf.MoveTowards(toolK, Pressing ? 0 : doorK, dt * 9);
            float swing = Mathf.SmoothStep(0, 1, doorK), reachOut = Mathf.SmoothStep(0, 1, toolK), chew = sucking && !Pressing ? Mathf.Sin(Time.time * 26) * 5 * swing : 0;
            door.localRotation = Quaternion.Euler(DoorOpen * swing + chew, 0, 0);
            funnel.localPosition = new Vector3(0, .5f, Mathf.Lerp(-.25f, .42f, reachOut));
            // Three heaves and a slam: the box shrinks under the strain, trembles, slips and bounces back, then tries harder.
            float push = 0, effort = 0, hop = 0, tilt = 0;
            if (Pressing && pressT > Shut && pressT < Slam) push = Heave((pressT - Shut) / (Slam - Shut), out effort, out hop, out tilt);
            else if (Pressing && pressT >= Slam)
            {
                float since = pressT - Slam; push = Mathf.Clamp01(1 - since / .07f);
                if (since > .07f) hop = Mathf.Exp(-(since - .07f) * 13) * Mathf.Sin((since - .07f) * 48); // springs back like jelly
            }
            straining = effort;
            ramL.localPosition = new Vector3(-.7f + push * .13f, .36f, -.14f); ramR.localPosition = new Vector3(.7f - push * .13f, .36f, -.14f);
            // Turns its face to the camera to press, so the chomp is never hidden behind its back.
            twist = Mathf.MoveTowards(twist, Pressing && pressT < .95f ? 1 : 0, dt * 6);
            body.localRotation = Quaternion.Slerp(Quaternion.identity, Quaternion.Inverse(transform.rotation) * Quaternion.Euler(0, 180, 0), Mathf.SmoothStep(0, 1, twist))
                * Quaternion.Euler(effort * 4, Mathf.Sin(Time.time * 41) * effort * 1.6f, tilt * 5 + Mathf.Sin(Time.time * 53) * effort * 1.4f);
            body.localPosition = new Vector3(Mathf.Sin(Time.time * 61) * effort * .012f, .42f + Mathf.Max(0, hop) * .16f, 0);
            float sq = squash * .05f * Mathf.Sin(Time.time * 45), strain = Mathf.Max(effort, push * .4f) * Mathf.Sin(Time.time * 60) * .018f, small = 1 - push * .15f;
            body.localScale = new Vector3(small + sq * .6f + strain + push * .07f - hop * .06f, small + idle - sq - strain - push * .22f + hop * .12f + land * .03f, small + sq * .4f + push * .05f - hop * .05f);
            Squish(push, dt);
            antenna.localRotation = Quaternion.Euler(-lv.z * 4 + Mathf.Sin(Time.time * 9) * (2 + move * 6), 0, lv.x * 4);
            blink -= dt; if (blink < -3) blink = .12f;
            eyes.localScale = new Vector3(1, Pressing && pressT < Slam + .1f ? Mathf.Lerp(hop > .3f ? 1.15f : .5f, .16f, Mathf.Max(effort, push)) : blink > 0 ? .1f : 1, 1);
            toolPop = Mathf.Max(0, toolPop - dt * 1.8f);
            brush.Rotate(dt * (sucking ? 1100 : 260), 0, 0);
            funnel.localScale = Vector3.one * Mathf.Max(.01f, reachOut) * (1 + Mathf.Sin(toolPop * Mathf.PI) * .7f + (sucking ? .08f + Mathf.Sin(Time.time * 50) * .06f : 0));
            if (buoy) buoy.localPosition = new Vector3(0, .16f + Mathf.Sin(Time.time * 2.4f) * .04f, 0);
            Tint();
            DrawPucks(dt);
            Vector4 rc = OverdriveLeft > 0 ? Palette.Lime.Lin() : room ? (tool == 0 ? Palette.Sky : tool == 2 ? Palette.Mint : Palette.White).Lin() * .6f : Palette.Rose.Lin();
            rc.w = 1;
            if (g.State == State.Playing) { ringBatch.Add(Matrix4x4.TRS(p + transform.forward * Reach * .4f + Vector3.up * .06f, Quaternion.Euler(0, swirl * 60, 0), new Vector3(Reach, 1, Reach)), rc); ringBatch.Flush(); }
        }

        void Tint()
        {
            mpb.SetVector("_BaseColor", new Vector4(1, 1, 1, 1 + flash * .8f));
            foreach (var s in skins) if (s) s.SetPropertyBlock(mpb);
        }

        void Press(float dt)
        {
            int room = Upgrades.Cargo - pucks.Count;
            if (pressT < 0)
            {
                // Shuts after a full meal, once the last pieces have flown in, and only if there is room for the blocks.
                if (room <= 0 || hopper == 0 || Belly < 1 || sinceEat < .12f) return;
                pressT = 0; eatT = 0; pressUse = hopper;
                pressing = Mostly(0, pressUse);
                Game.I.sfx.Play("hiss", .5f, Random.Range(.95f, 1.05f));
            }
            float was = pressT;
            pressT += dt / (Upgrades.PressTime * (OverdriveLeft > 0 ? .7f : 1));
            Vector3 front = body.TransformPoint(new Vector3(0, .45f, .6f));
            for (int i = 0; i < 3; i++)
            {
                float beat = Shut + (Slam - Shut) * (.06f + i) / 3;
                if (was < beat && pressT >= beat) { Game.I.sfx.Play("crunch", .5f, .72f + i * .14f); if (pressing != Matter.Plastic) Game.I.sfx.Play(pressing == Matter.Iron ? "clank" : "slurp", pressing == Matter.Iron ? .4f : .6f, .55f + i * .1f); }
            }
            if (was < Slam && pressT >= Slam)
            {
                pressN = Mathf.Min(pressUse, chunks.Count); chunks.RemoveRange(0, pressN);
                slam = 1;
                Game.I.sfx.Play("crunch", .9f, Random.Range(.92f, 1.1f)); Game.I.sfx.Play("thud", .5f, 1.3f);
                Game.I.fx.Sparks(front, Blocks.Tint[(int)pressing], 8); Game.I.fx.Shake(.16f);
            }
            if (was < Spit && pressT >= Spit)
            {
                int used = Mathf.Min(pressUse, hopper), made = Mathf.Clamp(PerPress, 1, Mathf.Max(1, room));
                float val = hopperValue * used / Mathf.Max(1, hopper);
                hopper -= used; hopperValue -= val;
                for (int i = 0; i < made; i++) pucks.Add(new Puck { value = val / made, matter = Mostly(i * used / made, (i + 1) * used / made), flip = pucks.Count % 2 == 1, t = -.3f - i * .16f });
                matters.RemoveRange(0, used);
                Game.I.sfx.Play("pop", .7f, .6f); Game.I.fx.Dust(front, Palette.White, 5);
                Game.I.OnPuck();
            }
            if (pressT >= 1) pressT = -1;
        }

        /// <summary>How far in the plates are during the struggle (0 to 1). Each heave digs in, trembles against the load, then slips and hops.</summary>
        static float Heave(float u, out float effort, out float hop, out float tilt)
        {
            float x = Mathf.Clamp01(u) * 3; int i = Mathf.Min(2, (int)x); float f = x - i;
            float from = i * .2f, deep = .5f + i * .2f, rest = i == 2 ? .1f : (i + 1) * .2f; // it never quite springs back, until it winds up for the slam
            effort = 0; hop = 0; tilt = 0; float side = i % 2 == 0 ? 1 : -1;
            if (f < .22f) { float k = Ease.OutCubic(f / .22f); effort = k * .6f; tilt = side * k; return Mathf.Lerp(from, deep, k); }
            if (f < .74f) { float k = (f - .22f) / .52f; effort = .6f + .4f * k; tilt = side; return deep + k * .08f; }
            float r = (f - .74f) / .26f; hop = Mathf.Sin(r * Mathf.PI); tilt = side * (1 - r);
            return Mathf.Lerp(deep + .08f, rest, Ease.OutCubic(r));
        }

        /// <summary>What most of the pieces in this part of the belly are made of.</summary>
        Matter Mostly(int from, int to)
        {
            int iron = 0, plastic = 0, sludge = 0;
            for (int i = from; i < to; i++) { if (matters[i] == Matter.Iron) iron++; else if (matters[i] == Matter.Plastic) plastic++; else sludge++; }
            return iron >= plastic && iron >= sludge ? Matter.Iron : plastic >= sludge ? Matter.Plastic : Matter.Sludge;
        }

        // Where the box leaks, in body space: position, then the way it shoots out.
        static readonly Vector3[] Leaks =
        {
            new(-.3f, .3f, .54f), new(-.3f, .1f, 1), new(0, .3f, .54f), new(0, .1f, 1), new(.3f, .3f, .54f), new(.3f, .1f, 1), // drain holes in the jaw
            new(-.47f, .7f, .52f), new(-.7f, .5f, .8f), new(.47f, .7f, .52f), new(.7f, .5f, .8f), // corners of the mouth
            new(-.59f, .55f, .2f), new(-1, .35f, .2f), new(.59f, .55f, .2f), new(1, .35f, .2f), new(-.59f, .4f, .32f), new(-1, .2f, .1f), new(.59f, .4f, .32f), new(1, .2f, .1f), // drain holes in the sides
            new(-.4f, .97f, .4f), new(-.4f, 1, .5f), new(.4f, .97f, .4f), new(.4f, 1, .5f), // under the lid
        };
        /// <summary>What the press squeezes out through the holes and seams of the box: iron dust, ordinary dust, or water from sludge. Harder the deeper the plates go.</summary>
        void Squish(float push, float dt)
        {
            if (push < .12f) { leak = 0; return; }
            var fx = Game.I.fx;
            for (leak += dt * push * (pressing == Matter.Sludge ? 650 : pressing == Matter.Iron ? 900 : 260); leak >= 1; leak--)
            {
                int i = Random.Range(0, Leaks.Length / 2) * 2;
                Vector3 at = body.TransformPoint(Leaks[i]), dir = body.TransformDirection(Leaks[i + 1].normalized + Random.insideUnitSphere * .16f);
                Vector3 v = dir * (Random.Range(1.8f, 3.4f) * (.45f + push)) + vel * .6f;
                if (pressing == Matter.Iron) { fx.IronDust(at, v); continue; }
                if (pressing == Matter.Plastic) { fx.Puff(at, v); continue; }
                fx.Water(at, v, .17f);
                // Some of it only wells up and runs down the front.
                if (Random.value < .3f) fx.Water(body.TransformPoint(new Vector3(Random.Range(-.46f, .46f), Random.Range(.35f, .8f), .56f)), Vector3.down * .5f + vel, .1f, .4f);
                if (Random.value < .06f) { Vector3 d = dir; d.y = 0; fx.Ripple(at + d * Random.Range(.5f, 1.2f), Random.Range(.5f, .9f)); }
            }
        }


        /// <summary>The trash piling up in the belly, seen through the open mouth.</summary>
        void DrawBelly(float dt)
        {
            if (Dead) return;
            for (int i = 0; i < chunks.Count; i++)
            {
                Chunk c = chunks[i]; c.t = Mathf.Min(1, c.t + dt * 4.5f); chunks[i] = c;
                Vector3 slot = new Vector3(c.slot.x * .9f, .24f + Mathf.Min(i, 40) / 40f * .4f, Mathf.Lerp(-.26f, .3f, c.slot.z));
                float k = Ease.OutCubic(c.t);
                Vector3 at = Vector3.Lerp(new Vector3(slot.x * .5f, .45f, .85f), slot, k) + Vector3.up * Mathf.Sin(k * Mathf.PI) * .1f;
                chunkBatch[(int)c.kind].Add(body.localToWorldMatrix * Matrix4x4.TRS(at, Quaternion.Euler(c.slot.y * 360, c.slot.x * 700, 0), Vector3.one * .56f), c.col);
            }
            foreach (var b in chunkBatch) b.Flush();
        }

        void Sell(float dt)
        {
            sellT -= dt;
            if (pucks.Count == 0 || sellT > 0 || Dead) return;
            if (!Game.I.depot.Contains(transform.position)) return;
            sellT = Mathf.Max(.03f, .9f / Mathf.Max(8, pucks.Count));
            var pk = pucks[^1]; pucks.RemoveAt(pucks.Count - 1);
            Game.I.depot.Receive(pk.pos, pk.value, pk.matter);
        }

        /// <summary>Value of everything still on board, taken at the end of a level so nothing is wasted.</summary>
        public float CashOut()
        {
            float v = hopperValue; foreach (var p in pucks) v += p.value;
            pucks.Clear(); chunks.Clear(); matters.Clear(); eatT = 0; hopper = 0; hopperValue = 0; pressT = -1;
            return v;
        }

        void Arms(float dt)
        {
            // Arms swing while rolling and brace upward while pressing.
            float sw = Mathf.Sin(Time.time * 9) * Mathf.Min(1, vel.magnitude / 4) * 22, up = Pressing ? -55 + Mathf.Sin(Time.time * 57) * 9 * straining : 38;
            armL.localRotation = Quaternion.Slerp(armL.localRotation, Quaternion.Euler(up + sw, -8, 0), dt * 14); armR.localRotation = Quaternion.Slerp(armR.localRotation, Quaternion.Euler(up - sw, 8, 0), dt * 14);
        }

        /// <summary>Drove into a zombie: rolls over small ones, bounces back off big ones.</summary>
        public void Bump(bool hard) { land = 1; squash = 1; if (hard) vel *= -.5f; else vel *= .85f; }

        public void Hurt(float dmg)
        {
            if (Dead || Game.I.State != State.Playing) return;
            Hp -= dmg; regenT = 3; flash = 1;
            Game.I.fx.Shake(.35f); Game.I.sfx.Play("hurt", .8f, Random.Range(.9f, 1.1f));
            Game.I.fx.Sparks(body.position + Vector3.up * .4f, Palette.Rose, 8);
            if (Hp > 0) return;
            KnockOuts++;
            deadT = 2.5f; vel = Vector3.zero;
            Game.I.fx.Boom(body.position, Palette.Coral, 1.4f); Game.I.sfx.Play("boom");
            Game.I.field.Burst(transform.position, Mathf.Min(40, pucks.Count * 4), 6);
            pucks.RemoveRange(0, pucks.Count / 2);
            foreach (var r in GetComponentsInChildren<Renderer>()) r.enabled = false;
            Game.I.sfx.Suction(0, 1);
            Game.I.ui.Banner("KNOCKED OUT", "Rebuilding at the base", Palette.Rose);
        }

        void Revive()
        {
            Hp = MaxHp; transform.position = Game.I.Home + Vector3.forward * 1.2f;
            foreach (var r in GetComponentsInChildren<Renderer>()) r.enabled = true;
            Game.I.fx.Confetti(transform.position + Vector3.up); squash = 1;
        }

        void DrawPucks(float dt)
        {
            DrawBelly(dt);
            if (Dead) { DrawCap(dt); return; }
            float s = transform.localScale.x;
            for (int i = 0; i < pucks.Count; i++)
            {
                Puck k = pucks[i];
                int col = i / Rows, row = i % Rows;
                Vector3 slot = body.TransformPoint(new Vector3(col % 3 == 0 ? 0 : col % 3 == 1 ? .76f : -.76f, HeadTop + row * (Blocks.Height + .006f), HeadZ - col / 3 * .62f));
                slot -= vel * (row * row * .0018f); // tall stacks sway behind
                Quaternion turn = body.rotation;
                float pop = 1;
                if (k.t < 1)
                {
                    // Slides out of the mouth, then flips up over the face onto the head.
                    k.t = Mathf.Min(1, k.t + dt * 2.3f); float u = Mathf.Max(0, k.t), slide = Mathf.Clamp01((k.t + .3f) / .3f);
                    if (k.t < -.3f) { k.pos = body.TransformPoint(new Vector3(0, .22f, 0)); pucks[i] = k; continue; }
                    Vector3 start = body.TransformPoint(new Vector3(0, .22f, Mathf.Lerp(0, .95f, slide)));
                    k.pos = Vector3.Lerp(start, slot, Mathf.SmoothStep(0, 1, u)) + (Vector3.up * 1.1f + body.forward * .5f) * (Mathf.Sin(u * Mathf.PI) * s);
                    turn *= Quaternion.Euler(-360 * u, 0, 0); pop = 1 + Mathf.Sin(u * Mathf.PI) * .25f;
                    if (k.t >= 1) { Game.I.sfx.Play("clack", .6f, .8f + row * .05f); land = 1; }
                }
                else { k.pos = Vector3.Lerp(k.pos, slot, 1 - Mathf.Exp(-dt * (60 - row * 3))); if (land > 0) pop = 1 + Mathf.Sin(land * Mathf.PI) * .06f; }
                pucks[i] = k;
                puckBatch[(int)k.matter].Add(Matrix4x4.TRS(k.pos, k.flip ? turn * Quaternion.Euler(0, 180, 0) : turn, Vector3.one * s * pop), Vector4.one);
            }
            foreach (var b in puckBatch) b.Flush();
            DrawCap(dt);
        }
    }
}
