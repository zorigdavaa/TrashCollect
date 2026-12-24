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
            Upgrades.Convert(d);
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

    public enum Up { Tools, Press, Cargo, Wheels }

    public static class Upgrades
    {
        public const int Count = 4;
        public struct Info { public string name, desc, icon; public float cost, growth; public int max; }
        public static readonly Info[] All =
        {
            new() { name = "Tools", desc = "Collect faster, from further away", icon = "magnet", cost = 30, growth = 1.45f, max = 20 },
            new() { name = "Press", desc = "Press faster, blocks sell for more", icon = "press", cost = 30, growth = 1.45f, max = 30 },
            new() { name = "Cargo", desc = "Stack more blocks on the head", icon = "stack", cost = 25, growth = 1.42f, max = 25 },
            new() { name = "Wheels", desc = "Drive faster, more health, hit zombies harder", icon = "bolt", cost = 35, growth = 1.47f, max = 20 },
        };
        public static event Action Changed;
        public static int L(Up u) => Save.D.up[(int)u];
        public static bool Maxed(Up u) => L(u) >= All[(int)u].max;
        public static double Cost(Up u) => Math.Round(All[(int)u].cost * 1.5 * Math.Pow(All[(int)u].growth, L(u)));
        public static int Total { get { int s = 0; foreach (int i in Save.D.up) s += i; return s; } }
        /// <summary>Robot body tier, 0 to 4. The robot visibly grows with it.</summary>
        public static int Tier => Mathf.Min(4, Total / 10);

        public static bool Buy(Up u)
        {
            if (Maxed(u) || Save.D.coins < Cost(u)) return false;
            Save.D.coins -= Cost(u);
            Save.D.up[(int)u]++;
            Save.Write();
            Changed?.Invoke();
            return true;
        }
        public static float Reach => 2.3f + .125f * L(Up.Tools);
        public static float Rate => 18 + 7f * L(Up.Tools);
        public static float Power => 6 * Mathf.Pow(1.25f, L(Up.Tools));
        public static float PressTime => Mathf.Max(1f, 1.9f * Mathf.Pow(.95f, L(Up.Press)));
        public static float Value => 1 + .15f * L(Up.Press);
        public static int Cargo => 8 + L(Up.Cargo);
        public static float Speed => 5.2f + .2f * L(Up.Wheels);
        public static float Health => 100 + 15 * L(Up.Wheels);
        /// <summary>Damage of driving into a zombie. Small ones have 1 health, brutes 3 or more.</summary>
        public static float Ram => 1 + .2f * L(Up.Wheels);

        /// <summary>Saves from before there were only four upgrades: keeps the matching levels and refunds the coins spent on the rest.</summary>
        public static void Convert(SaveData d)
        {
            if (d.up == null || d.up.Length != 11) return;
            // Old order: reach, suction, press, cargo, speed, blaster, fire rate, armor, refinery, drones, turrets.
            float[] cost = { 25, 20, 20, 20, 30, 25, 35, 25, 40, 250, 200 }, growth = { 1.45f, 1.42f, 1.42f, 1.4f, 1.5f, 1.42f, 1.5f, 1.42f, 1.48f, 4, 4 };
            int[] old = d.up; int tools = old[0] > old[1] ? 0 : 1;
            for (int i = 0; i < old.Length; i++)
                if (i != tools && i != 2 && i != 3 && i != 4)
                    for (int l = 0; l < old[i]; l++) d.coins += Math.Round(cost[i] * 1.5 * Math.Pow(growth[i], l));
            d.up = new[] { old[tools], old[2], old[3], old[4] };
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => Changed = null;
    }
}
