using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Newtonsoft.Json.Linq;
using StreamTools.Core;

namespace StreamTools.Modules.ActionPaywall
{
    public enum ActionWiringStatus
    {
        Unknown,
        NotWired,
        WiredDirect,
        WiredViaAction,
        CheckerAction
    }

    public sealed class DiscoveredAction
    {
        public string Id { get; set; }
        public string Name { get; set; }
        public string Group { get; set; }
        public bool Enabled { get; set; }
        public bool HasCommandTrigger { get; set; }
        public bool HasRewardTrigger { get; set; }
        public ActionWiringStatus WiringStatus { get; set; }
        public string WiredVia { get; set; }

        public DiscoveredAction()
        {
            Id = "";
            Name = "";
            Group = "";
            Enabled = true;
            WiringStatus = ActionWiringStatus.Unknown;
            WiredVia = "";
        }

        public string TriggersLabel
        {
            get
            {
                if (HasRewardTrigger && HasCommandTrigger) return "Reward + Command";
                if (HasRewardTrigger) return "Reward";
                if (HasCommandTrigger) return "Command";
                return "—";
            }
        }

        public string WiringLabel
        {
            get
            {
                switch (WiringStatus)
                {
                    case ActionWiringStatus.WiredDirect: return "Wired (Method)";
                    case ActionWiringStatus.WiredViaAction: return "Wired (Action)";
                    case ActionWiringStatus.CheckerAction: return "Checker Action";
                    case ActionWiringStatus.NotWired: return "Not wired";
                    default: return "Unknown";
                }
            }
        }
    }

    public sealed class ActionCatalogResult
    {
        public List<DiscoveredAction> Actions { get; private set; }
        public bool UsedLiveApi { get; private set; }
        public bool UsedActionsFile { get; private set; }
        public string Warning { get; private set; }

        public ActionCatalogResult(
            List<DiscoveredAction> actions,
            bool usedLiveApi,
            bool usedActionsFile,
            string warning)
        {
            Actions = actions ?? new List<DiscoveredAction>();
            UsedLiveApi = usedLiveApi;
            UsedActionsFile = usedActionsFile;
            Warning = warning ?? "";
        }
    }

    public static class ActionCatalogReader
    {
        private const int CommandTriggerType = 401;
        private const int RewardTriggerType = 109;
        private const int ExecuteMethodSubActionType = 99998;
        private const int ExecuteCodeSubActionType = 99999;

        private sealed class ParsedFileAction
        {
            public string Id { get; set; }
            public string Name { get; set; }
            public string Group { get; set; }
            public bool Enabled { get; set; }
            public bool HasCommandTrigger { get; set; }
            public bool HasRewardTrigger { get; set; }
            public bool CallsCheckMethodDirectly { get; set; }
            public bool CallsEvaluatorInline { get; set; }
            public int EnabledSubActionCount { get; set; }
            public HashSet<string> ReferencedActionIds { get; private set; }
            public HashSet<string> ReferencedActionNames { get; private set; }

            public ParsedFileAction()
            {
                Id = "";
                Name = "";
                Group = "";
                Enabled = true;
                ReferencedActionIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                ReferencedActionNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            }
        }

        public static ActionCatalogResult Load(
            string dataFolder,
            Func<IList<ToolAction>> liveProvider,
            string checkerActionName)
        {
            var liveActions = new List<ToolAction>();
            string warning = "";

            if (liveProvider != null)
            {
                try
                {
                    var fetched = liveProvider();
                    if (fetched != null)
                    {
                        foreach (var action in fetched)
                        {
                            if (action != null && !string.IsNullOrWhiteSpace(action.Name))
                                liveActions.Add(action);
                        }
                    }
                }
                catch (Exception ex)
                {
                    warning = "Live action lookup failed: " + ex.Message;
                }
            }

            List<DiscoveredAction> fileActions = null;
            string actionsJsonPath = ResolveActionsJsonPath(dataFolder);
            if (!string.IsNullOrEmpty(actionsJsonPath))
            {
                try
                {
                    fileActions = ReadActionsFile(actionsJsonPath, checkerActionName);
                }
                catch (Exception ex)
                {
                    if (string.IsNullOrEmpty(warning))
                        warning = "Could not inspect actions.json (read-only): " + ex.Message;
                }
            }

            bool usedLive = liveActions.Count > 0;
            bool usedFile = fileActions != null;
            var merged = MergeActions(liveActions, fileActions);

            return new ActionCatalogResult(merged, usedLive, usedFile, warning);
        }

        public static List<DiscoveredAction> ReadActionsFile(string actionsJsonPath, string checkerActionName)
        {
            string raw;
            using (var stream = new FileStream(
                actionsJsonPath,
                FileMode.Open,
                FileAccess.Read,
                FileShare.ReadWrite | FileShare.Delete))
            {
                using (var reader = new StreamReader(stream, Encoding.UTF8, true))
                {
                    raw = reader.ReadToEnd();
                }
            }

            if (string.IsNullOrWhiteSpace(raw))
                return new List<DiscoveredAction>();

            var token = JToken.Parse(raw);
            var actionsArray = ExtractActionsArray(token);
            if (actionsArray == null)
                return new List<DiscoveredAction>();

            var parsed = new List<ParsedFileAction>();
            foreach (var item in actionsArray)
            {
                var obj = item as JObject;
                if (obj == null) continue;

                string name = ReadString(obj, "name");
                if (string.IsNullOrWhiteSpace(name)) continue;

                var entry = new ParsedFileAction
                {
                    Id = ReadString(obj, "id"),
                    Name = name.Trim(),
                    Group = ReadString(obj, "group").Trim(),
                    Enabled = ReadBool(obj, "enabled", true)
                };

                InspectTriggers(obj["triggers"] as JArray, entry);
                InspectSubActions(obj["subActions"] as JArray, entry);
                parsed.Add(entry);
            }

            // Pass 1: Identify dedicated checker actions so actions calling them show as Wired (Action)
            string configuredChecker = (checkerActionName ?? "").Trim();
            var checkerIds = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            var checkerNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            if (!string.IsNullOrWhiteSpace(configuredChecker))
                checkerNames.Add(configuredChecker);
            checkerNames.Add("Action Paywall Check");
            checkerNames.Add("Soundboard Permission Check");

            foreach (var entry in parsed)
            {
                if (IsDedicatedChecker(entry, configuredChecker))
                {
                    if (!string.IsNullOrWhiteSpace(entry.Id))
                        checkerIds[entry.Id] = entry.Name;
                    checkerNames.Add(entry.Name);
                }
            }

            // Pass 2: Build DiscoveredAction list with wiring status
            var results = new List<DiscoveredAction>(parsed.Count);
            foreach (var entry in parsed)
            {
                var status = ActionWiringStatus.NotWired;
                string wiredVia = "";

                if (IsDedicatedChecker(entry, configuredChecker))
                {
                    status = ActionWiringStatus.CheckerAction;
                    wiredVia = entry.Name;
                }
                else if (entry.CallsCheckMethodDirectly || entry.CallsEvaluatorInline)
                {
                    status = ActionWiringStatus.WiredDirect;
                    wiredVia = "CheckPaywall";
                }
                else
                {
                    string matchedChecker = FindMatchedChecker(entry, checkerIds, checkerNames);
                    if (!string.IsNullOrEmpty(matchedChecker))
                    {
                        status = ActionWiringStatus.WiredViaAction;
                        wiredVia = matchedChecker;
                    }
                }

                results.Add(new DiscoveredAction
                {
                    Id = entry.Id,
                    Name = entry.Name,
                    Group = entry.Group,
                    Enabled = entry.Enabled,
                    HasCommandTrigger = entry.HasCommandTrigger,
                    HasRewardTrigger = entry.HasRewardTrigger,
                    WiringStatus = status,
                    WiredVia = wiredVia
                });
            }

            return results
                .OrderBy(a => a.Group, StringComparer.OrdinalIgnoreCase)
                .ThenBy(a => a.Name, StringComparer.OrdinalIgnoreCase)
                .ToList();
        }

        private static bool IsDedicatedChecker(ParsedFileAction entry, string configuredChecker)
        {
            if (!string.IsNullOrWhiteSpace(configuredChecker) &&
                string.Equals(entry.Name, configuredChecker, StringComparison.OrdinalIgnoreCase))
                return true;

            if (string.Equals(entry.Name, "Action Paywall Check", StringComparison.OrdinalIgnoreCase))
                return true;

            if ((entry.CallsCheckMethodDirectly || entry.CallsEvaluatorInline) &&
                !entry.HasCommandTrigger &&
                !entry.HasRewardTrigger &&
                entry.EnabledSubActionCount <= 2)
                return true;

            return false;
        }

        private static string FindMatchedChecker(
            ParsedFileAction entry,
            Dictionary<string, string> checkerIds,
            HashSet<string> checkerNames)
        {
            foreach (var refId in entry.ReferencedActionIds)
            {
                string checkerName;
                if (checkerIds.TryGetValue(refId, out checkerName))
                    return checkerName;
            }

            foreach (var refName in entry.ReferencedActionNames)
            {
                if (checkerNames.Contains(refName))
                    return refName;
            }

            return "";
        }

        private static List<DiscoveredAction> MergeActions(
            List<ToolAction> liveActions,
            List<DiscoveredAction> fileActions)
        {
            var byId = new Dictionary<string, DiscoveredAction>(StringComparer.OrdinalIgnoreCase);
            var byName = new Dictionary<string, DiscoveredAction>(StringComparer.OrdinalIgnoreCase);

            if (fileActions != null)
            {
                foreach (var fa in fileActions)
                {
                    if (!string.IsNullOrWhiteSpace(fa.Id) && !byId.ContainsKey(fa.Id))
                        byId[fa.Id] = fa;
                    if (!string.IsNullOrWhiteSpace(fa.Name) && !byName.ContainsKey(fa.Name))
                        byName[fa.Name] = fa;
                }
            }

            if (liveActions == null || liveActions.Count == 0)
                return fileActions ?? new List<DiscoveredAction>();

            var merged = new List<DiscoveredAction>(liveActions.Count);
            var seenNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (var live in liveActions)
            {
                string name = (live.Name ?? "").Trim();
                if (string.IsNullOrWhiteSpace(name) || !seenNames.Add(name))
                    continue;

                DiscoveredAction fromFile = null;
                if (!string.IsNullOrWhiteSpace(live.Id))
                    byId.TryGetValue(live.Id.Trim(), out fromFile);
                if (fromFile == null)
                    byName.TryGetValue(name, out fromFile);

                if (fromFile != null)
                {
                    merged.Add(new DiscoveredAction
                    {
                        Id = !string.IsNullOrWhiteSpace(live.Id) ? live.Id.Trim() : fromFile.Id,
                        Name = name,
                        Group = !string.IsNullOrWhiteSpace(live.Group) ? live.Group.Trim() : fromFile.Group,
                        Enabled = live.Enabled,
                        HasCommandTrigger = fromFile.HasCommandTrigger,
                        HasRewardTrigger = fromFile.HasRewardTrigger,
                        WiringStatus = fromFile.WiringStatus,
                        WiredVia = fromFile.WiredVia
                    });
                }
                else
                {
                    merged.Add(new DiscoveredAction
                    {
                        Id = (live.Id ?? "").Trim(),
                        Name = name,
                        Group = (live.Group ?? "").Trim(),
                        Enabled = live.Enabled,
                        WiringStatus = ActionWiringStatus.Unknown
                    });
                }
            }

            return merged
                .OrderBy(a => a.Group, StringComparer.OrdinalIgnoreCase)
                .ThenBy(a => a.Name, StringComparer.OrdinalIgnoreCase)
                .ToList();
        }

        private static string ResolveActionsJsonPath(string dataFolder)
        {
            if (string.IsNullOrWhiteSpace(dataFolder))
                return null;

            string direct = Path.Combine(dataFolder, "actions.json");
            if (File.Exists(direct))
                return direct;

            var parent = Directory.GetParent(dataFolder.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
            if (parent != null)
            {
                string lowercase = Path.Combine(parent.FullName, "data", "actions.json");
                if (File.Exists(lowercase))
                    return lowercase;
            }

            return null;
        }

        private static JArray ExtractActionsArray(JToken root)
        {
            if (root is JArray)
                return (JArray)root;

            var obj = root as JObject;
            if (obj == null)
                return null;

            var direct = obj["actions"] as JArray;
            if (direct != null)
                return direct;

            var data = obj["data"] as JObject;
            if (data != null)
                return data["actions"] as JArray;

            return null;
        }

        private static void InspectTriggers(JArray triggers, ParsedFileAction entry)
        {
            if (triggers == null) return;

            foreach (var token in triggers)
            {
                var obj = token as JObject;
                if (obj == null) continue;
                if (!ReadBool(obj, "enabled", true)) continue;

                int type = ReadInt(obj, "type", -1);
                if (type == CommandTriggerType || obj["commandId"] != null)
                    entry.HasCommandTrigger = true;
                if (type == RewardTriggerType || obj["rewardId"] != null)
                    entry.HasRewardTrigger = true;
            }
        }

        private static void InspectSubActions(JArray subActions, ParsedFileAction entry)
        {
            if (subActions == null) return;

            foreach (var token in subActions)
            {
                var obj = token as JObject;
                if (obj == null) continue;
                if (!ReadBool(obj, "enabled", true)) continue;

                var nested = obj["subActions"] as JArray;
                if (nested != null && nested.Count > 0)
                {
                    InspectSubActions(nested, entry);
                    continue;
                }

                entry.EnabledSubActionCount++;

                int type = ReadInt(obj, "type", -1);
                if (type == ExecuteMethodSubActionType)
                {
                    string method = ReadString(obj, "method").Trim();
                    if (string.Equals(method, "CheckPaywall", StringComparison.OrdinalIgnoreCase))
                        entry.CallsCheckMethodDirectly = true;
                }
                else if (type == ExecuteCodeSubActionType)
                {
                    string code = DecodeCode(obj);
                    if (!string.IsNullOrEmpty(code) &&
                        code.IndexOf("StreamToolsHost.OpenWindow", StringComparison.OrdinalIgnoreCase) < 0 &&
                        (code.IndexOf("PaywallEvaluator.Evaluate", StringComparison.OrdinalIgnoreCase) >= 0 ||
                         code.IndexOf("SoundboardCheck", StringComparison.OrdinalIgnoreCase) >= 0))
                    {
                        entry.CallsEvaluatorInline = true;
                    }
                }
                else
                {
                    string refActionId = ReadString(obj, "actionId").Trim();
                    if (!string.IsNullOrWhiteSpace(refActionId))
                        entry.ReferencedActionIds.Add(refActionId);

                    string refActionName = ReadString(obj, "actionName").Trim();
                    if (!string.IsNullOrWhiteSpace(refActionName))
                        entry.ReferencedActionNames.Add(refActionName);
                }
            }
        }

        private static string DecodeCode(JObject subAction)
        {
            string plain = ReadString(subAction, "code");
            if (!string.IsNullOrEmpty(plain))
                return plain;

            string base64 = ReadString(subAction, "byteCode");
            if (string.IsNullOrWhiteSpace(base64))
                return "";

            try
            {
                byte[] bytes = Convert.FromBase64String(base64);
                return Encoding.UTF8.GetString(bytes);
            }
            catch
            {
                return "";
            }
        }

        private static string ReadString(JObject obj, string key)
        {
            JToken token;
            if (!obj.TryGetValue(key, StringComparison.OrdinalIgnoreCase, out token) ||
                token == null || token.Type == JTokenType.Null)
                return "";
            return token.ToString();
        }

        private static bool ReadBool(JObject obj, string key, bool fallback)
        {
            JToken token;
            if (!obj.TryGetValue(key, StringComparison.OrdinalIgnoreCase, out token) ||
                token == null || token.Type == JTokenType.Null)
                return fallback;
            if (token.Type == JTokenType.Boolean)
                return (bool)token;
            bool parsed;
            return bool.TryParse(token.ToString(), out parsed) ? parsed : fallback;
        }

        private static int ReadInt(JObject obj, string key, int fallback)
        {
            JToken token;
            if (!obj.TryGetValue(key, StringComparison.OrdinalIgnoreCase, out token) ||
                token == null || token.Type == JTokenType.Null)
                return fallback;
            if (token.Type == JTokenType.Integer)
                return (int)token;
            int parsed;
            return int.TryParse(token.ToString(), out parsed) ? parsed : fallback;
        }
    }
}
