using System;
using UnityEngine;

namespace Scrunch
{
    [Serializable]
    public class SaveData
    {
        public double coins;
        public int level = 1;
        public int[] up = new int[Upgrades.Count];
        public int[] stars = Array.Empty<int>();
        public int tutorial, seenTools;
        public long lastSeen;
        public float music = .7f, sfx = 1f;
        public bool vibrate = true;
        public long crushed;
    }

    public static class Save
    {
        const string Key = "scrunch.save.v1";
        static SaveData _d;
        public static SaveData D => _d ??= Load();

        static SaveData Load()
        {
            SaveData d = null;
            try { d = JsonUtility.FromJson<SaveData>(PlayerPrefs.GetString(Key, "")); }
            catch (Exception e) { Debug.LogWarning("Save was unreadable, starting fresh: " + e.Message); }
            d ??= new SaveData();
            if (d.up == null || d.up.Length != Upgrades.Count) Array.Resize(ref d.up, Upgrades.Count);
            d.stars ??= Array.Empty<int>();
            d.level = Mathf.Max(1, d.level);
            return d;
        }
        public static void Write()
        {
            D.lastSeen = DateTime.UtcNow.Ticks;
            PlayerPrefs.SetString(Key, JsonUtility.ToJson(D));
            PlayerPrefs.Save();
        }
        public static void SetStars(int level, int s)
        {
            if (D.stars.Length < level) Array.Resize(ref D.stars, level);
            D.stars[level - 1] = Mathf.Max(D.stars[level - 1], s);
        }
        public static void Wipe() { float m = D.music, s = D.sfx; _d = new SaveData { music = m, sfx = s }; Write(); }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => _d = null;
    }

    public enum Up { Reach, Suction, Press, Cargo, Speed, Blaster, FireRate, Armor, Value, Drones, Turrets }

    public static class Upgrades
    {
        public const int Count = 11;
        public struct Info { public string name, desc, icon; public float cost, growth; public int max; }
        public static readonly Info[] All =
        {
            new() { name = "Reach", desc = "Pull trash from further away", icon = "ring", cost = 25, growth = 1.45f, max = 18 },
            new() { name = "Tool power", desc = "Collect more every second", icon = "swirl", cost = 20, growth = 1.42f, max = 25 },
            new() { name = "Press", desc = "Crush faster", icon = "press", cost = 20, growth = 1.42f, max = 18 },
            new() { name = "Cargo", desc = "Stack more blocks on the head", icon = "stack", cost = 20, growth = 1.4f, max = 25 },
            new() { name = "Speed", desc = "Roll faster", icon = "bolt", cost = 30, growth = 1.5f, max = 14 },
            new() { name = "Blaster", desc = "Hit raiders harder", icon = "star", cost = 25, growth = 1.42f, max = 60 },
            new() { name = "Fire rate", desc = "Shoot more often", icon = "dots", cost = 35, growth = 1.5f, max = 16 },
            new() { name = "Armor", desc = "More health", icon = "shield", cost = 25, growth = 1.42f, max = 60 },
            new() { name = "Refinery", desc = "Blocks sell for more", icon = "coin", cost = 40, growth = 1.48f, max = 60 },
            new() { name = "Drones", desc = "Helpers that earn while you're away", icon = "drone", cost = 250, growth = 4f, max = 5 },
            new() { name = "Turrets", desc = "Guard the recycler", icon = "turret", cost = 200, growth = 4f, max = 4 },
        };
        public static event Action Changed;
        public static int L(Up u) => Save.D.up[(int)u];
        public static bool Maxed(Up u) => L(u) >= All[(int)u].max;
        public static double Cost(Up u) => Math.Round(All[(int)u].cost * 1.5 * Math.Pow(All[(int)u].growth, L(u)));
        public static int Total { get { int s = 0; foreach (int i in Save.D.up) s += i; return s; } }
        /// <summary>Robot body tier, 0 to 4. The robot visibly grows with it.</summary>
        public static int Tier => Mathf.Min(4, Total / 20);

        public static bool Buy(Up u)
        {
            if (Maxed(u) || Save.D.coins < Cost(u)) return false;
            Save.D.coins -= Cost(u);
            Save.D.up[(int)u]++;
            Save.Write();
            Changed?.Invoke();
            return true;
        }
        public static float Reach => 2.3f + .125f * L(Up.Reach);
        public static float Rate => 11 + 4.5f * L(Up.Suction);
        public static float Power => 6 * Mathf.Pow(1.25f, L(Up.Suction));
        public static float PressTime => Mathf.Max(.4f, 1.15f * Mathf.Pow(.93f, L(Up.Press)));
        public static int Cargo => 5 + L(Up.Cargo);
        public static float Speed => 5.2f + .24f * L(Up.Speed);
        public static float Damage => 4 * Mathf.Pow(1.27f, L(Up.Blaster));
        public static float FireRate => 1.8f + .22f * L(Up.FireRate);
        public static float Health => 60 * Mathf.Pow(1.22f, L(Up.Armor));
        public static float Value => 1 + .15f * L(Up.Value);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => Changed = null;
    }
}
