using BepInEx;
using BepInEx.Logging;
using BepInEx.Unity.IL2CPP;
using Comfort.Common;
using EFT;
using Newtonsoft.Json;
using SPTushonka.Common.Http;
using SPTushonka.Reflection.Il2Cpp;
using System;
using UnityEngine;

namespace DrakiaXYZ.NoCheese
{
    [BepInPlugin("xyz.drakia.nocheese", "DrakiaXYZ-NoCheese", "3.1.0")]
    [BepInDependency("com.sptushonka.core", "~5.0.0")]
    public class NoCheesePlugin : BasePlugin
    {
        // The server completes the tutorial on any raid end for this location, no matter the exit status
        private const string TutorialServerIdPrefix = "sandbox_start.";

        internal static ManualLogSource LogSource { get; private set; }

        public override void Load()
        {
            LogSource = Log;

            Application.quitting += new Action(Quit);
        }

        private static void Quit()
        {
            // If we're not in a game, don't do anything
            if (!Singleton<AbstractGame>.Instantiated)
            {
                return;
            }

            // Has to be TryCast, `as` doesn't work on generic game classes
            var game = Singleton<AbstractGame>.Instance.TryCast<BaseLocalGame<EftGamePlayerOwner>>();
            if (game == null)
            {
                return;
            }

            // Quitting the tutorial shouldn't count as finishing it
            var serverId = game._raidSettings.serverId;
            if (serverId.StartsWith(TutorialServerIdPrefix, StringComparison.OrdinalIgnoreCase))
            {
                LogSource.LogInfo("Quit during the tutorial, not ending the raid");
                return;
            }

            // Store the player's profile before we do anything, otherwise their armband goes away for some reason
            var profile = game.Profile;
            var descriptor = new ProfileDescriptor(profile, FullySearchedSearchController.Instance.Cast<ISearchController>());
            var resultProfile = JsonExtensions.ToUnparsedData(descriptor, EftJsonConverters.Converters);

            // Then kill the player, this is necessary to get insurance stuff working, might sync with Fika?
            game.GameWorld.MainPlayer.ActiveHealthController.Kill(EDamageType.Existence);

            var lostInsuredItems = game.GetLostInsuredItems();
            var transferItems = game.GetTransferItems();
            var duration = DateTimeExtensions.Now.ToManaged() - game.SessionStartTime.ToManaged();

            // Tell the server we left
            SessionResult results = new SessionResult
            {
                profile = resultProfile,
                result = ExitStatus.Left,
                killerId = "",
                killerAid = "",
                exitName = "",
                inSession = true,
                favorite = (profile.Info.Side == EPlayerSide.Savage),
                playTime = (int)duration.TotalSeconds,
                ProfileId = profile.Id
            };

            // The game builds this request from an anonymous type, whose name changes between builds, so put it together by hand
            var data = "{\"serverId\":" + System.Text.Json.JsonSerializer.Serialize(serverId)
                + ",\"results\":" + ToJson(results)
                + ",\"lostInsuredItems\":" + ToJson(lostInsuredItems.Cast<Il2CppSystem.Object>())
                + ",\"transferItems\":" + ToJson(transferItems)
                + ",\"locationTransit\":null}";

            RequestHandler.PostJson("/client/match/local/end", data);
        }

        // Same converters the game uses for its own requests
        private static string ToJson(Il2CppSystem.Object value)
        {
            return JsonConvert.SerializeObject(value, EftJsonConverters.Converters);
        }
    }
}
