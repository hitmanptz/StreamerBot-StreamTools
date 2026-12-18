using System;
using System.Globalization;
using StreamTools.Core;
using StreamTools.Modules.ActionPaywall;
using StreamTools.Modules.EarningsTracker;
using StreamTools.Modules.RaidStats;

public class CPHInline
{
    public bool RecordIncomingRaid() => RecordRaid("incoming");
    public bool RecordOutgoingRaid() => RecordRaid("outgoing");

    public bool RecordEarning()
    {
        try
        {
            string eventType = CPH.GetEventType().ToString();
            string eventSource = CPH.GetSource().ToString();
            EarningsRecorder.RecordFromTrigger(
                StreamToolsHost.DataFolder,
                eventType,
                eventSource,
                Argument,
                DateTimeOffset.UtcNow);
            return true;
        }
        catch (Exception ex)
        {
            CPH.LogError("[Stream Tools] Earning was not saved: " + ex);
            return false;
        }
    }

    public bool CheckPaywall()
    {
        try
        {
            return PaywallEvaluator.Evaluate(
                StreamToolsHost.DataFolder,
                new PaywallRuntime
                {
                    GetArg = Argument,
                    ResolveUserIdByLogin = login =>
                    {
                        var ext = CPH.TwitchGetExtendedUserInfoByLogin(login);
                        if (ext != null && !string.IsNullOrWhiteSpace(ext.UserId))
                            return ext.UserId;
                        var basic = CPH.TwitchGetUserInfoByLogin(login);
                        return basic == null ? "" : basic.UserId;
                    },
                    ResolveUserStatus = (userId, userLogin) =>
                    {
                        string rawTier;
                        bool isSubscribed = CPH.TwitchIsUserSubscribed(userId, out rawTier);
                        var info = CPH.TwitchGetUserInfoById(userId);
                        var broadcaster = CPH.TwitchGetBroadcaster();
                        bool isBroadcaster = broadcaster != null &&
                            string.Equals(broadcaster.UserId, userId, StringComparison.OrdinalIgnoreCase);

                        return new PaywallUserStatus
                        {
                            UserId = userId,
                            IsBroadcaster = isBroadcaster,
                            IsModerator = info != null && info.IsModerator,
                            IsVip = info != null && info.IsVip,
                            IsSubscribed = isSubscribed,
                            RawSubTier = rawTier
                        };
                    },
                    CancelRedemption = (rewardId, redemptionId) => CPH.TwitchRedemptionCancel(rewardId, redemptionId),
                    FulfillRedemption = (rewardId, redemptionId) => CPH.TwitchRedemptionFulfill(rewardId, redemptionId),
                    SendMessage = msg => CPH.SendMessage(msg),
                    LogInfo = msg => CPH.LogInfo(msg),
                    LogWarn = msg => CPH.LogWarn(msg)
                });
        }
        catch (Exception ex)
        {
            CPH.LogError("[Stream Tools] Paywall check failed: " + ex);
            return false;
        }
    }

    private string Argument(string name)
    {
        return CPH.TryGetArg<object>(name, out var value) && value != null
            ? Convert.ToString(value, CultureInfo.InvariantCulture)
            : "";
    }

    private bool RecordRaid(string direction)
    {
        try
        {
            if ((bool.TryParse(Argument("isTest"), out var isTest) && isTest) ||
                (bool.TryParse(Argument("isFromSharedChatGuest"), out var isGuest) && isGuest))
                return true;

            RaidRecorder.Record(StreamToolsHost.DataFolder, direction, Argument, DateTimeOffset.UtcNow);
            return true;
        }
        catch (Exception ex)
        {
            CPH.LogError("[Stream Tools] Raid was not saved: " + ex);
            return false;
        }
    }

    public bool Execute()
    {
        StreamToolsHost.OpenWindow(
            login =>
            {
                var u = CPH.TwitchGetUserInfoByLogin(login);
                return u == null ? null : new ToolUser(u.UserId, u.UserName);
            },
            id =>
            {
                var u = CPH.TwitchGetUserInfoById(id);
                return u == null ? null : new ToolUser(u.UserId, u.UserName);
            },
            msg => CPH.LogError("[Stream Tools] " + msg),
            () => StreamToolsHost.ReadActionsFromProxy(CPH)
        );
        return true;
    }
}
