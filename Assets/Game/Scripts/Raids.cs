using System.Collections.Generic;
using UnityEngine;

namespace Scrunch
{
    public enum Foe { Walker, Runner, Brute, Boss }

    /// <summary>The zombies of a level: a steady trickle, bigger hordes at set points, and the boss.</summary>
    public class Raids : MonoBehaviour
    {
        public readonly List<Enemy> foes = new();
        int next; float warn = -1, trickle = 7; Raid pending; bool bossPending;
        public Enemy Boss { get; private set; }
        /// <summary>Zombies flattened in this level.</summary>
        public int Squashed { get; set; }
        /// <summary>How many to flatten for the third star.</summary>
        public static int Goal => Mathf.Min(6 + 2 * Game.Level, 30);

        public void StartBoss() { bossPending = true; warn = 3; Game.I.ui.Banner("WARNING", Game.I.Def.bossName + " is hungry. Ram him!", Palette.Rose); Game.I.sfx.Play("alarm"); }

        public void Spawn(Foe k, Vector3 at)
        {
            var e = new GameObject(k.ToString()).AddComponent<Enemy>();
            e.transform.SetParent(transform, false); e.transform.position = at;
            e.Build(k); foes.Add(e);
            if (k == Foe.Boss) Boss = e;
        }
        public void ClearAll() { warn = -1; foreach (var e in foes.ToArray()) if (e) e.Flatten(true); }

        /// <summary>A spot to climb out of the ground: near the edge, off the base and never right beside Gobb.</summary>
        Vector3 Grave()
        {
            var g = Game.I; float l = g.Half - 1.2f; Vector3 p = default;
            for (int i = 0; i < 30; i++)
            {
                float a = Random.value * 6.283f; p = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * (l * Random.Range(.9f, 1.3f));
                p.x = Mathf.Clamp(p.x, -l, l); p.z = Mathf.Clamp(p.z, -l, l);
                if (!g.depot.Contains(p, 1.5f) && (p - g.player.transform.position).magnitude > 6) break;
            }
            return p;
        }

        void Update()
        {
            var g = Game.I; float dt = Time.deltaTime;
            foes.RemoveAll(e => !e);
            if (g.State != State.Playing) return;
            if (!g.Cleaned)
            {
                trickle -= dt;
                if (trickle <= 0)
                {
                    trickle = Mathf.Max(2.2f, 5.5f - .35f * Game.Level) * Random.Range(.8f, 1.2f);
                    if (foes.Count < 4 + 2 * Mathf.Min(Game.Level, 8)) Spawn(Game.Level > 1 && Random.value < .22f ? Foe.Runner : Foe.Walker, Grave());
                }
                if (warn < 0 && next < g.Def.raids.Length && g.field.Progress >= g.Def.raids[next].atProgress)
                {
                    pending = g.Def.raids[next++]; warn = 2.2f;
                    g.ui.Banner("ZOMBIES!", "Drive over them", Palette.Rose); g.sfx.Play("alarm");
                }
            }
            if (warn < 0) return;
            warn -= dt;
            if (warn >= 0) return;
            if (bossPending) { bossPending = false; Spawn(Foe.Boss, new Vector3(0, 0, 2)); return; }
            for (int i = 0; i < pending.walkers; i++) Spawn(Foe.Walker, Grave());
            for (int i = 0; i < pending.brutes; i++) Spawn(Foe.Brute, Grave());
            for (int i = 0; i < pending.runners; i++) Spawn(Foe.Runner, Grave());
        }
    }

    /// <summary>One zombie. It shuffles after Gobb and swipes at him. Driving into it flattens it; big ones take a few hits.</summary>
    public class Enemy : MonoBehaviour
    {
        const float RamSpeed = .8f, Rise = 1.1f, FlatTime = 1.6f;
        public Foe kind;
        public float Hp, MaxHp;
        float Radius => kind == Foe.Boss ? 1.3f : kind == Foe.Brute ? .7f : .4f;
        float rise = Rise, flat, wind = -1, rest, flash, bob, speed, dmg, stun, slam = -1, slamT = 4, callT = 6, hitT;
        Transform model, legL, legR, arms, head, marker;
        MeshRenderer[] skins; MaterialPropertyBlock mpb;
        Vector3 vel, knock;

        // Meshes are shared: a horde would otherwise build the same ones over and over.
        static readonly Dictionary<string, Mesh> meshes = new();
        Transform Part(string name, Transform parent, Vector3 at, System.Func<MeshKit> make)
        {
            string id = kind + name;
            if (!meshes.TryGetValue(id, out var m) || !m) meshes[id] = m = make().Build(id);
            var go = new GameObject(name); go.transform.SetParent(parent, false); go.transform.localPosition = at;
            go.AddComponent<MeshFilter>().sharedMesh = m; go.AddComponent<MeshRenderer>().sharedMaterial = Game.I.toon;
            return go.transform;
        }

        public void Build(Foe k)
        {
            kind = k; mpb = new MaterialPropertyBlock(); bob = Random.value * 6;
            int lv = Mathf.Min(Game.Level, 40);
            MaxHp = Hp = k == Foe.Brute ? 3 + lv * .15f : k == Foe.Boss ? 10 + lv * .5f : 1;
            dmg = (k == Foe.Runner ? 5 : k == Foe.Brute ? 13 : k == Foe.Boss ? 20 : 6) * Mathf.Pow(1.07f, lv - 1);
            speed = k == Foe.Walker ? Random.Range(1.5f, 2.1f) : k == Foe.Runner ? 3.6f : k == Foe.Brute ? 1.8f : 2.3f;
            Color skin = k == Foe.Brute ? Palette.Hex("6FA35C") : k == Foe.Runner ? Palette.Hex("B7D672") : Palette.Hex("93C572"), dk = skin * .7f; dk.a = 1;
            Color shirt = k == Foe.Brute ? Palette.Villain : k == Foe.Runner ? Palette.CoralDark : k == Foe.Boss ? Palette.VillainDark : Palette.Hex("4F6FA8"), pants = Palette.InkSoft;
            model = new GameObject("Model").transform; model.SetParent(transform, false);
            model.localScale = Vector3.one * (k == Foe.Boss ? 2.9f : k == Foe.Brute ? 1.65f : k == Foe.Runner ? 1f : 1.15f);
            float w = k == Foe.Brute || k == Foe.Boss ? 1.3f : k == Foe.Runner ? .85f : 1;
            Part("Body", model, new(0, .62f, 0), () => new MeshKit().Box(Vector3.zero, new(.46f * w, .48f, .3f), shirt, default, .1f).Box(new(.1f * w, -.2f, .02f), new(.2f, .16f, .31f), dk, default, .06f).Box(new(-.12f * w, .06f, .15f), new(.12f, .2f, .03f), skin, new(0, 0, 14), .03f));
            head = Part("Head", model, new(0, .86f, .04f), () =>
            {
                var m = new MeshKit().Box(new(0, .2f, 0), new(.42f, .38f, .38f), skin, default, .14f).Ball(new(.1f, .24f, .19f), new(.14f, .15f, .06f), Palette.White, 9).Ball(new(-.1f, .22f, .19f), new(.11f, .11f, .06f), Palette.White, 9)
                    .Ball(new(.1f, .24f, .22f), Vector3.one * .055f, Palette.Rose.A(.1f), 6).Ball(new(-.1f, .22f, .22f), Vector3.one * .05f, Palette.Rose.A(.1f), 6).Box(new(0, .08f, .19f), new(.22f, .07f, .03f), Palette.Ink, default, .02f)
                    .Box(new(.05f, .1f, .205f), new(.05f, .04f, .02f), Palette.Cream, default, .02f).Box(new(-.06f, .07f, .205f), new(.04f, .04f, .02f), Palette.Cream, default, .02f).Box(new(-.05f, .4f, -.03f), new(.3f, .07f, .3f), Palette.Ink, new(0, 0, 6), .08f).Ball(new(.13f, .38f, -.08f), new(.16f, .1f, .16f), Palette.Rose, 8);
                if (k == Foe.Boss) { m.Cyl(new(0, .47f, 0), .22f, .24f, .12f, Palette.Sun, default, 14); for (int i = 0; i < 6; i++) m.Cyl(Quaternion.Euler(0, i * 60, 0) * new Vector3(0, .58f, .2f), .055f, .005f, .13f, Palette.Sun, default, 5); }
                return m;
            });
            arms = Part("Arms", model, new(0, .76f, .08f), () => { var m = new MeshKit(); for (int s = -1; s <= 1; s += 2) m.Box(new(s * .27f * w, 0, .1f), new(.14f, .14f, .24f), shirt, default, .08f).Box(new(s * .27f * w, 0, .34f), new(.12f, .12f, .3f), skin, default, .08f).Box(new(s * .27f * w, -.01f, .52f), new(.16f, .1f, .12f), dk, default, .08f); return m; });
            Transform Leg(int s) => Part("Leg" + s, model, new(s * .12f * w, .4f, 0), () => new MeshKit().Box(new(0, -.17f, 0), new(.17f, .34f, .19f), pants, default, .06f).Box(new(0, -.35f, .05f), new(.18f, .1f, .28f), s > 0 ? Palette.Ink : dk, default, .06f));
            legL = Leg(-1); legR = Leg(1);
            skins = GetComponentsInChildren<MeshRenderer>();
            marker = Part("Marker", transform, new(0, .1f, 0), () => new MeshKit().Ring(Vector3.zero, 1, .05f, Palette.Rose.A(.2f), default, 32, 5)); marker.gameObject.SetActive(false);
            Vector3 to = Game.I.player.transform.position - transform.position; to.y = 0; if (to.sqrMagnitude > .1f) transform.rotation = Quaternion.LookRotation(to);
            model.localPosition = Vector3.down * 4;
        }

        /// <summary>Gobb drove into it.</summary>
        void Ram(Vector3 dir)
        {
            var g = Game.I; hitT = .45f; Hp -= Upgrades.Ram * (g.player.OverdriveLeft > 0 ? 2 : 1); flash = 1;
            g.player.Bump(kind >= Foe.Brute && Hp > 0);
            if (Hp <= 0) { Flatten(false); return; }
            knock = dir * (kind == Foe.Boss ? 5 : 9); stun = .7f; wind = -1;
            g.sfx.Play("thud", .8f, 1.2f); g.fx.Sparks(transform.position + Vector3.up * .8f, Palette.Lime, 10); g.fx.Shake(.25f);
        }

        /// <summary>Squashed flat as a pancake. Quiet ones pay nothing: they just drop when the level is clean.</summary>
        public void Flatten(bool quiet)
        {
            var g = Game.I; if (flat > 0) return;
            g.raids.foes.Remove(this); flat = FlatTime; marker.gameObject.SetActive(false);
            Vector3 p = transform.position; bool big = kind == Foe.Boss;
            g.fx.Sparks(p + Vector3.up * .3f, Palette.Lime, big ? 50 : 12); g.fx.Dust(p, Palette.Hex("93C572"), big ? 20 : 4);
            if (quiet) return;
            g.raids.Squashed++;
            g.sfx.Play("slurp", .9f, big ? .4f : Random.Range(.5f, .7f)); g.sfx.Play("thud", big ? 1 : .5f, big ? .7f : 1.4f);
            if (kind >= Foe.Brute) g.field.Burst(p, big ? 100 : 10, big ? 10 : 5);
            double c = System.Math.Round((big ? 120 : kind == Foe.Brute ? 12 : 4) * Levels.Pay(Game.Level));
            g.Earn(c); g.ui.FlyCoins(p + Vector3.up, big ? 24 : 2); g.fx.Text(p + Vector3.up * 1.6f, "SPLAT! +" + UI.Num(c), Palette.Lime, 1);
            if (big) g.BossDown();
        }

        void Update()
        {
            var g = Game.I; float dt = Time.deltaTime;
            flash = Mathf.Max(0, flash - dt * 6); hitT -= dt;
            mpb.SetVector("_BaseColor", new Vector4(1, 1, 1, 1 + flash * .8f)); foreach (var s in skins) s.SetPropertyBlock(mpb);
            if (flat > 0)
            {
                flat -= dt; float k = Mathf.Clamp01((FlatTime - flat) / .1f), size = kind == Foe.Boss ? 2.9f : kind == Foe.Brute ? 1.65f : 1.1f;
                model.localPosition = Vector3.up * (.05f - Mathf.Clamp01(1 - flat / .5f) * .25f);
                model.localRotation = Quaternion.identity;
                model.localScale = new Vector3(Mathf.Lerp(1, 1.6f, k), Mathf.Lerp(1, .07f, k), Mathf.Lerp(1, 1.6f, k)) * size;
                if (flat <= 0) Destroy(gameObject);
                return;
            }
            var pl = g.player; Vector3 me = transform.position, to = pl.transform.position - me; to.y = 0;
            float dist = to.magnitude, touch = .75f + Radius; Vector3 dir = dist > .01f ? to / dist : Vector3.forward;
            // Driving at it, or already on top of it, counts. So does catching it while it climbs out.
            if (g.State == State.Playing && !pl.Dead && hitT <= 0 && rise < Rise * .6f && dist < touch + .2f && pl.Velocity.magnitude > RamSpeed && (dist < touch * .7f || Vector3.Dot(pl.Velocity, -dir) > .3f)) { Ram(-dir); if (Hp <= 0) return; }
            if (rise > 0)
            {
                // Claws its way out of the ground.
                if (rise == Rise) g.sfx.Play("groan", .35f, Random.Range(.8f, 1.2f));
                rise -= dt; float k = Mathf.Clamp01(1 - rise / Rise), deep = kind == Foe.Boss ? 4 : kind == Foe.Brute ? 2.3f : 1.6f;
                model.localPosition = Vector3.down * (deep * (1 - Ease.OutCubic(k))); arms.localRotation = Quaternion.Euler(-80 * (1 - k), 0, 0);
                model.localRotation = Quaternion.Euler(0, 0, Mathf.Sin(Time.time * 22) * 6 * (1 - k));
                if (Random.value < dt * 20) g.fx.Dust(transform.position, g.Theme.Rim, 1);
                if (rise <= 0 && kind == Foe.Boss) g.fx.Shake(.8f);
                return;
            }
            if (g.State != State.Playing) return;

            stun -= dt; rest -= dt; knock = Vector3.Lerp(knock, Vector3.zero, dt * 5);
            bool safe = pl.Dead || g.depot.Contains(pl.transform.position); // it can't follow Gobb into the base
            Vector3 want = dist > touch && stun <= 0 && wind < 0 && slam < 0 ? dir * (safe && dist < 5 ? 0 : speed) : Vector3.zero;
            foreach (var o in g.raids.foes) if (o != this) { Vector3 d = me - o.transform.position; float m = d.magnitude, r = Radius + o.Radius + .15f; if (m < r && m > .01f) want += d / m * 1.6f; }
            vel = Vector3.Lerp(vel, want, dt * 6);
            Vector3 at = g.depot.KeepOut(me + (vel + knock) * dt); float lim = g.Half - .3f;
            transform.position = new Vector3(Mathf.Clamp(at.x, -lim, lim), Mathf.Lerp(me.y, g.field.Floor(at) * .7f, dt * 7), Mathf.Clamp(at.z, -lim, lim));
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(dir), dt * 6);

            // The shuffle: stiff legs, a lurching body and a lolling head.
            float mv = Mathf.Clamp01(vel.magnitude / speed); bob += dt * speed * 3.4f;
            legL.localRotation = Quaternion.Euler(Mathf.Sin(bob) * 34 * mv, 0, 0); legR.localRotation = Quaternion.Euler(-Mathf.Sin(bob) * 34 * mv, 0, 0);
            model.localPosition = Vector3.up * (Mathf.Abs(Mathf.Sin(bob)) * .07f * mv);
            model.localRotation = Quaternion.Euler(stun > 0 ? -22 : 7, 0, Mathf.Sin(bob) * 8 * mv);
            head.localRotation = Quaternion.Euler(0, Mathf.Sin(Time.time * 1.7f + bob * .1f) * 14, Mathf.Sin(Time.time * 2.3f + bob * .1f) * 13);
            float lift = Mathf.Sin(Time.time * 3 + bob * .2f) * 8;
            if (kind == Foe.Boss && BossMoves(dt, dist)) return;
            if (wind >= 0)
            {
                // Arms go up, then come down: time to back off or run it over.
                wind += dt / .5f; lift = wind < .7f ? -75 * wind / .7f : Mathf.Lerp(-75, 35, (wind - .7f) / .3f);
                if (wind >= 1) { wind = -1; rest = 1.3f; if (!safe && dist < touch + .55f) { pl.Hurt(dmg); g.sfx.Play("crunch", .5f, 1.3f); } }
            }
            else if (!safe && stun <= 0 && rest <= 0 && dist < touch + .25f) wind = 0;
            arms.localRotation = Quaternion.Euler(lift, 0, 0);
        }

        /// <summary>The boss slams the ground inside a red ring and calls more zombies. True while it is slamming.</summary>
        bool BossMoves(float dt, float dist)
        {
            var g = Game.I; Vector3 me = transform.position;
            slamT -= dt; callT -= dt;
            if (slam >= 0)
            {
                slam += dt / 1.15f; marker.gameObject.SetActive(true); marker.localScale = Vector3.one * Mathf.Lerp(.5f, 3.7f, slam);
                model.localPosition = Vector3.up * (slam < .7f ? slam * 1.6f : (1 - slam) * 3.7f); arms.localRotation = Quaternion.Euler(-80, 0, 0);
                if (slam < 1) return true;
                slam = -1; slamT = 4.5f; marker.gameObject.SetActive(false);
                g.fx.Boom(me + Vector3.up * .2f, Palette.Rose, 3); g.fx.Dust(me, g.Theme.Rim, 20); g.fx.Shake(1.1f); g.sfx.Play("thud", 1, .6f);
                if (!g.player.Dead && dist < 3.8f) g.player.Hurt(dmg * 1.4f);
                return true;
            }
            if (slamT <= 0 && dist < 5 && stun <= 0) { slam = 0; g.sfx.Play("alarm", .4f, 1.4f); return true; }
            if (callT <= 0) { callT = Hp < MaxHp * .5f ? 6 : 9; g.sfx.Play("groan", 1, .6f); for (int i = 0; i < 4; i++) if (g.raids.foes.Count < 14) g.raids.Spawn(Foe.Walker, g.depot.KeepOut(Vector3.ClampMagnitude(me + Quaternion.Euler(0, i * 90 + 45, 0) * Vector3.forward * 3.5f, g.Half - 1))); }
            return false;
        }
    }
}
