using System;
using UnityEngine;

namespace Scrunch
{
    [Serializable]
    public struct Raid
    {
        [Range(0, 1)] public float atProgress;
        public int crabs, bruisers, zappers;
        public int Total => crabs + bruisers + zappers;
    }

    /// <summary>One level. The first ten are assets in Resources/Levels; later ones come from <see cref="LevelGenerator"/>.</summary>
    [CreateAssetMenu(menuName = "Scrunch/Level", fileName = "Level")]
    public class LevelDef : ScriptableObject
    {
        public string title = "Level";
        public Place place;
        [Tooltip("The floor is dirty water: the robot floats and pumps sludge.")] public bool water;
        public int seed = 1;
        [Range(9, 20)] public float halfSize = 12;
        public int smallTrash = 300, bigTrash = 4, heaps = 6;
        [Tooltip("0 = iron, plastic and gunk. 1 = no iron. 2 = only gunk. Early levels teach one tool at a time.")] [Range(0, 2)] public int firstLayer;
        public Raid[] raids = Array.Empty<Raid>();
        public bool boss;
        public string bossName = "Baron Clank";
        [TextArea] public string intro;
    }

    public static class LevelGenerator
    {
        static readonly string[] A = { "Dusty", "Grimy", "Forgotten", "Sticky", "Rumbling", "Crooked", "Soggy", "Rattling", "Stinky", "Lost" };
        static readonly string[] Earth = { "Bay", "Park", "Harbor", "Market", "Garden" }, Moon = { "Crater", "Outpost", "Launchpad", "Basin" }, Mars = { "Dunes", "Canyon", "Colony", "Ridge" };
        static readonly string[] Bosses = { "Baron Clank", "Duchess Dent", "Count Corrode", "Sir Shred" };

        /// <summary>Same number always gives the same level, so a retry is fair.</summary>
        public static LevelDef Make(int number)
        {
            var r = new System.Random(number * 7919 + 17);
            float hard = Mathf.Clamp01((number - 10) / 30f);
            var d = ScriptableObject.CreateInstance<LevelDef>();
            d.place = (Place)r.Next(3);
            d.water = d.place != Place.Moon && r.NextDouble() < .4;
            string[] n = d.place == Place.Earth ? Earth : d.place == Place.Moon ? Moon : Mars;
            d.title = A[r.Next(A.Length)] + " " + (d.water ? (d.place == Place.Earth ? "Lagoon" : "Canal") : n[r.Next(n.Length)]);
            d.seed = r.Next();
            d.halfSize = 13 + r.Next(0, 4) + hard * 2;
            d.smallTrash = (int)(d.halfSize * d.halfSize * (8.5f + (float)r.NextDouble() * 4f));
            d.bigTrash = 6 + r.Next(0, 8);
            d.heaps = 5 + r.Next(0, 9);
            d.boss = number % 5 == 0;
            d.bossName = Bosses[number / 5 % Bosses.Length];
            int raids = 2 + (r.NextDouble() < .3 + hard * .7 ? 1 : 0);
            d.raids = new Raid[raids];
            for (int i = 0; i < raids; i++)
            {
                int budget = 14 + (int)(hard * 14) + i * 3;
                int zap = r.Next(0, 1 + budget / 3), bru = r.Next(0, 1 + budget / 3);
                d.raids[i] = new Raid { atProgress = (i + 1f) / (raids + 1f) - .08f, zappers = zap, bruisers = bru, crabs = budget - zap - bru };
            }
            d.intro = "A freshly scanned mess. Every one of these is new.";
            return d;
        }
    }

    public static class Levels
    {
        /// <summary>Prototype: only the first levels are playable. Set to 0 for all ten plus the endless ones.</summary>
        public const int Prototype = 3;
        static LevelDef[] _all;
        public static int Designed => All.Length;
        static LevelDef[] All
        {
            get
            {
                if (_all == null || _all.Length == 0 || _all[0] == null)
                {
                    _all = Resources.LoadAll<LevelDef>("Levels");
                    Array.Sort(_all, (a, b) => string.CompareOrdinal(a.name, b.name));
                }
                return _all;
            }
        }
        public static LevelDef Get(int number) => number <= All.Length ? All[number - 1] : LevelGenerator.Make(number);
        /// <summary>Coin value multiplier and enemy toughness for a level number.</summary>
        public static float Pay(int n) => Mathf.Pow(1.35f, Mathf.Min(n, 10) - 1) * Mathf.Pow(1.18f, Mathf.Max(0, n - 10));
        public static float Tough(int n) => Mathf.Pow(1.5f, Mathf.Min(n, 10) - 1) * Mathf.Pow(1.2f, Mathf.Max(0, n - 10));
    }
}
