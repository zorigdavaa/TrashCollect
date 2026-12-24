using System.Collections;
using UnityEngine;

namespace Scrunch
{
    /// <summary>The level floor: a paintable clean mask, plus plants that pop up where it is clean.</summary>
    public class Ground : MonoBehaviour
    {
        const int Res = 128;
        readonly byte[] mask = new byte[Res * Res];
        Texture2D tex;
        bool dirtyTex; Material floorMat; float goo;
        float half;
        struct Plant { public Vector3 pos; public float yaw, scale, t; public int kind; public Vector4 col; }
        Plant[] plants;
        Batch[] floraBatch;

        public void Build(LevelDef d, Theme th)
        {
            half = d.halfSize;
            tex = new Texture2D(Res, Res, TextureFormat.R8, false, true) { wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave };
            tex.SetPixelData(mask, 0); tex.Apply(false);
            var floor = new MeshKit().Slab(half, 3, 0, .3f, Color.white, Color.white).Spawn("Floor", transform);
            var mat = floorMat = new Material(Game.I.groundMat) { hideFlags = HideFlags.DontSave };
            goo = d.firstLayer == 2 ? 1 : 0; mat.SetFloat("_Goo", goo);
            mat.SetTexture("_Mask", tex); mat.SetFloat("_Half", half); mat.SetFloat("_Water", d.water ? 1 : 0);
            mat.SetColor("_DirtyA", th.DirtyA); mat.SetColor("_DirtyB", th.DirtyB); mat.SetColor("_CleanA", th.CleanA); mat.SetColor("_CleanB", th.CleanB); mat.SetColor("_Edge", th.Edge);
            floor.GetComponent<MeshRenderer>().sharedMaterial = mat;

            float lift = d.water ? .14f : -.05f;
            var rim = new MeshKit().Slab(half + 1.1f, 3.8f, d.water ? -.1f : -.05f, 2.5f, th.Rim, th.Rim * .8f);
            if (d.water) // a chunky quay around the pool
                for (int i = 0; i < 4; i++)
                    rim.Box(Quaternion.Euler(0, i * 90, 0) * new Vector3(0, lift, half + .55f), new Vector3(half * 2 + 2f, .5f, 1.1f), th.Rim, new Vector3(0, i * 90, 0));
            rim.Spawn("Rim", transform);

            var outside = new MeshKit().Slab(90, 10, d.place == Place.Earth ? -1.4f : -.9f, .1f, th.Outside, th.Outside);
            var rr = new System.Random(d.seed + 5);
            float F(float a, float b) => a + (float)rr.NextDouble() * (b - a);
            for (int i = 0; i < 46; i++)
            {
                float a = F(0, 6.283f), dist = half * 1.42f + F(2.5f, 22);
                Vector3 p = new Vector3(Mathf.Cos(a) * dist, d.place == Place.Earth ? -1.4f : -.9f, Mathf.Sin(a) * dist);
                if (Mathf.Abs(p.x) < half + 3 && Mathf.Abs(p.z) < half + 3) continue;
                if (d.place == Place.Earth)
                {
                    if (i % 3 == 0) { outside.Ball(p, new(F(2, 5), F(.8f, 1.6f), F(2, 4)), th.Rim, 12); outside.Ball(p + Vector3.up * .5f, new(1.8f, .8f, 1.5f), th.CleanB, 10); outside.Cyl(p + Vector3.up * 1.3f, .12f, .09f, 1.8f, Palette.Wood, new(0, 0, F(-14, 14)), 7); for (int k = 0; k < 5; k++) outside.Ball(p + Vector3.up * 2.2f + Quaternion.Euler(0, k * 72, 0) * new Vector3(.55f, 0, 0), new(1.1f, .22f, .45f), Palette.Mint, 7); }
                    else outside.Ball(p, new(F(1.5f, 4), .12f, F(.3f, .6f)), Palette.White, 8);
                }
                else if (d.place == Place.Moon) { float s = F(1, 3.4f); outside.Ring(p, s, s * .28f, th.Rim, default, 18, 6).Cyl(p, s, s, .1f, th.Outside * .7f, default, 18); }
                else { float s = F(1, 2.6f); outside.Cyl(p + Vector3.up * s, s * 1.1f, s * .7f, s * 2.2f, th.Rim, default, 8).Cyl(p + Vector3.up * s * 1.2f, s, s * .9f, s * .4f, th.CleanB, default, 8); }
            }
            outside.Spawn("Outside", transform);
            var fence = new MeshKit();
            if (!d.water)
                for (int i = 0; i < 44; i++)
                {
                    int side = i / 11; float u = (i % 11 / 10f - .5f) * (half * 2 - 5);
                    Vector3 p = Quaternion.Euler(0, side * 90, 0) * new Vector3(u, .28f, half + .55f);
                    Color c = i % 2 == 0 ? Palette.Coral : Palette.Cream;
                    if (d.place == Place.Earth) fence.Box(p, new(.24f, .7f, .24f), c); else fence.Box(p + Vector3.down * .1f, new(.4f, .4f, .4f), c).Ball(p + Vector3.up * .25f, Vector3.one * .22f, th.Edge.A(.3f), 7);
                }
            fence.Spawn("Fence", transform);
            BuildFlora(d, th, rr);
        }

        void BuildFlora(LevelDef d, Theme th, System.Random r)
        {
            var m = new System.Collections.Generic.List<Mesh>();
            Color W = Color.white, leaf = Palette.Mint;
            if (d.water)
            {
                m.Add(new MeshKit().Cyl(new(0, .03f, 0), .34f, .32f, .05f, leaf, default, 12).Ball(new(.05f, .14f, 0), new(.22f, .2f, .22f), W, 8).Ball(new(.05f, .23f, 0), new(.1f, .1f, .1f), Palette.Sun, 6).Build("Lily"));
                m.Add(new MeshKit().Cyl(new(0, .03f, 0), .22f, .2f, .05f, leaf, default, 10).Cyl(new(.3f, .03f, .1f), .14f, .13f, .05f, leaf, default, 8).Build("Pads"));
            }
            else if (d.place == Place.Earth)
            {
                m.Add(new MeshKit().Cyl(new(0, .15f, 0), .025f, .025f, .3f, leaf, default, 5).Ball(new(0, .34f, 0), new(.26f, .1f, .26f), W, 8).Ball(new(0, .38f, 0), new(.11f, .1f, .11f), Palette.Sun, 6).Build("Flower"));
                var g = new MeshKit(); for (int i = 0; i < 5; i++) g.Cyl(Quaternion.Euler(0, i * 72, 0) * new Vector3(.07f, .14f, 0), .04f, .004f, .32f, th.CleanA * .85f, new(0, i * 72, -16), 4);
                m.Add(g.Build("Tuft"));
            }
            else if (d.place == Place.Moon)
            {
                m.Add(new MeshKit().Cyl(new(0, .22f, 0), .09f, .005f, .5f, W.A(.55f), new(0, 0, 8), 5).Cyl(new(.12f, .14f, .03f), .06f, .004f, .32f, W.A(.55f), new(0, 0, -24), 5).Cyl(new(-.1f, .12f, .05f), .05f, .004f, .26f, W.A(.55f), new(10, 0, 30), 5).Build("Crystal"));
                m.Add(new MeshKit().Ball(new(0, .02f, 0), new(.3f, .14f, .26f), th.CleanB, 8).Build("Pebble"));
            }
            else
            {
                m.Add(new MeshKit().Ball(new(0, .24f, 0), new(.24f, .5f, .24f), leaf, 8).Ball(new(.16f, .3f, 0), new(.12f, .24f, .12f), leaf, 7).Ball(new(0, .52f, 0), new(.13f, .09f, .13f), W, 6).Build("Cactus"));
                m.Add(new MeshKit().Ball(new(0, .02f, 0), new(.4f, .2f, .36f), leaf, 8).Ball(new(.1f, .1f, .05f), new(.08f, .08f, .08f), W, 5).Build("Moss"));
            }
            floraBatch = new Batch[m.Count];
            for (int i = 0; i < m.Count; i++) floraBatch[i] = new Batch(m[i], false);
            Color[] pick = { Palette.Rose, Palette.Sun, Palette.White, Palette.Sky, Palette.Grape, Palette.Coral };
            plants = new Plant[(int)(half * half * (d.water ? .3f : d.place == Place.Earth ? 1.5f : .8f))];
            Vector3 home = Game.HomeFor(d);
            for (int i = 0; i < plants.Length; i++)
            {
                float l = half - .7f;
                var p = new Vector3((float)(r.NextDouble() * 2 - 1) * l, 0, (float)(r.NextDouble() * 2 - 1) * l);
                if ((p - home).sqrMagnitude < 9) p = new Vector3(l, 0, p.z);
                plants[i] = new Plant { pos = p, yaw = (float)r.NextDouble() * 360, scale = .7f + (float)r.NextDouble() * .7f, kind = r.Next(m.Count), col = pick[r.Next(pick.Length)].Lin() };
                // Living things stay close to their own colour, so they never read as litter.
                bool flower = d.place == Place.Earth && !d.water && plants[i].kind == 0;
                Color own = d.place == Place.Moon ? (i % 2 == 0 ? Palette.Hex("B9F3FF") : Palette.Hex("E3C8FF")) : flower ? Color.Lerp(pick[i % pick.Length], Palette.White, .35f) : Palette.White;
                plants[i].col = own.Lin(); plants[i].scale *= d.place == Place.Earth ? 1.1f : 1.35f;
            }
        }

        public void Paint(Vector3 at, float radius, float cap = 1)
        {
            float px = (at.x / (half * 2) + .5f) * Res, py = (at.z / (half * 2) + .5f) * Res, pr = radius / (half * 2) * Res;
            int x0 = Mathf.Max(0, (int)(px - pr)), x1 = Mathf.Min(Res - 1, (int)(px + pr) + 1), y0 = Mathf.Max(0, (int)(py - pr)), y1 = Mathf.Min(Res - 1, (int)(py + pr) + 1);
            for (int y = y0; y <= y1; y++)
            for (int x = x0; x <= x1; x++)
            {
                float dd = Mathf.Sqrt((x - px) * (x - px) + (y - py) * (y - py)) / pr;
                if (dd > 1) continue;
                int top = (int)(255 * cap), v = (int)(top * Mathf.Clamp01((1 - dd) * 2.2f)), i = y * Res + x;
                if (v > mask[i]) mask[i] = (byte)v; else if (dd < .8f && mask[i] < top) mask[i] = (byte)Mathf.Min(top, mask[i] + v / 6);
            }
            dirtyTex = true;
        }

        public float At(Vector3 p)
        {
            int x = (int)((p.x / (half * 2) + .5f) * Res), y = (int)((p.z / (half * 2) + .5f) * Res);
            return x < 0 || y < 0 || x >= Res || y >= Res ? 0 : mask[y * Res + x] / 255f;
        }

        /// <summary>A clean wave rolling out from a point over the whole floor.</summary>
        public IEnumerator CleanWave(Vector3 from, float seconds)
        {
            float far = half * 3;
            for (float t = 0; t < 1; t += Time.deltaTime / seconds) { Paint(from, 1 + far * t); yield return null; }
            for (int i = 0; i < mask.Length; i++) mask[i] = 255;
            dirtyTex = true;
        }

        void LateUpdate()
        {
            if (plants == null) return;
            if (dirtyTex) { tex.SetPixelData(mask, 0); tex.Apply(false); dirtyTex = false; }
            float dt = Time.deltaTime, time = Time.time;
            if (Game.I.field.Layer == 2 && goo < 1) { goo = Mathf.MoveTowards(goo, 1, dt * 1.4f); floorMat.SetFloat("_Goo", goo); }
            for (int i = 0; i < plants.Length; i++)
            {
                ref Plant p = ref plants[i];
                if (p.t < 1)
                {
                    if (p.t <= 0 && ((i + Time.frameCount) % 6 != 0 || At(p.pos) < .62f)) continue;
                    p.t += dt / .7f + .0001f;
                }
                float s = p.scale * Ease.OutElastic(p.t);
                floraBatch[p.kind].Add(Matrix4x4.TRS(p.pos, Quaternion.Euler(Mathf.Sin(time * 1.6f + p.pos.x) * 5, p.yaw, 0), new Vector3(s, s, s)), p.col);
            }
            foreach (var b in floraBatch) b.Flush();
        }
        void OnDestroy() { if (tex) Destroy(tex); if (floorMat) Destroy(floorMat); }
    }
}
