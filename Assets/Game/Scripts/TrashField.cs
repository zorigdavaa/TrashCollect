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
    [DefaultExecutionOrder(10)] // after Gobb has moved, so junk is out of his way in the same frame
    public class TrashField : MonoBehaviour
    {
        enum S : byte { Gone, Idle, Sucked, Falling }
        struct Item
        {
            public Vector3 pos, vel, from;
            public Quaternion rot;
            public float scale, t, dur, hp, maxHp, spin, r, awake; // r: size as a ball in the pile, awake: seconds until it may rest
            public Vector4 col;
            public Kind kind;
            public S state;
            public sbyte layer; // 0 iron, 1 plastic and paper, 2 gunk, -1 loose scrap any tool can take
            public bool counted, golden;
            public IEater eater;
        }

        public const int BigWeight = 6, Layers = 3;
        /// <summary>Junk in every level, as a multiple of the level's own Small Trash.</summary>
        public const float Junk = 5f;
        /// <summary>Coins per piece. Falls as junk rises, so a level pays the same however full it is.</summary>
        public const float Worth1 = 1.6f / Junk;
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
            meshes = new Mesh[batches.Length]; middle = new Vector3[batches.Length]; ball = new float[batches.Length];
            for (int i = 0; i < batches.Length; i++)
            {
                batches[i] = new Batch(meshes[i] = MakeMesh((Kind)i, d.place));
                var b = meshes[i].bounds; middle[i] = b.center; ball[i] = Flat((Kind)i) ? .15f : Mathf.Max(.13f, (b.extents.x + b.extents.y + b.extents.z) / 3 * .92f);
            }
            half = d.halfSize + 1; cells = Mathf.CeilToInt(half * 2 / Cell) + 1; head = new int[cells * cells]; System.Array.Fill(head, -1); floor = new float[cells * cells];
            Shader.SetGlobalColor("_Dust", Color.Lerp(th.DirtyA, new Color(.34f, .34f, .37f), .9f)); // locked junk is greyed out

            var r = new System.Random(d.seed);
            float F(float a, float b) => a + (float)r.NextDouble() * (b - a);
            bool earth = d.place == Place.Earth;
            Kind[][] kinds =
            {
                new[] { Kind.Can, Kind.Gear, Kind.Bolt, Kind.Pipe, Kind.Can, Kind.Bolt },
                earth ? new[] { Kind.Bottle, Kind.Carton, Kind.Bag, Kind.Tire, Kind.Boot, Kind.Bottle, Kind.Carton } : new[] { Kind.Panel, Kind.Chip, Kind.Carton, Kind.Bottle, Kind.Bag, Kind.Tire },
                earth && !d.water ? new[] { Kind.Sludge, Kind.Slime, Kind.Core, Kind.Bone } : new[] { Kind.Sludge, Kind.Slime, Kind.Sludge },
            };
            // Every stack holds two pieces of each layer, so there is always plenty to push.
            int first = d.firstLayer;
            int[] stack = first == 2 ? new[] { 2 } : first == 1 ? new[] { 1, 1, 2, 2 } : new[] { 0, 0, 1, 1, 2, 2 };
            int small = (int)(d.smallTrash * Junk) / stack.Length * stack.Length;
            Layer = first; for (int l = 0; l <= first; l++) lit[l] = 1;
            items = new Item[small + d.bigTrash + 500];
            next = new int[items.Length]; awake = new int[MaxAwake];
            int heaps = d.heaps > 0 ? Mathf.Max(d.heaps, small / 480) : 0; // enough mounds that none towers over Gobb
            var centres = new Vector3[heaps];
            float lim = d.halfSize - 1.2f;
            Vector3 Spot(float keep)
            {
                for (int k = 0; k < 40; k++)
                {
                    var p = new Vector3(F(-lim, lim), 0, F(-lim, lim));
                    if (!Depot.Inside(d, p, keep)) return p;
                }
                return Vector3.zero;
            }
            for (int h = 0; h < heaps; h++) centres[h] = Spot(2.6f);

            // Every spot is a real stack of three: gunk on the floor, plastic and paper on it, iron on top.
            for (int i = 0; i < small; i += stack.Length)
            {
                int h = heaps > 0 && r.NextDouble() < .5 ? r.Next(heaps) : -1;
                Vector3 spot;
                if (h >= 0)
                {
                    float rad = F(0, 1) * 2.7f, a = F(0, 6.283f); // thickest in the middle
                    spot = centres[h] + new Vector3(Mathf.Cos(a) * rad, 0, Mathf.Sin(a) * rad);
                }
                else spot = Spot(.5f);
                for (int j = 0; j < stack.Length; j++)
                {
                    int l = stack[j]; float w = j > 0 && stack[j - 1] == l ? .75f : .4f;
                    var it = new Item { state = S.Idle, counted = true, layer = (sbyte)l, kind = kinds[l][r.Next(kinds[l].Length)] };
                    it.pos = spot + new Vector3(F(-w, w), 0, F(-w, w));
                    it.pos.x = Mathf.Clamp(it.pos.x, -lim, lim); it.pos.z = Mathf.Clamp(it.pos.z, -lim, lim);
                    it.scale = F(.85f, 1.25f) * (l == Layers - 1 ? 1.25f : 1);
                    it.golden = r.NextDouble() < .012;
                    Dress(ref it, r);
                    items[i + j] = it; layerTotal[l]++;
                }
            }
            for (int i = 0; i < d.bigTrash; i++)
            {
                var it = new Item { state = S.Idle, counted = true, layer = (sbyte)first, kind = (Kind)((int)Kind.Barrel + (water ? 0 : r.Next(3))), pos = Spot(1.6f), scale = 1 };
                it.maxHp = it.hp = (it.kind == Kind.Barrel ? 5 : it.kind == Kind.Fridge ? 8 : 13) * Mathf.Pow(1.2f, Mathf.Min(Game.Level, 30) - 1);
                Dress(ref it, r);
                items[small + i] = it; layerTotal[first] += BigWeight;
            }
            total = small + d.bigTrash * BigWeight;
            Stack(small, d);
        }

        void Dress(ref Item it, System.Random r)
        {
            it.r = ball[(int)it.kind] * it.scale;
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
                var it = new Item { state = S.Falling, layer = -1, kind = k[r.Next(k.Length)], pos = at + Vector3.up * .6f, scale = .9f, vel = new Vector3(Mathf.Cos(a) * f * .7f, f * 1.1f, Mathf.Sin(a) * f * .7f), golden = r.NextDouble() < .04 };
                Dress(ref it, r);
                items[slot] = it;
            }
        }

        readonly List<(float d, int i)> menu = new();
        /// <summary>Pull trash near a point into an eater, the pieces closest to its mouth first. Budget is how many pieces may still start moving.</summary>
        public int Suck(IEater e, Vector3 c, float radius, ref float budget, float power, int tool)
        {
            int started = 0; menu.Clear(); Vector3 mouth = e.Mouth;
            float r2 = radius * radius, dt = Time.deltaTime;
            for (int i = 0; i < items.Length; i++)
            {
                ref Item it = ref items[i];
                if (it.state != S.Idle && !(it.state == S.Falling && it.t > .35f)) continue;
                if (Locked(it) || (it.layer >= 0 && it.layer != tool)) continue; // each layer needs its own tool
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
                if (budget >= 1 && dx * dx + dz * dz <= r2) menu.Add(((it.pos - mouth).sqrMagnitude, i));
            }
            for (; budget >= 1 && menu.Count > 0; budget--, started++)
            {
                int near = 0; for (int k = 1; k < menu.Count; k++) if (menu[k].d < menu[near].d) near = k;
                ref Item it = ref items[menu[near].i]; float far = Mathf.Sqrt(menu[near].d);
                menu[near] = menu[^1]; menu.RemoveAt(menu.Count - 1);
                Wake(it.pos, .55f); // whatever lay on it comes down
                Take(ref it, e, (it.layer == 0 ? .16f : .22f) + far * .055f);
            }
            return started;
        }

        void Take(ref Item it, IEater e, float dur)
        {
            it.from = Origin(it); it.t = 0; it.dur = dur; it.eater = e; it.state = S.Sucked;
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
            Layer++; Survey(); openedAt = Time.time; openedFrom = g.player.transform.position;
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

        /// <summary>Weight of the junk moving along in front of Gobb. Big things count for many.</summary>
        public float Pile { get; private set; }
        const float BladeW = .95f, BladeZ = .95f, TailZ = -.8f; // Gobb's outline: half width, front and back
        float pileNow;
        static float Girth(Kind k) => k == Kind.Barrel ? .45f : k == Kind.Fridge ? .5f : .95f;
        static float Heft(Kind k) => k == Kind.Barrel ? 10 : k == Kind.Fridge ? 16 : 24;

        // ---- Physical piles. Every small piece is a ball with weight and friction. Only pieces near the action are awake and
        // simulated; the rest sleep where they lie. Grey pieces never move, but the others rest on them.
        const float Cell = .5f, Grip = .8f, PileTop = 1.25f; const int MaxAwake = 900;
        int[] head, next, awake; int awakeN, cells; float half;
        float[] floor, ball; Vector3[] middle; // floor: how high the grey junk stands in each cell
        readonly List<int> bigs = new();
        /// <summary>Pieces being simulated right now.</summary>
        public int AwakeCount => awakeN;
        static bool Flat(Kind k) => k == Kind.Sludge || k == Kind.Slime;
        int At(float v) => Mathf.Clamp((int)((v + half) / Cell), 0, cells - 1);
        /// <summary>Where the mesh goes so that it turns around the middle of its ball.</summary>
        Vector3 Origin(in Item it) => Big(it.kind) ? it.pos : it.pos + Vector3.up * it.r - it.rot * (middle[(int)it.kind] * it.scale);
        void Enter(int i) { int c = At(items[i].pos.z) * cells + At(items[i].pos.x); next[i] = head[c]; head[c] = i; }

        /// <summary>Builds the piles: drops the pieces one by one, bottom layer first, and lets each roll down to where it is held.</summary>
        void Stack(int small, LevelDef d)
        {
            float lim = d.halfSize - .4f;
            float Rest(float x, float z, float r, out Vector2 away)
            {
                float y = 0; away = default;
                for (int cz = At(z - Cell); cz <= At(z + Cell); cz++) for (int cx = At(x - Cell); cx <= At(x + Cell); cx++)
                    for (int j = head[cz * cells + cx]; j >= 0; j = next[j])
                    {
                        ref Item b = ref items[j]; float dx = x - b.pos.x, dz = z - b.pos.z, rr = r + b.r, dd = dx * dx + dz * dz;
                        if (dd >= rr * rr) continue;
                        float top = b.pos.y + b.r + Mathf.Sqrt(rr * rr - dd) - r;
                        if (top > y) { y = top; away = new Vector2(dx + .001f, dz).normalized; }
                    }
                return y;
            }
            bool Blocked(float x, float z)
            {
                if (Depot.Inside(d, new Vector3(x, 0, z), .3f)) return true;
                for (int b = small; b < small + d.bigTrash; b++) { float dx = x - items[b].pos.x, dz = z - items[b].pos.z, g = Girth(items[b].kind) + .1f; if (dx * dx + dz * dz < g * g) return true; }
                return false;
            }
            var r = new System.Random(d.seed + 7);
            for (int l = Layers - 1; l >= Layer; l--)
            {
                float cap = PileTop * (Layers - l) / (Layers - Layer); // grey layers share the lower part of the mound
                for (int i = 0; i < small; i++)
                {
                    ref Item it = ref items[i]; if (it.layer != l) continue;
                    float x = it.pos.x, z = it.pos.z;
                    for (int b = small; b < small + d.bigTrash; b++) // not inside a fridge
                    {
                        var o = new Vector2(x - items[b].pos.x, z - items[b].pos.z); float g = Girth(items[b].kind) + it.r * .7f;
                        if (o.magnitude < g) { o = (o.sqrMagnitude > .001f ? o.normalized : Vector2.up) * g; x = items[b].pos.x + o.x; z = items[b].pos.z + o.y; }
                    }
                    // Rolls downhill. If the mound is already high enough here, it lands further out instead.
                    float bx = x, bz = z, best = float.MaxValue, sx = x, sz = z;
                    for (int k = 0; k < 12 && best > cap; k++)
                    {
                        if (k > 0) { float a = (float)r.NextDouble() * 6.283f, far = k * .45f; x = Mathf.Clamp(sx + Mathf.Cos(a) * far, -lim, lim); z = Mathf.Clamp(sz + Mathf.Sin(a) * far, -lim, lim); if (Blocked(x, z)) continue; }
                        float y = Rest(x, z, it.r, out var away);
                        for (int n = 0; n < 25 && y > 0; n++)
                        {
                            float x2 = Mathf.Clamp(x + away.x * .13f, -lim, lim), z2 = Mathf.Clamp(z + away.y * .13f, -lim, lim), y2 = Rest(x2, z2, it.r, out var a2);
                            if (y2 > y - .035f || Blocked(x2, z2)) break;
                            x = x2; z = z2; y = y2; away = a2;
                        }
                        if (y < best) { best = y; bx = x; bz = z; }
                    }
                    it.pos = new Vector3(bx, best, bz); Enter(i);
                }
            }
            Survey();
        }

        /// <summary>Measures how high the grey junk stands, for everything that drives or walks over it.</summary>
        void Survey()
        {
            System.Array.Clear(floor, 0, floor.Length);
            for (int i = 0; i < items.Length; i++)
            {
                ref Item it = ref items[i]; if (it.state != S.Idle || !Locked(it)) continue;
                int c = At(it.pos.z) * cells + At(it.pos.x); floor[c] = Mathf.Max(floor[c], it.pos.y + it.r * 1.5f);
            }
        }
        /// <summary>Height of the grey junk around a point, smoothed so that driving over it is a gentle ride.</summary>
        public float Floor(Vector3 p)
        {
            float sum = 0, w = 0;
            for (int cz = At(p.z) - 2; cz <= At(p.z) + 2; cz++) for (int cx = At(p.x) - 2; cx <= At(p.x) + 2; cx++)
            {
                if (cx < 0 || cz < 0 || cx >= cells || cz >= cells) continue;
                float dx = (cx + .5f) * Cell - half - p.x, dz = (cz + .5f) * Cell - half - p.z, k = Mathf.Max(0, 1.2f - dx * dx - dz * dz);
                sum += floor[cz * cells + cx] * k; w += k;
            }
            return w > 0 ? sum / w : 0;
        }

        void Rouse(int i)
        {
            ref Item it = ref items[i]; if (it.awake > 0 || awakeN >= MaxAwake) return;
            it.awake = .35f; it.vel = Vector3.zero; it.from = it.pos; awake[awakeN++] = i;
        }
        /// <summary>Wakes the loose pieces around a point.</summary>
        void Wake(Vector3 p, float radius)
        {
            for (int cz = At(p.z - radius); cz <= At(p.z + radius); cz++) for (int cx = At(p.x - radius); cx <= At(p.x + radius); cx++)
                for (int j = head[cz * cells + cx]; j >= 0; j = next[j])
                {
                    ref Item b = ref items[j]; if (b.state != S.Idle || Locked(b)) continue;
                    float dx = b.pos.x - p.x, dz = b.pos.z - p.z; if (dx * dx + dz * dz < radius * radius) Rouse(j);
                }
        }

        /// <summary>One step for all awake pieces: fall, push apart, grip, then get out of Gobb's way.</summary>
        void Step(float h, bool gobb, Vector3 me, Vector3 fwd, float lim)
        {
            float g = Mathf.Max(5, gravity);
            for (int n = 0; n < awakeN; n++) { ref Item a = ref items[awake[n]]; a.from = a.pos; a.vel.y -= g * h; a.pos += a.vel * h; }
            for (int pass = 0; pass < 3; pass++)
                for (int n = 0; n < awakeN; n++)
                {
                    int i = awake[n]; ref Item a = ref items[i]; if (a.state != S.Idle) continue;
                    for (int cz = At(a.pos.z - Cell); cz <= At(a.pos.z + Cell); cz++) for (int cx = At(a.pos.x - Cell); cx <= At(a.pos.x + Cell); cx++)
                        for (int j = head[cz * cells + cx]; j >= 0; j = next[j])
                        {
                            if (j == i) continue;
                            ref Item b = ref items[j]; float rr = a.r + b.r, dx = a.pos.x - b.pos.x, dz = a.pos.z - b.pos.z, dy = a.pos.y + a.r - b.pos.y - b.r, dd = dx * dx + dy * dy + dz * dz;
                            if (dd >= rr * rr || b.state != S.Idle) continue;
                            float dist = Mathf.Sqrt(dd), pen = rr - dist; Vector3 nrm = dist > .001f ? new Vector3(dx, dy, dz) / dist : Vector3.up;
                            if (b.awake <= 0 && pen > .025f && !Locked(b)) Rouse(j);
                            bool moves = b.awake > 0; float mine = moves ? .5f : 1;
                            a.pos += nrm * (pen * mine); if (moves) b.pos -= nrm * (pen * .5f);
                            Vector3 rel = a.pos - a.from; if (moves) rel -= b.pos - b.from;
                            rel -= nrm * Vector3.Dot(rel, nrm); float slip = rel.magnitude; if (slip < 1e-5f) continue;
                            rel *= Mathf.Min(1, Grip * pen / slip); a.pos -= rel * mine; if (moves) b.pos += rel * .5f; // friction holds slopes up
                        }
                    foreach (int k in bigs)
                    {
                        ref Item b = ref items[k]; if (b.state != S.Idle) continue;
                        float dx = a.pos.x - b.pos.x, dz = a.pos.z - b.pos.z, gg = Girth(b.kind) + a.r * .7f, dd = dx * dx + dz * dz;
                        if (dd < gg * gg && dd > .0001f) { dd = gg / Mathf.Sqrt(dd); a.pos.x = b.pos.x + dx * dd; a.pos.z = b.pos.z + dz * dd; }
                    }
                    if (a.pos.y < 0)
                    {
                        float dx = a.pos.x - a.from.x, dz = a.pos.z - a.from.z, slip = Mathf.Sqrt(dx * dx + dz * dz), k = slip > 1e-5f ? Mathf.Min(1, -Grip * a.pos.y / slip) : 0;
                        a.pos.x -= dx * k; a.pos.z -= dz * k; a.pos.y = 0;
                    }
                    a.pos = Fit(a.pos, lim, 0);
                    if (gobb) Clear(ref a, me, fwd, lim);
                }
            for (int n = awakeN - 1; n >= 0; n--)
            {
                ref Item a = ref items[awake[n]]; Vector3 v = (a.pos - a.from) / h; float s = v.magnitude;
                if (s > .001f && !Flat(a.kind)) a.rot = Quaternion.AngleAxis(new Vector2(v.x, v.z).magnitude * h / a.r * 40, new Vector3(v.z, 0, -v.x)) * a.rot; // rolls
                a.awake = s > .2f ? .35f : a.awake - h;
                v.y = Mathf.Min(v.y, 2.5f); a.vel = Vector3.ClampMagnitude(v, 7) * .985f;
                if (a.awake > 0 && a.state == S.Idle) continue;
                a.awake = 0; a.vel = Vector3.zero; awake[n] = awake[--awakeN];
            }
        }

        /// <summary>Nothing loose stays inside Gobb's outline: it goes out the front, or wherever else there is room.</summary>
        static void Clear(ref Item a, Vector3 me, Vector3 fwd, float lim)
        {
            Vector3 right = new(fwd.z, 0, -fwd.x), d = a.pos - me; float x = d.x * right.x + d.z * right.z, z = d.x * fwd.x + d.z * fwd.z, w = BladeW + a.r * .3f, f = BladeZ + a.r * .5f, t = TailZ - a.r * .3f;
            if (Mathf.Abs(x) >= w || z >= f || z <= t) return;
            float side = x < 0 ? -1 : 1; Vector3 p = a.pos;
            Vector3 ahead = p + fwd * (f - z), out1 = p + right * (side * w - x), out2 = p + right * (-side * w - x), back = p + fwd * (t - z);
            bool front = z > -.1f && (z > .5f || w - Mathf.Abs(x) > .25f);
            if (front && Free(ahead, lim)) a.pos = ahead; else if (Free(out1, lim)) a.pos = out1; else if (Free(ahead, lim)) a.pos = ahead; else if (Free(out2, lim)) a.pos = out2; else a.pos = back;
        }
        static bool Free(Vector3 p, float lim) => Mathf.Abs(p.x) <= lim && Mathf.Abs(p.z) <= lim && !Game.I.depot.Contains(p, .19f);

        void Simulate(float dt, bool gobb, Vector3 me, Vector3 fwd, float speed, float lim)
        {
            System.Array.Fill(head, -1); bigs.Clear();
            for (int i = 0; i < items.Length; i++)
            {
                if (items[i].state != S.Idle) continue;
                if (Big(items[i].kind)) bigs.Add(i); else Enter(i);
            }
            if (gobb)
            {
                foreach (int i in bigs) Shove(ref items[i], me, fwd, speed, dt, lim);
                Vector3 c = me + fwd * .08f; Vector3 right = new(fwd.z, 0, -fwd.x);
                for (int cz = At(c.z - 1.6f); cz <= At(c.z + 1.6f); cz++) for (int cx = At(c.x - 1.6f); cx <= At(c.x + 1.6f); cx++)
                    for (int j = head[cz * cells + cx]; j >= 0; j = next[j])
                    {
                        ref Item b = ref items[j]; if (Locked(b)) continue;
                        Vector3 d = b.pos - me; float x = d.x * right.x + d.z * right.z, z = d.x * fwd.x + d.z * fwd.z;
                        if (Mathf.Abs(x) < BladeW + .1f && z < BladeZ + .15f && z > TailZ - .1f) Rouse(j);
                    }
            }
            int steps = Mathf.Clamp(Mathf.CeilToInt(dt / .021f), 1, 4); float h = Mathf.Min(dt / steps, .03f);
            for (int s = 0; s < steps; s++) Step(h, gobb, me, fwd, lim);
            // What rides along in front of Gobb is what he is pushing.
            if (gobb && speed > .2f)
                for (int n = 0; n < awakeN; n++)
                {
                    ref Item a = ref items[awake[n]]; Vector3 d = a.pos - me; float z = d.x * fwd.x + d.z * fwd.z;
                    if (z > 0 && z < 3 && a.vel.x * fwd.x + a.vel.z * fwd.z > speed * .4f) pileNow++;
                }
        }

        /// <summary>Would driving this way run into loose junk?</summary>
        public bool InTheWay(Vector3 me, Vector3 dir)
        {
            bool Hit(in Item b, float girth)
            {
                float dx = b.pos.x - me.x, dz = b.pos.z - me.z, x = dx * dir.z - dz * dir.x, z = dx * dir.x + dz * dir.z;
                return Mathf.Abs(x) < BladeW * .95f + girth * .8f && z > .3f && z < BladeZ + girth + .12f;
            }
            foreach (int i in bigs) if (items[i].state == S.Idle && Hit(items[i], Girth(items[i].kind))) return true;
            for (int cz = At(me.z - 1.6f); cz <= At(me.z + 1.6f); cz++) for (int cx = At(me.x - 1.6f); cx <= At(me.x + 1.6f); cx++)
                for (int j = head[cz * cells + cx]; j >= 0; j = next[j])
                    if (items[j].state == S.Idle && !Locked(items[j]) && Hit(items[j], items[j].r * .5f)) return true;
            return false;
        }

        /// <summary>Pushes a big thing ahead of Gobb.</summary>
        void Shove(ref Item it, Vector3 me, Vector3 fwd, float speed, float dt, float lim)
        {
            float girth = Girth(it.kind), w = BladeW + girth * .8f, line = BladeZ + girth;
            Vector3 right = new(fwd.z, 0, -fwd.x), d = it.pos - me; float x = d.x * right.x + d.z * right.z, z = d.x * fwd.x + d.z * fwd.z;
            if (Mathf.Abs(x) >= w || z >= line + .12f || z <= TailZ - girth) return;
            if (z > 0 && speed > .2f) pileNow += Heft(it.kind);
            if (z >= line) return;
            float step = (speed + 14) * dt;
            if (z > -.3f) z = Mathf.MoveTowards(z, line, step); else x = Mathf.MoveTowards(x, w * (x < 0 ? -1 : 1), step);
            Vector3 to = me + right * x + fwd * z; to.y = it.pos.y; Vector3 at = Fit(to, lim, girth);
            if ((at - to).sqrMagnitude > .0001f) at = Fit(at + right * ((x < 0 ? -1 : 1) * step), lim, girth); // jammed: slides off sideways
            it.pos = at; Wake(at, girth + .5f);
        }
        static Vector3 Fit(Vector3 p, float lim, float girth)
        {
            float y = p.y; lim -= girth;
            p = Game.I.depot.KeepOut(new Vector3(Mathf.Clamp(p.x, -lim, lim), 0, Mathf.Clamp(p.z, -lim, lim)), .2f + girth); p.y = y; return p;
        }

        void Update()
        {
            if (items == null) return;
            float dt = Time.deltaTime, time = Time.time;
            Vector3 cam = Game.I.player ? Game.I.player.transform.position : Vector3.zero;
            Vector3 fwd = Game.I.player ? Game.I.player.transform.forward : Vector3.forward;
            float push = Game.I.player ? Mathf.Max(0, Vector3.Dot(Game.I.player.Velocity, fwd)) : 0; pileNow = 0;
            bool shove = Game.I.State == State.Playing && Game.I.player && !Game.I.player.Dead;
            float lim = Game.I.Half - .12f;
            int live = 0;
            if (Layer < Layers - 1 && Game.I.State == State.Playing && !Game.I.player.Dead && LayerProgress(Layer) >= Game.I.cleanGoal) NextLayer();
            for (int l = 0; l < Layers; l++) lit[l] = Mathf.MoveTowards(lit[l], l <= Layer ? 1 : 0, dt * 1.6f);
            float pull = Game.I.State == State.Playing && Layer == 0 && Game.I.player.Tool == 0 ? Game.I.player.Reach * 1.3f : 0; pull *= pull;
            Simulate(dt, shove, cam, fwd, push, lim);
            for (int i = 0; i < items.Length; i++)
            {
                ref Item it = ref items[i];
                if (it.state == S.Gone) continue;
                live++;
                Vector3 p = it.pos, s = Vector3.one * it.scale;
                Quaternion rot = it.rot;
                Vector4 col = it.col;
                if (it.layer > 0 && lit[it.layer] < 1) col.w = Mathf.Lerp(.1f, col.w, lit[it.layer]); // locked trash is grey
                switch (it.state)
                {
                    case S.Idle:
                        bool locked = Locked(it); // grey junk lies dead still until its layer opens
                        float ddx = it.pos.x - cam.x, ddz = it.pos.z - cam.z, dd = ddx * ddx + ddz * ddz;
                        p = Origin(it);
                        if (water && !locked && it.pos.y < .05f && it.awake <= 0) { p.y += Mathf.Sin(time * 1.7f + it.spin) * .04f - .02f; rot = Quaternion.Euler(Mathf.Sin(time * 1.3f + it.spin) * 8, 0, 0) * rot; }
                        if (!locked && (it.kind == Kind.Sludge || it.kind == Kind.Slime)) { float w = 1 + Mathf.Sin(time * 2.2f + it.spin) * .1f; s = new Vector3(it.scale * w, it.scale / w, it.scale * w); }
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
                        if (it.golden && !locked) p.y += .15f + Mathf.Sin(time * 4 + it.spin) * .08f;
                        break;
                    case S.Falling:
                        it.t += dt;
                        it.vel.y -= gravity * dt;
                        it.pos += it.vel * dt;
                        it.pos.x = Mathf.Clamp(it.pos.x, -lim, lim); it.pos.z = Mathf.Clamp(it.pos.z, -lim, lim);
                        rot = Quaternion.Euler(it.t * 300, it.t * 200, 0) * it.rot;
                        if (it.pos.y <= 0 || (it.t > .35f && it.vel.y < 0)) { it.pos.y = Mathf.Max(0, it.pos.y); Vector3 v = it.vel; it.state = S.Idle; it.t = 0; it.rot = rot; it.awake = 0; Rouse(i); it.vel = v; p = Origin(it); break; } // joins the pile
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
            LiveCount = live; Pile = Mathf.Lerp(Pile, pileNow, 1 - Mathf.Exp(-dt * 8));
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
