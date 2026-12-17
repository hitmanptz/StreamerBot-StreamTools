using System;
using System.Globalization;
using StreamTools.Core;
using StreamTools.Modules.RaidStats;

public class CPHInline
{
    public bool RecordIncomingRaid() => RecordRaid("incoming");
    public bool RecordOutgoingRaid() => RecordRaid("outgoing");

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
            msg => CPH.LogError("[Stream Tools] " + msg)
        );
        return true;
    }
}