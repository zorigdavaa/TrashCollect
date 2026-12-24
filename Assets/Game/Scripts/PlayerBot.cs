using System.Collections.Generic;
using UnityEngine;

namespace Scrunch
{
    /// <summary>Gobb: an egg-bodied robot balancing on a ball. Inhales trash, presses it into hex pucks and carries them on its back.</summary>
    public class PlayerBot : MonoBehaviour, IEater
    {
        public const int PerPuck = 8;
        struct Puck { public float value, t; public Vector4 col; public Vector3 from, pos; }
        readonly List<Puck> pucks = new();
        Transform lean, body, ball, eyes, antenna, funnel, brush, gunL, gunR, buoy;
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
        public Vector3 Mouth => funnel.position + funnel.forward * .25f;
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
            body = new GameObject("Body").transform; body.SetParent(lean, false); body.localPosition = new(0, .55f, 0);
            ball = new MeshKit().Ball(Vector3.zero, Vector3.one * .66f, Palette.Ink, 16).Ring(Vector3.zero, .325f, .03f, Palette.Sun).Ring(Vector3.zero, .325f, .03f, Palette.Cream, new(90, 0, 0)).Spawn("Ball", transform, new(0, .33f, 0)).transform;
            if (Game.I.Def.water) buoy = new MeshKit().Ring(Vector3.zero, .58f, .17f, Palette.White).Ring(Vector3.zero, .585f, .172f, Palette.Rose, default, 4, 7).Spawn("Buoy", transform, new(0, .16f, 0)).transform;
            Dress();
            Upgrades.Changed += OnUpgrade;
            puckBatch = new Batch(new MeshKit().Cyl(new(0, .09f, 0), .27f, .27f, .13f, Color.white, default, 6).Cyl(new(0, .165f, 0), .27f, .22f, .03f, Color.white, default, 6).Cyl(new(0, .17f, 0), .13f, .13f, .03f, Palette.Cream, default, 6).Build("Puck"));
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
            var k = new MeshKit().Ball(new(0, .42f, 0), new(1.02f, 1.12f, .98f), s, 20)
                .Ball(new(0, .3f, .1f), new(.86f, .74f, .86f), Palette.Cream, 18)
                .Ring(new(0, .2f, 0), .485f, .055f, Palette.Ink, default, 24)
                .Ball(new(0, .68f, .2f), new(.8f, .42f, .66f), Palette.Ink, 18)
                .Box(new(0, .52f, -.5f), new(.62f, .7f, .1f), Palette.SteelDark).Box(new(0, .16f, -.72f), new(.66f, .08f, .5f), Palette.Steel);
            if (tier >= 1) k.Ball(new(.5f, .55f, 0), new(.34f, .3f, .4f), dk, 12).Ball(new(-.5f, .55f, 0), new(.34f, .3f, .4f), dk, 12);
            if (tier >= 2) k.Cyl(new(.24f, 1.02f, -.3f), .07f, .09f, .34f, Palette.Steel, new(-14, 0, -8), 9).Cyl(new(-.24f, 1.02f, -.3f), .07f, .09f, .34f, Palette.Steel, new(-14, 0, 8), 9);
            if (tier >= 3) k.Box(new(0, 1.08f, .05f), new(.09f, .34f, .5f), Palette.Rose, new(-18, 0, 0));
            if (tier >= 4) for (int i = 0; i < 5; i++) k.Cyl(Quaternion.Euler(0, i * 72, 0) * new Vector3(0, 1.02f, .2f), .06f, .01f, .24f, Palette.White.A(.5f), default, 6);
            k.Spawn("Shell", body);
            eyes = new MeshKit().Ball(new(.17f, 0, 0), new(.17f, .22f, .1f), Palette.Lime.A(0), 10).Ball(new(-.17f, 0, 0), new(.17f, .22f, .1f), Palette.Lime.A(0), 10).Spawn("Eyes", body, new(0, .7f, .5f)).transform;
            funnel = new GameObject("Tool").transform; funnel.SetParent(body, false); funnel.localPosition = new(0, .36f, .47f);
            tools[0] = new MeshKit().Box(new(0, 0, .1f), new(.66f, .2f, .2f), Palette.Rose).Box(new(.24f, 0, .3f), new(.18f, .2f, .32f), Palette.Rose).Box(new(-.24f, 0, .3f), new(.18f, .2f, .32f), Palette.Rose)
                .Box(new(.24f, 0, .5f), new(.185f, .205f, .13f), Palette.White).Box(new(-.24f, 0, .5f), new(.185f, .205f, .13f), Palette.White).Spawn("Magnet", funnel);
            tools[1] = new MeshKit().Cyl(new(0, 0, .08f), .13f, .25f, .24f, Palette.Steel, new(90, 0, 0), 14, Palette.Ink).Ring(new(0, 0, .2f), .24f, .035f, Palette.Sun, new(90, 0, 0)).Spawn("Vacuum", funnel);
            tools[2] = new GameObject("Scrubber"); tools[2].transform.SetParent(funnel, false);
            new MeshKit().Box(new(.42f, -.1f, .16f), new(.07f, .1f, .44f), Palette.Steel).Box(new(-.42f, -.1f, .16f), new(.07f, .1f, .44f), Palette.Steel).Spawn("Arms", tools[2].transform);
            var b = new MeshKit().Cyl(Vector3.zero, .13f, .13f, .76f, Palette.Sun, new(0, 0, 90), 12);
            for (int i = 0; i < 8; i++) b.Box(Quaternion.Euler(i * 45, 0, 0) * new Vector3(0, .16f, 0), new(.7f, .13f, .07f), i % 2 == 0 ? Palette.Mint : Palette.White, new(i * 45, 0, 0));
            brush = b.Spawn("Brush", tools[2].transform, new(0, -.13f, .38f)).transform;
            for (int i = 0; i < tools.Length; i++) tools[i].SetActive(i == tool);
            antenna = new MeshKit().Cyl(new(0, .16f, 0), .02f, .015f, .32f, Palette.Ink, default, 6).Ball(new(0, .36f, 0), Vector3.one * .13f, Palette.Sun.A(.4f), 9).Spawn("Antenna", body, new(0, .94f, 0)).transform;
            Transform Gun(float x) => new MeshKit().Ball(Vector3.zero, Vector3.one * .22f, Palette.Ink, 9).Cyl(new(0, 0, .17f), .06f, .08f, .26f, Palette.Steel, new(90, 0, 0), 9, Palette.Sun).Spawn("Gun", body, new(x, .5f, .1f)).transform;
            gunL = Gun(-.58f); gunR = Gun(.58f);
            skins = body.GetComponentsInChildren<MeshRenderer>(true);
            transform.localScale = Vector3.one * (1 + tier * .09f);
        }

        public void SetTool(int t) { tool = t; toolPop = 1; squash = 1; for (int i = 0; i < tools.Length; i++) tools[i].SetActive(i == t); }

        public void Eat(Kind kind, float value, Vector4 col, bool golden)
        {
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
            float lim = g.Half - .8f;
            p.x = Mathf.Clamp(p.x, -lim, lim); p.z = Mathf.Clamp(p.z, -lim, lim);
            Vector3 off = p - g.depot.transform.position; off.y = 0;
            if (off.magnitude < 1.75f) p = g.depot.transform.position + off.normalized * 1.75f;
            p.y = 0;
            transform.position = p;
            if (want.sqrMagnitude > .1f) transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(want), dt * 720);
            ball.Rotate(Vector3.Cross(Vector3.up, vel) * dt * 100, Space.World);
            if (vel.sqrMagnitude > 9 && Random.value < dt * 14) g.fx.Dust(p + Vector3.up * .1f, g.Def.water ? Palette.White : g.Theme.Rim, 1);

            // Suction
            bool room = !Full || hopper < PerPuck;
            bool sucking = false;
            if (g.State == State.Playing)
            {
                float od = (OverdriveLeft > 0 ? 2.5f : 1) * (tool == 2 ? 2 : 1); // the brush eats twice as fast
                budget = room ? Mathf.Min(budget + Upgrades.Rate * od * dt, 6 + Upgrades.Rate * .1f) : 0;
                float before = budget;
                int n = g.field.Suck(this, p + transform.forward * Reach * .25f, Reach, ref budget, Upgrades.Power * od);
                sucking = n > 0 || sinceEat < .25f;
                if (tool == 2)
                {
                    // The brush wipes the slime itself, not just the lumps in it.
                    Vector3 b = p + transform.forward * .8f; float wide = Reach * .3f;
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
            float pr = pressT >= 0 ? Mathf.Sin(Mathf.Clamp01(pressT) * Mathf.PI) : 0;
            float fill = Mathf.Clamp01(hopper / (float)PerPuck) * .07f, sq = squash * .07f * Mathf.Sin(Time.time * 45);
            body.localScale = new Vector3(1 + fill + sq + pr * .22f, 1 + idle - pr * .26f - sq, 1 + fill + sq + pr * .22f);
            antenna.localRotation = Quaternion.Euler(-lv.z * 4 + Mathf.Sin(Time.time * 9) * (2 + move * 6), 0, lv.x * 4);
            blink -= dt; if (blink < -3) blink = .12f;
            eyes.localScale = new Vector3(1, blink > 0 ? .1f : pressT >= 0 ? .35f : 1, 1);
            toolPop = Mathf.Max(0, toolPop - dt * 1.8f);
            brush.Rotate(dt * (sucking ? 1100 : 260), 0, 0);
            funnel.localScale = Vector3.one * (1 + Mathf.Sin(toolPop * Mathf.PI) * 1.1f + (sucking ? .12f + Mathf.Sin(Time.time * 50) * .06f : 0));
            if (buoy) buoy.localPosition = new Vector3(0, .16f + Mathf.Sin(Time.time * 2.4f) * .04f, 0);
            Tint();
            DrawPucks(dt);
            Vector4 rc = OverdriveLeft > 0 ? Palette.Lime.Lin() : room ? (tool == 0 ? Palette.Sky : tool == 2 ? Palette.Mint : Palette.White).Lin() * .6f : Palette.Rose.Lin();
            rc.w = 1;
            if (g.State == State.Playing) { ringBatch.Add(Matrix4x4.TRS(p + transform.forward * Reach * .25f + Vector3.up * .06f, Quaternion.Euler(0, swirl * 60, 0), new Vector3(Reach, 1, Reach)), rc); ringBatch.Flush(); }
        }

        void Tint()
        {
            mpb.SetVector("_BaseColor", new Vector4(1, 1, 1, 1 + flash * .8f));
            foreach (var s in skins) if (s) s.SetPropertyBlock(mpb);
        }

        void Press(float dt)
        {
            if (pressT >= 0)
            {
                pressT += dt / (Upgrades.PressTime * (OverdriveLeft > 0 ? .5f : 1));
                if (pressT < 1) return;
                pressT = -1;
                int used = Mathf.Min(PerPuck, hopper);
                float val = hopperValue * used / Mathf.Max(1, hopper);
                hopper -= used; hopperValue -= val;
                pucks.Add(new Puck { value = val, col = lastCol, from = body.position + Vector3.up * .5f, pos = body.position });
                Game.I.sfx.Play("crunch", .8f, Random.Range(.92f, 1.1f));
                Game.I.fx.Sparks(body.position + Vector3.up * .3f, (Color)new Color(lastCol.x, lastCol.y, lastCol.z).gamma, 6);
                Game.I.fx.Shake(.09f);
                Game.I.OnPuck();
            }
            else if (pucks.Count < Upgrades.Cargo && (hopper >= PerPuck || (hopper > 0 && sinceEat > 1.6f))) pressT = 0;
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
            pucks.Clear(); hopper = 0; hopperValue = 0; pressT = -1;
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
            Game.I.field.Burst(transform.position, Mathf.Min(40, pucks.Count * 2), 6);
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

        void DrawPucks(float dt)
        {
            if (Dead) return;
            for (int i = 0; i < pucks.Count; i++)
            {
                Puck k = pucks[i];
                int col = i / 12, row = i % 12;
                Vector3 slot = body.TransformPoint(new Vector3((col % 3 == 0 ? 0 : col % 3 == 1 ? .5f : -.5f), .2f + row * .165f, -.78f - col / 3 * .5f));
                slot -= vel * (row * row * .0016f); // tall stacks sway behind
                if (k.t < 1)
                {
                    k.t = Mathf.Min(1, k.t + dt * 2.8f);
                    k.pos = Vector3.Lerp(k.from, slot, Ease.OutCubic(k.t)) + Vector3.up * Mathf.Sin(k.t * Mathf.PI) * 1.5f;
                    if (k.t >= 1) Game.I.sfx.Play("clack", .4f, .9f + row * .05f);
                }
                else k.pos = Vector3.Lerp(k.pos, slot, 1 - Mathf.Exp(-dt * (34 - row)));
                pucks[i] = k;
                float s = (.92f + Mathf.Max(0, 1 - Mathf.Abs(k.t - 1) * 5) * .08f) * transform.localScale.x;
                puckBatch.Add(Matrix4x4.TRS(k.pos, transform.rotation * Quaternion.Euler(0, i * 7, 0) * Quaternion.Euler((1 - k.t) * 540, 0, 0), Vector3.one * s), k.col);
            }
            puckBatch.Flush();
        }
    }
}
