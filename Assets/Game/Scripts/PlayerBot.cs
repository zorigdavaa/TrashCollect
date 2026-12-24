using System.Collections.Generic;
using UnityEngine;

namespace Scrunch
{
    /// <summary>Gobb: a square toy-truck robot on four ball wheels. Swallows trash in front, presses it in the open bin behind, and stacks the blocks on its head.</summary>
    public class PlayerBot : MonoBehaviour, IEater
    {
        public const int PerPuck = 20;
        const int Rows = 14;
        const float BinBack = -.96f, BinMid = -.42f, RamRest = .06f, HeadTop = 1.16f, HeadZ = .45f, Slam = .56f;
        struct Chunk { public Kind kind; public Vector4 col; public Vector3 slot; public float t; }
        readonly List<Chunk> chunks = new(); readonly Batch[] chunkBatch = new Batch[(int)Kind.Barrel];
        readonly Transform[] balls = new Transform[4]; Transform ram; int pressN, pressUse; float slam, land;
        struct Puck { public float value, t; public Vector4 col; public Vector3 from, pos; }
        readonly List<Puck> pucks = new();
        Transform lean, body, eyes, antenna, funnel, brush, gunL, gunR, buoy;
        MeshRenderer[] skins;
        MaterialPropertyBlock mpb;
        Batch puckBatch, ringBatch;
        Vector3 vel;
        int hopper, combo, tier = -1;
        float hopperValue, pressT = -1, sinceEat = 9, budget, sellT, fireT, popT, blink, flash, squash, deadT, regenT, warnT, swirl, goldT;
        Vector4 lastCol;
        readonly GameObject[] tools = new GameObject[TrashField.Layers];
        int tool; float toolPop;

        public Vector3 Velocity => vel;
        public Vector3 Mouth => funnel.position;
        public float Hp { get; private set; }
        public float MaxHp => Upgrades.Health;
        public bool Dead => deadT > 0;
        public int PuckCount => pucks.Count;
        public int Hopper => hopper;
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
            body = new GameObject("Body").transform; body.SetParent(lean, false); body.localPosition = new(0, .3f, 0);
            for (int i = 0; i < 4; i++)
                balls[i] = new MeshKit().Ball(Vector3.zero, Vector3.one * .46f, Palette.Ink, 14).Ring(Vector3.zero, .225f, .025f, Palette.Sun).Ring(Vector3.zero, .225f, .025f, Palette.Cream, new(90, 0, 0)).Spawn("Ball wheel", transform, new(i % 2 == 0 ? -.44f : .44f, .23f, i < 2 ? .42f : -.72f)).transform;
            if (Game.I.Def.water)
            {
                var f = new MeshKit(); for (int i = -1; i <= 1; i += 2) f.Box(new(i * .74f, 0, -.12f), new(.3f, .3f, 2f), Palette.White, default, .3f).Box(new(i * .74f, 0, .5f), new(.31f, .31f, .3f), Palette.Rose, default, .3f).Box(new(i * .74f, 0, -.72f), new(.31f, .31f, .3f), Palette.Rose, default, .3f);
                buoy = f.Spawn("Floats", transform, new(0, .16f, 0)).transform;
            }
            Dress();
            Upgrades.Changed += OnUpgrade;
            puckBatch = new Batch(BlockMesh());
            for (int i = 0; i < chunkBatch.Length; i++) chunkBatch[i] = new Batch(Game.I.field.MeshOf((Kind)i));
            ringBatch = new Batch(new MeshKit().Ring(Vector3.zero, 1, .012f, Color.white.A(.5f), default, 48, 4).Build("Reach ring"), false);
        }
        void OnDestroy() => Upgrades.Changed -= OnUpgrade;
        void OnUpgrade()
        {
            if (Upgrades.Tier != tier) { Dress(); Game.I.fx.Confetti(transform.position + Vector3.up); Game.I.sfx.Play("sting"); Game.I.ui.Banner("EVOLVED!", "Body mark " + (tier + 1), Palette.Sun); }
            Hp = Mathf.Min(MaxHp, Hp + MaxHp * .25f);
            squash = 1;
        }

        static readonly Color[] Shell = { Palette.Coral, Palette.Sky, Palette.Grape, Palette.Mint, Palette.Sun };
        void Dress()
        {
            tier = Upgrades.Tier;
            for (int i = body.childCount - 1; i >= 0; i--) { body.GetChild(i).gameObject.SetActive(false); Destroy(body.GetChild(i).gameObject); }
            Color s = Shell[tier], dk = s * .75f; dk.a = 1;
            // A square toy truck: mouth in front, open press bed behind it, flat head that carries the blocks.
            var k = new MeshKit().Box(new(0, .1f, -.12f), new(1.08f, .2f, 1.86f), Palette.Ink)
                .Box(new(0, .24f, BinMid), new(.9f, .08f, 1.02f), Palette.InkSoft, default, .02f)
                .Box(new(.52f, .42f, BinMid), new(.11f, .46f, 1.1f), s).Box(new(-.52f, .42f, BinMid), new(.11f, .46f, 1.1f), s)
                .Box(new(.52f, .66f, BinMid), new(.14f, .06f, 1.12f), Palette.Cream).Box(new(-.52f, .66f, BinMid), new(.14f, .06f, 1.12f), Palette.Cream)
                .Box(new(0, .46f, BinBack - .08f), new(1.16f, .56f, .14f), Palette.SteelDark)
                .Box(new(0, .62f, .45f), new(1.16f, .94f, .62f), s, default, .1f)
                .Box(new(0, .9f, .75f), new(.96f, .34f, .08f), Palette.Ink)
                .Box(new(0, .44f, .75f), new(.94f, .42f, .08f), Palette.Sun).Box(new(0, .44f, .775f), new(.8f, .3f, .07f), Palette.Ink)
                .Box(new(0, HeadTop - .04f, HeadZ), new(.94f, .08f, .66f), Palette.Cream);
            for (int i = -2; i <= 2; i++) k.Box(new(i * .22f, .46f, BinBack - .155f), new(.1f, .5f, .02f), Palette.Sun, new(0, 0, 24), .02f);
            if (tier >= 1) k.Box(new(.62f, .6f, .45f), new(.12f, .5f, .44f), dk).Box(new(-.62f, .6f, .45f), new(.12f, .5f, .44f), dk);
            if (tier >= 2) k.Cyl(new(.5f, .95f, BinBack + .05f), .07f, .09f, .5f, Palette.Steel, default, 9, Palette.Ink).Cyl(new(-.5f, .95f, BinBack + .05f), .07f, .09f, .5f, Palette.Steel, default, 9, Palette.Ink);
            if (tier >= 3) k.Box(new(0, .14f, .82f), new(1.24f, .14f, .16f), Palette.Rose);
            if (tier >= 4) for (int i = -1; i <= 1; i += 2) k.Box(new(i * .55f, 1.16f, .45f), new(.08f, .2f, .5f), Palette.White.A(.5f));
            k.Spawn("Shell", body);
            var plate = new MeshKit().Box(Vector3.zero, new(.88f, .54f, .12f), Palette.Sun, default, .06f).Cyl(new(.24f, 0, .36f), .06f, .06f, .66f, Palette.Steel, new(90, 0, 0), 9).Cyl(new(-.24f, 0, .36f), .06f, .06f, .66f, Palette.Steel, new(90, 0, 0), 9);
            for (int i = -1; i <= 1; i++) plate.Box(new(i * .27f, .02f, 0), new(.11f, .55f, .13f), Palette.Ink, new(0, 0, 0), .02f);
            ram = plate.Spawn("Press plate", body, new(0, .5f, RamRest)).transform;
            eyes = new MeshKit().Box(new(.21f, 0, 0), new(.17f, .2f, .05f), Palette.Lime.A(0)).Box(new(-.21f, 0, 0), new(.17f, .2f, .05f), Palette.Lime.A(0)).Spawn("Eyes", body, new(0, .9f, .79f)).transform;
            funnel = new GameObject("Tool").transform; funnel.SetParent(body, false); funnel.localPosition = new(0, .42f, .8f);
            tools[0] = new MeshKit().Box(new(0, 0, .1f), new(.66f, .2f, .2f), Palette.Rose).Box(new(.24f, 0, .3f), new(.18f, .2f, .32f), Palette.Rose).Box(new(-.24f, 0, .3f), new(.18f, .2f, .32f), Palette.Rose)
                .Box(new(.24f, 0, .5f), new(.185f, .205f, .13f), Palette.White).Box(new(-.24f, 0, .5f), new(.185f, .205f, .13f), Palette.White).Spawn("Magnet", funnel);
            tools[1] = new MeshKit().Cyl(new(0, 0, .08f), .13f, .25f, .24f, Palette.Steel, new(90, 0, 0), 14, Palette.Ink).Ring(new(0, 0, .2f), .24f, .035f, Palette.Sun, new(90, 0, 0)).Spawn("Vacuum", funnel);
            tools[2] = new GameObject("Scrubber"); tools[2].transform.SetParent(funnel, false);
            new MeshKit().Box(new(.42f, -.1f, .16f), new(.07f, .1f, .44f), Palette.Steel).Box(new(-.42f, -.1f, .16f), new(.07f, .1f, .44f), Palette.Steel).Spawn("Arms", tools[2].transform);
            var b = new MeshKit().Cyl(Vector3.zero, .13f, .13f, .76f, Palette.Sun, new(0, 0, 90), 12);
            for (int i = 0; i < 8; i++) b.Box(Quaternion.Euler(i * 45, 0, 0) * new Vector3(0, .16f, 0), new(.7f, .13f, .07f), i % 2 == 0 ? Palette.Mint : Palette.White, new(i * 45, 0, 0));
            brush = b.Spawn("Brush", tools[2].transform, new(0, -.13f, .38f)).transform;
            for (int i = 0; i < tools.Length; i++) tools[i].SetActive(i == tool);
            antenna = new MeshKit().Cyl(new(0, .14f, 0), .02f, .015f, .28f, Palette.Ink, default, 6).Ball(new(0, .32f, 0), Vector3.one * .13f, Palette.Sun.A(.4f), 9).Spawn("Antenna", body, new(.5f, 1.06f, .2f)).transform;
            Transform Gun(float x) => new MeshKit().Ball(Vector3.zero, Vector3.one * .22f, Palette.Ink, 9).Cyl(new(0, 0, .17f), .06f, .08f, .26f, Palette.Steel, new(90, 0, 0), 9, Palette.Sun).Spawn("Gun", body, new(x, .72f, .5f)).transform;
            gunL = Gun(-.74f); gunR = Gun(.74f);
            skins = body.GetComponentsInChildren<MeshRenderer>(true);
            transform.localScale = Vector3.one * (1.42f + tier * .05f);
        }

        public void SetTool(int t) { tool = t; toolPop = 1; squash = 1; for (int i = 0; i < tools.Length; i++) tools[i].SetActive(i == t); }

        public void Eat(Kind kind, float value, Vector4 col, bool golden)
        {
            if (chunks.Count < 44) chunks.Add(new Chunk { kind = kind, col = col, slot = new Vector3(Random.Range(-.33f, .33f), Random.value, Random.value) });
            hopper++; hopperValue += value; lastCol = golden ? Palette.Sun.Lin() : kind is Kind.Sludge or Kind.Slime or Kind.Core or Kind.Bone ? Palette.Mint.Lin() * .8f : col; lastCol.w = 1;
            sinceEat = 0; combo++;
            squash = Mathf.Min(1, squash + .12f);
            Save.D.crushed++;
            if (OverdriveLeft <= 0 && Game.I.State == State.Playing) { Overdrive += 1f / (170 + 24 * Upgrades.L(Up.Suction)); if (Overdrive >= 1) { Overdrive = 0; OverdriveLeft = 7; Game.I.sfx.Play("sting", .8f, 1.2f); Game.I.fx.Text(transform.position + Vector3.up * 2.4f, "OVERDRIVE!", Palette.Lime, 1.5f); Game.I.fx.Shake(.4f); } }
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
            Vector3 want = live ? new Vector3(Input.x, 0, Input.y) * Upgrades.Speed * (OverdriveLeft > 0 ? 1.2f : 1) : Vector3.zero;
            vel = Vector3.MoveTowards(vel, want, dt * (g.Def.water ? 22 : 38));
            Vector3 p = transform.position + vel * dt;
            float lim = g.Half - 1.1f;
            p.x = Mathf.Clamp(p.x, -lim, lim); p.z = Mathf.Clamp(p.z, -lim, lim);
            Vector3 off = p - g.depot.transform.position; off.y = 0;
            if (off.magnitude < 2.25f) p = g.depot.transform.position + off.normalized * 2.25f;
            p.y = 0;
            transform.position = p;
            if (want.sqrMagnitude > .1f) transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(want), dt * 720);
            foreach (var b in balls) b.Rotate(Vector3.Cross(Vector3.up, vel) * dt * 130, Space.World);
            slam = Mathf.Max(0, slam - dt * 5); land = Mathf.Max(0, land - dt * 6);
            if (vel.sqrMagnitude > 9 && Random.value < dt * 14) g.fx.Dust(p + Vector3.up * .1f, g.Def.water ? Palette.White : g.Theme.Rim, 1);

            // Suction
            bool room = hopper < (Full ? PerPuck : PerPuck * 2 + Upgrades.Rate * .5f);
            bool sucking = false;
            if (g.State == State.Playing)
            {
                float od = (OverdriveLeft > 0 ? 2.5f : 1) * (tool == 2 ? 2 : 1); // the brush eats twice as fast
                budget = room ? Mathf.Min(budget + Upgrades.Rate * od * dt, 6 + Upgrades.Rate * .1f) : 0;
                float before = budget;
                int n = g.field.Suck(this, p + transform.forward * Reach * .4f, Reach, ref budget, Upgrades.Power * od);
                sucking = n > 0 || sinceEat < .25f;
                if (tool == 2)
                {
                    // The brush wipes the slime itself, not just the lumps in it.
                    Vector3 b = p + transform.forward * 1.2f; float wide = Reach * .3f;
                    if (g.ground.At(b + transform.forward * wide * .5f) < .5f && vel.sqrMagnitude > 1)
                    {
                        sucking = true;
                        if (Random.value < dt * 45) g.fx.Dust(b + transform.right * Random.Range(-wide, wide) + Vector3.up * .15f, Random.value < .5f ? Palette.White : Palette.Mint, 1);
                    }
                    g.ground.Paint(b, wide);
                }
                if (!room && warnT <= 0 && g.field.Nearest(p, out Vector3 near) && (near - p).sqrMagnitude < 6) { warnT = 1.6f; g.fx.Text(p + Vector3.up * 2.6f, "FULL!", Palette.Rose, 1.1f); g.sfx.Play("deny", .5f); }
                if (sucking && Random.value < dt * 40) g.fx.Swirl(p + Quaternion.Euler(0, Random.value * 360, 0) * Vector3.forward * Reach * .8f, Mouth, OverdriveLeft > 0 ? Palette.Lime : tool == 0 ? Palette.Sky : tool == 2 ? Palette.Mint : Palette.White);
            }
            g.sfx.Suction(live ? (sucking ? 1 : .25f) : 0, (OverdriveLeft > 0 ? 1.35f : 1 + Mathf.Min(combo, 60) * .004f) * (tool == 0 ? .6f : tool == 2 ? 1.25f : 1));

            Press(dt);
            Sell(dt);
            Shoot(dt);
            if (regenT > 0) regenT -= dt; else Hp = Mathf.Min(MaxHp, Hp + MaxHp * .12f * dt);

            // Body language
            float idle = Mathf.Sin(Time.time * 3.1f) * .02f, move = vel.magnitude / 6;
            Vector3 lv = transform.InverseTransformDirection(vel);
            lean.localRotation = Quaternion.Slerp(lean.localRotation, Quaternion.Euler(lv.z * 2.4f, 0, -lv.x * 3 + Mathf.Sin(Time.time * 13) * move * 3), dt * 10);
            float sq = squash * .05f * Mathf.Sin(Time.time * 45), strain = pressT >= 0 && pressT < Slam ? Mathf.Sin(Time.time * 60) * .012f : 0;
            body.localScale = new Vector3(1 + sq * .6f + strain + slam * .05f, 1 + idle - sq - slam * .07f, 1 + sq * .4f + slam * .09f);
            antenna.localRotation = Quaternion.Euler(-lv.z * 4 + Mathf.Sin(Time.time * 9) * (2 + move * 6), 0, lv.x * 4);
            blink -= dt; if (blink < -3) blink = .12f;
            eyes.localScale = new Vector3(1, blink > 0 ? .1f : pressT >= 0 && pressT < .74f ? .35f : 1, 1);
            toolPop = Mathf.Max(0, toolPop - dt * 1.8f);
            brush.Rotate(dt * (sucking ? 1100 : 260), 0, 0);
            funnel.localScale = Vector3.one * (1 + Mathf.Sin(toolPop * Mathf.PI) * 1.1f + (sucking ? .12f + Mathf.Sin(Time.time * 50) * .06f : 0));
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

        /// <summary>Where the press plate stands during one cycle: squeeze, back off, slam, lift away.</summary>
        static float RamZ(float u)
        {
            const float end = BinBack + .16f, half = BinBack + .42f;
            if (u < .34f) return Mathf.Lerp(RamRest, half, Mathf.SmoothStep(0, 1, u / .34f));
            if (u < .46f) return Mathf.Lerp(half, half + .18f, (u - .34f) / .12f);
            if (u < Slam) { float k = (u - .46f) / (Slam - .46f); return Mathf.Lerp(half + .18f, end, k * k); }
            if (u < .74f) return end;
            return Mathf.Lerp(end, RamRest, Mathf.SmoothStep(0, 1, (u - .74f) / .26f));
        }

        void Press(float dt)
        {
            int room = Upgrades.Cargo - pucks.Count;
            if (pressT < 0)
            {
                // Presses when the bin is full; a part load is only squeezed at the recycler.
                bool full = hopper >= PerPuck, rest = hopper > 0 && sinceEat > .5f && NearDepot;
                if (room <= 0 || !(full || rest)) return;
                pressT = 0; pressN = chunks.Count; pressUse = full ? Mathf.Min(hopper / PerPuck, room) * PerPuck : hopper;
                Game.I.sfx.Play("hiss", .5f, Random.Range(.95f, 1.05f));
            }
            float was = pressT;
            pressT += dt / (Upgrades.PressTime * (OverdriveLeft > 0 ? .7f : 1));
            Vector3 back = body.TransformPoint(new Vector3(0, .5f, BinBack + .1f));
            if (was < .34f && pressT >= .34f) { Game.I.sfx.Play("crunch", .5f, Random.Range(.75f, .85f)); Game.I.fx.Dust(back, Palette.Cream, 3); }
            if (was < Slam && pressT >= Slam)
            {
                int used = Mathf.Min(pressUse, hopper), made = Mathf.Max(1, used / PerPuck);
                float val = hopperValue * used / Mathf.Max(1, hopper);
                hopper -= used; hopperValue -= val;
                chunks.RemoveRange(0, Mathf.Min(pressN, chunks.Count)); pressN = 0;
                for (int i = 0; i < made; i++) pucks.Add(new Puck { value = val / made, col = lastCol, t = -.18f - i * .12f, from = new Vector3(0, .5f, BinBack + .07f) });
                slam = 1;
                Game.I.sfx.Play("crunch", .9f, Random.Range(.92f, 1.1f)); Game.I.sfx.Play("thud", .5f, 1.3f);
                Game.I.fx.Sparks(back, (Color)new Color(lastCol.x, lastCol.y, lastCol.z).gamma, 12);
                Game.I.fx.Dust(back + transform.right * .7f, Palette.White, 4); Game.I.fx.Dust(back - transform.right * .7f, Palette.White, 4);
                Game.I.fx.Shake(.16f);
                Game.I.OnPuck();
            }
            if (pressT >= 1) pressT = -1;
        }

        bool NearDepot { get { Vector3 d = Game.I.depot.transform.position - transform.position; d.y = 0; return d.magnitude < Depot.SellRadius; } }

        /// <summary>The trash you can see lying in the open bin, and being squeezed flat by the plate.</summary>
        void DrawBin(float dt)
        {
            if (Dead) return;
            float z = RamZ(Mathf.Max(0, pressT)), lift = pressT > .74f ? Mathf.Sin((pressT - .74f) / .26f * Mathf.PI) * .5f : 0;
            ram.localPosition = new Vector3(0, .5f + lift, z);
            float s = transform.localScale.x, full = RamRest - BinBack;
            bool pressing = pressT >= 0 && pressT < Slam;
            for (int i = 0; i < chunks.Count; i++)
            {
                Chunk c = chunks[i]; c.t = Mathf.Min(1, c.t + dt * 4.5f); chunks[i] = c;
                bool old = pressing && i < pressN;
                int n = old || !pressing ? i : i - pressN;
                float lo = pressing && !old ? z + .08f : BinBack + .06f, hi = old ? z - .07f : RamRest - .07f;
                if (hi < lo) hi = lo + .02f;
                float squeeze = old ? Mathf.Clamp((hi - lo) / (full - .13f), .12f, 1) : 1;
                Vector3 slot = new Vector3(c.slot.x, .32f + Mathf.Min(n, 34) / 34f * .34f + (1 - squeeze) * .1f * c.slot.y, Mathf.Lerp(lo, hi, c.slot.z));
                if (old) slot += new Vector3(Mathf.Sin(Time.time * 70 + i), Mathf.Cos(Time.time * 61 + i), 0) * .012f;
                float k = Ease.OutCubic(c.t);
                Vector3 at = Vector3.Lerp(new Vector3(slot.x * .4f, .85f, .16f), slot, k) + Vector3.up * Mathf.Sin(k * Mathf.PI) * .3f;
                // Squash along the bin, whatever way the piece itself is turned.
                Matrix4x4 mat = body.localToWorldMatrix * Matrix4x4.Translate(at) * Matrix4x4.Scale(new Vector3(1 + (1 - squeeze) * .25f, 1 + (1 - squeeze) * .3f, squeeze)) * Matrix4x4.Rotate(Quaternion.Euler(c.slot.y * 360, c.slot.x * 700, 0)) * Matrix4x4.Scale(Vector3.one * .62f);
                chunkBatch[(int)c.kind].Add(mat, c.col);
            }
            foreach (var b in chunkBatch) b.Flush();
        }

        void Sell(float dt)
        {
            sellT -= dt;
            if (pucks.Count == 0 || sellT > 0 || Dead) return;
            Vector3 d = Game.I.depot.transform.position - transform.position; d.y = 0;
            if (d.magnitude > Depot.SellRadius) return;
            sellT = Mathf.Max(.02f, .5f / Mathf.Max(8, pucks.Count));
            var pk = pucks[^1]; pucks.RemoveAt(pucks.Count - 1);
            Game.I.depot.Receive(pk.pos, pk.value, pk.col);
        }

        /// <summary>Value of everything still on board, taken at the end of a level so nothing is wasted.</summary>
        public float CashOut()
        {
            float v = hopperValue; foreach (var p in pucks) v += p.value;
            pucks.Clear(); chunks.Clear(); hopper = 0; hopperValue = 0; pressT = -1;
            return v;
        }

        void Shoot(float dt)
        {
            fireT -= dt;
            Enemy e = Game.I.raids.Closest(transform.position, 7.5f);
            if (!e) return;
            Vector3 aim = e.transform.position + Vector3.up * .5f;
            gunL.LookAt(aim); gunR.LookAt(aim);
            if (fireT > 0) return;
            fireT = 1 / (Upgrades.FireRate * (OverdriveLeft > 0 ? 1.6f : 1));
            var gun = Random.value < .5f ? gunL : gunR;
            Game.I.raids.Fire(gun.position + gun.forward * .3f, aim, Upgrades.Damage, true, 17, e);
            Game.I.sfx.Play("laser", .35f, Random.Range(.9f, 1.15f));
        }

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
            Game.I.ui.Banner("KNOCKED OUT", "Rebuilding at the recycler", Palette.Rose);
        }

        void Revive()
        {
            Hp = MaxHp; transform.position = Game.I.Home + Vector3.forward * 2.2f;
            foreach (var r in GetComponentsInChildren<Renderer>()) r.enabled = true;
            Game.I.fx.Confetti(transform.position + Vector3.up); squash = 1;
        }

        /// <summary>A flat pressed slab with a strap around it.</summary>
        public static Mesh BlockMesh() => new MeshKit().Box(new(0, .075f, 0), new(.72f, .145f, .56f), Color.white, default, .1f).Box(new(0, .075f, 0), new(.12f, .16f, .575f), Palette.Cream, default, .03f)
            .Box(new(.22f, .145f, .1f), new(.13f, .02f, .1f), new Color(.6f, .6f, .6f), default, .02f).Box(new(-.2f, .145f, -.12f), new(.16f, .02f, .08f), new Color(.65f, .65f, .65f), default, .02f).Build("Block");

        void DrawPucks(float dt)
        {
            DrawBin(dt);
            if (Dead) return;
            float s = transform.localScale.x;
            for (int i = 0; i < pucks.Count; i++)
            {
                Puck k = pucks[i];
                int col = i / Rows, row = i % Rows;
                Vector3 slot = body.TransformPoint(new Vector3(col % 3 == 0 ? 0 : col % 3 == 1 ? .74f : -.74f, HeadTop + row * .152f, HeadZ));
                slot -= vel * (row * row * .0013f); // tall stacks sway behind
                Vector3 start = body.TransformPoint(k.from); Quaternion turn = transform.rotation;
                float pop = 1;
                if (k.t < 1)
                {
                    // Stands against the rear wall for a beat, then flips over the bin onto the head.
                    k.t = Mathf.Min(1, k.t + dt * 1.9f); float u = Mathf.Max(0, k.t);
                    k.pos = Vector3.Lerp(start, slot, Mathf.SmoothStep(0, 1, u)) + Vector3.up * Mathf.Sin(u * Mathf.PI) * 1.5f * s;
                    turn *= Quaternion.Euler(-90 + u * 450, 0, 0); pop = 1 + Mathf.Sin(u * Mathf.PI) * .25f;
                    if (k.t >= 1) { Game.I.sfx.Play("clack", .6f, .8f + row * .05f); land = 1; }
                }
                else { k.pos = Vector3.Lerp(k.pos, slot, 1 - Mathf.Exp(-dt * (36 - row))); if (land > 0) pop = 1 + Mathf.Sin(land * Mathf.PI) * .06f; }
                pucks[i] = k;
                puckBatch.Add(Matrix4x4.TRS(k.pos, turn, Vector3.one * s * pop), k.col);
            }
            puckBatch.Flush();
        }
    }
}
