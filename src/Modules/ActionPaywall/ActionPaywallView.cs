using System;
using System.Collections.Generic;
using System.Data;
using System.Drawing;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using StreamTools.Core;

namespace StreamTools.Modules.ActionPaywall
{
    public sealed class ActionPaywallView : UserControl
    {
        private const string AllGroupsOption = "All groups";
        private const string UngroupedOption = "(Ungrouped)";

        private const int FilterConfiguredOnly = 0;
        private const int FilterAllActions = 1;
        private const int FilterUnconfiguredOnly = 2;

        private readonly ToolContext context;
        private readonly PaywallStore store;

        // Rules editor controls
        private readonly ComboBox editorGroupFilter = new ComboBox
        {
            DropDownStyle = ComboBoxStyle.DropDownList,
            Width = 170,
            AccessibleName = "Filter actions by group"
        };
        private readonly ComboBox actionPicker = new ComboBox
        {
            DropDownStyle = ComboBoxStyle.DropDown,
            AutoCompleteMode = AutoCompleteMode.SuggestAppend,
            AutoCompleteSource = AutoCompleteSource.ListItems,
            Dock = DockStyle.Fill,
            AccessibleName = "Action name"
        };
        private readonly CheckBox ruleEnabledCheck = new CheckBox
        {
            Text = "Active",
            Checked = true,
            AutoSize = true,
            Anchor = AnchorStyles.Left
        };
        private readonly ComboBox pointsTierCombo = new ComboBox
        {
            DropDownStyle = ComboBoxStyle.DropDownList,
            Width = 215,
            AccessibleName = "Channel Points access tier"
        };
        private readonly ComboBox freeTierCombo = new ComboBox
        {
            DropDownStyle = ComboBoxStyle.DropDownList,
            Width = 215,
            AccessibleName = "Free command and refund tier"
        };
        private readonly Button saveRuleButton = new Button { Text = "Save rule", AutoSize = true };
        private readonly Button clearEditorButton = new Button { Text = "Clear", AutoSize = true };

        // Rules table & filter controls
        private readonly TextBox searchBox = new TextBox { Width = 190, AccessibleName = "Search actions" };
        private readonly ComboBox showModeCombo = new ComboBox
        {
            DropDownStyle = ComboBoxStyle.DropDownList,
            Width = 195,
            AccessibleName = "Display mode"
        };
        private readonly ComboBox tableGroupFilter = new ComboBox
        {
            DropDownStyle = ComboBoxStyle.DropDownList,
            Width = 170,
            AccessibleName = "Table group filter"
        };
        private readonly DataGridView grid = new DataGridView
        {
            Dock = DockStyle.Fill,
            ReadOnly = true,
            AllowUserToAddRows = false,
            AllowUserToDeleteRows = false,
            AllowUserToResizeRows = false,
            RowHeadersVisible = false,
            MultiSelect = false,
            SelectionMode = DataGridViewSelectionMode.FullRowSelect,
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.AllCells,
            BackgroundColor = SystemColors.Window,
            BorderStyle = BorderStyle.FixedSingle,
            AutoGenerateColumns = true
        };
        private readonly Button toggleRuleButton = new Button { Text = "Pause / Enable", AutoSize = true, Enabled = false };
        private readonly Button removeRuleButton = new Button { Text = "Remove rule", AutoSize = true, Enabled = false };
        private readonly Button refreshButton = new Button { Text = "Refresh actions", AutoSize = true };
        private readonly Label countLabel = new Label { AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(8, 6, 3, 3) };
        private readonly Label rulesStatus = new Label { AutoSize = true, Dock = DockStyle.Fill, Margin = new Padding(3, 8, 3, 3) };

        // Settings controls
        private readonly CheckBox enforceDefaultCheck = new CheckBox
        {
            Text = "Apply default paywall rule to unlisted actions",
            AutoSize = true
        };
        private readonly ComboBox defaultPointsCombo = new ComboBox
        {
            DropDownStyle = ComboBoxStyle.DropDownList,
            Width = 225,
            AccessibleName = "Default points access tier"
        };
        private readonly ComboBox defaultFreeCombo = new ComboBox
        {
            DropDownStyle = ComboBoxStyle.DropDownList,
            Width = 225,
            AccessibleName = "Default free access tier"
        };
        private readonly Label defaultRuleHint = new Label
        {
            AutoSize = true,
            ForeColor = SystemColors.GrayText
        };
        private readonly CheckBox bypassBroadcasterCheck = new CheckBox
        {
            Text = "Broadcaster bypasses all paywalls (including Always Paid commands; rewards refunded)",
            AutoSize = true
        };
        private readonly CheckBox bypassModeratorsCheck = new CheckBox
        {
            Text = "Moderators bypass all paywalls",
            AutoSize = true
        };
        private readonly CheckBox bypassVipsCheck = new CheckBox
        {
            Text = "VIPs bypass all paywalls",
            AutoSize = true
        };
        private readonly TextBox checkerActionNameBox = new TextBox { Width = 280, AccessibleName = "Helper check action name" };
        private readonly TextBox rewardDeniedBox = new TextBox { Dock = DockStyle.Fill, AccessibleName = "Reward denied message" };
        private readonly TextBox rewardDisabledBox = new TextBox { Dock = DockStyle.Fill, AccessibleName = "Reward disabled message" };
        private readonly TextBox cmdAlwaysPaidBox = new TextBox { Dock = DockStyle.Fill, AccessibleName = "Command always paid message" };
        private readonly TextBox cmdPointsOrSubBox = new TextBox { Dock = DockStyle.Fill, AccessibleName = "Command points or sub message" };
        private readonly TextBox cmdSubOnlyBox = new TextBox { Dock = DockStyle.Fill, AccessibleName = "Command sub only message" };
        private readonly Button saveSettingsButton = new Button { Text = "Save settings", AutoSize = true };
        private readonly Button resetMessagesButton = new Button { Text = "Reset default messages", AutoSize = true };
        private readonly Label settingsStatus = new Label { AutoSize = true, Dock = DockStyle.Fill, Margin = new Padding(3, 8, 3, 3) };

        // State
        private PaywallConfig currentConfig = new PaywallConfig();
        private List<DiscoveredAction> discoveredActions = new List<DiscoveredAction>();
        private ActionCatalogResult lastCatalogResult;
        private bool busy;
        private bool suppressGridSelection;
        private bool suppressFilterEvents;
        private string pendingStatusMessage;

        public ActionPaywallView(ToolContext context)
        {
            this.context = context;
            store = new PaywallStore(PaywallStore.GetDefaultPath(context.DataFolder));

            InitializeCombos();

            var tabs = new TabControl { Dock = DockStyle.Fill };
            var rulesPage = new TabPage("Rules") { Padding = new Padding(10) };
            rulesPage.Controls.Add(BuildRulesPage());

            var settingsPage = new TabPage("Settings & Messages") { Padding = new Padding(10) };
            settingsPage.Controls.Add(BuildSettingsPage());

            tabs.TabPages.Add(rulesPage);
            tabs.TabPages.Add(settingsPage);
            Controls.Add(tabs);

            WireEvents();
        }

        private void InitializeCombos()
        {
            BindTierCombo(pointsTierCombo, PaywallTier.CreatePointsOptions(), PaywallTier.Everyone);
            BindTierCombo(freeTierCombo, PaywallTier.CreateFreeOptions(), PaywallTier.Tier1);
            BindTierCombo(defaultPointsCombo, PaywallTier.CreatePointsOptions(), PaywallTier.Everyone);
            BindTierCombo(defaultFreeCombo, PaywallTier.CreateFreeOptions(), PaywallTier.Tier1);

            showModeCombo.Items.Add("Configured rules");
            showModeCombo.Items.Add("All Streamer.bot actions");
            showModeCombo.Items.Add("Unconfigured actions");
            showModeCombo.SelectedIndex = FilterConfiguredOnly;

            editorGroupFilter.Items.Add(AllGroupsOption);
            editorGroupFilter.SelectedIndex = 0;

            tableGroupFilter.Items.Add(AllGroupsOption);
            tableGroupFilter.SelectedIndex = 0;
        }

        private Control BuildRulesPage()
        {
            var layout = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 5
            };
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            layout.Controls.Add(new Label
            {
                Text = "Manage subscriber & channel point paywalls for your Streamer.bot actions. Changes save immediately.",
                AutoSize = true,
                Margin = new Padding(0, 0, 0, 8)
            }, 0, 0);

            layout.Controls.Add(BuildRuleEditorBox(), 0, 1);
            layout.Controls.Add(BuildFilterBar(), 0, 2);
            layout.Controls.Add(grid, 0, 3);
            layout.Controls.Add(BuildRulesFooter(), 0, 4);

            return layout;
        }

        private Control BuildRuleEditorBox()
        {
            var box = new GroupBox
            {
                Text = "Add or Edit Paywall Rule",
                Dock = DockStyle.Fill,
                AutoSize = true,
                Padding = new Padding(10, 8, 10, 8),
                Margin = new Padding(0, 0, 0, 8)
            };

            var editorLayout = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                AutoSize = true,
                ColumnCount = 1,
                RowCount = 2
            };
            editorLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            editorLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            var topRow = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                AutoSize = true,
                ColumnCount = 5,
                Margin = new Padding(0, 0, 0, 6)
            };
            topRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            topRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            topRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            topRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            topRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

            topRow.Controls.Add(new Label { Text = "Group", AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(0, 4, 6, 0) }, 0, 0);
            editorGroupFilter.Margin = new Padding(0, 0, 12, 0);
            topRow.Controls.Add(editorGroupFilter, 1, 0);
            topRow.Controls.Add(new Label { Text = "Action", AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(0, 4, 6, 0) }, 2, 0);
            actionPicker.Margin = new Padding(0, 0, 12, 0);
            topRow.Controls.Add(actionPicker, 3, 0);
            topRow.Controls.Add(ruleEnabledCheck, 4, 0);

            var bottomRow = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                AutoSize = true,
                WrapContents = true,
                Margin = new Padding(0)
            };
            bottomRow.Controls.Add(new Label { Text = "Points access", AutoSize = true, Margin = new Padding(0, 6, 6, 3) });
            pointsTierCombo.Margin = new Padding(0, 2, 14, 3);
            bottomRow.Controls.Add(pointsTierCombo);

            bottomRow.Controls.Add(new Label { Text = "Free access", AutoSize = true, Margin = new Padding(0, 6, 6, 3) });
            freeTierCombo.Margin = new Padding(0, 2, 14, 3);
            bottomRow.Controls.Add(freeTierCombo);

            saveRuleButton.Margin = new Padding(0, 1, 6, 2);
            clearEditorButton.Margin = new Padding(0, 1, 0, 2);
            bottomRow.Controls.Add(saveRuleButton);
            bottomRow.Controls.Add(clearEditorButton);

            editorLayout.Controls.Add(topRow, 0, 0);
            editorLayout.Controls.Add(bottomRow, 0, 1);
            box.Controls.Add(editorLayout);
            return box;
        }

        private Control BuildFilterBar()
        {
            var bar = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                AutoSize = true,
                WrapContents = true,
                Margin = new Padding(0, 0, 0, 6)
            };
            bar.Controls.Add(new Label { Text = "Search", AutoSize = true, Margin = new Padding(0, 6, 6, 3) });
            searchBox.Margin = new Padding(0, 2, 14, 3);
            bar.Controls.Add(searchBox);

            bar.Controls.Add(new Label { Text = "Show", AutoSize = true, Margin = new Padding(0, 6, 6, 3) });
            showModeCombo.Margin = new Padding(0, 2, 14, 3);
            bar.Controls.Add(showModeCombo);

            bar.Controls.Add(new Label { Text = "Group", AutoSize = true, Margin = new Padding(0, 6, 6, 3) });
            tableGroupFilter.Margin = new Padding(0, 2, 0, 3);
            bar.Controls.Add(tableGroupFilter);

            return bar;
        }

        private Control BuildRulesFooter()
        {
            var footer = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                AutoSize = true,
                ColumnCount = 1,
                RowCount = 2,
                Margin = new Padding(0, 6, 0, 0)
            };
            footer.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            footer.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            var actions = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                AutoSize = true,
                Margin = new Padding(0)
            };
            actions.Controls.Add(toggleRuleButton);
            actions.Controls.Add(removeRuleButton);
            actions.Controls.Add(refreshButton);
            actions.Controls.Add(countLabel);

            rulesStatus.Text = "Loading...";
            footer.Controls.Add(actions, 0, 0);
            footer.Controls.Add(rulesStatus, 0, 1);
            return footer;
        }

        private Control BuildSettingsPage()
        {
            var outer = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 2
            };
            outer.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            outer.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            var scroll = new Panel
            {
                Dock = DockStyle.Fill,
                AutoScroll = true
            };

            var stack = new TableLayoutPanel
            {
                Dock = DockStyle.Top,
                AutoSize = true,
                ColumnCount = 1,
                RowCount = 3,
                Padding = new Padding(0, 0, 12, 0)
            };
            stack.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            stack.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            stack.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            // 1. Default rule group
            var defaultGroup = new GroupBox
            {
                Text = "Default Behavior (Unlisted Actions)",
                Dock = DockStyle.Fill,
                AutoSize = true,
                Padding = new Padding(10, 8, 10, 8),
                Margin = new Padding(0, 0, 0, 10)
            };
            var defaultLayout = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                AutoSize = true,
                ColumnCount = 1,
                RowCount = 3
            };
            defaultLayout.Controls.Add(enforceDefaultCheck, 0, 0);

            var defaultTierRow = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, Margin = new Padding(0, 4, 0, 2) };
            defaultTierRow.Controls.Add(new Label { Text = "Default Points access", AutoSize = true, Margin = new Padding(0, 6, 6, 3) });
            defaultPointsCombo.Margin = new Padding(0, 2, 16, 3);
            defaultTierRow.Controls.Add(defaultPointsCombo);
            defaultTierRow.Controls.Add(new Label { Text = "Default Free access", AutoSize = true, Margin = new Padding(0, 6, 6, 3) });
            defaultFreeCombo.Margin = new Padding(0, 2, 0, 3);
            defaultTierRow.Controls.Add(defaultFreeCombo);
            defaultLayout.Controls.Add(defaultTierRow, 0, 1);

            defaultRuleHint.Margin = new Padding(2, 2, 0, 0);
            defaultLayout.Controls.Add(defaultRuleHint, 0, 2);
            defaultGroup.Controls.Add(defaultLayout);
            stack.Controls.Add(defaultGroup, 0, 0);

            // 2. Role bypasses & wiring group
            var bypassGroup = new GroupBox
            {
                Text = "Role Bypasses & Wiring Detection",
                Dock = DockStyle.Fill,
                AutoSize = true,
                Padding = new Padding(10, 8, 10, 8),
                Margin = new Padding(0, 0, 0, 10)
            };
            var bypassLayout = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                AutoSize = true,
                ColumnCount = 1,
                RowCount = 5
            };
            bypassLayout.Controls.Add(bypassBroadcasterCheck, 0, 0);
            bypassLayout.Controls.Add(bypassModeratorsCheck, 0, 1);
            bypassLayout.Controls.Add(bypassVipsCheck, 0, 2);

            var checkerRow = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, Margin = new Padding(0, 6, 0, 0) };
            checkerRow.Controls.Add(new Label { Text = "Shared check action name", AutoSize = true, Margin = new Padding(0, 6, 6, 3) });
            checkerActionNameBox.Margin = new Padding(0, 2, 0, 3);
            checkerRow.Controls.Add(checkerActionNameBox);
            bypassLayout.Controls.Add(checkerRow, 0, 3);

            bypassLayout.Controls.Add(new Label
            {
                Text = "Optional: Name of a wrapper action (such as 'Soundboard Permission Check') used for Wired detection and reward title fallback.",
                AutoSize = true,
                ForeColor = SystemColors.GrayText,
                Margin = new Padding(2, 2, 0, 0)
            }, 0, 4);
            bypassGroup.Controls.Add(bypassLayout);
            stack.Controls.Add(bypassGroup, 0, 1);

            // 3. Chat denial messages group
            var msgGroup = new GroupBox
            {
                Text = "Chat Denial Messages",
                Dock = DockStyle.Fill,
                AutoSize = true,
                Padding = new Padding(10, 8, 10, 8),
                Margin = new Padding(0, 0, 0, 6)
            };
            var msgLayout = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                AutoSize = true,
                ColumnCount = 2,
                RowCount = 6
            };
            msgLayout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            msgLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));

            var hint = new Label
            {
                Text = "Placeholders: {user}, {action}, {tier}, {pointsTier}, {freeTier}. Leave a field empty to deny without sending a chat message.",
                AutoSize = true,
                ForeColor = SystemColors.GrayText,
                Margin = new Padding(0, 0, 0, 8)
            };
            msgLayout.Controls.Add(hint, 0, 0);
            msgLayout.SetColumnSpan(hint, 2);

            AddMessageRow(msgLayout, 1, "Reward denied (tier too low)", rewardDeniedBox);
            AddMessageRow(msgLayout, 2, "Reward disabled (points blocked)", rewardDisabledBox);
            AddMessageRow(msgLayout, 3, "Command denied (always paid)", cmdAlwaysPaidBox);
            AddMessageRow(msgLayout, 4, "Command denied (points or sub)", cmdPointsOrSubBox);
            AddMessageRow(msgLayout, 5, "Command denied (sub only)", cmdSubOnlyBox);

            msgGroup.Controls.Add(msgLayout);
            stack.Controls.Add(msgGroup, 0, 2);

            scroll.Controls.Add(stack);
            outer.Controls.Add(scroll, 0, 0);

            var settingsFooter = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                AutoSize = true,
                ColumnCount = 1,
                RowCount = 2,
                Margin = new Padding(0, 8, 0, 0)
            };
            var btnRow = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, Margin = new Padding(0) };
            btnRow.Controls.Add(saveSettingsButton);
            btnRow.Controls.Add(resetMessagesButton);
            settingsFooter.Controls.Add(btnRow, 0, 0);
            settingsFooter.Controls.Add(settingsStatus, 0, 1);

            outer.Controls.Add(settingsFooter, 0, 1);
            return outer;
        }

        private static void AddMessageRow(TableLayoutPanel layout, int row, string labelText, TextBox textBox)
        {
            layout.Controls.Add(new Label
            {
                Text = labelText,
                AutoSize = true,
                Anchor = AnchorStyles.Left,
                Margin = new Padding(0, 5, 10, 4)
            }, 0, row);
            textBox.Margin = new Padding(0, 2, 0, 4);
            layout.Controls.Add(textBox, 1, row);
        }

        private void WireEvents()
        {
            Load += async (sender, e) => await RunRulesOperationAsync(() => ReloadAllAsync(), "Loading rules and Streamer.bot actions...");
            refreshButton.Click += async (sender, e) => await RunRulesOperationAsync(() => ReloadAllAsync(), "Refreshing...");

            editorGroupFilter.SelectedIndexChanged += (sender, e) =>
            {
                if (!suppressFilterEvents)
                    PopulateActionPicker(actionPicker.Text);
            };

            searchBox.TextChanged += (sender, e) => RenderGrid();
            showModeCombo.SelectedIndexChanged += (sender, e) =>
            {
                if (!suppressFilterEvents) RenderGrid();
            };
            tableGroupFilter.SelectedIndexChanged += (sender, e) =>
            {
                if (!suppressFilterEvents) RenderGrid();
            };

            saveRuleButton.Click += async (sender, e) => await SaveRuleAsync();
            clearEditorButton.Click += (sender, e) => ClearEditor();
            actionPicker.SelectionChangeCommitted += (sender, e) =>
            {
                var chosen = actionPicker.SelectedItem as string;
                if (string.IsNullOrWhiteSpace(chosen)) return;
                var discovered = FindDiscoveredAction(chosen);
                var existing = FindRuleForAction(chosen, discovered != null ? discovered.Id : "");
                if (existing != null)
                {
                    SelectTier(pointsTierCombo, existing.MinPointsTier);
                    SelectTier(freeTierCombo, existing.MinFreeTier);
                    ruleEnabledCheck.Checked = existing.Enabled;
                }
            };
            actionPicker.KeyDown += async (sender, e) =>
            {
                if (e.KeyCode != Keys.Enter) return;
                e.SuppressKeyPress = true;
                if (!busy) await SaveRuleAsync();
            };

            grid.SelectionChanged += (sender, e) =>
            {
                if (suppressGridSelection) return;
                SyncSelectionToEditor();
            };
            grid.CellDoubleClick += (sender, e) =>
            {
                if (e.RowIndex < 0) return;
                SyncSelectionToEditor();
                pointsTierCombo.Focus();
            };
            grid.CellFormatting += OnGridCellFormatting;

            toggleRuleButton.Click += async (sender, e) => await ToggleSelectedRuleAsync();
            removeRuleButton.Click += async (sender, e) => await RemoveSelectedRuleAsync();

            enforceDefaultCheck.CheckedChanged += (sender, e) => UpdateDefaultRuleControls();
            defaultPointsCombo.SelectedIndexChanged += (sender, e) => UpdateDefaultRuleControls();
            defaultFreeCombo.SelectedIndexChanged += (sender, e) => UpdateDefaultRuleControls();

            saveSettingsButton.Click += async (sender, e) => await SaveSettingsAsync();
            resetMessagesButton.Click += (sender, e) => ResetDefaultMessages();
        }

        private async Task ReloadAllAsync()
        {
            var loaded = await Task.Run(() =>
            {
                var config = store.Load();
                var catalog = ActionCatalogReader.Load(
                    context.DataFolder,
                    context.GetActions,
                    config.Settings.CheckerActionName);
                return new Tuple<PaywallConfig, ActionCatalogResult>(config, catalog);
            });

            if (IsDisposed) return;

            currentConfig = loaded.Item1;
            lastCatalogResult = loaded.Item2;
            discoveredActions = lastCatalogResult.Actions;

            PopulateGroupFilters();
            PopulateActionPicker(actionPicker.Text);
            PopulateSettingsControls(currentConfig.Settings);
            RenderGrid();

            int ruleCount = currentConfig.Rules.Count;
            int actionCount = discoveredActions.Count;
            countLabel.Text = ruleCount + (ruleCount == 1 ? " rule" : " rules") +
                " · " + actionCount + (actionCount == 1 ? " action found" : " actions found");

            if (!string.IsNullOrWhiteSpace(lastCatalogResult.Warning))
            {
                pendingStatusMessage = lastCatalogResult.Warning;
            }
            else if (actionCount == 0)
            {
                pendingStatusMessage = "No Streamer.bot actions detected automatically. You can still type action names above.";
            }
            else if (ruleCount == 0)
            {
                pendingStatusMessage = "No paywall rules yet. Pick an action above or switch 'Show' to 'All Streamer.bot actions' to add one.";
            }
            else
            {
                pendingStatusMessage = "Rules and actions are up to date.";
            }
        }

        private void PopulateGroupFilters()
        {
            suppressFilterEvents = true;
            try
            {
                string prevEditorGroup = editorGroupFilter.SelectedItem as string ?? AllGroupsOption;
                string prevTableGroup = tableGroupFilter.SelectedItem as string ?? AllGroupsOption;

                var groups = discoveredActions
                    .Select(a => a.Group)
                    .Where(g => !string.IsNullOrWhiteSpace(g))
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .OrderBy(g => g, StringComparer.OrdinalIgnoreCase)
                    .ToList();

                bool hasUngrouped = discoveredActions.Any(a => string.IsNullOrWhiteSpace(a.Group));

                FillGroupCombo(editorGroupFilter, groups, hasUngrouped, prevEditorGroup);
                FillGroupCombo(tableGroupFilter, groups, hasUngrouped, prevTableGroup);
            }
            finally
            {
                suppressFilterEvents = false;
            }
        }

        private static void FillGroupCombo(ComboBox combo, List<string> groups, bool hasUngrouped, string previous)
        {
            combo.BeginUpdate();
            combo.Items.Clear();
            combo.Items.Add(AllGroupsOption);
            if (hasUngrouped)
                combo.Items.Add(UngroupedOption);
            foreach (var g in groups)
                combo.Items.Add(g);

            int idx = combo.Items.IndexOf(previous);
            combo.SelectedIndex = idx >= 0 ? idx : 0;
            combo.EndUpdate();
        }

        private void PopulateActionPicker(string preserveText)
        {
            string selectedGroup = editorGroupFilter.SelectedItem as string ?? AllGroupsOption;
            var names = discoveredActions
                .Where(a => MatchesGroup(a.Group, selectedGroup))
                .Select(a => a.Name)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(n => n, StringComparer.OrdinalIgnoreCase)
                .ToList();

            actionPicker.BeginUpdate();
            actionPicker.Items.Clear();
            foreach (var name in names)
                actionPicker.Items.Add(name);
            actionPicker.EndUpdate();

            actionPicker.Text = preserveText ?? "";
        }

        private void RenderGrid()
        {
            string previousSelectedAction = GetSelectedActionName();

            var table = new DataTable();
            table.Columns.Add("Action", typeof(string));
            table.Columns.Add("Group", typeof(string));
            table.Columns.Add("Triggers", typeof(string));
            table.Columns.Add("Wired", typeof(string));
            table.Columns.Add("Points Access", typeof(string));
            table.Columns.Add("Free Access", typeof(string));
            table.Columns.Add("Rule Summary", typeof(string));
            table.Columns.Add("Active", typeof(string));

            var discoveredById = new Dictionary<string, DiscoveredAction>(StringComparer.OrdinalIgnoreCase);
            var discoveredByName = new Dictionary<string, DiscoveredAction>(StringComparer.OrdinalIgnoreCase);
            foreach (var action in discoveredActions)
            {
                if (!string.IsNullOrWhiteSpace(action.Id) && !discoveredById.ContainsKey(action.Id))
                    discoveredById[action.Id] = action;
                if (!string.IsNullOrWhiteSpace(action.Name) && !discoveredByName.ContainsKey(action.Name))
                    discoveredByName[action.Name] = action;
            }

            var rulesById = new Dictionary<string, PaywallRule>(StringComparer.OrdinalIgnoreCase);
            var rulesByName = new Dictionary<string, PaywallRule>(StringComparer.OrdinalIgnoreCase);
            foreach (var rule in currentConfig.Rules)
            {
                if (!string.IsNullOrWhiteSpace(rule.ActionId) && !rulesById.ContainsKey(rule.ActionId))
                    rulesById[rule.ActionId] = rule;
                if (!string.IsNullOrWhiteSpace(rule.ActionName) && !rulesByName.ContainsKey(rule.ActionName))
                    rulesByName[rule.ActionName] = rule;
            }

            int mode = showModeCombo.SelectedIndex;
            string groupFilter = tableGroupFilter.SelectedItem as string ?? AllGroupsOption;
            string query = searchBox.Text.Trim();

            var rows = new List<Tuple<string, DiscoveredAction, PaywallRule>>();
            var addedNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            if (mode == FilterConfiguredOnly || mode == FilterAllActions)
            {
                foreach (var rule in currentConfig.Rules)
                {
                    DiscoveredAction discovered = null;
                    if (!string.IsNullOrWhiteSpace(rule.ActionId))
                        discoveredById.TryGetValue(rule.ActionId, out discovered);
                    if (discovered == null)
                        discoveredByName.TryGetValue(rule.ActionName, out discovered);

                    string displayName = discovered != null ? discovered.Name : rule.ActionName;
                    addedNames.Add(displayName);
                    addedNames.Add(rule.ActionName);
                    rows.Add(new Tuple<string, DiscoveredAction, PaywallRule>(displayName, discovered, rule));
                }
            }

            if (mode == FilterAllActions || mode == FilterUnconfiguredOnly)
            {
                foreach (var action in discoveredActions)
                {
                    if (addedNames.Contains(action.Name))
                        continue;

                    PaywallRule rule = null;
                    if (!string.IsNullOrWhiteSpace(action.Id))
                        rulesById.TryGetValue(action.Id, out rule);
                    if (rule == null)
                        rulesByName.TryGetValue(action.Name, out rule);

                    if (mode == FilterUnconfiguredOnly && rule != null)
                        continue;

                    addedNames.Add(action.Name);
                    rows.Add(new Tuple<string, DiscoveredAction, PaywallRule>(action.Name, action, rule));
                }
            }

            var ordered = rows
                .OrderBy(r => r.Item2 != null ? r.Item2.Group : "", StringComparer.OrdinalIgnoreCase)
                .ThenBy(r => r.Item1, StringComparer.OrdinalIgnoreCase);

            foreach (var item in ordered)
            {
                string actionName = item.Item1;
                var discovered = item.Item2;
                var rule = item.Item3;

                string group = discovered != null ? discovered.Group : "";
                if (!MatchesGroup(group, groupFilter))
                    continue;

                string triggers = discovered != null ? discovered.TriggersLabel : "—";
                string wired = discovered != null ? discovered.WiringLabel : "Unknown";
                string pointsCol = rule != null ? PaywallTier.FormatShortPoints(rule.MinPointsTier) : "—";
                string freeCol = rule != null ? PaywallTier.FormatShortFree(rule.MinFreeTier) : "—";
                string summaryCol = rule != null
                    ? PaywallTier.DescribeRule(rule.MinPointsTier, rule.MinFreeTier)
                    : (currentConfig.Settings.EnforceDefaultRule
                        ? "Default: " + PaywallTier.DescribeRule(currentConfig.Settings.DefaultMinPointsTier, currentConfig.Settings.DefaultMinFreeTier)
                        : "No rule (allowed)");
                string activeCol = rule != null ? (rule.Enabled ? "Yes" : "Paused") : "—";

                if (!string.IsNullOrEmpty(query) &&
                    actionName.IndexOf(query, StringComparison.OrdinalIgnoreCase) < 0 &&
                    group.IndexOf(query, StringComparison.OrdinalIgnoreCase) < 0 &&
                    summaryCol.IndexOf(query, StringComparison.OrdinalIgnoreCase) < 0 &&
                    wired.IndexOf(query, StringComparison.OrdinalIgnoreCase) < 0)
                {
                    continue;
                }

                table.Rows.Add(
                    actionName,
                    string.IsNullOrWhiteSpace(group) ? "—" : group,
                    triggers,
                    wired,
                    pointsCol,
                    freeCol,
                    summaryCol,
                    activeCol);
            }

            suppressGridSelection = true;
            try
            {
                var oldTable = grid.DataSource as DataTable;
                grid.DataSource = table;
                if (oldTable != null) oldTable.Dispose();

                if (grid.Columns["Rule Summary"] != null)
                    grid.Columns["Rule Summary"].AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;

                grid.ClearSelection();
                if (!string.IsNullOrEmpty(previousSelectedAction))
                {
                    foreach (DataGridViewRow row in grid.Rows)
                    {
                        var name = row.Cells["Action"].Value as string;
                        if (string.Equals(name, previousSelectedAction, StringComparison.OrdinalIgnoreCase))
                        {
                            row.Selected = true;
                            break;
                        }
                    }
                }
            }
            finally
            {
                suppressGridSelection = false;
            }

            UpdateRowActionButtons();
        }

        private void OnGridCellFormatting(object sender, DataGridViewCellFormattingEventArgs e)
        {
            if (e.RowIndex < 0 || e.ColumnIndex < 0 || e.Value == null)
                return;

            string columnName = grid.Columns[e.ColumnIndex].Name;
            string text = e.Value.ToString();

            if (columnName == "Wired")
            {
                if (text.StartsWith("Wired", StringComparison.OrdinalIgnoreCase))
                    e.CellStyle.ForeColor = Color.DarkGreen;
                else if (text == "Not wired")
                    e.CellStyle.ForeColor = Color.Firebrick;
                else if (text == "Checker Action")
                    e.CellStyle.ForeColor = Color.DarkGoldenrod;
                else
                    e.CellStyle.ForeColor = SystemColors.GrayText;
            }
            else if (columnName == "Active")
            {
                if (text == "Paused")
                    e.CellStyle.ForeColor = Color.DarkGoldenrod;
                else if (text == "Yes")
                    e.CellStyle.ForeColor = Color.DarkGreen;
                else
                    e.CellStyle.ForeColor = SystemColors.GrayText;
            }
        }

        private void SyncSelectionToEditor()
        {
            UpdateRowActionButtons();

            string actionName = GetSelectedActionName();
            if (string.IsNullOrWhiteSpace(actionName))
                return;

            var discovered = FindDiscoveredAction(actionName);
            var rule = FindRuleForAction(actionName, discovered != null ? discovered.Id : "");

            actionPicker.Text = actionName;
            if (rule != null)
            {
                SelectTier(pointsTierCombo, rule.MinPointsTier);
                SelectTier(freeTierCombo, rule.MinFreeTier);
                ruleEnabledCheck.Checked = rule.Enabled;
            }
            else
            {
                SelectTier(pointsTierCombo, currentConfig.Settings.DefaultMinPointsTier);
                SelectTier(freeTierCombo, currentConfig.Settings.DefaultMinFreeTier);
                ruleEnabledCheck.Checked = true;
            }
        }

        private void UpdateRowActionButtons()
        {
            string selected = GetSelectedActionName();
            var discovered = FindDiscoveredAction(selected);
            var rule = FindRuleForAction(selected, discovered != null ? discovered.Id : "");

            bool hasRule = !busy && rule != null;
            toggleRuleButton.Enabled = hasRule;
            removeRuleButton.Enabled = hasRule;
            if (rule != null)
                toggleRuleButton.Text = rule.Enabled ? "Pause rule" : "Enable rule";
            else
                toggleRuleButton.Text = "Pause / Enable";
        }

        private async Task SaveRuleAsync()
        {
            string actionName = (actionPicker.Text ?? "").Trim();
            int minPoints = GetSelectedTier(pointsTierCombo, PaywallTier.Everyone);
            int minFree = GetSelectedTier(freeTierCombo, PaywallTier.Tier1);
            bool enabled = ruleEnabledCheck.Checked;

            await RunRulesOperationAsync(async () =>
            {
                if (string.IsNullOrWhiteSpace(actionName))
                    throw new InvalidOperationException("Select or enter a Streamer.bot action name.");

                var discovered = FindDiscoveredAction(actionName);
                var rule = new PaywallRule
                {
                    ActionName = discovered != null ? discovered.Name : actionName,
                    ActionId = discovered != null ? discovered.Id : "",
                    MinPointsTier = minPoints,
                    MinFreeTier = minFree,
                    Enabled = enabled
                };

                bool updated = await Task.Run(() => store.UpsertRule(rule));
                await ReloadAllAsync();
                pendingStatusMessage = (updated ? "Updated rule for " : "Added paywall rule for ") + rule.ActionName + ".";
            }, "Saving rule...");
        }

        private async Task ToggleSelectedRuleAsync()
        {
            string actionName = GetSelectedActionName();
            if (string.IsNullOrWhiteSpace(actionName)) return;

            var discovered = FindDiscoveredAction(actionName);
            var rule = FindRuleForAction(actionName, discovered != null ? discovered.Id : "");
            if (rule == null) return;

            bool nextState = !rule.Enabled;
            await RunRulesOperationAsync(async () =>
            {
                await Task.Run(() => store.SetRuleEnabled(rule.ActionName, rule.ActionId, nextState));
                await ReloadAllAsync();
                pendingStatusMessage = (nextState ? "Enabled" : "Paused") + " paywall rule for " + rule.ActionName + ".";
            }, nextState ? "Enabling rule..." : "Pausing rule...");
        }

        private async Task RemoveSelectedRuleAsync()
        {
            string actionName = GetSelectedActionName();
            if (string.IsNullOrWhiteSpace(actionName)) return;

            var discovered = FindDiscoveredAction(actionName);
            var rule = FindRuleForAction(actionName, discovered != null ? discovered.Id : "");
            if (rule == null) return;

            if (MessageBox.Show(
                this,
                "Remove paywall rule for \"" + rule.ActionName + "\"?",
                "Remove paywall rule",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Question) != DialogResult.Yes)
            {
                return;
            }

            await RunRulesOperationAsync(async () =>
            {
                bool removed = await Task.Run(() => store.RemoveRule(rule.ActionName, rule.ActionId));
                await ReloadAllAsync();
                pendingStatusMessage = removed
                    ? "Removed paywall rule for " + rule.ActionName + "."
                    : "Rule was already removed.";
            }, "Removing rule...");
        }

        private void ClearEditor()
        {
            actionPicker.Text = "";
            SelectTier(pointsTierCombo, PaywallTier.Everyone);
            SelectTier(freeTierCombo, PaywallTier.Tier1);
            ruleEnabledCheck.Checked = true;
            grid.ClearSelection();
            UpdateRowActionButtons();
            actionPicker.Focus();
        }

        private void PopulateSettingsControls(PaywallSettings settings)
        {
            enforceDefaultCheck.Checked = settings.EnforceDefaultRule;
            SelectTier(defaultPointsCombo, settings.DefaultMinPointsTier);
            SelectTier(defaultFreeCombo, settings.DefaultMinFreeTier);
            bypassBroadcasterCheck.Checked = settings.BypassBroadcaster;
            bypassModeratorsCheck.Checked = settings.BypassModerators;
            bypassVipsCheck.Checked = settings.BypassVips;
            checkerActionNameBox.Text = settings.CheckerActionName ?? "";
            rewardDeniedBox.Text = settings.RewardDeniedMessage ?? "";
            rewardDisabledBox.Text = settings.RewardDisabledMessage ?? "";
            cmdAlwaysPaidBox.Text = settings.CommandAlwaysPaidMessage ?? "";
            cmdPointsOrSubBox.Text = settings.CommandPointsOrSubMessage ?? "";
            cmdSubOnlyBox.Text = settings.CommandSubOnlyMessage ?? "";
            UpdateDefaultRuleControls();
        }

        private void UpdateDefaultRuleControls()
        {
            bool enforce = enforceDefaultCheck.Checked;
            defaultPointsCombo.Enabled = enforce && !busy;
            defaultFreeCombo.Enabled = enforce && !busy;

            if (enforce)
            {
                int pts = GetSelectedTier(defaultPointsCombo, PaywallTier.Everyone);
                int free = GetSelectedTier(defaultFreeCombo, PaywallTier.Tier1);
                defaultRuleHint.Text = "Unlisted actions will enforce: " + PaywallTier.DescribeRule(pts, free) + ".";
            }
            else
            {
                defaultRuleHint.Text = "Unlisted actions run normally without paywall checks.";
            }
        }

        private void ResetDefaultMessages()
        {
            rewardDeniedBox.Text = PaywallSettings.DefaultRewardDeniedMessage;
            rewardDisabledBox.Text = PaywallSettings.DefaultRewardDisabledMessage;
            cmdAlwaysPaidBox.Text = PaywallSettings.DefaultCommandAlwaysPaidMessage;
            cmdPointsOrSubBox.Text = PaywallSettings.DefaultCommandPointsOrSubMessage;
            cmdSubOnlyBox.Text = PaywallSettings.DefaultCommandSubOnlyMessage;
            settingsStatus.ForeColor = SystemColors.ControlText;
            settingsStatus.Text = "Default message templates restored. Click Save settings to apply.";
        }

        private async Task SaveSettingsAsync()
        {
            var nextSettings = new PaywallSettings
            {
                EnforceDefaultRule = enforceDefaultCheck.Checked,
                DefaultMinPointsTier = GetSelectedTier(defaultPointsCombo, PaywallTier.Everyone),
                DefaultMinFreeTier = GetSelectedTier(defaultFreeCombo, PaywallTier.Tier1),
                BypassBroadcaster = bypassBroadcasterCheck.Checked,
                BypassModerators = bypassModeratorsCheck.Checked,
                BypassVips = bypassVipsCheck.Checked,
                CheckerActionName = (checkerActionNameBox.Text ?? "").Trim(),
                RewardDeniedMessage = (rewardDeniedBox.Text ?? "").Trim(),
                RewardDisabledMessage = (rewardDisabledBox.Text ?? "").Trim(),
                CommandAlwaysPaidMessage = (cmdAlwaysPaidBox.Text ?? "").Trim(),
                CommandPointsOrSubMessage = (cmdPointsOrSubBox.Text ?? "").Trim(),
                CommandSubOnlyMessage = (cmdSubOnlyBox.Text ?? "").Trim()
            };

            if (busy || IsDisposed) return;
            busy = true;
            SetBusyControls(false);
            settingsStatus.ForeColor = SystemColors.ControlText;
            settingsStatus.Text = "Saving settings...";
            try
            {
                await Task.Run(() => store.SaveSettings(nextSettings));
                await ReloadAllAsync();
                if (!IsDisposed)
                {
                    settingsStatus.ForeColor = SystemColors.ControlText;
                    settingsStatus.Text = "Settings saved.";
                    rulesStatus.ForeColor = SystemColors.ControlText;
                    rulesStatus.Text = "Settings updated.";
                }
            }
            catch (Exception ex)
            {
                context.LogError(ex.ToString());
                if (!IsDisposed)
                {
                    settingsStatus.ForeColor = Color.Firebrick;
                    settingsStatus.Text = ex.Message;
                }
            }
            finally
            {
                busy = false;
                if (!IsDisposed) SetBusyControls(true);
            }
        }

        private async Task RunRulesOperationAsync(Func<Task> operation, string message)
        {
            if (busy || IsDisposed) return;
            busy = true;
            SetBusyControls(false);
            rulesStatus.ForeColor = SystemColors.ControlText;
            rulesStatus.Text = message;
            pendingStatusMessage = "Done.";
            try
            {
                await operation();
                if (!IsDisposed)
                {
                    rulesStatus.ForeColor = SystemColors.ControlText;
                    rulesStatus.Text = pendingStatusMessage;
                }
            }
            catch (Exception ex)
            {
                context.LogError(ex.ToString());
                if (!IsDisposed)
                {
                    rulesStatus.ForeColor = Color.Firebrick;
                    rulesStatus.Text = ex.Message;
                }
            }
            finally
            {
                busy = false;
                if (!IsDisposed) SetBusyControls(true);
            }
        }

        private void SetBusyControls(bool enabled)
        {
            editorGroupFilter.Enabled = enabled;
            actionPicker.Enabled = enabled;
            ruleEnabledCheck.Enabled = enabled;
            pointsTierCombo.Enabled = enabled;
            freeTierCombo.Enabled = enabled;
            saveRuleButton.Enabled = enabled;
            clearEditorButton.Enabled = enabled;
            refreshButton.Enabled = enabled;
            saveSettingsButton.Enabled = enabled;
            resetMessagesButton.Enabled = enabled;
            enforceDefaultCheck.Enabled = enabled;
            bypassBroadcasterCheck.Enabled = enabled;
            bypassModeratorsCheck.Enabled = enabled;
            bypassVipsCheck.Enabled = enabled;
            checkerActionNameBox.Enabled = enabled;
            rewardDeniedBox.Enabled = enabled;
            rewardDisabledBox.Enabled = enabled;
            cmdAlwaysPaidBox.Enabled = enabled;
            cmdPointsOrSubBox.Enabled = enabled;
            cmdSubOnlyBox.Enabled = enabled;
            UpdateDefaultRuleControls();
            UpdateRowActionButtons();
        }

        private string GetSelectedActionName()
        {
            if (grid.SelectedRows.Count != 1)
                return "";
            var cell = grid.SelectedRows[0].Cells["Action"];
            return cell != null && cell.Value != null ? cell.Value.ToString() : "";
        }

        private DiscoveredAction FindDiscoveredAction(string actionName)
        {
            if (string.IsNullOrWhiteSpace(actionName))
                return null;
            return discoveredActions.FirstOrDefault(a =>
                string.Equals(a.Name, actionName.Trim(), StringComparison.OrdinalIgnoreCase));
        }

        private PaywallRule FindRuleForAction(string actionName, string actionId)
        {
            if (string.IsNullOrWhiteSpace(actionName) && string.IsNullOrWhiteSpace(actionId))
                return null;
            return currentConfig.FindRule(actionId, actionName, "");
        }

        private static bool MatchesGroup(string actionGroup, string filter)
        {
            if (string.IsNullOrEmpty(filter) || filter == AllGroupsOption)
                return true;
            if (filter == UngroupedOption)
                return string.IsNullOrWhiteSpace(actionGroup);
            return string.Equals(actionGroup ?? "", filter, StringComparison.OrdinalIgnoreCase);
        }

        private static void BindTierCombo(ComboBox combo, IList<TierOption> options, int defaultValue)
        {
            combo.BeginUpdate();
            combo.Items.Clear();
            foreach (var option in options)
                combo.Items.Add(option);
            SelectTier(combo, defaultValue);
            combo.EndUpdate();
        }

        private static void SelectTier(ComboBox combo, int value)
        {
            for (int i = 0; i < combo.Items.Count; i++)
            {
                var option = combo.Items[i] as TierOption;
                if (option != null && option.Value == value)
                {
                    combo.SelectedIndex = i;
                    return;
                }
            }
            if (combo.Items.Count > 0)
                combo.SelectedIndex = 0;
        }

        private static int GetSelectedTier(ComboBox combo, int fallback)
        {
            var option = combo.SelectedItem as TierOption;
            return option != null ? option.Value : fallback;
        }
    }
}
