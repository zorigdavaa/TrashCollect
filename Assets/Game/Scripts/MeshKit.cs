using System.Collections.Generic;
using UnityEngine;

namespace Scrunch
{
    /// <summary>Builds small vertex-coloured meshes from primitives, so every prop shares one material.</summary>
    public class MeshKit
    {
        readonly List<Vector3> v = new(), n = new();
        readonly List<Color> c = new();
        readonly List<int> t = new();
        static readonly Color White = Color.white;

        void Vert(Vector3 p, Vector3 nn, Color col) { v.Add(p); n.Add(nn); Color l = col.linear; l.a = col.a; c.Add(l); }

        public MeshKit Box(Vector3 at, Vector3 size, Color col, Vector3 euler = default, float round = .12f)
        {
            // Rounded box: a subdivided cube whose corners are pushed onto a small sphere.
            Quaternion q = Quaternion.Euler(euler);
            float r = Mathf.Min(size.x, Mathf.Min(size.y, size.z)) * .5f * Mathf.Clamp01(round * 3f);
            Vector3 h = size * .5f, inner = h - Vector3.one * r;
            const int S = 3;
            for (int f = 0; f < 6; f++)
            {
                Vector3 nn = f < 2 ? Vector3.right : f < 4 ? Vector3.up : Vector3.forward;
                if ((f & 1) == 1) nn = -nn;
                Vector3 a = new Vector3(nn.y, nn.z, nn.x), b = Vector3.Cross(nn, a);
                int s0 = v.Count;
                for (int y = 0; y <= S; y++)
                for (int x = 0; x <= S; x++)
                {
                    float U(int i, Vector3 ax) { float e = Mathf.Abs(Vector3.Dot(ax, h)), ii = Mathf.Abs(Vector3.Dot(ax, inner)); return i == 0 ? -e : i == 1 ? -ii : i == 2 ? ii : e; }
                    Vector3 p = Vector3.Scale(nn, h) + a * U(x, a) + b * U(y, b);
                    Vector3 cl = new Vector3(Mathf.Clamp(p.x, -inner.x, inner.x), Mathf.Clamp(p.y, -inner.y, inner.y), Mathf.Clamp(p.z, -inner.z, inner.z));
                    Vector3 d = p - cl;
                    Vector3 no = d.sqrMagnitude < 1e-8f ? nn : d.normalized;
                    Vert(at + q * (cl + no * r), q * no, col);
                }
                Grid(s0, S, S);
            }
            return this;
        }

        void Grid(int s0, int w, int hgt)
        {
            for (int y = 0; y < hgt; y++)
            for (int x = 0; x < w; x++)
            {
                int i = s0 + y * (w + 1) + x;
                t.Add(i); t.Add(i + 1); t.Add(i + w + 2);
                t.Add(i); t.Add(i + w + 2); t.Add(i + w + 1);
            }
        }

        public MeshKit Ball(Vector3 at, Vector3 size, Color col, int seg = 12)
        {
            int rings = Mathf.Max(4, seg / 2 + 1), s0 = v.Count;
            for (int y = 0; y <= rings; y++)
            for (int x = 0; x <= seg; x++)
            {
                float th = Mathf.PI * y / rings, ph = -2 * Mathf.PI * x / seg;
                Vector3 d = new Vector3(Mathf.Sin(th) * Mathf.Cos(ph), -Mathf.Cos(th), Mathf.Sin(th) * Mathf.Sin(ph));
                Vert(at + Vector3.Scale(d, size * .5f), new Vector3(d.x / size.x, d.y / size.y, d.z / size.z).normalized, col);
            }
            Grid(s0, seg, rings);
            return this;
        }

        /// <summary>Capped cylinder or cone along local Y.</summary>
        public MeshKit Cyl(Vector3 at, float r0, float r1, float h, Color col, Vector3 euler = default, int seg = 12, Color? cap = null)
        {
            Quaternion q = Quaternion.Euler(euler);
            int s0 = v.Count;
            float slope = (r0 - r1) / Mathf.Max(h, .001f);
            for (int y = 0; y < 2; y++)
            for (int x = 0; x <= seg; x++)
            {
                float a = -2 * Mathf.PI * x / seg;
                Vector3 d = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                Vert(at + q * (d * (y == 0 ? r0 : r1) + Vector3.up * (y == 0 ? -h / 2 : h / 2)), q * (d + Vector3.up * slope).normalized, col);
            }
            Grid(s0, seg, 1);
            for (int y = 0; y < 2; y++)
            {
                float r = y == 0 ? r0 : r1;
                if (r < .001f) continue;
                Vector3 nn = q * (y == 0 ? Vector3.down : Vector3.up), o = at + q * (Vector3.up * (y == 0 ? -h / 2 : h / 2));
                int m = v.Count;
                Vert(o, nn, cap ?? col);
                for (int x = 0; x <= seg; x++)
                {
                    float a = -2 * Mathf.PI * x / seg;
                    Vert(o + q * new Vector3(Mathf.Cos(a) * r, 0, Mathf.Sin(a) * r), nn, cap ?? col);
                    if (x == 0) continue;
                    if (y == 1) { t.Add(m); t.Add(m + x); t.Add(m + x + 1); } else { t.Add(m); t.Add(m + x + 1); t.Add(m + x); }
                }
            }
            return this;
        }

        public MeshKit Ring(Vector3 at, float R, float r, Color col, Vector3 euler = default, int seg = 16, int side = 7)
        {
            Quaternion q = Quaternion.Euler(euler);
            int s0 = v.Count;
            for (int y = 0; y <= side; y++)
            for (int x = 0; x <= seg; x++)
            {
                float a = -2 * Mathf.PI * x / seg, b = 2 * Mathf.PI * y / side;
                Vector3 d = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)), nn = d * Mathf.Cos(b) + Vector3.up * Mathf.Sin(b);
                Vert(at + q * (d * R + nn * r), q * nn, col);
            }
            Grid(s0, seg, side);
            return this;
        }

        /// <summary>Rounded-square slab with its top at y = 0; used for the level floor and its rim.</summary>
        public MeshKit Slab(float half, float corner, float y, float depth, Color top, Color side)
        {
            const int P = 48;
            var pts = new Vector3[P];
            for (int i = 0; i < P; i++)
            {
                float a = -2 * Mathf.PI * (i + .5f) / P;
                Vector3 d = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                pts[i] = new Vector3(Mathf.Sign(d.x) * (half - corner), y, Mathf.Sign(d.z) * (half - corner)) + d * corner;
            }
            int m = v.Count;
            Vert(new Vector3(0, y, 0), Vector3.up, top);
            for (int i = 0; i <= P; i++) Vert(pts[i % P], Vector3.up, top);
            for (int i = 0; i < P; i++) { t.Add(m); t.Add(m + 1 + i); t.Add(m + 2 + i); }
            int s0 = v.Count;
            for (int yy = 0; yy < 2; yy++)
            for (int i = 0; i <= P; i++)
            {
                Vector3 nn = pts[i % P] - pts[(i + P / 2) % P]; nn.y = 0;
                Vert(pts[i % P] + Vector3.down * (yy == 0 ? depth : 0), nn.normalized, side);
            }
            Grid(s0, P, 1);
            return this;
        }

        public Mesh Build(string name)
        {
            var m = new Mesh { name = name, hideFlags = HideFlags.DontSave };
            m.SetVertices(v); m.SetNormals(n); m.SetColors(c); m.SetTriangles(t, 0);
            m.RecalculateBounds();
            return m;
        }

        public GameObject Spawn(string name, Transform parent, Vector3 local = default)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = local;
            go.AddComponent<MeshFilter>().sharedMesh = Build(name);
            go.AddComponent<MeshRenderer>().sharedMaterial = Game.I.toon;
            return go;
        }
    }

    /// <summary>Collects instances of one mesh and draws them together.</summary>
    public class Batch
    {
        const int Max = 511;
        static MaterialPropertyBlock _mpb;
        static readonly int ColId = Shader.PropertyToID("_BaseColor");
        readonly Mesh mesh; readonly bool shadows;
        readonly Matrix4x4[] m = new Matrix4x4[Max];
        readonly Vector4[] c = new Vector4[Max];
        int count;
        public Batch(Mesh mesh, bool shadows = true) { this.mesh = mesh; this.shadows = shadows; }
        public void Add(in Matrix4x4 mat, Vector4 col) { m[count] = mat; c[count++] = col; if (count == Max) Flush(); }
        public void Flush()
        {
            if (count == 0) return;
            _mpb ??= new MaterialPropertyBlock();
            _mpb.SetVectorArray(ColId, c);
            var rp = new RenderParams(Game.I.toon)
            {
                matProps = _mpb, receiveShadows = true, worldBounds = new Bounds(Vector3.zero, Vector3.one * 200),
                shadowCastingMode = shadows ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off
            };
            Graphics.RenderMeshInstanced(rp, mesh, 0, m, count);
            count = 0;
        }
    }

    public static class Ease
    {
        public static float OutCubic(float t) { t = 1 - Mathf.Clamp01(t); return 1 - t * t * t; }
        public static float OutBack(float t) { t = Mathf.Clamp01(t) - 1; return 1 + 2.70158f * t * t * t + 1.70158f * t * t; }
        public static float OutElastic(float t) => t <= 0 ? 0 : t >= 1 ? 1 : Mathf.Pow(2, -10 * t) * Mathf.Sin((t * 10 - .75f) * 2 * Mathf.PI / 3) + 1;
        public static System.Collections.IEnumerator Tween(float dur, System.Action<float> apply, System.Func<float, float> ease, bool unscaled = true)
        {
            for (float t = 0; t < 1; t += (unscaled ? Time.unscaledDeltaTime : Time.deltaTime) / dur) { apply(ease(t)); yield return null; }
            apply(1);
        }
    }
}
