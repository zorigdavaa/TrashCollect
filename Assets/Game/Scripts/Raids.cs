using System.Collections.Generic;
using UnityEngine;

namespace Scrunch
{
    public enum Foe { Crab, Bruiser, Zapper, Boss }

    /// <summary>Runs the raids of a level: warning, drop pods, enemies and all bolts.</summary>
    public class Raids : MonoBehaviour
    {
        struct Bolt { public Vector3 pos, vel; public float dmg, life; public bool friendly; public Enemy target; }
        readonly List<Bolt> bolts = new();
        public readonly List<Enemy> foes = new();
        Batch good, bad;
        int next; float warn = -1, siren; Raid pending; bool bossPending;
        public Enemy Boss { get; private set; }
        public bool Active => foes.Count > 0 || warn >= 0;
        public bool Warning => warn >= 0;

        void Awake()
        {
            good = new Batch(new MeshKit().Ball(Vector3.zero, new(.17f, .17f, .5f), Palette.Sun.A(0), 8).Build("Bolt"), false);
            bad = new Batch(new MeshKit().Ball(Vector3.zero, Vector3.one * .36f, Palette.Rose.A(0), 9).Build("Bad bolt"), false);
        }

        public void StartBoss() { bossPending = true; warn = 3; Game.I.ui.Banner("WARNING", Game.I.Def.bossName + " wants the scrap back", Palette.Rose); Game.I.sfx.Play("alarm"); }

        public Enemy Closest(Vector3 p, float range)
        {
            Enemy b = null; float best = range * range;
            foreach (var e in foes) { if (!e || e.Dropping) continue; float d = (e.transform.position - p).sqrMagnitude; if (e.kind == Foe.Boss) d *= .5f; if (d < best) { best = d; b = e; } }
            return b;
        }
        public void Fire(Vector3 from, Vector3 at, float dmg, bool friendly, float speed, Enemy target = null) => bolts.Add(new Bolt { pos = from, vel = (at - from).normalized * speed, dmg = dmg, friendly = friendly, life = 2.2f, target = target });

        public Enemy Spawn(Foe k, Vector3 at)
        {
            var e = new GameObject(k.ToString()).AddComponent<Enemy>();
            e.transform.SetParent(transform, false); e.transform.position = at;
            e.Build(k); foes.Add(e);
            if (k == Foe.Boss) Boss = e;
            return e;
        }
        public void ClearAll() { foreach (var e in foes.ToArray()) if (e) e.Die(true); foes.Clear(); warn = -1; }

        Vector3 Edge() { float l = Game.I.Half - 2, a = Random.value * 6.283f; var p = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * l * 1.3f; p.x = Mathf.Clamp(p.x, -l, l); p.z = Mathf.Clamp(p.z, -l * .2f, l); return p; }

        void Update()
        {
            var g = Game.I; float dt = Time.deltaTime;
            foes.RemoveAll(e => !e);
            if (g.State == State.Playing)
            {
                if (warn < 0 && next < g.Def.raids.Length && g.field.Progress >= g.Def.raids[next].atProgress && foes.Count == 0)
                {
                    pending = g.Def.raids[next++]; warn = 2.6f;
                    g.ui.Banner("RAID!", "Protect the recycler", Palette.Rose); g.sfx.Play("alarm");
                }
                if (warn >= 0)
                {
                    warn -= dt;
                    if (warn < 0)
                    {
                        if (bossPending) { bossPending = false; Spawn(Foe.Boss, new Vector3(0, 0, 2)); }
                        else
                        {
                            for (int i = 0; i < pending.crabs; i++) Spawn(Foe.Crab, Edge());
                            for (int i = 0; i < pending.bruisers; i++) Spawn(Foe.Bruiser, Edge());
                            for (int i = 0; i < pending.zappers; i++) Spawn(Foe.Zapper, Edge());
                        }
                    }
                }
            }
            for (int i = bolts.Count - 1; i >= 0; i--)
            {
                Bolt b = bolts[i]; b.life -= dt;
                if (b.friendly && b.target) b.vel = Vector3.RotateTowards(b.vel, b.target.transform.position + Vector3.up * .5f - b.pos, dt * 7, 0);
                b.pos += b.vel * dt;
                bool gone = b.life <= 0 || b.pos.y < -.2f;
                if (!gone && b.friendly)
                {
                    foreach (var e in foes)
                    {
                        if (!e || e.Dropping) continue;
                        Vector3 d = b.pos - e.transform.position; d.y = 0;
                        if (d.sqrMagnitude < e.Radius * e.Radius) { e.Hurt(b.dmg); g.fx.Sparks(b.pos, Palette.Sun, 5); gone = true; break; }
                    }
                }
                else if (!gone && g.player && !g.player.Dead)
                {
                    Vector3 d = b.pos - g.player.transform.position; d.y = 0;
                    if (d.sqrMagnitude < .36f) { g.player.Hurt(b.dmg); gone = true; }
                }
                if (gone) { bolts.RemoveAt(i); continue; }
                bolts[i] = b;
                (b.friendly ? good : bad).Add(Matrix4x4.TRS(b.pos, Quaternion.LookRotation(b.vel), Vector3.one), Vector4.one);
            }
            good.Flush(); bad.Flush();
        }
    }

    public class Enemy : MonoBehaviour
    {
        public Foe kind;
        public float Hp, MaxHp;
        public float Radius => kind == Foe.Boss ? 1.6f : kind == Foe.Bruiser ? .85f : .65f;
        public bool Dropping => drop > 0;
        float drop, atk, atk2, flash, bob, speed, dmg, stun, tele = -1;
        Transform model, legs, bar, fill, marker;
        MeshRenderer[] skins; MaterialPropertyBlock mpb;
        Vector3 vel;

        public void Build(Foe k)
        {
            kind = k; mpb = new MaterialPropertyBlock(); bob = Random.value * 6;
            float tough = Levels.Tough(Game.Level);
            MaxHp = Hp = (k == Foe.Crab ? 30 : k == Foe.Bruiser ? 105 : k == Foe.Zapper ? 50 : 1400) * tough;
            dmg = (k == Foe.Crab ? 4.5f : k == Foe.Bruiser ? 12 : k == Foe.Zapper ? 8 : 16) * Mathf.Pow(1.2f, Mathf.Min(Game.Level, 40) - 1);
            speed = k == Foe.Crab ? 2.7f : k == Foe.Bruiser ? 2.9f : k == Foe.Zapper ? 3.3f : 2.7f;
            drop = 1 + Random.value * .6f; atk = 1; atk2 = 5;
            model = new GameObject("Model").transform; model.SetParent(transform, false);
            Color a = Palette.Villain, b = Palette.VillainDark, eye = Palette.Rose.A(0);
            var m = new MeshKit(); var l = new MeshKit();
            switch (k)
            {
                case Foe.Crab:
                    m.Ball(new(0, .42f, 0), new(.85f, .5f, .7f), a, 14).Ball(new(.15f, .58f, .28f), Vector3.one * .15f, eye, 8).Ball(new(-.15f, .58f, .28f), Vector3.one * .15f, eye, 8).Ball(new(.48f, .4f, .36f), new(.32f, .24f, .4f), Palette.Rose, 9).Ball(new(-.48f, .4f, .36f), new(.32f, .24f, .4f), Palette.Rose, 9);
                    for (int i = 0; i < 6; i++) l.Cyl(new((i % 2 * 2 - 1) * .45f, .18f, i / 2 * .25f - .25f), .03f, .06f, .4f, b, new(0, 0, (i % 2 * 2 - 1) * 28), 6);
                    break;
                case Foe.Bruiser:
                    m.Box(new(0, .85f, 0), new(1.05f, .95f, .8f), a).Box(new(0, 1.02f, .4f), new(.7f, .2f, .08f), Palette.Ink).Ball(new(.17f, 1.02f, .45f), new(.16f, .12f, .06f), eye, 7).Ball(new(-.17f, 1.02f, .45f), new(.16f, .12f, .06f), eye, 7).Ball(new(.72f, .6f, .2f), Vector3.one * .5f, Palette.SteelDark, 11).Ball(new(-.72f, .6f, .2f), Vector3.one * .5f, Palette.SteelDark, 11).Cyl(new(.3f, 1.45f, 0), .1f, .01f, .3f, Palette.Cream, new(0, 0, -18), 7).Cyl(new(-.3f, 1.45f, 0), .1f, .01f, .3f, Palette.Cream, new(0, 0, 18), 7);
                    l.Box(new(.25f, .2f, 0), new(.28f, .4f, .4f), b).Box(new(-.25f, .2f, 0), new(.28f, .4f, .4f), b);
                    break;
                case Foe.Zapper:
                    m.Ball(new(0, 1.1f, 0), new(.95f, .36f, .95f), a, 16).Ball(new(0, 1.25f, 0), new(.5f, .42f, .5f), Palette.Sky, 12).Ring(new(0, 1.08f, 0), .46f, .05f, Palette.Rose.A(.3f)).Cyl(new(0, .88f, .1f), .05f, .1f, .24f, Palette.Ink, default, 8);
                    break;
                default:
                    m.Ball(new(0, 1.5f, 0), new(2.5f, 2.1f, 2.2f), a, 24).Ball(new(0, 1.2f, .25f), new(2.1f, 1.3f, 1.9f), b, 20).Box(new(0, 1.85f, .95f), new(1.5f, .42f, .3f), Palette.Ink).Ball(new(.36f, 1.86f, 1.1f), new(.36f, .26f, .12f), eye, 10).Ball(new(-.36f, 1.86f, 1.1f), new(.36f, .26f, .12f), eye, 10)
                        .Ball(new(1.5f, 1f, .5f), Vector3.one * 1.05f, Palette.SteelDark, 14).Ball(new(-1.5f, 1f, .5f), Vector3.one * 1.05f, Palette.SteelDark, 14).Cyl(new(0, 2.58f, 0), .62f, .62f, .22f, Palette.Sun, default, 18);
                    for (int i = 0; i < 6; i++) m.Cyl(Quaternion.Euler(0, i * 60, 0) * new Vector3(0, 2.82f, .56f), .15f, .01f, .36f, Palette.Sun, default, 6);
                    for (int i = 0; i < 5; i++) m.Box(new(i * .26f - .52f, 1.18f, 1.16f), new(.2f, .24f, .1f), Palette.Cream);
                    for (int i = 0; i < 4; i++) l.Cyl(new((i % 2 * 2 - 1) * .8f, .35f, i / 2 * 1.2f - .6f), .2f, .3f, .8f, Palette.Ink, new(0, 0, (i % 2 * 2 - 1) * 14), 9);
                    break;
            }
            m.Spawn("Body", model); if (k != Foe.Zapper) legs = l.Spawn("Legs", model).transform;
            skins = GetComponentsInChildren<MeshRenderer>();
            marker = new MeshKit().Ring(Vector3.zero, 1, .05f, Palette.Rose.A(.2f), default, 32, 5).Spawn("Marker", transform, new(0, .08f, 0)).transform;
            if (k != Foe.Boss)
            {
                bar = new MeshKit().Box(Vector3.zero, new(1.04f, .16f, .05f), Palette.Ink).Spawn("Bar", transform, new(0, k == Foe.Crab ? 1.15f : 1.9f, 0)).transform;
                fill = new MeshKit().Box(new(.5f, 0, -.03f), new(1, .1f, .05f), Palette.Rose.A(.3f)).Spawn("Fill", bar, new(-.5f, 0, 0)).transform;
                bar.gameObject.SetActive(false);
            }
            model.localPosition = Vector3.up * 14;
        }

        public void Hurt(float d)
        {
            if (Hp <= 0) return;
            Hp -= d; if (flash <= 0) flash = kind == Foe.Boss ? .3f : 1;
            if (bar) bar.gameObject.SetActive(true);
            Game.I.sfx.Play("clank", .35f, Random.Range(1f, 1.4f));
            if (Hp <= 0) Die(false);
        }
        public void Die(bool quiet)
        {
            Game.I.raids.foes.Remove(this);
            var p = transform.position;
            Game.I.fx.Boom(p + Vector3.up * .6f, Palette.Rose, kind == Foe.Boss ? 4 : 1.3f);
            if (!quiet)
            {
                Game.I.sfx.Play("boom", kind == Foe.Boss ? 1 : .6f, kind == Foe.Boss ? .7f : Random.Range(1f, 1.3f));
                Game.I.field.Burst(p, kind == Foe.Boss ? 130 : kind == Foe.Bruiser ? 12 : 6, kind == Foe.Boss ? 11 : 5);
                double c = System.Math.Round((kind == Foe.Boss ? 120 : kind == Foe.Bruiser ? 10 : 5) * Levels.Pay(Game.Level));
                Game.I.Earn(c); Game.I.ui.FlyCoins(p + Vector3.up, kind == Foe.Boss ? 24 : 4);
                Game.I.fx.Text(p + Vector3.up * 2, "+" + UI.Num(c), Palette.Sun, 1.2f);
                if (kind == Foe.Boss) Game.I.BossDown();
            }
            Destroy(gameObject);
        }

        void Update()
        {
            var g = Game.I; float dt = Time.deltaTime;
            flash = Mathf.Max(0, flash - dt * 7);
            mpb.SetVector("_BaseColor", new Vector4(1, 1, 1, 1 + flash * .9f));
            foreach (var s in skins) s.SetPropertyBlock(mpb);
            if (drop > 0)
            {
                drop -= dt;
                float k = Mathf.Clamp01(drop / .45f);
                model.localPosition = Vector3.up * 14 * k * k;
                marker.localScale = Vector3.one * Radius * (1.2f + .15f * Mathf.Sin(Time.time * 14));
                if (drop <= 0) { marker.gameObject.SetActive(false); g.fx.Dust(transform.position, g.Theme.Rim, 10); g.fx.Shake(kind == Foe.Boss ? 1 : .15f); g.sfx.Play("thud", kind == Foe.Boss ? 1 : .5f, kind == Foe.Boss ? .7f : 1.1f); }
                return;
            }
            if (g.State != State.Playing) return;
            bob += dt * speed * 4;
            atk -= dt; atk2 -= dt;
            var pl = g.player; Vector3 me = transform.position;
            bool goPlayer = kind != Foe.Crab && !pl.Dead;
            Vector3 target = goPlayer ? pl.transform.position : g.depot.transform.position, to = target - me; to.y = 0;
            float dist = to.magnitude, stop = kind == Foe.Zapper ? 6 : kind == Foe.Boss ? 2.2f : goPlayer ? 1.1f : 2.1f;
            Vector3 want = dist > stop ? to / dist * speed : Vector3.zero;
            if (tele >= 0) want = Vector3.zero;
            foreach (var o in g.raids.foes) if (o && o != this) { Vector3 d = me - o.transform.position; float m = d.magnitude; if (m < 1.1f && m > .01f) want += d / m * 2; }
            vel = Vector3.Lerp(vel, want, dt * 6);
            transform.position = new Vector3(Mathf.Clamp(me.x + vel.x * dt, -g.Half, g.Half), 0, Mathf.Clamp(me.z + vel.z * dt, -g.Half, g.Half));
            if (dist > .1f) transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(to), dt * 7);
            float mv = vel.magnitude / speed;
            model.localPosition = Vector3.up * (kind == Foe.Zapper ? Mathf.Sin(bob * .3f) * .12f : Mathf.Abs(Mathf.Sin(bob)) * .1f * mv);
            model.localRotation = Quaternion.Euler(0, 0, Mathf.Sin(bob) * 7 * mv);

            if (kind == Foe.Boss) BossMoves(dt, dist);
            else if (kind == Foe.Zapper) { if (dist < 7.5f && atk <= 0) { atk = 2.1f; g.raids.Fire(me + Vector3.up * .9f, target + Vector3.up * .5f, dmg, false, 6.5f); g.sfx.Play("zap", .5f); } }
            else if (dist < stop + .35f && atk <= 0)
            {
                atk = kind == Foe.Crab ? .8f : 1.25f;
                model.localPosition += transform.InverseTransformDirection(to.normalized) * .4f;
                if (goPlayer) pl.Hurt(dmg); else { g.depot.Hurt(dmg); g.fx.Sparks(target + Vector3.up, Palette.Rose, 4); }
            }
            if (bar) { bar.rotation = Camera.main.transform.rotation; fill.localScale = new Vector3(Mathf.Max(.01f, Hp / MaxHp), 1, 1); }
        }

        void BossMoves(float dt, float dist)
        {
            var g = Game.I; Vector3 me = transform.position;
            if (tele >= 0)
            {
                // Slam: a growing red ring says exactly where it will hit and when.
                tele += dt / 1.15f;
                marker.gameObject.SetActive(true); marker.localScale = Vector3.one * Mathf.Lerp(.5f, 3.7f, tele);
                model.localPosition = Vector3.up * (tele < .7f ? tele * 1.6f : (1 - tele) * 3.7f);
                if (tele >= 1)
                {
                    tele = -1; atk = 4.2f; marker.gameObject.SetActive(false);
                    g.fx.Boom(me + Vector3.up * .2f, Palette.Rose, 3); g.fx.Dust(me, g.Theme.Rim, 20); g.fx.Shake(1.1f); g.sfx.Play("thud", 1, .6f);
                    if (!g.player.Dead && (g.player.transform.position - me).magnitude < 3.8f) g.player.Hurt(dmg * 1.6f);
                }
                return;
            }
            if (atk <= 0 && dist < 5) { tele = 0; g.sfx.Play("alarm", .4f, 1.4f); return; }
            if (atk2 <= 0)
            {
                atk2 = Hp < MaxHp * .5f ? 3.2f : 5;
                int n = Hp < MaxHp * .5f ? 14 : 9;
                for (int i = 0; i < n; i++) { Vector3 d = Quaternion.Euler(0, i * 360f / n + bob * 10, 0) * Vector3.forward; g.raids.Fire(me + Vector3.up * .7f + d * 1.4f, me + Vector3.up * .5f + d * 12, dmg * .7f, false, 5.5f); }
                g.sfx.Play("zap", .9f, .7f);
            }
        }
    }
}
