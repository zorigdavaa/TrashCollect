using UnityEngine;

namespace Scrunch
{
    /// <summary>What a pressed block is made of. Same order as the trash layers.</summary>
    public enum Matter : byte { Iron, Plastic, Sludge }

    /// <summary>The pressed blocks: each one is a box of the trash that went into it.</summary>
    public static class Blocks
    {
        public const int Count = 3;
        public static readonly Color[] Tint = { Palette.Steel, Palette.Sky, Palette.Gunk[0] };

        public static Matter Of(Kind k) => k switch
        {
            Kind.Can or Kind.Gear or Kind.Bolt or Kind.Pipe or Kind.Barrel or Kind.Fridge or Kind.Wreck => Matter.Iron,
            Kind.Sludge or Kind.Slime or Kind.Core or Kind.Bone => Matter.Sludge,
            _ => Matter.Plastic,
        };

        public static Batch[] Batches()
        {
            var b = new Batch[Count];
            for (int i = 0; i < Count; i++) b[i] = new Batch(Mesh((Matter)i));
            return b;
        }

        /// <summary>How tall a pressed box is. Everything that stacks them reads this.</summary>
        public const float Height = .29f;

        // About .72 x .29 x .56, sitting on y = 0. In a stack only the sides show, so that is where the detail goes.
        static Mesh Mesh(Matter m) => (m == Matter.Iron ? Iron() : m == Matter.Plastic ? Plastic() : Sludge()).Build("Pressed " + m);

        static MeshKit Iron()
        {
            Color a = Palette.Iron[0], b = Palette.Iron[1], rust = Palette.Iron[2], light = Palette.Iron[3], dark = Palette.SteelDark, hole = Palette.Ink;
            var k = new MeshKit().Box(new(0, Height / 2, 0), new(.66f, Height - .015f, .5f), dark, default, .04f);
            Vector3 face = new(90, 0, 0), end = new(0, 0, 90);
            for (int t = 0; t < 2; t++)
            for (int s = -1; s <= 1; s += 2)
            {
                // Front and back, two rows: a pipe end, a squashed can, a bolt head, folded sheet. The upper row is mirrored.
                float z = s * .255f, y = t * .138f, m = t == 0 ? s : -s;
                k.Cyl(new(m * -.24f, y + .078f, z), .064f, .064f, .06f, a, face, 10).Cyl(new(m * -.24f, y + .078f, z), .038f, .038f, .066f, hole, face, 10)
                    .Box(new(m * -.05f, y + .05f, z), new(.21f, .07f, .06f), t == 0 ? rust : b, new(0, 0, m * 5), .1f).Box(new(m * -.05f, y + .05f, z + s * .004f), new(.07f, .074f, .06f), Palette.Cream, new(0, 0, m * 5), .1f)
                    .Box(new(m * -.04f, y + .115f, z), new(.23f, .04f, .05f), light, new(0, 0, m * -4), .06f)
                    .Cyl(new(m * .16f, y + .08f, z), .062f, .062f, .07f, light, face, 6).Cyl(new(m * .16f, y + .08f, z + s * .01f), .03f, .03f, .07f, b, face, 8)
                    .Box(new(m * .285f, y + .072f, z), new(.09f, .12f, .05f), t == 0 ? b : rust, new(0, 0, m * 8), .06f);
                // Ends.
                float x = s * .335f;
                k.Cyl(new(x, y + .078f, m * .13f), .06f, .06f, .06f, light, end, 10).Cyl(new(x, y + .078f, m * .13f), .036f, .036f, .066f, hole, end, 10)
                    .Box(new(x, y + .05f, m * -.04f), new(.05f, .06f, .17f), a, new(m * 6, 0, 0), .06f).Box(new(x, y + .11f, m * -.05f), new(.05f, .045f, .2f), rust, new(m * -5, 0, 0), .06f);
            }
            // Top: a flattened gear, a pipe and a can.
            const float T = Height - .006f;
            k.Cyl(new(.17f, T, .06f), .12f, .12f, .022f, light, default, 12).Cyl(new(.17f, T + .002f, .06f), .045f, .045f, .024f, hole, default, 8);
            for (int i = 0; i < 6; i++) k.Box(new Vector3(.17f, T, .06f) + Quaternion.Euler(0, i * 60, 0) * new Vector3(.13f, 0, 0), new(.06f, .02f, .055f), light, new(0, i * 60, 0));
            return k.Box(new(-.17f, T, .1f), new(.24f, .025f, .13f), rust, new(0, 24, 0)).Box(new(-.17f, T + .002f, .1f), new(.08f, .025f, .132f), Palette.Cream, new(0, 24, 0))
                .Box(new(-.1f, T, -.13f), new(.42f, .025f, .1f), a, new(0, -9, 0)).Box(new(.2f, T, -.16f), new(.14f, .024f, .12f), b, new(0, 30, 0));
        }

        static MeshKit Plastic()
        {
            var k = new MeshKit().Box(new(0, Height / 2, 0), new(.64f, Height - .02f, .48f), Palette.InkSoft, default, .04f);
            Color[] c = { Palette.Rose, Palette.Sky, Palette.Sun, Palette.Mint, Palette.Wood, Palette.White, Palette.Grape, Palette.Coral };
            // Layers of squashed bottles, bags and cartons, every piece its own colour.
            const int Rows = 5; const float Row = Height / Rows;
            float[] cut = { -.35f, -.13f, .08f, .35f, -.35f, -.2f, .13f, .35f, -.35f, -.06f, .16f, .35f };
            for (int y = 0; y < Rows; y++)
            for (int i = 0; i < 3; i++)
            for (int s = 0; s < 2; s++)
            {
                float l = cut[y % 3 * 4 + i], r = cut[y % 3 * 4 + i + 1], jut = ((y * 5 + i * 3 + s * 2) % 4) * .009f;
                if ((s == 0) != (y > 2)) { (l, r) = (-r, -l); }
                float z = (s == 0 ? -1 : 1) * (.135f + jut);
                float at = (l + r) / 2, h = Row * (y + .5f), w = r - l; Color col = c[(y * 3 + i * 2 + s * 5) % c.Length];
                if ((y + i + s) % 3 == 2) { k.Box(new(at, h, z), new(w - .008f, Row, .27f), col, new(0, 0, (i - 1) * 3), .12f); continue; } // carton
                // A bottle squashed flat on its side: round belly, label, neck and cap.
                float d = i == 0 ? 1 : -1;
                k.Box(new(at - d * w * .12f, h, z), new(w * .74f, Row + .008f, .28f), col, default, .33f).Box(new(at - d * w * .16f, h, z), new(w * .24f, Row + .01f, .283f), Palette.Cream, default, .3f)
                    .Box(new(at + d * w * .3f, h, z), new(w * .2f, .038f, .262f), col, default, .3f).Box(new(at + d * w * .42f, h, z), new(w * .13f, .048f, .27f), Color.Lerp(col, Palette.Ink, .35f), default, .2f);
            }
            // Bottle caps poking out of every side.
            Vector3 front = new(90, 0, 0), end = new(0, 0, 90);
            k.Cyl(new(-.24f, .087f, .3f), .036f, .036f, .05f, Palette.White, front, 8).Cyl(new(.2f, .2f, .3f), .036f, .036f, .05f, Palette.Rose, front, 8).Cyl(new(.27f, .05f, .3f), .03f, .03f, .05f, Palette.Sun, front, 8)
                .Cyl(new(.22f, .087f, -.3f), .036f, .036f, .05f, Palette.White, front, 8).Cyl(new(-.22f, .2f, -.3f), .036f, .036f, .05f, Palette.Sky, front, 8)
                .Cyl(new(.37f, .2f, .1f), .034f, .034f, .05f, Palette.Sun, end, 8).Cyl(new(.37f, .08f, -.12f), .034f, .034f, .05f, Palette.White, end, 8).Cyl(new(-.37f, .08f, -.08f), .034f, .034f, .05f, Palette.White, end, 8).Cyl(new(-.37f, .2f, .12f), .034f, .034f, .05f, Palette.Rose, end, 8);
            // Baling straps.
            for (int i = -1; i <= 1; i += 2) k.Box(new(i * .11f, Height / 2, 0), new(.032f, Height + .012f, .6f), Palette.Ink, default, .03f);
            return k;
        }

        static MeshKit Sludge()
        {
            Color a = Palette.Gunk[0], b = Palette.Gunk[3], mud = Palette.Gunk[1], dark = a * .62f, bone = Palette.Cream; dark.a = 1;
            var k = new MeshKit().Box(new(0, .13f, 0), new(.67f, .26f, .51f), dark, default, .12f).Box(new(0, Height - .055f, 0), new(.72f, .11f, .56f), a, default, .33f);
            // Slime hangs over the edge in uneven drips, down the sides of the box.
            float[] x = { -.28f, -.17f, -.03f, .1f, .25f }, len = { .2f, .11f, .24f, .09f, .17f };
            for (int s = -1; s <= 1; s += 2)
            {
                for (int i = 0; i < x.Length; i++) k.Ball(new(s * x[i], .21f - len[i] * .4f, s * .265f), new(.095f, len[i] + .05f, .07f), i % 2 == 0 ? a : b, 8);
                for (int i = 0; i < 3; i++) k.Ball(new(s * .345f, .15f + i % 2 * .04f, s * (i - 1) * .16f), new(.07f, .21f - i % 2 * .07f, .11f), i == 1 ? mud : a, 8);
                k.Ball(new(s * .18f, .06f, s * .255f), new(.13f, .09f, .06f), mud, 7).Ball(new(s * -.1f, .05f, s * .255f), new(.08f, .06f, .05f), b, 7).Ball(new(s * .335f, .05f, 0), new(.05f, .07f, .14f), mud, 7);
            }
            // Bubbles and a fish bone caught in the cake.
            const float T = Height - .008f;
            k.Ball(new(.2f, T, .1f), new(.14f, .05f, .13f), b, 9).Ball(new(-.22f, T, -.12f), new(.18f, .045f, .15f), mud, 9).Ball(new(.1f, T, -.17f), new(.07f, .04f, .07f), bone, 7).Ball(new(.27f, T, -.06f), new(.045f, .035f, .045f), bone, 6)
                .Cyl(new(-.1f, T + .006f, .1f), .014f, .014f, .3f, bone, new(0, 20, 90), 6).Ball(new(-.24f, T + .006f, .15f), new(.09f, .03f, .08f), bone, 7);
            for (int i = 0; i < 3; i++) k.Box(new Vector3(-.1f, T + .006f, .1f) + Quaternion.Euler(0, 20, 0) * new Vector3(-.05f + i * .06f, 0, 0), new(.02f, .02f, .13f - i * .025f), bone, new(0, 20, 0));
            return k.Cyl(new(.03f, .1f, .3f), .02f, .02f, .09f, bone, new(90, 0, 0), 6).Ball(new(.03f, .1f, .345f), new(.06f, .045f, .035f), bone, 7)
                .Cyl(new(-.05f, .1f, -.3f), .02f, .02f, .09f, bone, new(90, 0, 0), 6).Ball(new(-.05f, .1f, -.345f), new(.06f, .045f, .035f), bone, 7);
        }
    }
}
