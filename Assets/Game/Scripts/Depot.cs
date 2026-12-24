using System.Collections.Generic;
using UnityEngine;

namespace Scrunch
{
    /// <summary>The recycler: buys pucks, and is what raiders come to smash. Losing it loses the level.</summary>
    public class Depot : MonoBehaviour
    {
        public const float SellRadius = 3.3f;
        struct Fly { public Vector3 from; public float t, value; public Vector4 col; }
        readonly List<Fly> flying = new();
        Batch puck;
        Transform top, fan;
        float bump, flash, saidT;
        double said;
        MeshRenderer[] skins; MaterialPropertyBlock mpb;
        readonly List<Transform> turrets = new();
        readonly List<float> turretT = new();
        public float Hp { get; private set; }
        public float MaxHp { get; private set; }

        public void Build()
        {
            mpb = new MaterialPropertyBlock();
            Hp = MaxHp = 140 * Mathf.Pow(1.24f, Mathf.Min(Game.Level, 40) - 1);
            new MeshKit().Cyl(new(0, .06f, 0), 1.75f, 1.65f, .14f, Palette.Cream, default, 32).Ring(new(0, .12f, 0), 1.68f, .06f, Palette.Sun, default, 32).Spawn("Pad", transform);
            top = new MeshKit().Box(new(0, .75f, 0), new(1.7f, 1.15f, 1.5f), Palette.Mint).Box(new(0, .3f, 0), new(1.85f, .3f, 1.65f), Palette.Ink).Cyl(new(0, 1.62f, 0), .55f, 1f, .7f, Palette.Sun, default, 20, Palette.Ink)
                .Ring(new(0, 1.97f, 0), 1f, .08f, Palette.Cream, default, 24).Ball(new(.42f, .85f, .74f), new(.3f, .36f, .12f), Palette.Ink, 10).Ball(new(-.42f, .85f, .74f), new(.3f, .36f, .12f), Palette.Ink, 10)
                .Ball(new(.45f, .9f, .79f), new(.1f, .12f, .06f), Palette.White, 7).Ball(new(-.39f, .9f, .79f), new(.1f, .12f, .06f), Palette.White, 7).Box(new(0, .55f, .76f), new(.5f, .09f, .06f), Palette.Ink).Spawn("Recycler", transform, new(0, .1f, 0)).transform;
            fan = new MeshKit().Box(Vector3.zero, new(1.1f, .06f, .18f), Palette.Steel).Box(Vector3.zero, new(.18f, .06f, 1.1f), Palette.Steel).Spawn("Grinder", transform, new(0, 2.12f, 0)).transform;
            top.localRotation = Quaternion.Euler(0, 180, 0);
            skins = GetComponentsInChildren<MeshRenderer>();
            puck = new Batch(new MeshKit().Cyl(new(0, 0, 0), .27f, .27f, .15f, Color.white, default, 6).Build("Sold puck"));
            Turrets();
            Upgrades.Changed += Turrets;
        }
        void OnDestroy() => Upgrades.Changed -= Turrets;

        void Turrets()
        {
            while (turrets.Count < Upgrades.L(Up.Turrets))
            {
                int i = turrets.Count;
                Vector3 at = new Vector3(i % 2 == 0 ? -2.7f : 2.7f, 0, i < 2 ? .4f : 2.3f);
                new MeshKit().Cyl(new(0, .25f, 0), .42f, .3f, .5f, Palette.Ink, default, 12).Spawn("Turret base", transform, at);
                var t = new MeshKit().Ball(Vector3.zero, new(.6f, .5f, .6f), Palette.Sky, 14).Cyl(new(.13f, 0, .38f), .07f, .09f, .5f, Palette.Steel, new(90, 0, 0), 9, Palette.Sun).Cyl(new(-.13f, 0, .38f), .07f, .09f, .5f, Palette.Steel, new(90, 0, 0), 9, Palette.Sun).Spawn("Turret", transform, at + Vector3.up * .68f).transform;
                turrets.Add(t); turretT.Add(0);
            }
        }

        public void Receive(Vector3 from, float value, Vector4 col)
        {
            double pay = System.Math.Max(1, System.Math.Round(value * Upgrades.Value * Levels.Pay(Game.Level)));
            Game.I.Earn(pay); said += pay; saidT = .35f;
            flying.Add(new Fly { from = from, value = value, col = col });
        }

        public void Hurt(float d)
        {
            if (Game.I.State != State.Playing) return;
            Hp -= d; flash = 1;
            if (Random.value < .3f) Game.I.sfx.Play("clank", .5f, Random.Range(.8f, 1.1f));
            if (Hp <= 0) { Hp = 0; Game.I.fx.Boom(transform.position + Vector3.up, Palette.Coral, 3); Game.I.sfx.Play("boom"); Game.I.Lose(); }
        }
        public void Repair() => Hp = MaxHp;

        void Update()
        {
            float dt = Time.deltaTime;
            bump = Mathf.Max(0, bump - dt * 5); flash = Mathf.Max(0, flash - dt * 5);
            for (int i = flying.Count - 1; i >= 0; i--)
            {
                Fly f = flying[i]; f.t += dt * 3.2f;
                Vector3 to = transform.position + Vector3.up * 2;
                if (f.t >= 1)
                {
                    flying.RemoveAt(i); bump = 1;
                    Game.I.sfx.Play("coin", .5f, 1 + Mathf.Min(flying.Count, 12) * .03f);
                    Game.I.fx.Sparks(to, Palette.Sun, 4);
                    Game.I.ui.FlyCoins(to, 2);
                    continue;
                }
                flying[i] = f;
                puck.Add(Matrix4x4.TRS(Vector3.Lerp(f.from, to, f.t) + Vector3.up * Mathf.Sin(f.t * Mathf.PI) * 1.6f, Quaternion.Euler(f.t * 600, f.t * 300, 0), Vector3.one), f.col);
            }
            puck.Flush();
            if (said > 0) { saidT -= dt; if (saidT <= 0) { Game.I.fx.Text(transform.position + Vector3.up * 3.3f, "+" + UI.Num(said), Palette.Sun, 1.6f); said = 0; } }
            fan.Rotate(0, dt * (120 + bump * 900), 0);
            top.localScale = new Vector3(1 + bump * .1f, 1 - bump * .12f + Mathf.Sin(Time.time * 2.4f) * .012f, 1 + bump * .1f);
            mpb.SetVector("_BaseColor", new Vector4(1, 1, 1, 1 + flash * .6f));
            foreach (var s in skins) s.SetPropertyBlock(mpb);

            for (int i = 0; i < turrets.Count; i++)
            {
                turretT[i] -= dt;
                Enemy e = Game.I.raids.Closest(turrets[i].position, 9);
                if (!e) { turrets[i].localRotation = Quaternion.Slerp(turrets[i].localRotation, Quaternion.Euler(0, Mathf.Sin(Time.time * .7f + i) * 50, 0), dt * 2); continue; }
                Vector3 aim = e.transform.position + Vector3.up * .5f;
                turrets[i].rotation = Quaternion.Slerp(turrets[i].rotation, Quaternion.LookRotation(aim - turrets[i].position), dt * 12);
                if (turretT[i] > 0) continue;
                turretT[i] = .55f;
                Game.I.raids.Fire(turrets[i].position + turrets[i].forward * .6f, aim, Upgrades.Damage * .7f, true, 18, e);
                Game.I.sfx.Play("laser", .2f, .8f);
            }
        }
    }

    /// <summary>Helper drone: finds trash, swallows a load, flies it home.</summary>
    public class Drone : MonoBehaviour, IEater
    {
        int load; float value, budget, think; Vector3 goal, vel; Transform rotor; int index;
        public Vector3 Mouth => transform.position;
        public static float LoadSize => 10 + 2 * Upgrades.L(Up.Drones);
        public void Build(int i)
        {
            index = i;
            new MeshKit().Ball(Vector3.zero, new(.55f, .38f, .55f), Palette.Cream, 14).Ball(new(0, .02f, .2f), new(.3f, .2f, .2f), Palette.Ink, 10).Ball(new(0, .03f, .29f), new(.1f, .1f, .06f), Palette.Lime.A(0), 7).Cyl(new(0, -.2f, 0), .16f, .08f, .16f, Palette.Coral, default, 10).Cyl(new(0, .24f, 0), .03f, .03f, .14f, Palette.Ink, default, 6).Spawn("Drone body", transform);
            rotor = new MeshKit().Box(Vector3.zero, new(.8f, .025f, .1f), Palette.Sky).Spawn("Rotor", transform, new(0, .32f, 0)).transform;
        }
        public void Eat(Kind k, float v, Vector4 c, bool gold) { load++; value += v; }
        void Update()
        {
            var g = Game.I; float dt = Time.deltaTime;
            rotor.Rotate(0, dt * 1500, 0);
            bool full = load >= LoadSize || g.State == State.Finishing;
            think -= dt;
            if (full) goal = g.Home;
            else if (think <= 0) { think = .7f + index * .13f; if (!g.field.Nearest(transform.position + Quaternion.Euler(0, index * 72, 0) * Vector3.forward * 2.5f, out goal, false)) goal = g.Home + Vector3.forward * (2 + index); }
            Vector3 to = goal - transform.position; to.y = 0;
            vel = Vector3.Lerp(vel, Vector3.ClampMagnitude(to * 3, 5.5f), dt * 4);
            Vector3 p = transform.position + vel * dt; p.y = 1.7f + Mathf.Sin(Time.time * 3 + index) * .12f;
            transform.position = p;
            if (vel.sqrMagnitude > .3f) transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(vel) * Quaternion.Euler(vel.magnitude * 3, 0, 0), dt * 8);
            if (full && load > 0 && to.magnitude < 1.2f) { g.depot.Receive(p, value, Palette.Cream.Lin()); load = 0; value = 0; }
            if (!full && g.State == State.Playing) { budget = Mathf.Min(2, budget + dt * 5); g.field.Suck(this, p, 1.1f, ref budget, 0); }
        }
    }
}
