using System;
using System.Text.RegularExpressions;

namespace StreamTools.Modules.ActionPaywall
{
    public sealed class PaywallUserStatus
    {
        public string UserId { get; set; }
        public bool IsBroadcaster { get; set; }
        public bool IsModerator { get; set; }
        public bool IsVip { get; set; }
        public bool IsSubscribed { get; set; }
        public string RawSubTier { get; set; }
    }

    public sealed class PaywallRuntime
    {
        public Func<string, string> GetArg { get; set; }
        public Func<string, string> ResolveUserIdByLogin { get; set; }
        public Func<string, string, PaywallUserStatus> ResolveUserStatus { get; set; }
        public Func<string, string, bool> CancelRedemption { get; set; }
        public Func<string, string, bool> FulfillRedemption { get; set; }
        public Action<string> SendMessage { get; set; }
        public Action<string> LogInfo { get; set; }
        public Action<string> LogWarn { get; set; }
    }

    public static class PaywallEvaluator
    {
        private const string RewardTriggerName = "Reward Redemption";
        private const string CommandTriggerName = "Command Triggered";

        public static bool Evaluate(string dataFolder, PaywallRuntime runtime)
        {
            if (runtime == null)
                throw new ArgumentNullException(nameof(runtime));

            var store = new PaywallStore(PaywallStore.GetDefaultPath(dataFolder));
            var config = store.Load();
            return Evaluate(config, runtime);
        }

        public static bool Evaluate(PaywallConfig config, PaywallRuntime runtime)
        {
            if (runtime == null)
                throw new ArgumentNullException(nameof(runtime));

            if (config == null)
                config = new PaywallConfig();
            config.Normalize();

            var settings = config.Settings;

            // 0. Bypass permission checks for Stream Deck, hotkeys, test triggers, or direct API calls
            string triggerName = Arg(runtime, "triggerName");
            bool isReward = string.Equals(triggerName, RewardTriggerName, StringComparison.OrdinalIgnoreCase);
            bool isCommand = string.Equals(triggerName, CommandTriggerName, StringComparison.OrdinalIgnoreCase);
            if (!isReward && !isCommand)
            {
                return true;
            }

            // 1. Resolve target action name & ID reliably
            string parentActionName = Arg(runtime, "parentActionName");
            string actionNameArg = Arg(runtime, "actionName");
            string parentActionId = Arg(runtime, "parentActionId");
            string actionIdArg = Arg(runtime, "actionId");
            string rewardTitle = Arg(runtime, "rewardTitle");
            if (string.IsNullOrWhiteSpace(rewardTitle))
                rewardTitle = Arg(runtime, "rewardName");

            string resolvedActionName = !string.IsNullOrWhiteSpace(parentActionName)
                ? parentActionName.Trim()
                : actionNameArg.Trim();

            string resolvedActionId = !string.IsNullOrWhiteSpace(parentActionId)
                ? parentActionId.Trim()
                : (!string.IsNullOrWhiteSpace(parentActionName) ? "" : actionIdArg.Trim());

            if (IsCheckerActionName(resolvedActionName, settings.CheckerActionName) &&
                !string.IsNullOrWhiteSpace(rewardTitle))
            {
                resolvedActionName = rewardTitle.Trim();
                resolvedActionId = "";
            }

            // 2. Match explicit rule or fall back to global default policy
            var rule = config.FindRule(resolvedActionId, resolvedActionName, isReward ? rewardTitle : "");
            int minPointsTier;
            int minFreeTier;

            if (rule != null)
            {
                if (!rule.Enabled)
                {
                    LogInfo(runtime, "[ActionPaywall] Rule is paused for Action=" + resolvedActionName + "; allowing execution.");
                    return true;
                }

                minPointsTier = rule.MinPointsTier;
                minFreeTier = rule.MinFreeTier;
            }
            else if (settings.EnforceDefaultRule)
            {
                minPointsTier = settings.DefaultMinPointsTier;
                minFreeTier = settings.DefaultMinFreeTier;
            }
            else
            {
                return true;
            }

            // 3. Resolve user ID, roles, and subscription tier
            string userLogin = Arg(runtime, "userName");
            string displayName = Arg(runtime, "user");
            if (string.IsNullOrWhiteSpace(displayName))
                displayName = userLogin;

            string userId = Arg(runtime, "userId");
            if (string.IsNullOrWhiteSpace(userId) && !string.IsNullOrWhiteSpace(userLogin) && runtime.ResolveUserIdByLogin != null)
            {
                userId = runtime.ResolveUserIdByLogin(userLogin) ?? "";
            }

            if (string.IsNullOrWhiteSpace(userId))
            {
                LogWarn(runtime, "[ActionPaywall] Cannot resolve Twitch user ID for " + userLogin + "; denying execution. Review pending rewards if applicable.");
                return false;
            }

            bool isBroadcaster = ParseBool(Arg(runtime, "isBroadcaster"));
            bool isModerator = ParseBool(Arg(runtime, "isModerator"));
            bool isVip = ParseBool(Arg(runtime, "isVip"));

            string broadcastUserId = Arg(runtime, "broadcastUserId");
            if (!isBroadcaster && !string.IsNullOrWhiteSpace(broadcastUserId) &&
                string.Equals(broadcastUserId.Trim(), userId.Trim(), StringComparison.OrdinalIgnoreCase))
            {
                isBroadcaster = true;
            }

            bool isSubscribed = false;
            string rawTier = "";

            if (runtime.ResolveUserStatus != null)
            {
                var status = runtime.ResolveUserStatus(userId, userLogin);
                if (status != null)
                {
                    if (status.IsBroadcaster) isBroadcaster = true;
                    if (status.IsModerator) isModerator = true;
                    if (status.IsVip) isVip = true;
                    isSubscribed = status.IsSubscribed;
                    rawTier = status.RawSubTier ?? "";
                }
            }

            bool isBypassed =
                (settings.BypassBroadcaster && isBroadcaster) ||
                (settings.BypassModerators && isModerator) ||
                (settings.BypassVips && isVip);

            int userTier = isSubscribed ? PaywallTier.ParseSubTier(rawTier) : PaywallTier.Everyone;

            LogInfo(runtime,
                "[ActionPaywall] User=" + userLogin +
                " | UserId=" + userId +
                " | IsSubscribed=" + isSubscribed +
                " | RawTier=" + rawTier +
                " | ParsedTier=" + userTier +
                " | Bypass=" + isBypassed +
                " | Action=" + resolvedActionName +
                " | Rule=(" + minPointsTier + "," + minFreeTier + ")" +
                " | Trigger=" + triggerName);

            // 4. Enforce Channel Reward vs. Chat Command rules
            if (isReward)
            {
                string rewardId = Arg(runtime, "rewardId");
                string redemptionId = Arg(runtime, "redemptionId");

                if (isBypassed)
                {
                    TryCancelRedemption(runtime, rewardId, redemptionId,
                        "[ActionPaywall] Failed to refund bypassed reward " + rewardId + " for " + userLogin +
                        ". Ensure reward is owned by Streamer.bot and 'Skip Reward Request Queue' is OFF.");
                    return true;
                }

                if (minPointsTier >= PaywallTier.Never)
                {
                    TryCancelRedemption(runtime, rewardId, redemptionId,
                        "[ActionPaywall] Failed to cancel/refund disabled reward " + rewardId +
                        ". Check reward ownership & queue setting.");
                    SendFormatted(runtime, settings.RewardDisabledMessage, displayName, resolvedActionName, minPointsTier, minFreeTier, minPointsTier);
                    return false;
                }

                if (userTier < minPointsTier)
                {
                    TryCancelRedemption(runtime, rewardId, redemptionId,
                        "[ActionPaywall] Failed to cancel/refund reward " + rewardId +
                        ". Check reward ownership & queue setting.");
                    SendFormatted(runtime, settings.RewardDeniedMessage, displayName, resolvedActionName, minPointsTier, minFreeTier, minPointsTier);
                    return false;
                }

                if (userTier >= minFreeTier)
                {
                    TryCancelRedemption(runtime, rewardId, redemptionId,
                        "[ActionPaywall] Failed to refund reward " + rewardId + " for " + userLogin +
                        ". Ensure reward is owned by Streamer.bot and 'Skip Reward Request Queue' is OFF.");
                }
                else
                {
                    TryFulfillRedemption(runtime, rewardId, redemptionId);
                }

                return true;
            }
            else
            {
                if (isBypassed)
                    return true;

                if (userTier < minFreeTier)
                {
                    string template;
                    if (minFreeTier >= PaywallTier.Never && minPointsTier >= PaywallTier.Never)
                        template = "@{user}, {action} is currently unavailable.";
                    else if (minFreeTier >= PaywallTier.Never)
                        template = settings.CommandAlwaysPaidMessage;
                    else if (minPointsTier < minFreeTier)
                        template = settings.CommandPointsOrSubMessage;
                    else
                        template = settings.CommandSubOnlyMessage;

                    SendFormatted(runtime, template, displayName, resolvedActionName, minPointsTier, minFreeTier, minFreeTier);
                    return false;
                }

                return true;
            }
        }

        public static string FormatMessage(
            string template,
            string displayName,
            string actionName,
            int minPointsTier,
            int minFreeTier,
            int primaryTier)
        {
            if (string.IsNullOrWhiteSpace(template))
                return "";

            string pointsLabel = PaywallTier.FormatTier(minPointsTier);
            string freeLabel = PaywallTier.FormatTier(minFreeTier);
            string primaryLabel = PaywallTier.FormatTier(primaryTier);

            string result = template;
            result = ReplaceToken(result, "{user}", displayName ?? "");
            result = ReplaceToken(result, "{action}", actionName ?? "");
            result = ReplaceToken(result, "{pointsTier}", pointsLabel);
            result = ReplaceToken(result, "{freeTier}", freeLabel);
            result = ReplaceToken(result, "{tier}", primaryLabel);
            return result.Trim();
        }

        private static string ReplaceToken(string input, string token, string value)
        {
            return Regex.Replace(input, Regex.Escape(token), value.Replace("$", "$$"), RegexOptions.IgnoreCase);
        }

        private static bool IsCheckerActionName(string actionName, string configuredCheckerName)
        {
            if (string.IsNullOrWhiteSpace(actionName))
                return false;

            if (!string.IsNullOrWhiteSpace(configuredCheckerName) &&
                string.Equals(actionName, configuredCheckerName.Trim(), StringComparison.OrdinalIgnoreCase))
                return true;

            return string.Equals(actionName, "Soundboard Permission Check", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(actionName, "Action Paywall Check", StringComparison.OrdinalIgnoreCase);
        }

        private static void TryCancelRedemption(PaywallRuntime runtime, string rewardId, string redemptionId, string warnMessage)
        {
            if (string.IsNullOrWhiteSpace(rewardId) || string.IsNullOrWhiteSpace(redemptionId))
            {
                LogWarn(runtime, "[ActionPaywall] Missing rewardId or redemptionId; cannot refund redemption.");
                return;
            }

            if (runtime.CancelRedemption != null)
            {
                bool canceled = runtime.CancelRedemption(rewardId, redemptionId);
                if (!canceled) LogWarn(runtime, warnMessage);
            }
        }

        private static void TryFulfillRedemption(PaywallRuntime runtime, string rewardId, string redemptionId)
        {
            if (string.IsNullOrWhiteSpace(rewardId) || string.IsNullOrWhiteSpace(redemptionId))
            {
                LogWarn(runtime, "[ActionPaywall] Missing rewardId or redemptionId; cannot fulfill redemption.");
                return;
            }

            if (runtime.FulfillRedemption != null)
                runtime.FulfillRedemption(rewardId, redemptionId);
        }

        private static void SendFormatted(
            PaywallRuntime runtime,
            string template,
            string displayName,
            string actionName,
            int minPointsTier,
            int minFreeTier,
            int primaryTier)
        {
            if (runtime.SendMessage == null)
                return;

            string formatted = FormatMessage(template, displayName, actionName, minPointsTier, minFreeTier, primaryTier);
            if (!string.IsNullOrWhiteSpace(formatted))
                runtime.SendMessage(formatted);
        }

        private static string Arg(PaywallRuntime runtime, string key)
        {
            if (runtime.GetArg == null) return "";
            return runtime.GetArg(key) ?? "";
        }

        private static bool ParseBool(string value)
        {
            bool parsed;
            return !string.IsNullOrWhiteSpace(value) && bool.TryParse(value.Trim(), out parsed) && parsed;
        }

        private static void LogInfo(PaywallRuntime runtime, string message)
        {
            if (runtime.LogInfo != null) runtime.LogInfo(message);
        }

        private static void LogWarn(PaywallRuntime runtime, string message)
        {
            if (runtime.LogWarn != null) runtime.LogWarn(message);
        }
    }
}
