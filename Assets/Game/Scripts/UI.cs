using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace Scrunch
{
    /// <summary>All screens, built in code from the palette: title, HUD, workshop, pause, results.</summary>
    public class UI : MonoBehaviour
    {
        RectTransform root, hud, panel, stick, knob, coinIcon, flyers;
        Image fade, odFill, hpFill, dhpFill, bossFill, cargoFill, flashImg;
        TMP_Text coins, levelTxt, pct, banner, bannerSub, cargo, hint, bossName;
        RectTransform hpBox, dhpBox, bossBox, odBox, bannerBox, upBtn, hintBox, upDot, cargoBox;
        double shown; float bannerT, coinBump; readonly Image[] layerFill = new Image[3], layerIcon = new Image[3]; readonly float[] shownBar = new float[3];
        Coroutine bannerCo;
        static Sprite round, circle; static readonly Dictionary<string, Sprite> icons = new();
        readonly List<(RectTransform t, Vector2 from, float time, float delay)> coinsFlying = new();
        Canvas canvas; RawImage goalPic; readonly RenderTexture[] shots = new RenderTexture[3];

        public static string Num(double v)
        {
            if (v < 1000) return Math.Floor(v).ToString("0");
            string[] s = { "K", "M", "B", "T", "aa", "ab", "ac", "ad" }; int i = -1;
            while (v >= 1000 && i < s.Length - 1) { v /= 1000; i++; }
            return v.ToString(v < 10 ? "0.00" : v < 100 ? "0.0" : "0") + s[i];
        }

        // ---------- drawing helpers ----------
        static Sprite Draw(int n, Func<float, float, float> sdf, Vector4 border = default)
        {
            var t = new Texture2D(n, n, TextureFormat.RGBA32, false) { hideFlags = HideFlags.DontSave }; var c = new Color32[n * n];
            for (int y = 0; y < n; y++) for (int x = 0; x < n; x++) { float d = sdf((x + .5f) / n * 2 - 1, (y + .5f) / n * 2 - 1) * n / 2; c[y * n + x] = new Color32(255, 255, 255, (byte)(255 * Mathf.Clamp01(.5f - d))); }
            t.SetPixels32(c); t.Apply();
            var s = Sprite.Create(t, new Rect(0, 0, n, n), Vector2.one * .5f, 100, 0, SpriteMeshType.FullRect, border); s.hideFlags = HideFlags.DontSave; return s;
        }
        static float Seg(float x, float y, float ax, float ay, float bx, float by, float r) { float px = x - ax, py = y - ay, dx = bx - ax, dy = by - ay, h = Mathf.Clamp01((px * dx + py * dy) / (dx * dx + dy * dy)); return new Vector2(px - dx * h, py - dy * h).magnitude - r; }
        static float Bx(float x, float y, float cx, float cy, float w, float h, float r) { float dx = Mathf.Abs(x - cx) - w + r, dy = Mathf.Abs(y - cy) - h + r; return new Vector2(Mathf.Max(dx, 0), Mathf.Max(dy, 0)).magnitude + Mathf.Min(0, Mathf.Max(dx, dy)) - r; }
        static float Cr(float x, float y, float cx, float cy, float r) => new Vector2(x - cx, y - cy).magnitude - r;
        static float M(params float[] v) => Mathf.Min(v);
        static Sprite Icon(string n)
        {
            if (icons.TryGetValue(n, out var s) && s) return s;
            Func<float, float, float> f = n switch
            {
                "ring" => (x, y) => M(Mathf.Abs(Cr(x, y, 0, 0, .68f)) - .09f, Mathf.Abs(Cr(x, y, 0, 0, .36f)) - .08f, Cr(x, y, 0, 0, .13f)),
                "swirl" => (x, y) => { float a = Mathf.Atan2(y, x), r = Mathf.Sqrt(x * x + y * y), k = Mathf.Repeat(a / (2 * Mathf.PI) * .36f - r + .02f, .36f); return Mathf.Max(Mathf.Min(k, .36f - k) - .095f, r - .8f); },
                "press" => (x, y) => M(Bx(x, y, 0, .62f, .62f, .16f, .06f), Bx(x, y, 0, .3f, .13f, .3f, .03f), Bx(x, y, 0, -.62f, .62f, .16f, .06f), Bx(x, y, 0, -.22f, .4f, .17f, .05f)),
                "stack" => (x, y) => M(Bx(x, y, 0, .5f, .55f, .17f, .1f), Bx(x, y, 0, 0, .55f, .17f, .1f), Bx(x, y, 0, -.5f, .55f, .17f, .1f)),
                "bolt" => (x, y) => M(Seg(x, y, .22f, .7f, -.24f, .02f, .12f), Seg(x, y, -.24f, .02f, .24f, .02f, .12f), Seg(x, y, .24f, .02f, -.2f, -.7f, .12f)),
                "star" => (x, y) => Star(x, y),
                "dots" => (x, y) => M(Bx(x, y, -.45f, 0, .13f, .5f, .13f), Bx(x, y, 0, 0, .13f, .5f, .13f), Bx(x, y, .45f, 0, .13f, .5f, .13f)),
                "shield" => (x, y) => Mathf.Max(Bx(x, y, 0, .1f, .55f, .6f, .12f), Mathf.Abs(x) * .8f - (y + .82f) * .62f),
                "coin" => (x, y) => Mathf.Max(Cr(x, y, 0, 0, .8f), -(Mathf.Abs(Cr(x, y, 0, 0, .55f)) - .055f)),
                "drone" => (x, y) => M(Bx(x, y, 0, -.12f, .36f, .24f, .2f), Bx(x, y, -.48f, .36f, .32f, .07f, .06f), Bx(x, y, .48f, .36f, .32f, .07f, .06f), Seg(x, y, -.48f, .3f, -.2f, 0, .05f), Seg(x, y, .48f, .3f, .2f, 0, .05f)),
                "turret" => (x, y) => M(Cr(x, y, -.1f, .1f, .36f), Seg(x, y, 0, .15f, .66f, .42f, .12f), Bx(x, y, -.1f, -.5f, .46f, .16f, .06f)),
                "magnet" => (x, y) => { float d = Mathf.Abs(new Vector2(x, y + .1f).magnitude - .5f) - .19f; float arc = Mathf.Max(d, y + .1f); return M(arc, Bx(x, y, -.5f, .2f, .19f, .34f, .02f), Bx(x, y, .5f, .2f, .19f, .34f, .02f)); },
                "drop" => (x, y) => M(Cr(x, y, 0, -.22f, .5f), Mathf.Max(Mathf.Abs(x) * .86f + (y - .78f) * .5f, -y - .1f)),
                "pause" => (x, y) => M(Bx(x, y, -.28f, 0, .15f, .5f, .08f), Bx(x, y, .28f, 0, .15f, .5f, .08f)),
                "up" => (x, y) => M(Seg(x, y, 0, .55f, 0, -.55f, .13f), Seg(x, y, 0, .55f, -.42f, .1f, .13f), Seg(x, y, 0, .55f, .42f, .1f, .13f)),
                "play" => (x, y) => Mathf.Max(-x - .42f, Mathf.Abs(y) * .87f + x * .5f - .33f) - .08f,
                _ => (x, y) => Cr(x, y, 0, 0, .8f)
            };
            return icons[n] = Draw(96, f);
        }
        static float Star(float x, float y)
        {
            float a = Mathf.Atan2(x, y), r = Mathf.Sqrt(x * x + y * y), seg = 2 * Mathf.PI / 5; a = Mathf.Abs(Mathf.Repeat(a + seg / 2, seg) - seg / 2);
            Vector2 p = new(Mathf.Sin(a) * r, Mathf.Cos(a) * r), o = new(0, .82f), i = new(Mathf.Sin(seg / 2) * .42f, Mathf.Cos(seg / 2) * .42f), e = i - o, nn = new Vector2(e.y, -e.x).normalized;
            float d = Vector2.Dot(p - o, nn); return (Vector2.Dot(-o, nn) > 0 ? -d : d) - .05f;
        }

        RectTransform Rect(string n, Transform parent, Vector2 anchor, Vector2 pos, Vector2 size, Vector2? pivot = null)
        {
            var t = new GameObject(n, typeof(RectTransform)).GetComponent<RectTransform>(); t.SetParent(parent, false);
            t.anchorMin = t.anchorMax = anchor; t.pivot = pivot ?? anchor; t.anchoredPosition = pos; t.sizeDelta = size; return t;
        }
        Image Img(string n, Transform p, Vector2 a, Vector2 pos, Vector2 size, Color c, Sprite s = null, Vector2? pivot = null)
        {
            var i = Rect(n, p, a, pos, size, pivot).gameObject.AddComponent<Image>(); i.sprite = s ? s : round; i.type = s ? Image.Type.Simple : Image.Type.Sliced; i.color = c; i.raycastTarget = false; i.pixelsPerUnitMultiplier = 1; return i;
        }
        TMP_Text Txt(string s, Transform p, Vector2 a, Vector2 pos, Vector2 size, float fs, Color c, TextAlignmentOptions al = TextAlignmentOptions.Center, bool outline = false)
        {
            var t = Rect("Text", p, a, pos, size).gameObject.AddComponent<TextMeshProUGUI>(); t.text = s; t.fontSize = fs; t.color = c; t.alignment = al; t.fontStyle = FontStyles.Bold; t.raycastTarget = false; t.textWrappingMode = TextWrappingModes.Normal;
            t.fontSharedMaterial = outline ? Game.I.textOutline : Game.I.text;
            return t;
        }
        static readonly Vector2 C = new(.5f, .5f), TL = new(0, 1), TR = new(1, 1), T = new(.5f, 1), B = new(.5f, 0), BR = new(1, 0), L = new(0, .5f), Rt = new(1, .5f);
        RectTransform Btn(string label, Transform p, Vector2 a, Vector2 pos, Vector2 size, Color c, Action act, float fs = 46, string icon = null)
        {
            var under = Img(label + " button", p, a, pos, size, c * .72f + new Color(0, 0, 0, 1)); under.raycastTarget = true;
            var face = Img("Face", under.transform, C, new(0, 7), size + new Vector2(0, -12), c);
            if (icon != null) Img("Icon", face.transform, label == "" ? C : L, label == "" ? Vector2.zero : new(28, 0), Vector2.one * Mathf.Min(size.y * .52f, 80), Palette.Ink, Icon(icon));
            if (label != "") Txt(label, face.transform, C, new(icon != null ? size.y * .24f : 0, 0), size - new Vector2(icon != null ? size.y * .8f : 30, 10), fs, Palette.Ink);
            var b = under.gameObject.AddComponent<Button>(); b.transition = Selectable.Transition.None;
            b.onClick.AddListener(() => { Game.I.sfx.Play("click"); StartCoroutine(Ease.Tween(.18f, k => { if (face) face.rectTransform.localScale = Vector3.one * (1 + .1f * Mathf.Sin(k * Mathf.PI)); }, x => x)); act(); });
            return under.rectTransform;
        }
        Image Bar(string n, Transform p, Vector2 a, Vector2 pos, Vector2 size, Color fill, out RectTransform box)
        {
            var bg = Img(n, p, a, pos, size, Palette.Ink.A(.85f)); box = bg.rectTransform;
            var f = Img("Fill", bg.transform, L, new(6, 0), size - new Vector2(12, 12), fill, null, L); return f;
        }
        static void Fill(Image i, float k) { var bg = (RectTransform)i.transform.parent; float w = bg.sizeDelta.x - 12, h = bg.sizeDelta.y - 12; i.enabled = k > .005f; i.rectTransform.sizeDelta = new(Mathf.Max(h, w * Mathf.Clamp01(k)), h); }

        // ---------- build ----------
        public void Build()
        {
            if (!round) round = Draw(64, (x, y) => Bx(x, y, 0, 0, .98f, .98f, .85f), Vector4.one * 30);
            if (!circle) circle = Draw(96, (x, y) => Cr(x, y, 0, 0, .96f));
            canvas = gameObject.AddComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var sc = gameObject.AddComponent<CanvasScaler>(); sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; sc.referenceResolution = new(1080, 1920); sc.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            gameObject.AddComponent<GraphicRaycaster>();
            if (!EventSystem.current) { var es = new GameObject("Events", typeof(EventSystem)); es.AddComponent<InputSystemUIInputModule>().AssignDefaultActions(); }
            root = Rect("Safe area", transform, C, Vector2.zero, Vector2.zero); Safe();
            BuildHud();
            fade = Img("Fade", transform, C, Vector2.zero, Vector2.one * 5000, Palette.Ink); fade.sprite = null; fade.raycastTarget = false;
            StartCoroutine(Ease.Tween(.45f, k => fade.color = Palette.Ink.A(1 - k), Ease.OutCubic));
            shown = Save.D.coins;
        }
        void Safe()
        {
            Rect s = Screen.safeArea; root.anchorMin = new(s.xMin / Screen.width, s.yMin / Screen.height); root.anchorMax = new(s.xMax / Screen.width, s.yMax / Screen.height); root.offsetMin = root.offsetMax = Vector2.zero;
        }
        RectTransform Fullscreen(string n, Transform p) { var t = Rect(n, p, C, Vector2.zero, Vector2.zero); t.anchorMin = Vector2.zero; t.anchorMax = Vector2.one; t.offsetMin = t.offsetMax = Vector2.zero; return t; }

        void BuildHud()
        {
            hud = Fullscreen("HUD", root);
            stick = Img("Stick", hud, Vector2.zero, Vector2.zero, Vector2.one * 230, Palette.White.A(.22f), circle, C).rectTransform; knob = Img("Knob", stick, C, Vector2.zero, Vector2.one * 100, Palette.White.A(.8f), circle).rectTransform; stick.gameObject.SetActive(false);
            var cp = Img("Coins", hud, TL, new(28, -28), new(300, 92), Palette.Ink.A(.85f));
            coinIcon = Img("Coin", cp.transform, L, new(12, 0), Vector2.one * 70, Palette.Sun, Icon("coin")).rectTransform; coinIcon.pivot = C; coinIcon.anchoredPosition = new(48, 0);
            coins = Txt("0", cp.transform, L, new(96, 0), new(195, 80), 48, Palette.White, TextAlignmentOptions.Left);
            Btn("", hud, TR, new(-28, -28), new(96, 96), Palette.Cream, OpenPause, 0, "pause");
            levelTxt = Txt("", hud, T, new(0, -146), new(900, 60), 40, Palette.White, TextAlignmentOptions.Center, true);
            string[] li = { "magnet", "swirl", "drop" };
            int first = Game.I.Def.firstLayer;
            for (int i = first; i < 3; i++)
            {
                layerFill[i] = Bar(Game.LayerNames[i] + " bar", hud, T, new((i - (first + 2) / 2f) * 232, -206), new(216, 50), Game.LayerColors[i], out var lb);
                layerIcon[i] = Img("Badge", lb, L, new(-8, 0), Vector2.one * 66, Game.LayerColors[i], circle); Img("Icon", layerIcon[i].transform, C, Vector2.zero, Vector2.one * 44, Palette.Ink, Icon(li[i]));
            }
            var goal = Img("Goal", hud, T, new(0, -274), new(640, 104), Palette.Cream); goalPic = Pic("Goal picture", goal.transform, L, new(12, 0), new(200, 86));
            pct = Txt("", goal.transform, L, new(222, 0), new(410, 96), 36, Palette.Ink, TextAlignmentOptions.Left);
            odFill = Bar("Overdrive", hud, T, new(0, -388), new(420, 26), Palette.Lime, out odBox);
            bossFill = Bar("Boss", hud, T, new(0, -458), new(760, 46), Palette.Rose, out bossBox); bossName = Txt("", bossBox, C, Vector2.zero, new(700, 46), 30, Palette.White); bossBox.gameObject.SetActive(false);
            dhpFill = Bar("Recycler health", hud, T, new(0, -424), new(420, 40), Palette.Sky, out dhpBox); Txt("RECYCLER", dhpBox, C, Vector2.zero, new(400, 40), 24, Palette.White); dhpBox.gameObject.SetActive(false);
            cargoFill = Bar("Cargo", hud, Vector2.zero, new(28, 52), new(400, 64), Palette.Sun, out cargoBox); cargo = Txt("", cargoBox, C, Vector2.zero, new(370, 58), 32, Palette.White);
            hpFill = Bar("Health", hud, Vector2.zero, new(28, 126), new(400, 38), Palette.Rose, out hpBox); hpBox.gameObject.SetActive(false);
            upBtn = Btn("UPGRADE", hud, BR, new(-28, 40), new(330, 130), Palette.Sun, OpenShop, 36, "up");
            upDot = Img("Can afford", upBtn, TR, new(8, 8), Vector2.one * 44, Palette.Rose, circle).rectTransform; Txt("!", upDot, C, Vector2.zero, new(44, 44), 32, Palette.White);
            hintBox = Img("Hint", hud, B, new(0, 330), new(820, 110), Palette.Ink.A(.85f)).rectTransform; hint = Txt("", hintBox, C, Vector2.zero, new(780, 100), 40, Palette.White); hintBox.gameObject.SetActive(false);
            flyers = Fullscreen("Flying coins", root);
            flashImg = Img("Flash", root, C, Vector2.zero, Vector2.one * 5000, Color.clear); flashImg.sprite = null;
            bannerBox = Rect("Banner", root, C, new(0, 340), new(1040, 300)); banner = Txt("", bannerBox, C, new(0, 36), new(1040, 170), 112, Palette.White, TextAlignmentOptions.Center, true); banner.enableAutoSizing = true; banner.fontSizeMax = 112; banner.fontSizeMin = 50; banner.textWrappingMode = TextWrappingModes.NoWrap;
            bannerSub = Txt("", bannerBox, C, new(0, -66), new(1000, 70), 46, Palette.White, TextAlignmentOptions.Center, true); bannerBox.gameObject.SetActive(false);
            hud.gameObject.SetActive(false);
        }

        public bool Over(Vector2 at)
        {
            var l = new List<RaycastResult>(); EventSystem.current.RaycastAll(new PointerEventData(EventSystem.current) { position = at }, l); return l.Count > 0;
        }
        public void Stick(bool on, Vector2 at, Vector2 v)
        {
            if (stick.gameObject.activeSelf != on) stick.gameObject.SetActive(on);
            if (!on) return; stick.position = at; knob.anchoredPosition = v * 80;
        }
        public void Banner(string a, string b, Color c)
        {
            banner.text = a; banner.color = c; bannerSub.text = b; bannerT = 1.9f; flashImg.color = c.A(.2f);
            if (bannerCo != null) StopCoroutine(bannerCo); bannerCo = StartCoroutine(BannerRun());
        }
        IEnumerator BannerRun()
        {
            bannerBox.gameObject.SetActive(true);
            yield return Ease.Tween(.35f, k => bannerBox.localScale = Vector3.one * k, Ease.OutBack);
            yield return new WaitForSecondsRealtime(1.35f);
            yield return Ease.Tween(.2f, k => bannerBox.localScale = Vector3.one * (1 - k), Ease.OutCubic);
            bannerBox.gameObject.SetActive(false);
        }
        public void FlyCoins(Vector3 world, int n)
        {
            Vector2 s = Camera.main.WorldToScreenPoint(world);
            for (int i = 0; i < n && coinsFlying.Count < 40; i++)
            {
                var c = Img("c", flyers, Vector2.zero, Vector2.zero, Vector2.one * 52, Palette.Sun, Icon("coin"), C).rectTransform;
                c.position = s; coinsFlying.Add((c, s + UnityEngine.Random.insideUnitCircle * 70, 0, i * .025f));
            }
        }

        void Update()
        {
            float dt = Time.unscaledDeltaTime; var g = Game.I;
            double diff = Save.D.coins - shown; shown = Math.Abs(diff) < 1 ? Save.D.coins : shown + diff * Math.Min(1, dt * 9);
            coins.text = Num(shown);
            coinBump = Mathf.Max(0, coinBump - dt * 6); coinIcon.localScale = Vector3.one * (1 + coinBump * .3f);
            flashImg.color = flashImg.color.A(Mathf.MoveTowards(flashImg.color.a, 0, dt * 2.4f));
            for (int i = coinsFlying.Count - 1; i >= 0; i--)
            {
                var f = coinsFlying[i]; if (f.delay > 0) { f.delay -= dt; coinsFlying[i] = f; continue; }
                f.time += dt / .55f; if (f.time >= 1) { Destroy(f.t.gameObject); coinsFlying.RemoveAt(i); coinBump = 1; continue; }
                f.t.position = Vector2.Lerp(Vector2.Lerp(f.t.position, f.from, Mathf.Clamp01(1 - f.time * 4)), coinIcon.position, f.time * f.time * f.time); coinsFlying[i] = f;
            }
            if (!hud.gameObject.activeSelf || !g.player) return;
            int lay = g.field.Layer;
            for (int i = g.Def.firstLayer; i < 3; i++)
            {
                shownBar[i] = Mathf.Lerp(shownBar[i], g.Cleaned || i < lay ? 1 : g.field.LayerProgress(i) / g.cleanGoal, dt * 8); Fill(layerFill[i], shownBar[i]);
                layerIcon[i].color = i <= lay ? Game.LayerColors[i] : Palette.SteelDark; layerIcon[i].rectTransform.localScale = Vector3.one * (i == lay && !g.Cleaned ? 1.15f + Mathf.Sin(Time.unscaledTime * 4) * .06f : .9f);
            }
            goalPic.texture = Snapshot(lay);
            pct.text = "COLLECT <color=#D9553B>" + Game.LayerNames[lay] + "</color>\n" + Mathf.FloorToInt(Mathf.Clamp01(shownBar[lay] + .002f) * 100) + "%";
            bool od = g.player.OverdriveLeft > 0; Fill(odFill, od ? g.player.OverdriveLeft / 7 : g.player.Overdrive); odFill.color = od ? Color.Lerp(Palette.Lime, Palette.White, Mathf.PingPong(Time.unscaledTime * 6, 1)) : Palette.Lime;
            int cap = Upgrades.Cargo; Fill(cargoFill, (g.player.PuckCount + Mathf.Min(1, g.player.Hopper / (float)PlayerBot.PerPuck) * .99f) / cap); cargo.text = g.player.Full ? "FULL - SELL!" : "BLOCKS " + g.player.PuckCount + "/" + cap; cargoFill.color = g.player.Full ? Palette.Rose : Palette.Coral;
            bool hurt = g.raids.Active || g.player.Hp < g.player.MaxHp - .5f; if (hpBox.gameObject.activeSelf != hurt) hpBox.gameObject.SetActive(hurt); Fill(hpFill, g.player.Hp / g.player.MaxHp);
            bool bo = g.raids.Boss; if (bossBox.gameObject.activeSelf != bo) { bossBox.gameObject.SetActive(bo); bossName.text = g.Def.bossName.ToUpper(); } if (bo) Fill(bossFill, g.raids.Boss.Hp / g.raids.Boss.MaxHp);
            bool dh = !bo && (g.raids.Active || g.depot.Hp < g.depot.MaxHp); if (dhpBox.gameObject.activeSelf != dh) dhpBox.gameObject.SetActive(dh); Fill(dhpFill, g.depot.Hp / g.depot.MaxHp);
            bool afford = false; for (int i = 0; i < Upgrades.Count; i++) if (!Upgrades.Maxed((Up)i) && Save.D.coins >= Upgrades.Cost((Up)i)) afford = true;
            upDot.gameObject.SetActive(afford); upBtn.localScale = Vector3.one * (afford ? 1 + Mathf.Sin(Time.unscaledTime * 5) * .03f : 1);
            string h = Save.D.tutorial switch { 0 => lay == 2 ? "Drag to roll and wipe up the gunk!" : "Drag to roll. Collect the colorful trash!", 1 => "Bring the pressed blocks to the recycler", 2 => afford ? "Tap UPGRADE to improve Gobb" : null, _ => null };
            if (g.State != State.Playing || panel) h = null;
            if (hintBox.gameObject.activeSelf != (h != null)) hintBox.gameObject.SetActive(h != null); if (h != null) { hint.text = h; hintBox.localScale = Vector3.one * (1 + Mathf.Sin(Time.unscaledTime * 3) * .015f); }
        }

        // ---------- screens ----------
        RectTransform Open(string n, Vector2 size, bool dim = true)
        {
            Close();
            panel = Fullscreen(n, root);
            if (dim) { var d = Img("Dim", panel, C, Vector2.zero, Vector2.one * 5000, Palette.Ink.A(.62f)); d.sprite = null; d.raycastTarget = true; }
            var card = Img("Card border", panel, C, Vector2.zero, size + Vector2.one * 20, Palette.Ink).rectTransform; var c = Img("Card", card, C, Vector2.zero, size, Palette.Cream).rectTransform;
            StartCoroutine(Ease.Tween(.3f, k => { if (card) card.localScale = Vector3.one * (.6f + .4f * k); }, Ease.OutBack));
            return c;
        }
        void Close() { if (panel) { panel.gameObject.SetActive(false); Destroy(panel.gameObject); panel = null; } }
        public void ShowHud() { Close(); hud.gameObject.SetActive(true); levelTxt.text = "LEVEL " + Game.Level + "  " + Game.I.Def.title.ToUpper(); }
        public void LevelIntro() => Banner("LEVEL " + Game.Level, Game.I.Def.title + " - " + Game.I.Def.place, Palette.Sun);

        // ---------- tool cards ----------
        RawImage Pic(string n, Transform p, Vector2 a, Vector2 pos, Vector2 size) { var r = Rect(n, p, a, pos, size).gameObject.AddComponent<RawImage>(); r.raycastTarget = false; return r; }

        /// <summary>A small picture of the real trash in a layer, so nobody has to read to know what to collect.</summary>
        Texture Snapshot(int layer)
        {
            if (shots[layer]) return shots[layer];
            var rt = shots[layer] = new RenderTexture(560, 240, 24) { antiAliasing = 4, hideFlags = HideFlags.DontSave };
            var at = new Vector3(0, -300, 0); var rig = new GameObject("Picture booth"); rig.transform.position = at;
            var cam = new GameObject("Camera").AddComponent<Camera>(); cam.transform.SetParent(rig.transform); cam.transform.position = at + new Vector3(0, 2.2f, -2.6f); cam.transform.LookAt(at + Vector3.up * .15f);
            cam.fieldOfView = 17; cam.aspect = 560f / 240; cam.farClipPlane = 20; cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = Palette.Cream; cam.targetTexture = rt; cam.enabled = false;
            Color[] tint = layer == 0 ? Palette.Iron : layer == 1 ? new[] { Palette.Sky, Palette.Sun, Palette.Rose } : new[] { Palette.White, Palette.Gunk[0], Palette.Food[0] }; var block = new MaterialPropertyBlock();
            for (int i = 0; i < 3; i++)
            {
                var kind = TrashField.Samples[layer][i]; var o = new GameObject("Sample"); o.transform.SetParent(rig.transform); o.transform.position = at + new Vector3((i - 1) * .68f, 0, 0); o.transform.rotation = Quaternion.Euler(0, 25, 0); o.transform.localScale = Vector3.one * 1.15f;
                o.AddComponent<MeshFilter>().sharedMesh = Game.I.field.MeshOf(kind); var mr = o.AddComponent<MeshRenderer>(); mr.sharedMaterial = Game.I.toon;
                block.SetVector("_BaseColor", kind == Kind.Sludge ? Vector4.one : tint[i].Lin()); mr.SetPropertyBlock(block);
            }
            cam.Render(); cam.targetTexture = null; rig.SetActive(false); Destroy(rig);
            return rt;
        }
        void OnDestroy() { foreach (var r in shots) if (r) { r.Release(); Destroy(r); } }

        /// <summary>First time a tool is used: stop and show what it collects. Returns false if the player already knows it.</summary>
        public bool IntroduceTool(int layer)
        {
            if ((Save.D.seenTools & 1 << layer) != 0) return false;
            Save.D.seenTools |= 1 << layer;
            Game.I.Pause(true);
            string[] icon = { "magnet", "swirl", "drop" }, what = { "It only picks up IRON. Dusty trash is locked until all the iron is gone.", "It picks up PLASTIC and PAPER. Dusty trash is still locked.", "Wipe up all the GUNK. Clean ground turns green!" };
            var c = Open("New tool", new(860, 1000));
            Txt("NEW TOOL", c, T, new(0, -40), new(760, 60), 46, Palette.InkSoft);
            var badge = Img("Badge", c, T, new(0, -190), Vector2.one * 170, Game.LayerColors[layer], circle, C); Img("Icon", badge.transform, C, Vector2.zero, Vector2.one * 112, Palette.Ink, Icon(icon[layer]));
            Txt(Game.ToolNames[layer], c, T, new(0, -285), new(800, 100), 84, Palette.CoralDark);
            Pic("Picture", c, T, new(0, -395), new(560, 240)).texture = Snapshot(layer);
            Txt(what[layer], c, T, new(0, -645), new(740, 150), 42, Palette.Ink);
            Btn("GOT IT", c, B, new(0, 50), new(640, 130), Palette.Mint, () => { Close(); Save.Write(); Game.I.Pause(false); }, 56);
            return true;
        }

        public void ShowTitle(double offline)
        {
            Close(); panel = Fullscreen("Title", root);
            var hit = Img("Tap", panel, C, Vector2.zero, Vector2.one * 5000, Color.clear); hit.sprite = null; hit.raycastTarget = true; hit.gameObject.AddComponent<Button>().onClick.AddListener(() => { Game.I.sfx.Play("click"); Game.I.Play(); });
            var t = Txt("SCRUNCH", panel, new(.5f, .9f), Vector2.zero, new(1000, 230), 190, Palette.Sun, TextAlignmentOptions.Center, true); t.characterSpacing = 2; t.enableAutoSizing = true; t.fontSizeMax = 190; t.fontSizeMin = 80; t.textWrappingMode = TextWrappingModes.NoWrap;
            var t2 = Txt("CLEAN UP THE SOLAR SYSTEM", panel, new(.5f, .775f), Vector2.zero, new(1000, 70), 48, Palette.White, TextAlignmentOptions.Center, true);
            StartCoroutine(Ease.Tween(.7f, k => { if (t) t.transform.localScale = Vector3.one * k; }, Ease.OutBack));
            Txt("LEVEL " + Game.Level + " - " + Game.I.Def.title, panel, new(.5f, .23f), Vector2.zero, new(900, 70), 50, Palette.White, TextAlignmentOptions.Center, true);
            var go = Txt("TAP TO START", panel, new(.5f, .16f), Vector2.zero, new(900, 90), 66, Palette.White, TextAlignmentOptions.Center, true); StartCoroutine(Pulse(go));
            Btn("", panel, TR, new(-28, -28), new(96, 96), Palette.Cream, () => OpenPause(), 0, "pause");
            if (offline >= 1) ShowOffline(offline);
        }
        IEnumerator Pulse(TMP_Text t) { while (t) { t.alpha = .75f + .25f * Mathf.Sin(Time.unscaledTime * 4); yield return null; } }

        void ShowOffline(double pay)
        {
            var c = Open("While you were away", new(860, 760));
            Txt("WELCOME BACK!", c, T, new(0, -50), new(800, 90), 68, Palette.Ink); Txt("Your drones kept working and earned", c, T, new(0, -160), new(760, 60), 38, Palette.InkSoft);
            Txt("+" + Num(pay), c, C, new(0, 60), new(700, 140), 110, Palette.CoralDark);
            void Take(double v) { Save.D.coins += v; Save.Write(); FlyCoins(Camera.main.transform.position + Camera.main.transform.forward * 5, 20); ShowTitle(0); }
            if (Services.CanReward) Btn("DOUBLE (AD)", c, B, new(0, 180), new(600, 130), Palette.Mint, () => Services.Reward("OfflineDouble", ok => Take(ok ? pay * 2 : pay)), 48, "play");
            Btn("COLLECT", c, B, new(0, 40), new(600, 120), Palette.Sun, () => Take(pay), 48);
        }

        public void OpenShop()
        {
            if (Game.I.State != State.Playing && Game.I.State != State.Paused) return;
            Game.I.Pause(true);
            float rowH = 122; var c = Open("Workshop", new(1000, 200 + rowH * Upgrades.Count + 40));
            Txt("WORKSHOP", c, TL, new(50, -34), new(500, 90), 66, Palette.Ink, TextAlignmentOptions.Left);
            Btn("CLOSE", c, TR, new(-40, -34), new(230, 96), Palette.Coral, CloseShop, 40);
            var bal = Txt("", c, T, new(60, -44), new(300, 80), 52, Palette.CoralDark);
            var refresh = new List<Action>();
            for (int i = 0; i < Upgrades.Count; i++)
            {
                Up u = (Up)i; var inf = Upgrades.All[i];
                var row = Img(inf.name, c, T, new(0, -160 - i * rowH), new(930, rowH - 12), Palette.White).rectTransform;
                Color col = i < 5 ? Palette.Sky : i < 8 ? Palette.Rose : i == 8 ? Palette.Sun : Palette.Mint;
                var ic = Img("Badge", row, L, new(16, 0), Vector2.one * 86, col, circle); Img("Icon", ic.transform, C, Vector2.zero, Vector2.one * 56, Palette.Ink, Icon(inf.icon));
                var nm = Txt("", row, L, new(122, 22), new(520, 50), 40, Palette.Ink, TextAlignmentOptions.Left); Txt(inf.desc, row, L, new(122, -24), new(540, 44), 27, Palette.InkSoft, TextAlignmentOptions.Left);
                var under = Img("Buy", row, Rt, new(-16, 0), new(230, 92), Palette.Mint); under.raycastTarget = true; var price = Txt("", under.transform, C, Vector2.zero, new(220, 90), 42, Palette.Ink);
                var b = under.gameObject.AddComponent<Button>(); b.transition = Selectable.Transition.None;
                refresh.Add(() => { bool mx = Upgrades.Maxed(u), can = !mx && Save.D.coins >= Upgrades.Cost(u); nm.text = inf.name + " <color=#D9553B>" + Upgrades.L(u) + "</color>"; price.text = mx ? "MAX" : Num(Upgrades.Cost(u)); under.color = mx ? Palette.Sun : can ? Palette.Mint : Palette.Steel; });
                b.onClick.AddListener(() =>
                {
                    if (!Upgrades.Buy(u)) { Game.I.sfx.Play("deny"); return; }
                    if (Save.D.tutorial < 3) Save.D.tutorial = 3;
                    Game.I.sfx.Play("buy", 1, 1 + Mathf.Min(Upgrades.L(u), 12) * .02f);
                    foreach (var r in refresh) r(); bal.text = Num(Save.D.coins);
                    StartCoroutine(Ease.Tween(.25f, k => { if (ic) ic.transform.localScale = Vector3.one * (1 + .35f * Mathf.Sin(k * Mathf.PI)); }, x => x));
                });
            }
            foreach (var r in refresh) r(); bal.text = Num(Save.D.coins);
        }
        void CloseShop() { Close(); Game.I.Pause(false); }

        public void OpenPause()
        {
            bool title = Game.I.State == State.Title; if (!title && Game.I.State != State.Playing && Game.I.State != State.Finishing) return;
            Game.I.Pause(true);
            var c = Open(title ? "Settings" : "Paused", new(840, title ? 900 : 1080));
            Txt(title ? "SETTINGS" : "PAUSED", c, T, new(0, -44), new(700, 100), 76, Palette.Ink);
            Slide("Music", c, -190, Save.D.music, v => Save.D.music = v); Slide("Sounds", c, -320, Save.D.sfx, v => Save.D.sfx = v);
            TMP_Text vt = null; var vb = Btn("VIBRATION: " + (Save.D.vibrate ? "ON" : "OFF"), c, T, new(0, -440), new(640, 110), Palette.Sky, () => { Save.D.vibrate = !Save.D.vibrate; vt.text = "VIBRATION: " + (Save.D.vibrate ? "ON" : "OFF"); }, 42); vt = vb.GetComponentInChildren<TMP_Text>();
            if (title)
            {
                TMP_Text wt = null; bool sure = false; var wb = Btn("ERASE PROGRESS", c, T, new(0, -570), new(640, 110), Palette.Rose, () => { if (!sure) { sure = true; wt.text = "TAP AGAIN TO ERASE"; } else { Save.Wipe(); Game.I.Reload(true); } }, 42); wt = wb.GetComponentInChildren<TMP_Text>();
                Btn("BACK", c, B, new(0, 50), new(640, 120), Palette.Sun, () => { Save.Write(); ShowTitle(0); }, 48);
            }
            else
            {
                Btn("RESTART LEVEL", c, T, new(0, -570), new(640, 110), Palette.Coral, () => Game.I.Reload(), 42); Btn("QUIT TO TITLE", c, T, new(0, -700), new(640, 110), Palette.Steel, () => Game.I.Reload(true), 42);
                Btn("RESUME", c, B, new(0, 50), new(640, 130), Palette.Mint, () => { Close(); Save.Write(); Game.I.Pause(false); }, 54, "play");
            }
        }
        void Slide(string n, Transform p, float y, float v, Action<float> set)
        {
            Txt(n, p, T, new(-250, y), new(240, 80), 44, Palette.Ink, TextAlignmentOptions.Left);
            var bg = Img(n + " slider", p, T, new(110, y - 20), new(440, 40), Palette.Ink); bg.raycastTarget = true;
            var area = Fullscreen("Area", bg.transform); area.offsetMin = new(20, 0); area.offsetMax = new(-20, 0);
            var h = Img("Handle", area, C, Vector2.zero, Vector2.one * 74, Palette.Sun, circle); h.raycastTarget = true;
            var s = bg.gameObject.AddComponent<Slider>(); s.transition = Selectable.Transition.None; s.handleRect = h.rectTransform; h.rectTransform.sizeDelta = new(74, 34); s.value = v; s.onValueChanged.AddListener(x => set(x));
        }
        public void AutoPause() { if (Game.I.State == State.Playing) OpenPause(); }
        public void Back() { if (Game.I.State == State.Paused) { Close(); Game.I.Pause(false); } else if (Game.I.State == State.Playing) OpenPause(); }

        public void ShowWin(int level, int stars, double earned)
        {
            hud.gameObject.SetActive(false);
            var c = Open("Level complete", new(880, 1120)); Game.I.fx.Confetti(Game.I.player.transform.position + Vector3.up * 2);
            Txt(level == Levels.Prototype ? "PROTOTYPE COMPLETE" : "LEVEL " + level, c, T, new(0, -50), new(800, 70), 50, Palette.InkSoft); bool last = level == Levels.Prototype; Txt(last ? "ALL CLEAN!" : "SPOTLESS!", c, T, new(0, -110), new(820, 120), 104, Palette.CoralDark);
            string[] why = { "Cleaned", "Recycler safe", "Never knocked out" }; bool[] got = { true, Game.I.depot.Hp >= Game.I.depot.MaxHp * .6f, Game.I.player.KnockOuts == 0 };
            for (int i = 0; i < 3; i++)
            {
                var s = Img("Star", c, T, new((i - 1) * 240, -370 + (i == 1 ? 24 : 0)), Vector2.one * 190, got[i] ? Palette.Sun : Palette.Steel.A(.5f), Icon("star"), C).rectTransform; s.localScale = Vector3.zero; StartCoroutine(PopStar(s, .35f + i * .28f, got[i]));
                Txt(why[i], c, T, new((i - 1) * 260, -480), new(250, 80), 30, Palette.InkSoft);
            }
            var t = Txt("+0", c, C, new(0, -90), new(760, 130), 104, Palette.CoralDark); StartCoroutine(Ease.Tween(1.3f, k => { if (t) t.text = "+" + Num(earned * k); }, Ease.OutCubic));
            RectTransform dbl = null;
            if (Services.CanReward) dbl = Btn("DOUBLE (AD)", c, B, new(0, 200), new(640, 130), Palette.Mint, () => Services.Reward("WinDouble", ok => { if (!ok) return; Save.D.coins += earned; Save.Write(); FlyCoins(Game.I.player.transform.position, 24); Game.I.sfx.Play("buy"); if (dbl) Destroy(dbl.gameObject); if (t) t.text = "+" + Num(earned * 2); }), 50, "play");
            bool went = false; Btn(last ? "START OVER" : "NEXT LEVEL", c, B, new(0, 50), new(640, 130), Palette.Sun, () => { if (went) return; went = true; if (last) { Save.Wipe(); Game.I.Reload(); return; } Services.Between(() => Game.I.Reload()); }, 54);
        }
        IEnumerator PopStar(RectTransform r, float wait, bool got) { yield return new WaitForSecondsRealtime(wait); if (got) Game.I.sfx.Play("coin", 1, .9f + wait * .4f); yield return Ease.Tween(.4f, k => { if (r) r.localScale = Vector3.one * k; }, Ease.OutBack); }
        public void ShowLose() => StartCoroutine(LoseRun());
        IEnumerator LoseRun()
        {
            yield return new WaitForSecondsRealtime(1.3f);
            var c = Open("Recycler lost", new(860, 820)); Txt("RECYCLER LOST", c, T, new(0, -60), new(820, 110), 80, Palette.CoralDark);
            Txt("The raiders got it this time. You keep every coin and upgrade.", c, T, new(0, -190), new(720, 130), 42, Palette.InkSoft); Txt("Tip: Blaster and Turrets win raids", c, C, new(0, 10), new(760, 70), 38, Palette.Ink);
            Btn("TRY AGAIN", c, B, new(0, 190), new(640, 130), Palette.Sun, () => Game.I.Reload(), 54); Btn("QUIT TO TITLE", c, B, new(0, 50), new(640, 110), Palette.Steel, () => Game.I.Reload(true), 42);
        }
        public void FadeOut(Action then) => StartCoroutine(FadeRun(then));
        IEnumerator FadeRun(Action then) { fade.raycastTarget = true; yield return Ease.Tween(.3f, k => fade.color = Palette.Ink.A(k), Ease.OutCubic); then(); }
    }
}
