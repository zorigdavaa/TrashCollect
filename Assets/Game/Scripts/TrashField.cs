using System.Collections.Generic;
using UnityEngine;

namespace Scrunch
{
    public enum Kind { Can, Bottle, Carton, Bag, Tire, Gear, Boot, Chip, Panel, Sludge, Barrel, Fridge, Wreck }

    public interface IEater
    {
        Vector3 Mouth { get; }
        void Eat(Kind kind, float value, Vector4 color, bool golden);
    }

    /// <summary>All the trash in a level: plain structs, drawn in batches, so a level can hold well over a thousand pieces.</summary>
    public class TrashField : MonoBehaviour
    {
        enum S : byte { Gone, Idle, Sucked, Falling }
        struct Item
        {
            public Vector3 pos, vel, from;
            public Quaternion rot;
            public float scale, t, dur, hp, maxHp, heapY, spin;
            public Vector4 col;
            public Kind kind;
            public S state;
            public short heap;
            public bool counted, golden;
            public IEater eater;
        }

        public const int BigWeight = 6;
        Item[] items;
        int[] heapLeft, heapTotal;
        Batch[] batches;
        int total, cleared, cursor;
        float gravity;
        bool water;
        Ground ground;
        public float Progress => total == 0 ? 1 : (float)cleared / total;
        public int LiveCount { get; private set; }

        static bool Big(Kind k) => k >= Kind.Barrel;
        static float Worth(Kind k) => k == Kind.Gear || k == Kind.Chip || k == Kind.Panel ? 2f : k == Kind.Tire || k == Kind.Sludge ? 1.5f : 1f;

        public void Build(LevelDef d, Theme th, Ground g)
        {
            ground = g; gravity = th.Gravity; water = d.water;
            batches = new Batch[System.Enum.GetValues(typeof(Kind)).Length];
            for (int i = 0; i < batches.Length; i++) batches[i] = new Batch(MakeMesh((Kind)i, d.place));

            var r = new System.Random(d.seed);
            float F(float a, float b) => a + (float)r.NextDouble() * (b - a);
            Kind[] small = d.water ? new[] { Kind.Bottle, Kind.Can, Kind.Bag, Kind.Sludge, Kind.Sludge, Kind.Sludge, Kind.Tire, Kind.Boot }
                : d.place == Place.Earth ? new[] { Kind.Can, Kind.Bottle, Kind.Carton, Kind.Bag, Kind.Tire, Kind.Boot, Kind.Carton, Kind.Can }
                : new[] { Kind.Gear, Kind.Chip, Kind.Panel, Kind.Can, Kind.Tire, Kind.Panel, Kind.Carton, Kind.Chip };
            items = new Item[d.smallTrash + d.bigTrash + 500];
            heapLeft = new int[d.heaps]; heapTotal = new int[d.heaps];
            var centres = new Vector3[d.heaps];
            float lim = d.halfSize - 1.2f;
            Vector3 home = Game.HomeFor(d);
            Vector3 Spot(float keep)
            {
                for (int k = 0; k < 40; k++)
                {
                    var p = new Vector3(F(-lim, lim), 0, F(-lim, lim));
                    if ((p - home).sqrMagnitude > keep * keep) return p;
                }
                return Vector3.zero;
            }
            for (int h = 0; h < d.heaps; h++) centres[h] = Spot(6.5f);

            for (int i = 0; i < d.smallTrash; i++)
            {
                var it = new Item { state = S.Idle, counted = true, heap = -1, kind = small[r.Next(small.Length)] };
                if (d.heaps > 0 && r.NextDouble() < .5)
                {
                    int h = r.Next(d.heaps);
                    float rad = Mathf.Sqrt(F(0, 1)) * 2.6f, a = F(0, 6.283f);
                    it.pos = centres[h] + new Vector3(Mathf.Cos(a) * rad, 0, Mathf.Sin(a) * rad);
                    it.pos.x = Mathf.Clamp(it.pos.x, -lim, lim); it.pos.z = Mathf.Clamp(it.pos.z, -lim, lim);
                    it.heap = (short)h; heapTotal[h]++; heapLeft[h]++;
                    it.heapY = water ? 0 : (1 - rad / 2.6f) * 1.9f * F(.3f, 1);
                }
                else it.pos = Spot(3.6f);
                it.scale = F(.85f, 1.25f);
                it.golden = r.NextDouble() < .012;
                Dress(ref it, r);
                items[i] = it;
            }
            for (int i = 0; i < d.bigTrash; i++)
            {
                var it = new Item { state = S.Idle, counted = true, heap = -1, kind = (Kind)((int)Kind.Barrel + (water ? 0 : r.Next(3))), pos = Spot(7), scale = 1 };
                it.maxHp = it.hp = (it.kind == Kind.Barrel ? 5 : it.kind == Kind.Fridge ? 8 : 13) * Mathf.Pow(1.2f, Mathf.Min(Game.Level, 30) - 1);
                Dress(ref it, r);
                items[d.smallTrash + i] = it;
            }
            cursor = d.smallTrash + d.bigTrash;
            total = d.smallTrash + d.bigTrash * BigWeight;
        }

        static void Dress(ref Item it, System.Random r)
        {
            float yaw = (float)r.NextDouble() * 360;
            it.rot = Quaternion.Euler(Big(it.kind) || it.kind == Kind.Sludge ? 0 : (float)(r.NextDouble() - .5) * 70, yaw, Big(it.kind) || it.kind == Kind.Sludge ? 0 : (float)(r.NextDouble() - .5) * 70);
            it.col = it.golden ? new Vector4(1.6f, 1.05f, .18f, 1.12f) : it.kind == Kind.Sludge ? Vector4.one : Palette.Trash[r.Next(Palette.Trash.Length)].Lin();
            it.spin = (float)r.NextDouble() * 6.28f;
        }

        /// <summary>Throws loose pieces out of a point. They are worth coins but never count toward the level.</summary>
        public void Burst(Vector3 at, int n, float force = 5)
        {
            var r = new System.Random((int)(Time.time * 1000) + cursor);
            Kind[] k = { Kind.Gear, Kind.Chip, Kind.Can, Kind.Panel };
            int baseI = items.Length - 500;
            for (int j = 0; j < n; j++)
            {
                int slot = -1;
                for (int s = 0; s < 500; s++) { int q = baseI + (cursor + s) % 500; if (items[q].state == S.Gone) { slot = q; cursor = q - baseI + 1; break; } }
                if (slot < 0) return;
                float a = (float)r.NextDouble() * 6.283f, f = force * (.4f + .6f * (float)r.NextDouble());
                var it = new Item { state = S.Falling, heap = -1, kind = k[r.Next(k.Length)], pos = at + Vector3.up * .6f, scale = .9f, vel = new Vector3(Mathf.Cos(a) * f * .7f, f * 1.1f, Mathf.Sin(a) * f * .7f), golden = r.NextDouble() < .04 };
                Dress(ref it, r);
                items[slot] = it;
            }
        }

        /// <summary>Pull trash near a point into an eater. Budget is how many pieces may still start moving.</summary>
        public int Suck(IEater e, Vector3 c, float radius, ref float budget, float power)
        {
            int started = 0;
            float r2 = radius * radius, dt = Time.deltaTime;
            for (int i = 0; i < items.Length; i++)
            {
                ref Item it = ref items[i];
                if (it.state != S.Idle && !(it.state == S.Falling && it.t > .35f)) continue;
                float dx = it.pos.x - c.x, dz = it.pos.z - c.z;
                if (Big(it.kind))
                {
                    float rr = radius + .5f;
                    if (dx * dx + dz * dz > rr * rr) continue;
                    it.hp -= power * dt;
                    it.t = 1;
                    ground.Paint(it.pos, 1.2f * dt * 3);
                    if (Random.value < dt * 20) Game.I.fx.Dust(it.pos + Vector3.up * .8f, Palette.Cream, 1);
                    if (it.hp <= 0)
                    {
                        it.state = S.Gone; Count(ref it);
                        ground.Paint(it.pos, 3f);
                        Burst(it.pos, it.kind == Kind.Barrel ? 9 : it.kind == Kind.Fridge ? 14 : 20, 6);
                        Game.I.fx.Boom(it.pos + Vector3.up * .5f, Palette.Sun, 1.2f);
                        Game.I.sfx.Play("break", 1, .9f + Random.value * .2f);
                    }
                    continue;
                }
                if (budget < 1 || dx * dx + dz * dz > r2) continue;
                budget--; started++;
                Take(ref it, e, .22f + Mathf.Sqrt(dx * dx + dz * dz) * .055f);
            }
            return started;
        }

        void Take(ref Item it, IEater e, float dur)
        {
            it.from = it.pos; it.t = 0; it.dur = dur; it.eater = e; it.state = S.Sucked;
            if (it.heap >= 0) heapLeft[it.heap]--;
            if (it.counted) ground.Paint(it.pos, 1.55f);
            Count(ref it);
        }
        void Count(ref Item it) { if (it.counted) { cleared += Big(it.kind) ? BigWeight : 1; it.counted = false; } }

        /// <summary>End of level: every last piece swirls into the robot.</summary>
        public void TakeEverything(IEater e)
        {
            for (int i = 0; i < items.Length; i++)
            {
                ref Item it = ref items[i];
                if (it.state != S.Idle && it.state != S.Falling) continue;
                if (Big(it.kind)) { it.state = S.Gone; Count(ref it); Game.I.fx.Boom(it.pos, Palette.Sun, 1); continue; }
                Take(ref it, e, .5f + Random.value * .9f);
            }
        }

        public bool Nearest(Vector3 p, out Vector3 at, bool bigToo = true)
        {
            float best = float.MaxValue; at = p;
            for (int i = 0; i < items.Length; i++)
            {
                if (items[i].state != S.Idle || (!bigToo && Big(items[i].kind))) continue;
                float d = (items[i].pos - p).sqrMagnitude;
                if (d < best) { best = d; at = items[i].pos; }
            }
            return best < float.MaxValue;
        }

        void Update()
        {
            if (items == null) return;
            float dt = Time.deltaTime, time = Time.time;
            Vector3 cam = Game.I.player ? Game.I.player.transform.position : Vector3.zero;
            Vector3 pv = Game.I.player ? Game.I.player.Velocity : Vector3.zero;
            float lim = Game.I.Half - .5f;
            int live = 0;
            for (int i = 0; i < items.Length; i++)
            {
                ref Item it = ref items[i];
                if (it.state == S.Gone) continue;
                live++;
                Vector3 p = it.pos, s = Vector3.one * it.scale;
                Quaternion rot = it.rot;
                switch (it.state)
                {
                    case S.Idle:
                        if (it.heap >= 0)
                        {
                            float want = it.heapY * heapLeft[it.heap] / Mathf.Max(1, heapTotal[it.heap]);
                            it.pos.y = Mathf.MoveTowards(it.pos.y, want, dt * 3);
                        }
                        p = it.pos;
                        float ddx = p.x - cam.x, ddz = p.z - cam.z, dd = ddx * ddx + ddz * ddz;
                        if (dd < .8f && !Big(it.kind))
                        {
                            // The robot shoves trash it can't swallow yet.
                            it.pos.x = Mathf.Clamp(p.x + (ddx * 3 + pv.x * .5f) * dt * 2, -lim, lim);
                            it.pos.z = Mathf.Clamp(p.z + (ddz * 3 + pv.z * .5f) * dt * 2, -lim, lim);
                        }
                        if (water) { p.y += Mathf.Sin(time * 1.7f + it.spin) * .07f - .03f; rot = Quaternion.Euler(Mathf.Sin(time * 1.3f + it.spin) * 8, 0, 0) * rot; }
                        if (it.kind == Kind.Sludge) { float w = 1 + Mathf.Sin(time * 2.2f + it.spin) * .1f; s = new Vector3(it.scale * w, it.scale / w, it.scale * w); }
                        if (Big(it.kind))
                        {
                            if (it.t > 0)
                            {
                                float k = 1 - it.hp / it.maxHp;
                                p += new Vector3(Mathf.Sin(time * 60), 0, Mathf.Cos(time * 53)) * (.03f + .07f * k);
                                s *= 1 + .06f * Mathf.Sin(time * 40) * k;
                                it.t -= dt * 5;
                            }
                        }
                        else if (dd > 21 * 21) continue;
                        if (it.golden) p.y += .15f + Mathf.Sin(time * 4 + it.spin) * .08f;
                        break;
                    case S.Falling:
                        it.t += dt;
                        it.vel.y -= gravity * dt;
                        it.pos += it.vel * dt;
                        it.pos.x = Mathf.Clamp(it.pos.x, -lim, lim); it.pos.z = Mathf.Clamp(it.pos.z, -lim, lim);
                        rot = Quaternion.Euler(it.t * 300, it.t * 200, 0) * it.rot;
                        if (it.pos.y <= 0) { it.pos.y = 0; it.vel = new Vector3(it.vel.x * .5f, -it.vel.y * .4f, it.vel.z * .5f); if (it.vel.y < 1) { it.state = S.Idle; it.t = 0; } }
                        p = it.pos;
                        break;
                    case S.Sucked:
                        it.t += dt / it.dur;
                        if (it.t >= 1)
                        {
                            it.state = S.Gone;
                            it.eater?.Eat(it.kind, Worth(it.kind) * (it.golden ? 12 : 1), it.col, it.golden);
                            it.eater = null;
                            continue;
                        }
                        // Accelerating spiral toward the mouth, stretching on the way in.
                        float e = it.t * it.t * it.t;
                        Vector3 m = it.eater.Mouth, line = m - it.from, side = Vector3.Cross(Vector3.up, line).normalized;
                        p = it.from + line * e + Vector3.up * (Mathf.Sin(it.t * Mathf.PI) * .7f) + side * (Mathf.Sin(it.t * Mathf.PI * 1.5f + it.spin) * .35f * (1 - it.t));
                        rot = Quaternion.Euler(it.t * 500, it.t * 720, 0) * it.rot;
                        s *= Mathf.Lerp(1.1f, .35f, it.t * it.t);
                        it.pos = p;
                        break;
                }
                batches[(int)it.kind].Add(Matrix4x4.TRS(p, rot, s), it.col);
            }
            LiveCount = live;
            foreach (var b in batches) b.Flush();
        }

        static Mesh MakeMesh(Kind k, Place place)
        {
            Color W = Color.white, G = Palette.Steel, D = Palette.SteelDark, I = Palette.InkSoft;
            var m = new MeshKit();
            switch (k)
            {
                case Kind.Can: m.Cyl(new(0, .2f, 0), .13f, .13f, .3f, W, default, 10, G).Cyl(new(0, .37f, 0), .13f, .1f, .04f, G, default, 10).Cyl(new(0, .2f, 0), .133f, .133f, .09f, Palette.Cream, default, 10); break;
                case Kind.Bottle: m.Cyl(new(0, .18f, 0), .11f, .11f, .3f, W, default, 9).Cyl(new(0, .39f, 0), .11f, .045f, .12f, W, default, 9).Cyl(new(0, .48f, 0), .055f, .055f, .07f, Palette.Cream, default, 8); break;
                case Kind.Carton: m.Box(new(0, .18f, 0), new(.42f, .32f, .34f), Palette.Wood, default, .05f).Box(new(0, .345f, 0), new(.43f, .02f, .08f), W, default, .1f).Box(new(.2f, .38f, 0), new(.2f, .02f, .32f), Palette.Wood, new(0, 0, 40), .1f); break;
                case Kind.Bag: m.Ball(new(0, .2f, 0), new(.46f, .4f, .46f), W, 9).Cyl(new(0, .42f, 0), .05f, .12f, .14f, W, default, 7); break;
                case Kind.Tire: m.Ring(new(0, .1f, 0), .2f, .1f, I, default, 14, 6).Cyl(new(0, .1f, 0), .1f, .1f, .06f, W, default, 8); break;
                case Kind.Gear: m.Cyl(new(0, .08f, 0), .18f, .18f, .12f, W, default, 10).Cyl(new(0, .08f, 0), .07f, .07f, .15f, I, default, 8); for (int i = 0; i < 6; i++) m.Box(Quaternion.Euler(0, i * 60, 0) * new Vector3(.2f, .08f, 0), new(.1f, .11f, .09f), W, new(0, i * 60, 0)); break;
                case Kind.Boot: m.Cyl(new(0, .24f, -.06f), .1f, .11f, .3f, W, default, 9).Ball(new(0, .1f, .06f), new(.21f, .2f, .36f), W, 9).Box(new(0, .03f, .03f), new(.22f, .05f, .38f), I); break;
                case Kind.Chip: m.Box(new(0, .06f, 0), new(.36f, .06f, .3f), Palette.Mint, default, .05f).Box(new(0, .11f, 0), new(.16f, .07f, .14f), W).Box(new(.13f, .1f, .08f), new(.05f, .06f, .05f), Palette.Sun); break;
                case Kind.Panel: m.Box(new(0, .06f, 0), new(.5f, .05f, .32f), Palette.Sky, default, .05f).Box(new(0, .09f, 0), new(.03f, .02f, .32f), W).Box(new(0, .09f, 0), new(.5f, .02f, .03f), W); break;
                case Kind.Sludge: m.Ball(new(0, .02f, 0), new(.62f, .3f, .55f), Palette.Sludge, 11).Ball(new(.2f, .05f, .16f), new(.26f, .2f, .26f), Palette.Hex("57553A"), 8).Ball(new(-.14f, .12f, .02f), new(.1f, .08f, .1f), Palette.Hex("8B8A5C"), 6); break;
                case Kind.Barrel: m.Cyl(new(0, .55f, 0), .42f, .42f, 1.05f, W, default, 14, G).Ring(new(0, .3f, 0), .42f, .04f, G).Ring(new(0, .8f, 0), .42f, .04f, G).Box(new(0, .55f, .41f), new(.3f, .3f, .06f), Palette.Sun, new(0, 0, 45)); break;
                case Kind.Fridge:
                    if (place == Place.Earth) m.Box(new(0, .85f, 0), new(1, 1.7f, .8f), W).Box(new(0, 1.2f, .41f), new(.92f, .02f, .02f), I).Box(new(.35f, 1.4f, .44f), new(.06f, .3f, .08f), G).Box(new(.35f, .85f, .44f), new(.06f, .4f, .08f), G);
                    else m.Cyl(new(0, .7f, 0), .5f, .32f, 1.1f, W, new(12, 0, 8), 12, G).Cyl(new(.1f, 1.45f, .1f), .75f, .1f, .35f, Palette.Cream, new(200, 0, 8), 14).Cyl(new(.13f, 1.7f, .16f), .03f, .03f, .5f, I, new(20, 0, 8), 6); // dead antenna dish
                    break;
                default:
                    if (place == Place.Earth) m.Box(new(0, .55f, 0), new(1.2f, .55f, 2.3f), W).Box(new(0, 1, -.1f), new(1.05f, .5f, 1.1f), Palette.Cream).Box(new(0, 1, .46f), new(.9f, .32f, .04f), I).Ball(new(.38f, .6f, 1.15f), new(.22f, .22f, .1f), Palette.Sun, 8).Ball(new(-.38f, .6f, 1.15f), new(.22f, .22f, .1f), Palette.Sun, 8);
                    else if (place == Place.Moon) m.Box(new(0, .8f, 0), new(.9f, .9f, .9f), Palette.Sun).Box(new(1.25f, .8f, 0), new(1.4f, .06f, .8f), Palette.Sky, new(0, 0, 14)).Box(new(-1.2f, .7f, 0), new(1.3f, .06f, .8f), Palette.Sky, new(0, 0, 20)).Cyl(new(0, 1.45f, 0), .1f, .4f, .3f, W); // satellite
                    else m.Box(new(0, .7f, 0), new(1.2f, .35f, 1.8f), W).Box(new(0, .95f, -.2f), new(1.4f, .05f, 1.2f), Palette.Sky).Cyl(new(.3f, 1.3f, .6f), .05f, .05f, .8f, G, default, 6).Box(new(.3f, 1.7f, .65f), new(.35f, .2f, .2f), Palette.Cream); // rover
                    if (place != Place.Moon) for (int i = 0; i < 4; i++) m.Cyl(new((i & 1) * 1.24f - .62f, .3f, (i >> 1) * 1.4f - .7f), .3f, .3f, .2f, I, new(0, 0, 90), 12, G);
                    break;
            }
            return m.Build("Trash " + k);
        }
    }
}
