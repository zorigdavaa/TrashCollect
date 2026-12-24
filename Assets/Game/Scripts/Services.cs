using System;
using UnityEngine;
using ZKitSDK;

namespace Scrunch
{
    /// <summary>
    /// The only place the game talks to ZKit. Everything works without the ad SDKs: until ZKitSettings exists
    /// (BlackCandy > ZKit > Settings) ZKit isn't started and ads are simply skipped.
    /// </summary>
    public static class Services
    {
        static bool started;
        public static void Start()
        {
            if (started) return;
            started = true;
            if (ZKit.Settings == null) return;
            ZKit.Initialize(() => { });
        }
        /// <summary>True when a rewarded ad can play. The Editor always grants the reward, for testing.</summary>
        public static bool CanReward => Application.isEditor || ZKit.IsRewardedAdReady();
        public static void Reward(string placement, Action<bool> done) => ZKit.ShowRewardedVideo(placement, ok => done(ok));
        public static void Between(Action next) { if (Game.Level > 3) ZKit.ShowInterstitial("LevelEnd", () => next()); else next(); }
        public static void LevelStart(int n) => ZKit.NotifyLevelStarted(n);
        public static void LevelWin(int n) => ZKit.NotifyLevelCompleted(n);
        public static void LevelFail(int n) => ZKit.NotifyLevelFailed(n, "recycler_destroyed");
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] static void Reset() => started = false;
    }
}
