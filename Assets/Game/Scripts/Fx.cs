using TMPro;
using Unity.Cinemachine;
using UnityEngine;

namespace Scrunch
{
    /// <summary>All one-shot visual effects. Particle systems and texts are reused, never created per event.</summary>
    public class Fx : MonoBehaviour
    {
        ParticleSystem soft, heavy, rings, water;
        CinemachineImpulseSource impulse;
        struct Txt { public TextMeshPro t; public float life; public Vector3 pos; public float size; }
        readonly Txt[] texts = new Txt[18];
        int nextText;

        public void Build(CinemachineImpulseSource src)
        {
            impulse = src;
            soft = Make("Soft particles", 0, Game.I.particle, true, 1200);
            heavy = Make("Falling particles", 1.6f, Game.I.particle, true, 900);
            water = Make("Water", 1.3f, Game.I.particle, true, 700);
            var wr = water.GetComponent<ParticleSystemRenderer>(); wr.renderMode = ParticleSystemRenderMode.Stretch; wr.lengthScale = 1.3f; wr.velocityScale = .07f;
            rings = Make("Ring particles", 0, Game.I.ring, false, 60);
            for (int i = 0; i < texts.Length; i++)
            {
                var go = new GameObject("Float text"); go.transform.SetParent(transform, false);
                var t = go.AddComponent<TextMeshPro>();
                t.alignment = TextAlignmentOptions.Center; t.fontStyle = FontStyles.Bold; t.fontSize = 6; t.rectTransform.sizeDelta = new(12, 2);
                t.fontSharedMaterial = Game.I.textOutline; t.sortingOrder = 10;
                go.SetActive(false); texts[i].t = t;
            }
        }

        ParticleSystem Make(string n, float gravity, Material mat, bool shrink, int max)
        {
            var go = new GameObject(n); go.transform.SetParent(transform, false);
            var ps = go.AddComponent<ParticleSystem>(); ps.Stop();
            var m = ps.main; m.loop = false; m.playOnAwake = false; m.simulationSpace = ParticleSystemSimulationSpace.World; m.maxParticles = max; m.gravityModifier = gravity; m.startColor = Palette.Cream;
            var e = ps.emission; e.enabled = false; var s = ps.shape; s.enabled = false;
            var z = ps.sizeOverLifetime; z.enabled = true; z.size = new ParticleSystem.MinMaxCurve(1, shrink ? AnimationCurve.EaseInOut(0, 1, 1, 0) : new AnimationCurve(new Keyframe(0, .1f, 0, 4), new Keyframe(1, 1, 0, 0)));
            if (!shrink) { var c = ps.colorOverLifetime; c.enabled = true; var g = new Gradient(); g.SetKeys(new[] { new GradientColorKey(Color.white, 0) }, new[] { new GradientAlphaKey(1, 0), new GradientAlphaKey(0, 1) }); c.color = g; }
            var r = go.GetComponent<ParticleSystemRenderer>(); r.sharedMaterial = mat; r.renderMode = shrink ? ParticleSystemRenderMode.Billboard : ParticleSystemRenderMode.HorizontalBillboard; r.maxParticleSize = 5;
            return ps;
        }
        static void E(ParticleSystem ps, Vector3 p, Vector3 v, Color c, float size, float life)
        {
            ps.Emit(new ParticleSystem.EmitParams { position = p, velocity = v, startColor = c, startSize = size, startLifetime = life }, 1);
        }
        static Vector3 R => Random.onUnitSphere;

        public void Dust(Vector3 p, Color c, int n) { for (int i = 0; i < n; i++) { var d = R; d.y = Mathf.Abs(d.y) * .5f; E(soft, p + d * .3f, d * (n > 5 ? 4 : 1), c.A(.8f), Random.Range(.2f, .45f), Random.Range(.25f, .5f)); } }
        public void Sparks(Vector3 p, Color c, int n) { for (int i = 0; i < n; i++) { var d = R; d.y = Mathf.Abs(d.y) + .4f; E(heavy, p, d * Random.Range(2f, 4.5f), i % 3 == 0 ? Palette.White : c, Random.Range(.1f, .22f), Random.Range(.3f, .6f)); } }
        public void Swirl(Vector3 from, Vector3 to, Color c) { var d = to - from; var side = Vector3.Cross(Vector3.up, d) * .7f; E(soft, from + Vector3.up * .2f, d * 2.6f + side, c.A(.55f), Random.Range(.08f, .18f), .36f); }
        /// <summary>One drop of a jet of water.</summary>
        public void Water(Vector3 p, Vector3 v, float size = .13f, float life = .55f) => E(water, p, v, Random.value < .25f ? Palette.White : Random.value < .5f ? Palette.Sky : Palette.Hex("8FE4FA"), size * Random.Range(.7f, 1.3f), life * Random.Range(.8f, 1.2f));
        /// <summary>Iron dust: heavy dark filings with a few bright glints, in a thin grey haze.</summary>
        public void IronDust(Vector3 p, Vector3 v)
        {
            float r = Random.value;
            if (r < .22f) E(soft, p, v * .45f, Palette.SteelDark.A(.5f), Random.Range(.25f, .45f), Random.Range(.35f, .6f));
            else E(heavy, p, v * 1.15f, r < .3f ? Palette.Iron[2] : r < .42f ? Palette.White : r < .62f ? Palette.Iron[1] : r < .82f ? Palette.SteelDark : Palette.InkSoft, Random.Range(.05f, .1f), Random.Range(.35f, .65f));
        }
        /// <summary>Ordinary dust: soft beige puffs that drift and fade.</summary>
        public void Puff(Vector3 p, Vector3 v) => E(soft, p, v * .5f + Vector3.up * .3f, Color.Lerp(Palette.Cream, Palette.Wood, Random.Range(.1f, .5f)).A(.7f), Random.Range(.22f, .5f), Random.Range(.4f, .7f));
        /// <summary>A ripple where water lands on the floor.</summary>
        public void Ripple(Vector3 p, float size) => E(rings, new Vector3(p.x, .1f, p.z), Vector3.zero, Palette.Hex("8FE4FA"), size, .45f);
        public void Boom(Vector3 p, Color c, float size)
        {
            E(rings, new Vector3(p.x, .12f, p.z), Vector3.zero, Palette.White, size * 3.4f, .4f);
            int n = (int)(14 * Mathf.Sqrt(size));
            for (int i = 0; i < n; i++) { var d = R; E(soft, p, d * size * Random.Range(1.5f, 3.5f), i % 2 == 0 ? c : Palette.Cream, size * Random.Range(.35f, .8f), Random.Range(.25f, .55f)); }
            Sparks(p, c, n);
            Shake(.12f * size);
        }
        public void Confetti(Vector3 p) { for (int i = 0; i < 44; i++) { var d = R * 2.4f; d.y = Random.Range(4f, 9f); E(heavy, p, d, Palette.Trash[i % Palette.Trash.Length], Random.Range(.14f, .28f), Random.Range(.8f, 1.3f)); } }
        public void Shake(float f) { if (impulse) impulse.GenerateImpulseWithVelocity(new Vector3(Random.Range(-1f, 1f), Random.Range(.5f, 1f), 0).normalized * Mathf.Min(f, 1.2f)); }

        public void Text(Vector3 p, string s, Color c, float size)
        {
            ref Txt x = ref texts[nextText++ % texts.Length];
            x.t.text = s; x.t.color = c; x.life = 1; x.pos = p; x.size = size; x.t.gameObject.SetActive(true);
        }
        void LateUpdate()
        {
            Quaternion cam = Camera.main.transform.rotation;
            for (int i = 0; i < texts.Length; i++)
            {
                ref Txt x = ref texts[i];
                if (x.life <= 0) continue;
                x.life -= Time.deltaTime / .95f;
                if (x.life <= 0) { x.t.gameObject.SetActive(false); continue; }
                float k = 1 - x.life;
                x.t.transform.SetPositionAndRotation(x.pos + Vector3.up * Ease.OutCubic(k) * 1.1f, cam);
                x.t.transform.localScale = Vector3.one * x.size * Ease.OutBack(Mathf.Min(1, k * 5));
                x.t.alpha = Mathf.Clamp01(x.life * 3);
            }
        }
    }
}
