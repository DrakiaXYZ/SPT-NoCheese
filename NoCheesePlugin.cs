using BepInEx;
using Comfort.Common;
using EFT;
using HarmonyLib;
using JsonType;
using Newtonsoft.Json;
using SPT.Common.Http;
using SPT.Common.Utils;
using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

namespace DrakiaXYZ.NoCheese
{
    [BepInPlugin("xyz.drakia.nocheese", "DrakiaXYZ-NoCheese", "3.0.0")]
    [BepInDependency("com.SPT.core", "4.1.0")]
    public class NoCheesePlugin : BaseUnityPlugin
    {
        private static FieldInfo _raidSettingsField;
        private static FieldInfo _dateTimeField;

        public void Awake()
        {
            _raidSettingsField = AccessTools.Field(typeof(LocalGame).BaseType, "_raidSettings");
            _dateTimeField = AccessTools.Field(typeof(LocalGame).BaseType, "SessionStartTime");

            Application.quitting += Quit;
        }

        private static void Quit()
        {
            // If we're not in a game, don't do anything
            if (!Singleton<AbstractGame>.Instantiated)
            {
                return;
            }

            BaseLocalGame<EftGamePlayerOwner> game = Singleton<AbstractGame>.Instance as BaseLocalGame<EftGamePlayerOwner>;
            if (game == null)
            {
                return;
            }

            // Store the player's profile before we do anything, otherwise their armband goes away for some reason
            var profile = game.Profile;
            var resultProfile = (new ProfileDescriptor(profile, FullySearchedSearchController.Instance)).ToUnparsedData(Array.Empty<JsonConverter>());

            // Then kill the player, this is necessary to get insurance stuff working, might sync with Fika?
            game.GameWorld.MainPlayer.ActiveHealthController.Kill(EDamageType.Existence);

            var raidSettings = _raidSettingsField.GetValue(game) as LocalRaidSettings;
            var lostInsuredItems = game.GetLostInsuredItems();
            var transferItems = game.GetTransferItems();
            var duration = DateTimeExtensions.Now - (DateTime)_dateTimeField.GetValue(game);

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

            var data = new MatchEndRequestParams<string, SessionResult, FlatItem[], Dictionary<string, FlatItem[]>, LocationTransit>(raidSettings.serverId, results, lostInsuredItems, transferItems, null);

            RequestHandler.PostJson("/client/match/local/end", Json.Serialize(data));
        }
    }
}
