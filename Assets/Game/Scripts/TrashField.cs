using System.Collections.Generic;
using UnityEngine;

namespace Scrunch
{
    public enum Kind { Can, Bottle, Carton, Bag, Tire, Gear, Boot, Chip, Panel, Sludge, Bolt, Pipe, Slime, Core, Bone, Barrel, Fridge, Wreck }

    public interface IEater
    {
        Vector3 Mouth { get; }
        void Eat(Kind kind, float value, Vector4 color, bool golden);
    }

    /// <summary>All the trash in a level, in three sorted layers: plain structs, drawn in batches, so a level can hold well over a thousand pieces.</summary>
    public class TrashField : MonoBehaviour
    {
        enum S : byte { Gone, Idle, Sucked, Falling }
        struct Item
        {
            public Vector3 pos, vel, from;
            public Quaternion rot;
            public float scale, t, dur, hp, maxHp, heapY, lift, spin;
            public Vector4 col;
            public Kind kind;
            public S state;
            public short heap;
            public sbyte layer; // 0 iron, 1 plastic and paper, 2 gunk, -1 loose scrap any tool can take
            public bool counted, golden;
            public IEater eater;
        }

        public const int BigWeight = 6, Layers = 3;
        readonly int[] layerTotal = new int[Layers], layerDone = new int[Layers];
        readonly float[] lit = { 1, 0, 0 };
        float openedAt = -9;
        Vector3 openedFrom;
        /// <summary>The layer that can be collected now. The ones under it stay locked.</summary>
        public int Layer { get; private set; }
        public float LayerProgress(int l) => layerTotal[l] == 0 ? 1 : (float)layerDone[l] / layerTotal[l];
        public bool Done => Layer == Layers - 1 && LayerProgress(Layer) >= Game.I.cleanGoal;
        bool Locked(in Item it) => it.layer > Layer;
        Item[] items;
        int[] heapLeft, heapTotal;
        Batch[] batches; Mesh[] meshes;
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
            meshes = new Mesh[batches.Length];
            for (int i = 0; i < batches.Length; i++) batches[i] = new Batch(meshes[i] = MakeMesh((Kind)i, d.place));
            Shader.SetGlobalColor("_Dust", th.DirtyA);

            var r = new System.Random(d.seed);
            float F(float a, float b) => a + (float)r.NextDouble() * (b - a);
            bool earth = d.place == Place.Earth;
            Kind[][] kinds =
            {
                new[] { Kind.Can, Kind.Gear, Kind.Bolt, Kind.Pipe, Kind.Can, Kind.Bolt },
                earth ? new[] { Kind.Bottle, Kind.Carton, Kind.Bag, Kind.Tire, Kind.Boot, Kind.Bottle, Kind.Carton } : new[] { Kind.Panel, Kind.Chip, Kind.Carton, Kind.Bottle, Kind.Bag, Kind.Tire },
                earth && !d.water ? new[] { Kind.Sludge, Kind.Slime, Kind.Core, Kind.Bone } : new[] { Kind.Sludge, Kind.Slime, Kind.Sludge },
            };
            // Gunk is the most fun to clean, so every stack holds two of it.
            int first = d.firstLayer;
            int[] stack = first == 2 ? new[] { 2 } : first == 1 ? new[] { 1, 2, 2 } : new[] { 0, 1, 2, 2 };
            int small = d.smallTrash / stack.Length * stack.Length;
            Layer = first; for (int l = 0; l <= first; l++) lit[l] = 1;
            items = new Item[small + d.bigTrash + 500];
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

            // Every spot is a real stack of three: gunk on the floor, plastic and paper on it, iron on top.
            for (int i = 0; i < small; i += stack.Length)
            {
                int h = d.heaps > 0 && r.NextDouble() < .5 ? r.Next(d.heaps) : -1;
                Vector3 spot; float hill = 0;
                if (h >= 0)
                {
                    float rad = Mathf.Sqrt(F(0, 1)) * 2.6f, a = F(0, 6.283f);
                    spot = centres[h] + new Vector3(Mathf.Cos(a) * rad, 0, Mathf.Sin(a) * rad);
                    hill = water ? 0 : (1 - rad / 2.6f) * 1.5f * F(.5f, 1);
                }
                else spot = Spot(3.6f);
                for (int j = 0; j < stack.Length; j++)
                {
                    int l = stack[j]; float w = j > 0 && stack[j - 1] == l ? .75f : .4f;
                    var it = new Item { state = S.Idle, counted = true, heap = (short)h, layer = (sbyte)l, kind = kinds[l][r.Next(kinds[l].Length)] };
                    it.pos = spot + new Vector3(F(-w, w), 0, F(-w, w));
                    it.pos.x = Mathf.Clamp(it.pos.x, -lim, lim); it.pos.z = Mathf.Clamp(it.pos.z, -lim, lim);
                    if (h >= 0) { heapTotal[h]++; heapLeft[h]++; }
                    it.lift = (Layers - 1 - l) * (water ? .09f : .19f);
                    it.heapY = hill * (1 - l * .3f);
                    it.pos.y = it.lift + it.heapY;
                    it.scale = F(.85f, 1.25f) * (l == Layers - 1 ? 1.25f : 1);
                    it.golden = r.NextDouble() < .012;
                    Dress(ref it, r);
                    items[i + j] = it; layerTotal[l]++;
                }
            }
            for (int i = 0; i < d.bigTrash; i++)
            {
                var it = new Item { state = S.Idle, counted = true, heap = -1, layer = (sbyte)first, kind = (Kind)((int)Kind.Barrel + (water ? 0 : r.Next(3))), pos = Spot(7), scale = 1 };
                it.maxHp = it.hp = (it.kind == Kind.Barrel ? 5 : it.kind == Kind.Fridge ? 8 : 13) * Mathf.Pow(1.2f, Mathf.Min(Game.Level, 30) - 1);
                Dress(ref it, r);
                items[small + i] = it; layerTotal[first] += BigWeight;
            }
            total = small + d.bigTrash * BigWeight;
        }

        static void Dress(ref Item it, System.Random r)
        {
            float yaw = (float)r.NextDouble() * 360;
            it.rot = Quaternion.Euler(Big(it.kind) || it.kind == Kind.Sludge ? 0 : (float)(r.NextDouble() - .5) * 70, yaw, Big(it.kind) || it.kind == Kind.Sludge ? 0 : (float)(r.NextDouble() - .5) * 70);
            it.col = it.golden ? new Vector4(1.6f, 1.05f, .18f, 1.12f) : it.kind == Kind.Sludge ? Vector4.one : (it.layer == 0 ? Palette.Iron : it.layer == 2 ? it.kind == Kind.Slime ? Palette.Gunk : Palette.Food : Palette.Trash)[r.Next(4 * (it.layer == 1 || it.layer < 0 ? 2 : 1))].Lin();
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
                var it = new Item { state = S.Falling, heap = -1, layer = -1, kind = k[r.Next(k.Length)], pos = at + Vector3.up * .6f, scale = .9f, vel = new Vector3(Mathf.Cos(a) * f * .7f, f * 1.1f, Mathf.Sin(a) * f * .7f), golden = r.NextDouble() < .04 };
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
                if (Locked(it)) continue;
                float dx = it.pos.x - c.x, dz = it.pos.z - c.z;
                if (Big(it.kind))
                {
                    float rr = radius + .5f;
                    if (dx * dx + dz * dz > rr * rr) continue;
                    it.hp -= power * dt;
                    it.t = 1;
                    if (Random.value < dt * 20) Game.I.fx.Dust(it.pos + Vector3.up * .8f, Palette.Cream, 1);
                    if (it.hp <= 0)
                    {
                        it.state = S.Gone; Count(ref it);
                        ground.Paint(it.pos, 3f, Tidy(it.layer));
                        Burst(it.pos, it.kind == Kind.Barrel ? 9 : it.kind == Kind.Fridge ? 14 : 20, 6);
                        Game.I.fx.Boom(it.pos + Vector3.up * .5f, Palette.Sun, 1.2f);
                        Game.I.sfx.Play("break", 1, .9f + Random.value * .2f);
                    }
                    continue;
                }
                if (budget < 1 || dx * dx + dz * dz > r2) continue;
                budget--; started++;
                Take(ref it, e, (it.layer == 0 ? .16f : .22f) + Mathf.Sqrt(dx * dx + dz * dz) * .055f);
            }
            return started;
        }

        void Take(ref Item it, IEater e, float dur)
        {
            it.from = it.pos; it.t = 0; it.dur = dur; it.eater = e; it.state = S.Sucked;
            if (it.heap >= 0) heapLeft[it.heap]--;
            if (it.counted) ground.Paint(it.pos, 1.55f, Tidy(it.layer));
            Count(ref it);
        }
        void Count(ref Item it) { if (!it.counted) return; int w = Big(it.kind) ? BigWeight : 1; cleared += w; layerDone[it.layer] += w; it.counted = false; }
        /// <summary>Upper layers only loosen the grime. The last one turns the ground green.</summary>
        static float Tidy(int layer) => layer == 0 ? .07f : layer == 1 ? .15f : 1;

        /// <summary>The current layer is as good as gone: sweep up its last pieces and unlock the next.</summary>
        void NextLayer()
        {
            var g = Game.I;
            for (int i = 0; i < items.Length; i++)
            {
                ref Item it = ref items[i];
                if (it.state != S.Idle || it.layer != Layer) continue;
                if (Big(it.kind)) { it.state = S.Gone; Count(ref it); g.fx.Boom(it.pos + Vector3.up * .5f, Palette.Sun, 1); Burst(it.pos, 8); continue; }
                Take(ref it, g.player, .5f + Random.value * .6f);
            }
            Layer++; openedAt = Time.time; openedFrom = g.player.transform.position;
            g.OnLayer(Layer);
        }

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

        public static readonly Kind[][] Samples = { new[] { Kind.Can, Kind.Gear, Kind.Bolt }, new[] { Kind.Bottle, Kind.Carton, Kind.Bag }, new[] { Kind.Sludge, Kind.Slime, Kind.Bone } };
        public Mesh MeshOf(Kind k) => meshes[(int)k];

        public bool Nearest(Vector3 p, out Vector3 at, bool bigToo = true)
        {
            float best = float.MaxValue; at = p;
            for (int i = 0; i < items.Length; i++)
            {
                if (items[i].state != S.Idle || Locked(items[i]) || (!bigToo && Big(items[i].kind))) continue;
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
            if (Layer < Layers - 1 && Game.I.State == State.Playing && !Game.I.player.Dead && LayerProgress(Layer) >= Game.I.cleanGoal) NextLayer();
            for (int l = 0; l < Layers; l++) lit[l] = Mathf.MoveTowards(lit[l], l <= Layer ? 1 : 0, dt * 1.6f);
            float pull = Game.I.State == State.Playing && Layer == 0 ? Game.I.player.Reach * 1.3f : 0; pull *= pull;
            for (int i = 0; i < items.Length; i++)
            {
                ref Item it = ref items[i];
                if (it.state == S.Gone) continue;
                live++;
                Vector3 p = it.pos, s = Vector3.one * it.scale;
                Quaternion rot = it.rot;
                Vector4 col = it.col;
                if (it.layer > 0 && lit[it.layer] < 1) col.w = Mathf.Lerp(.1f, col.w, lit[it.layer]); // locked trash looks buried in dirt
                switch (it.state)
                {
                    case S.Idle:
                        if (it.heap >= 0)
                        {
                            float want = it.lift + it.heapY * heapLeft[it.heap] / Mathf.Max(1, heapTotal[it.heap]);
                            it.pos.y = Mathf.MoveTowards(it.pos.y, want, dt * 3);
                        }
                        p = it.pos;
                        float ddx = p.x - cam.x, ddz = p.z - cam.z, dd = ddx * ddx + ddz * ddz;
                        if (dd < .8f && !Big(it.kind) && !Locked(it))
                        {
                            // The robot shoves trash it can't swallow yet.
                            it.pos.x = Mathf.Clamp(p.x + (ddx * 3 + pv.x * .5f) * dt * 2, -lim, lim);
                            it.pos.z = Mathf.Clamp(p.z + (ddz * 3 + pv.z * .5f) * dt * 2, -lim, lim);
                        }
                        if (water) { p.y += Mathf.Sin(time * 1.7f + it.spin) * .07f - .03f; rot = Quaternion.Euler(Mathf.Sin(time * 1.3f + it.spin) * 8, 0, 0) * rot; }
                        if (it.kind == Kind.Sludge || it.kind == Kind.Slime) { float w = 1 + Mathf.Sin(time * 2.2f + it.spin) * .1f; s = new Vector3(it.scale * w, it.scale / w, it.scale * w); }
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
                        // Iron just outside the magnet's grip stands up and rattles.
                        else if (it.layer == 0 && dd < pull) { p.y += .1f + Mathf.Abs(Mathf.Sin(time * 31 + it.spin)) * .07f; rot = Quaternion.Euler(Mathf.Sin(time * 44 + it.spin) * 16, 0, Mathf.Cos(time * 39 + it.spin) * 16) * rot; }
                        if (it.layer == Layer && time - openedAt < 3)
                        {
                            // A freshly unlocked layer hops in a wave rolling out from the robot.
                            float w = (time - openedAt - new Vector2(p.x - openedFrom.x, p.z - openedFrom.z).magnitude * .05f) / .45f;
                            if (w > 0 && w < 1) p.y += Mathf.Sin(w * Mathf.PI) * .7f;
                        }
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
                        // Iron snaps straight to the magnet; gunk smears along the floor into the brush.
                        bool iron = it.layer == 0, gunk = it.layer == 2;
                        float e = iron ? it.t * it.t : it.t * it.t * it.t;
                        Vector3 m = it.eater.Mouth, line = m - it.from, side = Vector3.Cross(Vector3.up, line).normalized;
                        p = it.from + line * e + Vector3.up * (Mathf.Sin(it.t * Mathf.PI) * (iron ? .45f : gunk ? .12f : .7f)) + side * (Mathf.Sin(it.t * Mathf.PI * 1.5f + it.spin) * (iron ? .06f : .35f) * (1 - it.t));
                        if (gunk) { if (line.sqrMagnitude > .01f) rot = Quaternion.LookRotation(line); s = Vector3.Scale(s, new Vector3(1 - it.t * .6f, 1 - it.t * .3f, 1 + it.t * .9f)); }
                        else { rot = Quaternion.Euler(it.t * 500, it.t * 720, 0) * it.rot; s *= Mathf.Lerp(1.1f, iron ? .6f : .35f, it.t * it.t); }
                        it.pos = p;
                        break;
                }
                batches[(int)it.kind].Add(Matrix4x4.TRS(p, rot, s), col);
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
                case Kind.Bolt: m.Cyl(new(0, .06f, 0), .06f, .06f, .4f, W, new(0, 0, 90), 8).Cyl(new(-.21f, .06f, 0), .14f, .14f, .1f, W, new(0, 0, 90), 6).Cyl(new(.12f, .06f, 0), .12f, .12f, .09f, G, new(0, 0, 90), 6); break;
                case Kind.Pipe: m.Cyl(new(0, .1f, 0), .09f, .09f, .55f, W, new(0, 0, 90), 10, I).Cyl(new(-.26f, .1f, 0), .125f, .125f, .1f, G, new(0, 0, 90), 10, I).Cyl(new(.26f, .1f, 0), .125f, .125f, .1f, G, new(0, 0, 90), 10, I); break;
                case Kind.Slime: m.Ball(new(0, .02f, 0), new(.6f, .24f, .56f), W, 11).Ball(new(-.2f, .05f, .14f), new(.28f, .2f, .28f), W, 8).Ball(new(.17f, .1f, -.05f), new(.12f, .1f, .12f), Palette.Cream, 6).Ball(new(.02f, .12f, .14f), new(.08f, .07f, .08f), Palette.Cream, 6); break;
                case Kind.Core: m.Cyl(new(0, .16f, 0), .07f, .07f, .2f, Palette.Cream, default, 8).Ball(new(0, .28f, 0), new(.26f, .12f, .26f), W, 9).Ball(new(0, .06f, 0), new(.24f, .12f, .24f), W, 9).Cyl(new(.02f, .37f, 0), .015f, .015f, .1f, Palette.Wood, new(0, 0, -15), 5); break;
                case Kind.Bone: m.Cyl(new(0, .07f, 0), .025f, .025f, .46f, Palette.Cream, new(0, 0, 90), 6).Box(new(-.1f, .07f, 0), new(.04f, .04f, .24f), Palette.Cream).Box(new(0, .07f, 0), new(.04f, .04f, .2f), Palette.Cream).Box(new(.1f, .07f, 0), new(.04f, .04f, .15f), Palette.Cream).Ball(new(-.25f, .08f, 0), new(.2f, .14f, .18f), Palette.Cream, 8).Box(new(.25f, .07f, 0), new(.1f, .04f, .2f), Palette.Cream); break;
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
