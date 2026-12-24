using UnityEngine;

namespace Scrunch
{
    /// <summary>
    /// Art bible: "Toy-box planets. Chunky rounded shapes, soft toon bands, grimy muted ground that turns candy-bright
    /// when cleaned." Every colour in the game is read from here or from a Theme.
    /// </summary>
    public static class Palette
    {
        public static readonly Color Coral = Hex("FF7A59"), CoralDark = Hex("D9553B"), Cream = Hex("FFF1D6"),
            Ink = Hex("2B2747"), InkSoft = Hex("4A4470"), Sun = Hex("FFC93C"), Mint = Hex("3DDC97"),
            Sky = Hex("4CC9F0"), Grape = Hex("8E5BE8"), Rose = Hex("FF4F79"), Steel = Hex("A9B4C8"),
            SteelDark = Hex("66708C"), Rust = Hex("B5653A"), Sludge = Hex("3B3A2E"), Villain = Hex("7B2D8B"),
            VillainDark = Hex("4B1D5C"), Lime = Hex("B8F04A"), White = Hex("FFFDF7"), Wood = Hex("C98B52");

        public static readonly Color[] Trash = { Rose, Sky, Sun, Mint, Cream, Coral, Grape, Steel };

        public static Color Hex(string h)
        {
            ColorUtility.TryParseHtmlString("#" + h, out Color c);
            return c;
        }
        public static Color A(this Color c, float a) { c.a = a; return c; }
        public static Vector4 Lin(this Color c) { Color l = c.linear; return new Vector4(l.r, l.g, l.b, c.a); }
    }

    public enum Place { Earth, Moon, Mars }

    public class Theme
    {
        public Color DirtyA, DirtyB, CleanA, CleanB, Edge, Rim, Outside, Fog, Key, AmbSky, AmbMid, AmbGround;
        public float Gravity = 18f, MusicPitch = 1f;

        public static Theme Get(Place p, bool water)
        {
            Color H(string s) => Palette.Hex(s);
            Theme t;
            switch (p)
            {
                case Place.Moon:
                    t = new Theme { DirtyA = H("5B5870"), DirtyB = H("48455C"), CleanA = H("C9CCF2"), CleanB = H("DCDFFC"), Edge = H("A8F0FF"),
                        Rim = H("8E8BB5"), Outside = H("3A3760"), Fog = H("2A2750"), Key = H("F3F0FF"), AmbSky = H("8C8FD6"), AmbMid = H("6D6AA5"), AmbGround = H("4A3F70"),
                        Gravity = 6f, MusicPitch = .84f };
                    break;
                case Place.Mars:
                    t = new Theme { DirtyA = H("6E4438"), DirtyB = H("57352F"), CleanA = H("FF9E66"), CleanB = H("FFB27D"), Edge = H("FFE59A"),
                        Rim = H("C25F3C"), Outside = H("A34A35"), Fog = H("E08A5E"), Key = H("FFE3C2"), AmbSky = H("E8A58C"), AmbMid = H("B0706A"), AmbGround = H("6E3A4A"),
                        Gravity = 11f, MusicPitch = .94f };
                    break;
                default:
                    t = new Theme { DirtyA = H("8A7A5E"), DirtyB = H("70634F"), CleanA = H("7ED957"), CleanB = H("96E66B"), Edge = H("FFF6B0"),
                        Rim = H("F2D49B"), Outside = H("3FB8E8"), Fog = H("8FDDF5"), Key = H("FFF2DC"), AmbSky = H("9CC8F0"), AmbMid = H("93A0B8"), AmbGround = H("7A6458") };
                    break;
            }
            if (water)
            {
                t.DirtyA = H(p == Place.Mars ? "5A3F33" : "5A5B3A");
                t.DirtyB = H(p == Place.Mars ? "44302C" : "43472F");
                t.CleanA = H(p == Place.Mars ? "35C6C0" : "2FB9F2");
                t.CleanB = H(p == Place.Mars ? "5FE0D2" : "5AD4FF");
                t.Edge = Palette.White;
            }
            return t;
        }
    }
}
