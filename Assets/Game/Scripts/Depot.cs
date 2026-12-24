using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace Scrunch
{
    /// <summary>
    /// Gobb's base: a paved yard with three machines. Each machine buys its own kind of block (shredder: iron, plastic cleaner:
    /// plastic, gunk cleaner: sludge) and has a pad in front of it where Gobb picks up the matching tool. Zombies can't enter.
    /// </summary>
    public class Depot : MonoBehaviour
    {
        const float HalfW = 5.7f, Back = -3f, Front = 2.7f, MachineZ = -1.75f, PadZ = 1.05f, PadR = 1.15f, Hold = .3f;
        public static readonly string[] Names = { "SHREDDER", "PLASTIC CLEANER", "GUNK CLEANER" };
        struct Fly { public Vector3 from; public float t, value; public Matter matter; }
        readonly List<Fly> flying = new();
        Batch[] blocks;
        readonly Transform[] machine = new Transform[3], spinA = new Transform[3], spinB = new Transform[3], shown = new Transform[3], ring = new Transform[3], label = new Transform[3];
        readonly MeshRenderer[][] shownSkins = new MeshRenderer[3][]; readonly MeshRenderer[] ringSkin = new MeshRenderer[3];
        readonly float[] bump = new float[3], work = new float[3], hidden = new float[3];
        MaterialPropertyBlock mpb;
        float saidT, hold; double said;

        static float X(int i) => (i - 1) * 3.7f;
        static Vector3 Local(LevelDef d, Vector3 p) => p - Game.HomeFor(d);
        /// <summary>Is this spot on the base (or within a margin of it)?</summary>
        public static bool Inside(LevelDef d, Vector3 p, float margin = 0) { Vector3 l = Local(d, p); return Mathf.Abs(l.x) < HalfW + margin && l.z < Front + margin; }
        public bool Contains(Vector3 p, float margin = 0) => Inside(Game.I.Def, p, margin);
        /// <summary>Where to stand to pick up a tool.</summary>
        public Vector3 Pad(int i) => transform.position + new Vector3(X(i), 0, PadZ);

        public void Build()
        {
            mpb = new MaterialPropertyBlock();
            blocks = Blocks.Batches();
            var yard = new MeshKit().Box(new(0, -.02f, (Back + Front) / 2), new(HalfW * 2, .1f, Front - Back), Palette.Hex("8F98AE"), default, .02f)
                .Box(new(0, -.01f, (Back + Front) / 2), new(HalfW * 2 - .5f, .1f, Front - Back - .5f), Palette.Hex("B9C1D3"), default, .02f);
            for (int i = 0; i < 16; i++) yard.Box(new((i - 7.5f) * .7f, .0f, Front - .13f), new(.36f, .1f, .2f), i % 2 == 0 ? Palette.Sun : Palette.Ink, default, .02f); // hazard stripe along the gate
            for (int s = -1; s <= 1; s += 2)
                yard.Box(new(s * (HalfW - .1f), .28f, Back + 1.4f), new(.2f, .5f, 2.8f), Palette.Coral, default, .1f).Cyl(new(s * (HalfW - .1f), .5f, Front - .15f), .12f, .12f, 1f, Palette.Ink, default, 10).Ball(new(s * (HalfW - .1f), 1.1f, Front - .15f), Vector3.one * .34f, Palette.Sun.A(.2f), 10);
            yard.Spawn("Yard", transform);
            for (int i = 0; i < 3; i++)
            {
                Color c = Game.LayerColors[i];
                machine[i] = new GameObject(Names[i]).transform; machine[i].SetParent(transform, false); machine[i].localPosition = new(X(i), .03f, MachineZ);
                if (i == 0) Shredder(machine[i]); else if (i == 1) PlasticCleaner(machine[i]); else GunkCleaner(machine[i]);
                new MeshKit().Cyl(new(0, .05f, 0), PadR, PadR - .06f, .06f, Palette.Ink, default, 32).Cyl(new(0, .06f, 0), PadR - .14f, PadR - .16f, .07f, Color.Lerp(c, Palette.Ink, .45f), default, 32).Spawn("Pad", transform, new(X(i), 0, PadZ));
                ring[i] = new MeshKit().Ring(Vector3.zero, PadR, .06f, Color.white.A(.35f), default, 36, 6).Spawn("Pad ring", transform, new(X(i), .1f, PadZ)).transform; ringSkin[i] = ring[i].GetComponent<MeshRenderer>();
                shown[i] = new GameObject("Tool on display").transform; shown[i].SetParent(transform, false); shown[i].localPosition = new(X(i), .95f, PadZ);
                Tools.Make(i, shown[i], out _).transform.localPosition += i == 2 ? new Vector3(0, .35f, -.5f) : new Vector3(0, 0, -.2f);
                shownSkins[i] = shown[i].GetComponentsInChildren<MeshRenderer>();
                var t = new GameObject("Name").AddComponent<TextMeshPro>(); label[i] = t.transform; label[i].SetParent(transform, false); label[i].localPosition = new(X(i), 2.25f, MachineZ);
                t.text = Names[i]; t.color = c; t.alignment = TextAlignmentOptions.Center; t.fontStyle = FontStyles.Bold; t.fontSize = 3.6f; t.rectTransform.sizeDelta = new(3.4f, 1.4f); t.fontSharedMaterial = Game.I.textOutline; t.sortingOrder = 9;
            }
        }

        /// <summary>An open hopper with two toothed rollers turning against each other.</summary>
        void Shredder(Transform at)
        {
            Color c = Palette.Rose, dk = c * .72f; dk.a = 1;
            var k = new MeshKit().Box(new(0, .4f, 0), new(2.3f, .8f, 1.7f), Palette.SteelDark).Box(new(0, .82f, 0), new(1.8f, .05f, 1.2f), Palette.Ink)
                .Box(new(0, 1.05f, .78f), new(2.4f, .6f, .16f), c).Box(new(0, 1.05f, -.78f), new(2.4f, .6f, .16f), c).Box(new(1.12f, 1.05f, 0), new(.16f, .6f, 1.7f), dk).Box(new(-1.12f, 1.05f, 0), new(.16f, .6f, 1.7f), dk);
            for (int i = 0; i < 6; i++) k.Box(new((i - 2.5f) * .38f, .3f, -.86f), new(.2f, .3f, .04f), i % 2 == 0 ? Palette.Sun : Palette.Ink, default, .03f);
            k.Spawn("Hopper", at);
            Transform Roller(float z)
            {
                var r = new MeshKit().Cyl(Vector3.zero, .2f, .2f, 2f, Palette.Steel, new(0, 0, 90), 12);
                for (int i = 0; i < 6; i++) for (int j = 0; j < 4; j++) { float a = j * 90 + i * 30; r.Box(new Vector3((i - 2.5f) * .33f, 0, 0) + Quaternion.Euler(a, 0, 0) * new Vector3(0, .25f, 0), new(.17f, .2f, .13f), i % 2 == 0 ? Palette.White : Palette.Steel, new(a, 0, 0), .05f); }
                return r.Spawn("Roller", at, new(0, 1.12f, z)).transform;
            }
            spinA[0] = Roller(.3f); spinB[0] = Roller(-.3f);
        }

        /// <summary>A round washing tub: bottles go round in soapy water.</summary>
        void PlasticCleaner(Transform at)
        {
            var k = new MeshKit().Cyl(new(0, .55f, 0), 1.1f, 1.2f, 1.1f, Palette.Sky, default, 26, Palette.SteelDark).Ring(new(0, 1.12f, 0), 1.17f, .1f, Palette.White, default, 28).Cyl(new(0, 1.07f, 0), 1.1f, 1.1f, .06f, Palette.Hex("8FE4FA").A(.75f), default, 26)
                .Cyl(new(1.25f, .7f, -.35f), .16f, .16f, 1.4f, Palette.Steel, default, 10).Ball(new(1.25f, 1.42f, -.35f), Vector3.one * .4f, Palette.Sun, 10).Cyl(new(0, .5f, -1.12f), .3f, .3f, .12f, Palette.Ink, new(90, 0, 0), 14);
            k.Spawn("Tub", at);
            var b = new MeshKit().Cyl(new(0, .05f, 0), .16f, .1f, .3f, Palette.White, default, 10);
            Color[] c = { Palette.Rose, Palette.Sun, Palette.Mint, Palette.Grape };
            for (int i = 0; i < 4; i++) { var q = Quaternion.Euler(0, i * 90, 0); b.Cyl(q * new Vector3(.68f, .05f, 0), .12f, .12f, .36f, c[i], new(90, i * 90, 0), 9).Cyl(q * new Vector3(.68f, .05f, .27f), .05f, .05f, .14f, Palette.White, new(90, i * 90, 0), 7); }
            spinA[1] = b.Spawn("Bottles", at, new(0, 1.12f, 0)).transform;
            var f = new MeshKit(); for (int i = 0; i < 11; i++) { float a = i * 2.4f, r = .3f + i % 3 * .3f; f.Ball(new(Mathf.Cos(a) * r, 0, Mathf.Sin(a) * r), Vector3.one * (.16f + i % 4 * .06f), Palette.White.A(.8f), 7); }
            spinB[1] = f.Spawn("Suds", at, new(0, 1.12f, 0)).transform;
        }

        /// <summary>A vat of purple gunk between two car-wash brushes.</summary>
        void GunkCleaner(Transform at)
        {
            Color c = Palette.Mint, dk = c * .72f; dk.a = 1;
            var k = new MeshKit().Box(new(0, .45f, 0), new(2.3f, .9f, 1.8f), c).Box(new(0, .93f, 0), new(1.5f, .06f, 1.35f), Palette.Gunk[0], default, .1f)
                .Ball(new(.3f, .97f, .3f), new(.34f, .16f, .3f), Palette.Gunk[3], 9).Ball(new(-.32f, .97f, -.2f), new(.42f, .18f, .36f), Palette.Gunk[0], 9).Ball(new(.1f, .98f, -.35f), new(.16f, .12f, .16f), Palette.Cream, 7)
                .Box(new(0, 1.95f, 0), new(2.5f, .18f, .36f), dk).Box(new(1.16f, 1.4f, 0), new(.14f, 1.1f, .3f), dk).Box(new(-1.16f, 1.4f, 0), new(.14f, 1.1f, .3f), dk).Box(new(0, .45f, -.92f), new(1.3f, .4f, .05f), Palette.Ink);
            k.Spawn("Vat", at);
            Transform Brush(float x)
            {
                var b = new MeshKit().Cyl(Vector3.zero, .1f, .1f, 1f, Palette.Sun, default, 8);
                for (int i = 0; i < 8; i++) b.Box(Quaternion.Euler(0, i * 45, 0) * new Vector3(.22f, 0, 0), new(.32f, .9f, .1f), i % 2 == 0 ? Palette.White : Palette.Sky, new(0, i * 45, 0));
                return b.Spawn("Brush", at, new(x, 1.42f, 0)).transform;
            }
            spinA[2] = Brush(.62f); spinB[2] = Brush(-.62f);
        }

        public void Receive(Vector3 from, float value, Matter matter)
        {
            double pay = System.Math.Max(1, System.Math.Round(value * TrashField.Worth1 * Upgrades.Value * Levels.Pay(Game.Level)));
            Game.I.Earn(pay); said += pay; saidT = .35f;
            flying.Add(new Fly { from = from, value = value, matter = matter });
        }

        /// <summary>Keeps Gobb from driving through the machines.</summary>
        public Vector3 Push(Vector3 p)
        {
            for (int i = 0; i < 3; i++)
            {
                Vector3 c = machine[i].position, d = p - c; d.y = 0;
                float hx = 1.75f, hz = 1.6f;
                if (Mathf.Abs(d.x) >= hx || Mathf.Abs(d.z) >= hz) continue;
                if (hx - Mathf.Abs(d.x) < hz - Mathf.Abs(d.z)) p.x = c.x + hx * Mathf.Sign(d.x); else p.z = c.z + hz; // always out the front, never behind
            }
            return p;
        }
        /// <summary>Keeps zombies and pushed junk off the base.</summary>
        public Vector3 KeepOut(Vector3 p, float m = .5f)
        {
            if (!Contains(p, m)) return p;
            Vector3 l = p - transform.position; float side = HalfW + m - Mathf.Abs(l.x), top = Front + m - l.z;
            if (side < top && Mathf.Abs(p.x) + side < Game.I.Half) l.x = (HalfW + m) * Mathf.Sign(l.x); else l.z = Front + m;
            return transform.position + l;
        }

        void Update()
        {
            var g = Game.I; float dt = Time.deltaTime, time = Time.time;
            for (int i = flying.Count - 1; i >= 0; i--)
            {
                Fly f = flying[i]; f.t += dt * 2.6f; int m = (int)f.matter;
                Vector3 to = machine[m].position + Vector3.up * 1.15f;
                if (f.t >= 1)
                {
                    flying.RemoveAt(i); bump[m] = 1; work[m] = 1.1f;
                    g.sfx.Play("coin", .5f, 1 + Mathf.Min(flying.Count, 12) * .03f); g.sfx.Play(m == 0 ? "crunch" : "slurp", .6f, m == 0 ? 1.2f : m == 1 ? 1.3f : .7f);
                    g.ui.FlyCoins(to, 3);
                    continue;
                }
                flying[i] = f;
                blocks[m].Add(Matrix4x4.TRS(Vector3.Lerp(f.from, to, f.t) + Vector3.up * Mathf.Sin(f.t * Mathf.PI) * 1.8f, Quaternion.Euler(f.t * 400, f.t * 200, 0), Vector3.one * Mathf.Lerp(1.2f, .8f, f.t)), Vector4.one);
            }
            foreach (var b in blocks) b.Flush();
            if (said > 0) { saidT -= dt; if (saidT <= 0) { g.fx.Text(transform.position + Vector3.up * 3f, "+" + UI.Num(said), Palette.Sun, 1.6f); said = 0; } }

            bool live = g.State == State.Playing && !g.player.Dead;
            int need = g.field.Layer; bool fetch = live && !g.Cleaned && g.player.Tool != need;
            for (int i = 0; i < 3; i++)
            {
                bump[i] = Mathf.Max(0, bump[i] - dt * 4); work[i] = Mathf.Max(0, work[i] - dt);
                float on = work[i] > 0 ? 1 : .12f, shake = work[i] > 0 ? Mathf.Sin(time * 55) * .015f : 0;
                machine[i].localScale = new Vector3(1 + bump[i] * .08f + shake, 1 - bump[i] * .1f - shake, 1 + bump[i] * .08f);
                Vector3 axis = i == 0 ? Vector3.right : Vector3.up;
                spinA[i].Rotate(axis * (dt * (i == 1 ? 420 : 800) * on), Space.Self); spinB[i].Rotate(axis * (-dt * (i == 1 ? 160 : 800) * on), Space.Self);
                if (work[i] > 0)
                {
                    Vector3 top = machine[i].position + new Vector3(Random.Range(-.7f, .7f), 1.25f, Random.Range(-.5f, .5f)), v = new Vector3(Random.Range(-1.4f, 1.4f), Random.Range(2.5f, 4.5f), Random.Range(-1.2f, 1.2f));
                    if (Random.value < dt * 60) { if (i == 0) g.fx.IronDust(top, v); else if (i == 1) g.fx.Water(top, v, .15f); else { g.fx.Sparks(top, Palette.Gunk[0], 1); g.fx.Water(top, v, .12f); } }
                }
                // The tool this layer needs glows on its pad. The one Gobb wears is gone from its pad.
                bool worn = g.player.Tool == i, wanted = fetch && i == need;
                hidden[i] = Mathf.MoveTowards(hidden[i], worn ? 1 : 0, dt * 4);
                shown[i].gameObject.SetActive(hidden[i] < 1);
                shown[i].localScale = Vector3.one * ((1 - hidden[i]) * (wanted ? 1.45f + Mathf.Sin(time * 6) * .12f : .9f));
                shown[i].localPosition = new(X(i), .8f + (wanted ? .25f + Mathf.Sin(time * 4) * .1f : 0), PadZ);
                shown[i].Rotate(0, dt * (wanted ? 150 : 25), 0);
                mpb.SetVector("_BaseColor", new Vector4(1, 1, 1, wanted || i < need ? 1 : .15f)); foreach (var s in shownSkins[i]) s.SetPropertyBlock(mpb);
                Color rc = wanted ? Color.Lerp(Palette.Sun, Palette.White, .5f + .5f * Mathf.Sin(time * 8)) : worn ? Game.LayerColors[i] : Palette.SteelDark;
                mpb.SetVector("_BaseColor", rc.Lin()); ringSkin[i].SetPropertyBlock(mpb);
                ring[i].localScale = Vector3.one * (wanted ? 1.05f + Mathf.Sin(time * 8) * .06f : 1);
                label[i].rotation = Camera.main.transform.rotation;
                label[i].gameObject.SetActive(g.State != State.Title);
            }
            Vector3 off = g.player.transform.position - Pad(need); off.y = 0;
            if (!fetch || off.magnitude > PadR) { hold = 0; return; }
            hold += dt;
            if (hold > Hold) { hold = 0; bump[need] = 1; g.TakeTool(need); }
        }
    }

    /// <summary>The three tools, as worn in Gobb's mouth and as shown on their pads.</summary>
    public static class Tools
    {
        public static GameObject Make(int i, Transform parent, out Transform brush)
        {
            brush = null;
            if (i == 0)
                return new MeshKit().Box(new(0, 0, .1f), new(.66f, .2f, .2f), Palette.Rose).Box(new(.24f, 0, .3f), new(.18f, .2f, .32f), Palette.Rose).Box(new(-.24f, 0, .3f), new(.18f, .2f, .32f), Palette.Rose)
                    .Box(new(.24f, 0, .5f), new(.185f, .205f, .13f), Palette.White).Box(new(-.24f, 0, .5f), new(.185f, .205f, .13f), Palette.White).Spawn("Magnet", parent, new(0, .06f, .1f));
            if (i == 1)
                return new MeshKit().Cyl(new(0, 0, 0), .12f, .14f, .4f, Palette.SteelDark, new(90, 0, 0), 12).Cyl(new(0, 0, .3f), .14f, .28f, .26f, Palette.Steel, new(90, 0, 0), 14, Palette.Ink).Ring(new(0, 0, .43f), .27f, .04f, Palette.Sun, new(90, 0, 0)).Spawn("Vacuum", parent, new(0, .04f, .05f));
            var go = new GameObject("Scrubber"); go.transform.SetParent(parent, false);
            new MeshKit().Box(new(.42f, -.2f, .36f), new(.07f, .08f, .62f), Palette.Steel, new(48, 0, 0)).Box(new(-.42f, -.2f, .36f), new(.07f, .08f, .62f), Palette.Steel, new(48, 0, 0)).Spawn("Arms", go.transform);
            var b = new MeshKit().Cyl(Vector3.zero, .15f, .15f, .86f, Palette.Sun, new(0, 0, 90), 12);
            for (int k = 0; k < 8; k++) b.Box(Quaternion.Euler(k * 45, 0, 0) * new Vector3(0, .19f, 0), new(.8f, .15f, .08f), k % 2 == 0 ? Palette.Mint : Palette.White, new(k * 45, 0, 0));
            brush = b.Spawn("Brush", go.transform, new(0, -.56f, .72f)).transform;
            return go;
        }
    }
}
