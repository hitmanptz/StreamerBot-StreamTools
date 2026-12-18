using System;
using System.Collections.Generic;
using System.Data;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;
using StreamTools.Core;

namespace StreamTools.Modules.EarningsTracker
{
    public sealed class EarningsTrackerView : UserControl
    {
        private const string CurrentMonthSentinel = "__CURRENT__";
        private const string AllTimeSentinel = "__ALL__";

        private const string PlatformFilterAll = "All Platforms";
        private const string PlatformFilterUnmatched = "Unmatched Donations";

        private sealed class MonthFilterOption
        {
            public string Value { get; set; }
            public string Label { get; set; }
            public override string ToString() => Label;
        }

        private sealed class AliasListItem
        {
            public string AliasKey { get; set; }
            public string TargetName { get; set; }
            public override string ToString() => AliasKey + "  →  " + TargetName;
        }

        private readonly ToolContext context;
        private readonly EarningsStore store;

        // Overview controls
        private readonly Label summaryViewersValue = new Label { AutoSize = true, Font = new Font("Segoe UI", 10F, FontStyle.Bold) };
        private readonly Label summarySubsValue = new Label { AutoSize = true, Font = new Font("Segoe UI", 10F, FontStyle.Bold) };
        private readonly Label summaryGiftedValue = new Label { AutoSize = true, Font = new Font("Segoe UI", 10F, FontStyle.Bold) };
        private readonly Label summaryBitsValue = new Label { AutoSize = true, Font = new Font("Segoe UI", 10F, FontStyle.Bold) };
        private readonly Label summaryDonationsValue = new Label { AutoSize = true, Font = new Font("Segoe UI", 10F, FontStyle.Bold) };

        private readonly ComboBox monthFilterCombo = new ComboBox
        {
            DropDownStyle = ComboBoxStyle.DropDownList,
            Width = 195,
            AccessibleName = "Filter by month"
        };
        private readonly ComboBox platformFilterCombo = new ComboBox
        {
            DropDownStyle = ComboBoxStyle.DropDownList,
            Width = 175,
            AccessibleName = "Filter by platform"
        };
        private readonly TextBox searchBox = new TextBox
        {
            Width = 190,
            AccessibleName = "Find viewer"
        };
        private readonly Button refreshButton = new Button { Text = "Refresh", AutoSize = true };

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

        private readonly Button detailsButton = new Button { Text = "View Details", AutoSize = true, Enabled = false };
        private readonly Button mergeButton = new Button { Text = "Merge Viewer...", AutoSize = true, Enabled = false };
        private readonly Button manualEntryButton = new Button { Text = "Add Manual Entry...", AutoSize = true };
        private readonly Button deleteEntryButton = new Button { Text = "Delete Entry", AutoSize = true, Enabled = false };
        private readonly Button exportCsvButton = new Button { Text = "Export CSV", AutoSize = true };
        private readonly Label overviewStatus = new Label { AutoSize = true, Dock = DockStyle.Fill, Margin = new Padding(3, 8, 3, 3) };

        // Settings controls
        private readonly CheckBox ignoreTestsCheck = new CheckBox
        {
            Text = "Ignore Streamer.bot test events (isTest = true)",
            AutoSize = true
        };
        private readonly CheckBox ignoreGiftBombSubsCheck = new CheckBox
        {
            Text = "Skip individual Twitch Gift Sub events marked fromGiftBomb (prevents double-counting when Gift Bomb is connected)",
            AutoSize = true
        };
        private readonly ListBox aliasesList = new ListBox
        {
            Height = 140,
            Dock = DockStyle.Fill,
            AccessibleName = "Saved viewer aliases"
        };
        private readonly Button removeAliasButton = new Button { Text = "Remove Selected Alias", AutoSize = true, Enabled = false };
        private readonly Button saveSettingsButton = new Button { Text = "Save Settings", AutoSize = true };
        private readonly Label settingsStatus = new Label { AutoSize = true, Dock = DockStyle.Fill, Margin = new Padding(3, 8, 3, 3) };

        // State
        private EarningsData currentData = new EarningsData();
        private List<ViewerEarningEntry> activeMonthEntries = new List<ViewerEarningEntry>();
        private List<ViewerEarningEntry> visibleEntries = new List<ViewerEarningEntry>();
        private string selectedMonthValue = CurrentMonthSentinel;
        private bool suppressFilterEvents;
        private bool busy;

        public EarningsTrackerView(ToolContext context)
        {
            this.context = context;
            this.store = new EarningsStore(EarningsStore.GetDefaultPath(context.DataFolder));

            InitializePlatformFilter();

            var tabs = new TabControl { Dock = DockStyle.Fill };
            var overviewPage = new TabPage("Monthly Tracker") { Padding = new Padding(10) };
            var settingsPage = new TabPage("Settings") { Padding = new Padding(10) };

            overviewPage.Controls.Add(BuildOverviewLayout());
            settingsPage.Controls.Add(BuildSettingsLayout());

            tabs.TabPages.Add(overviewPage);
            tabs.TabPages.Add(settingsPage);
            Controls.Add(tabs);

            WireEvents();
            Load += async (s, e) => await ReloadAsync();
        }

        private void InitializePlatformFilter()
        {
            platformFilterCombo.Items.AddRange(new object[]
            {
                PlatformFilterAll,
                EarningsPlatform.Twitch,
                EarningsPlatform.Kick,
                EarningsPlatform.YouTube,
                EarningsPlatform.Streamlabs,
                EarningsPlatform.StreamElements,
                EarningsPlatform.Kofi,
                EarningsPlatform.Patreon,
                PlatformFilterUnmatched
            });
            platformFilterCombo.SelectedIndex = 0;
        }

        private Control BuildOverviewLayout()
        {
            var layout = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 6
            };
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            layout.Controls.Add(new Label
            {
                Text = "Monthly viewer support ledger across Twitch, Kick, YouTube, Streamlabs, StreamElements, Ko-fi & Patreon. Previous months are never deleted. Double-click a viewer for full event breakdown.",
                AutoSize = true,
                Margin = new Padding(0, 0, 0, 8)
            }, 0, 0);

            layout.Controls.Add(BuildSummaryStrip(), 0, 1);

            var filterBar = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                AutoSize = true,
                WrapContents = true,
                Margin = new Padding(0, 4, 0, 6)
            };
            filterBar.Controls.Add(new Label { Text = "Month:", AutoSize = true, Margin = new Padding(0, 6, 4, 3) });
            filterBar.Controls.Add(monthFilterCombo);
            filterBar.Controls.Add(new Label { Text = "Platform:", AutoSize = true, Margin = new Padding(12, 6, 4, 3) });
            filterBar.Controls.Add(platformFilterCombo);
            filterBar.Controls.Add(new Label { Text = "Find viewer:", AutoSize = true, Margin = new Padding(12, 6, 4, 3) });
            filterBar.Controls.Add(searchBox);
            filterBar.Controls.Add(refreshButton);
            layout.Controls.Add(filterBar, 0, 2);

            layout.Controls.Add(grid, 0, 3);

            var actionBar = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                AutoSize = true,
                Margin = new Padding(0, 8, 0, 0)
            };
            actionBar.Controls.Add(detailsButton);
            actionBar.Controls.Add(mergeButton);
            actionBar.Controls.Add(manualEntryButton);
            actionBar.Controls.Add(deleteEntryButton);
            actionBar.Controls.Add(exportCsvButton);
            layout.Controls.Add(actionBar, 0, 4);

            layout.Controls.Add(overviewStatus, 0, 5);
            return layout;
        }

        private Control BuildSummaryStrip()
        {
            var strip = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                AutoSize = true,
                WrapContents = true,
                Margin = new Padding(0, 0, 0, 6)
            };

            strip.Controls.Add(CreateSummaryCard("Supporters", summaryViewersValue));
            strip.Controls.Add(CreateSummaryCard("Subs / Resubs", summarySubsValue));
            strip.Controls.Add(CreateSummaryCard("Gifted Subs", summaryGiftedValue));
            strip.Controls.Add(CreateSummaryCard("Bits & Kicks", summaryBitsValue));
            strip.Controls.Add(CreateSummaryCard("Donations & Supers", summaryDonationsValue));

            return strip;
        }

        private static Panel CreateSummaryCard(string title, Label valueLabel)
        {
            var card = new Panel
            {
                BorderStyle = BorderStyle.FixedSingle,
                BackColor = SystemColors.Window,
                AutoSize = true,
                Padding = new Padding(10, 6, 12, 6),
                Margin = new Padding(0, 0, 8, 6)
            };
            PopulateCard(card, title, valueLabel);
            return card;
        }

        private static void PopulateCard(Panel card, string title, Label valueLabel)
        {
            var inner = new TableLayoutPanel
            {
                AutoSize = true,
                ColumnCount = 1,
                RowCount = 2
            };
            inner.Controls.Add(new Label
            {
                Text = title,
                AutoSize = true,
                ForeColor = SystemColors.GrayText,
                Font = new Font("Segoe UI", 8.5F),
                Margin = new Padding(0, 0, 0, 2)
            }, 0, 0);
            valueLabel.Margin = new Padding(0);
            valueLabel.Text = "—";
            inner.Controls.Add(valueLabel, 0, 1);
            card.Controls.Add(inner);
        }

        private Control BuildSettingsLayout()
        {
            var scroll = new Panel { Dock = DockStyle.Fill, AutoScroll = true };
            var root = new TableLayoutPanel
            {
                Dock = DockStyle.Top,
                AutoSize = true,
                ColumnCount = 1,
                RowCount = 4
            };

            // Group 1: Tracking options
            var trackingGroup = new GroupBox
            {
                Text = "Trigger & Deduplication Options",
                Dock = DockStyle.Fill,
                AutoSize = true,
                Padding = new Padding(12)
            };
            var trackingStack = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                FlowDirection = FlowDirection.TopDown,
                WrapContents = false,
                AutoSize = true
            };
            trackingStack.Controls.Add(ignoreTestsCheck);
            trackingStack.Controls.Add(ignoreGiftBombSubsCheck);
            trackingGroup.Controls.Add(trackingStack);
            root.Controls.Add(trackingGroup, 0, 0);

            // Group 2: Saved aliases
            var aliasGroup = new GroupBox
            {
                Text = "Saved Cross-Platform / Donation Aliases",
                Dock = DockStyle.Fill,
                AutoSize = true,
                Padding = new Padding(12),
                Margin = new Padding(0, 10, 0, 0)
            };
            var aliasLayout = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                AutoSize = true,
                ColumnCount = 1,
                RowCount = 3
            };
            aliasLayout.Controls.Add(new Label
            {
                Text = "Aliases are created when you merge two viewers with \"Remember alias\" checked, allowing future months to link them automatically.",
                AutoSize = true,
                ForeColor = SystemColors.GrayText,
                Margin = new Padding(0, 0, 0, 6)
            }, 0, 0);
            aliasLayout.Controls.Add(aliasesList, 0, 1);
            removeAliasButton.Margin = new Padding(0, 6, 0, 0);
            aliasLayout.Controls.Add(removeAliasButton, 0, 2);
            aliasGroup.Controls.Add(aliasLayout);
            root.Controls.Add(aliasGroup, 0, 1);

            // Buttons
            var buttonRow = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                AutoSize = true,
                Margin = new Padding(0, 12, 0, 0)
            };
            buttonRow.Controls.Add(saveSettingsButton);
            root.Controls.Add(buttonRow, 0, 2);

            root.Controls.Add(settingsStatus, 0, 3);

            scroll.Controls.Add(root);
            return scroll;
        }

        private void WireEvents()
        {
            refreshButton.Click += async (s, e) => await ReloadAsync();
            monthFilterCombo.SelectedIndexChanged += (s, e) =>
            {
                if (suppressFilterEvents) return;
                var opt = monthFilterCombo.SelectedItem as MonthFilterOption;
                selectedMonthValue = opt == null ? CurrentMonthSentinel : opt.Value;
                RenderMonthView();
            };
            platformFilterCombo.SelectedIndexChanged += (s, e) =>
            {
                if (suppressFilterEvents) return;
                RenderMonthView();
            };
            searchBox.TextChanged += (s, e) => RenderMonthView();

            grid.SelectionChanged += (s, e) => UpdateActionButtons();
            grid.CellDoubleClick += (s, e) =>
            {
                if (e.RowIndex >= 0) OpenSelectedDetails();
            };

            detailsButton.Click += (s, e) => OpenSelectedDetails();
            mergeButton.Click += (s, e) => OpenMergeDialog();
            manualEntryButton.Click += (s, e) => OpenManualEntryDialog();
            deleteEntryButton.Click += (s, e) => DeleteSelectedEntry();
            exportCsvButton.Click += (s, e) => ExportVisibleToCsv();

            aliasesList.SelectedIndexChanged += (s, e) => removeAliasButton.Enabled = aliasesList.SelectedItem != null;
            removeAliasButton.Click += (s, e) => RemoveSelectedAlias();
            saveSettingsButton.Click += (s, e) => SaveSettingsFromUi();
        }

        private async Task ReloadAsync()
        {
            if (busy) return;
            busy = true;
            refreshButton.Enabled = false;
            overviewStatus.ForeColor = SystemColors.ControlText;
            overviewStatus.Text = "Loading earnings history...";

            try
            {
                var loaded = await Task.Run(() => store.Load());
                if (IsDisposed) return;

                currentData = loaded;
                PopulateMonthDropdown();
                PopulateSettingsUi(currentData.Settings);
                RenderMonthView();
            }
            catch (Exception ex)
            {
                context.LogError(ex.ToString());
                if (!IsDisposed)
                {
                    overviewStatus.ForeColor = Color.Firebrick;
                    overviewStatus.Text = ex.Message;
                }
            }
            finally
            {
                busy = false;
                if (!IsDisposed) refreshButton.Enabled = true;
            }
        }

        private void PopulateMonthDropdown()
        {
            suppressFilterEvents = true;
            try
            {
                string currentMonthKey = EarningsMonth.CurrentMonthKey();
                var available = EarningsStore.GetAvailableMonthKeys(currentData.Entries);

                monthFilterCombo.Items.Clear();
                monthFilterCombo.Items.Add(new MonthFilterOption
                {
                    Value = CurrentMonthSentinel,
                    Label = "Current Month"
                });

                foreach (string monthKey in available)
                {
                    if (string.Equals(monthKey, currentMonthKey, StringComparison.OrdinalIgnoreCase))
                        continue;

                    monthFilterCombo.Items.Add(new MonthFilterOption
                    {
                        Value = monthKey,
                        Label = EarningsMonth.FormatMonthLabel(monthKey)
                    });
                }

                monthFilterCombo.Items.Add(new MonthFilterOption
                {
                    Value = AllTimeSentinel,
                    Label = "All Time"
                });

                int matchIndex = 0;
                for (int i = 0; i < monthFilterCombo.Items.Count; i++)
                {
                    var opt = monthFilterCombo.Items[i] as MonthFilterOption;
                    if (opt != null && string.Equals(opt.Value, selectedMonthValue, StringComparison.OrdinalIgnoreCase))
                    {
                        matchIndex = i;
                        break;
                    }
                }
                monthFilterCombo.SelectedIndex = matchIndex;
                var selectedOpt = monthFilterCombo.SelectedItem as MonthFilterOption;
                selectedMonthValue = selectedOpt == null ? CurrentMonthSentinel : selectedOpt.Value;
            }
            finally
            {
                suppressFilterEvents = false;
            }
        }

        private void RenderMonthView()
        {
            var settings = currentData.Settings ?? new EarningsSettings();
            bool isAllTime = string.Equals(selectedMonthValue, AllTimeSentinel, StringComparison.OrdinalIgnoreCase);
            string effectiveMonthKey = string.Equals(selectedMonthValue, CurrentMonthSentinel, StringComparison.OrdinalIgnoreCase)
                ? EarningsMonth.CurrentMonthKey()
                : selectedMonthValue;

            if (isAllTime)
            {
                activeMonthEntries = EarningsStore.BuildAllTimeRollup(currentData.Entries, settings);
            }
            else
            {
                activeMonthEntries = currentData.Entries
                    .Where(e => string.Equals(e.MonthKey, effectiveMonthKey, StringComparison.OrdinalIgnoreCase))
                    .Select(e => e.Clone())
                    .ToList();
            }

            string platformFilter = Convert.ToString(platformFilterCombo.SelectedItem) ?? PlatformFilterAll;
            string search = searchBox.Text.Trim();

            visibleEntries = activeMonthEntries
                .Where(e => MatchesPlatformFilter(e, platformFilter))
                .Where(e => MatchesSearchFilter(e, search))
                .OrderByDescending(e => e.LastAt)
                .ThenBy(e => e.DisplayName, StringComparer.OrdinalIgnoreCase)
                .ToList();

            UpdateSummaryCards(visibleEntries);

            var table = new DataTable();
            table.Columns.Add("EntryId", typeof(string));
            table.Columns.Add("Viewer", typeof(string));
            table.Columns.Add("Created In", typeof(string));
            table.Columns.Add("Platforms", typeof(string));
            table.Columns.Add("Subs / Resubs", typeof(string));
            table.Columns.Add("Gifted Subs", typeof(string));
            table.Columns.Add("Bits", typeof(long));
            table.Columns.Add("Kicks", typeof(long));
            table.Columns.Add("Donations", typeof(string));
            table.Columns.Add("Super Chats", typeof(string));
            table.Columns.Add("Last Activity", typeof(DateTime));

            foreach (var entry in visibleEntries)
            {
                string subsText = entry.FormatSelfSubsSummary();
                string giftedText = entry.FormatGiftedSubsSummary();
                string donationsText = ViewerEarningEntry.FormatCurrencyMap(entry.DonationsByCurrency);
                string superChatsText = ViewerEarningEntry.FormatCurrencyMap(entry.SuperChatsByCurrency);

                table.Rows.Add(
                    entry.Id,
                    entry.DisplayName,
                    entry.CreatedPlatform,
                    entry.PlatformsDisplay,
                    string.IsNullOrEmpty(subsText) ? (object)DBNull.Value : subsText,
                    string.IsNullOrEmpty(giftedText) ? (object)DBNull.Value : giftedText,
                    entry.Bits,
                    entry.Kicks,
                    string.IsNullOrEmpty(donationsText) ? (object)DBNull.Value : donationsText,
                    string.IsNullOrEmpty(superChatsText) ? (object)DBNull.Value : superChatsText,
                    entry.LastAt == default(DateTimeOffset) ? (object)DBNull.Value : entry.LastAt.LocalDateTime
                );
            }

            var oldTable = grid.DataSource as DataTable;
            grid.DataSource = table;
            if (oldTable != null) oldTable.Dispose();

            if (grid.Columns.Contains("EntryId"))
                grid.Columns["EntryId"].Visible = false;

            foreach (DataGridViewColumn col in grid.Columns)
            {
                col.DefaultCellStyle.NullValue = "—";
                if (col.ValueType == typeof(long)) col.DefaultCellStyle.Format = "N0";
                if (col.ValueType == typeof(decimal)) col.DefaultCellStyle.Format = "N2";
                if (col.ValueType == typeof(DateTime)) col.DefaultCellStyle.Format = "g";
            }

            UpdateActionButtons();

            string periodLabel = isAllTime
                ? "All Time"
                : EarningsMonth.FormatMonthLabel(effectiveMonthKey);

            int totalEvents = visibleEntries.Sum(e => e.Events == null ? 0 : e.Events.Count);
            int totalStoredMonths = EarningsStore.GetAvailableMonthKeys(currentData.Entries).Count;

            if (currentData.Entries.Count == 0)
            {
                overviewStatus.ForeColor = SystemColors.ControlText;
                overviewStatus.Text = "No earnings recorded yet. Wire your Twitch, Kick, YouTube, Streamlabs, StreamElements, Ko-fi, or Patreon triggers to CPHInline.RecordEarning() or click Add Manual Entry.";
            }
            else if (visibleEntries.Count == 0)
            {
                overviewStatus.ForeColor = SystemColors.ControlText;
                overviewStatus.Text = "No matching entries for " + periodLabel + ". (" + totalStoredMonths + " archived month" + (totalStoredMonths == 1 ? "" : "s") + " preserved.)";
            }
            else
            {
                int unmatchedCount = visibleEntries.Count(e => e.IsUnmatchedDonation);
                string unmatchedHint = unmatchedCount > 0
                    ? " · " + unmatchedCount + " unmatched donation" + (unmatchedCount == 1 ? "" : "s") + " (use Merge Viewer to link)"
                    : "";
                overviewStatus.ForeColor = SystemColors.ControlText;
                overviewStatus.Text = periodLabel + " · " + visibleEntries.Count + " viewer" + (visibleEntries.Count == 1 ? "" : "s") +
                    " · " + totalEvents + " event" + (totalEvents == 1 ? "" : "s") +
                    " · " + totalStoredMonths + " month" + (totalStoredMonths == 1 ? "" : "s") + " archived" + unmatchedHint;
            }
        }

        private void UpdateSummaryCards(IList<ViewerEarningEntry> entries)
        {
            summaryViewersValue.Text = entries.Count.ToString("N0", CultureInfo.CurrentCulture);

            var totalSelfSubs = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            var totalGiftedSubs = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            var totalMoney = new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase);
            long totalBits = 0;
            long totalKicks = 0;

            foreach (var entry in entries)
            {
                foreach (var kv in entry.GetCombinedSelfSubsByTier())
                    AddInt(totalSelfSubs, kv.Key, kv.Value);
                foreach (var kv in entry.GiftedSubsByTier)
                    AddInt(totalGiftedSubs, kv.Key, kv.Value);

                totalBits += entry.Bits;
                totalKicks += entry.Kicks;

                foreach (var kv in entry.DonationsByCurrency)
                    AddDecimal(totalMoney, kv.Key, kv.Value);
                foreach (var kv in entry.SuperChatsByCurrency)
                    AddDecimal(totalMoney, kv.Key, kv.Value);
            }

            string subsSummary = ViewerEarningEntry.FormatTierBreakdown(totalSelfSubs);
            summarySubsValue.Text = string.IsNullOrEmpty(subsSummary) ? "0" : subsSummary;

            string giftedSummary = ViewerEarningEntry.FormatTierBreakdown(totalGiftedSubs);
            summaryGiftedValue.Text = string.IsNullOrEmpty(giftedSummary) ? "0" : giftedSummary;

            var bitsParts = new List<string>();
            if (totalBits > 0) bitsParts.Add(totalBits.ToString("N0", CultureInfo.CurrentCulture) + " bits");
            if (totalKicks > 0) bitsParts.Add(totalKicks.ToString("N0", CultureInfo.CurrentCulture) + " kicks");
            summaryBitsValue.Text = bitsParts.Count == 0 ? "0" : string.Join(" · ", bitsParts);

            string moneySummary = ViewerEarningEntry.FormatCurrencyMap(totalMoney);
            summaryDonationsValue.Text = string.IsNullOrEmpty(moneySummary) ? "—" : moneySummary;
        }

        private static bool MatchesPlatformFilter(ViewerEarningEntry entry, string platformFilter)
        {
            if (string.IsNullOrWhiteSpace(platformFilter) ||
                string.Equals(platformFilter, PlatformFilterAll, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            if (string.Equals(platformFilter, PlatformFilterUnmatched, StringComparison.OrdinalIgnoreCase))
                return entry.IsUnmatchedDonation;

            return string.Equals(entry.CreatedPlatform, platformFilter, StringComparison.OrdinalIgnoreCase) ||
                entry.Platforms.Any(p => string.Equals(p, platformFilter, StringComparison.OrdinalIgnoreCase));
        }

        private static bool MatchesSearchFilter(ViewerEarningEntry entry, string search)
        {
            if (string.IsNullOrWhiteSpace(search))
                return true;

            if (entry.DisplayName.IndexOf(search, StringComparison.OrdinalIgnoreCase) >= 0) return true;
            if (entry.CreatedPlatform.IndexOf(search, StringComparison.OrdinalIgnoreCase) >= 0) return true;
            if (entry.PlatformsDisplay.IndexOf(search, StringComparison.OrdinalIgnoreCase) >= 0) return true;
            if (entry.NormalizedNames.Any(n => n.IndexOf(search, StringComparison.OrdinalIgnoreCase) >= 0)) return true;
            if (entry.PlatformUserIds.Values.Any(id => id.IndexOf(search, StringComparison.OrdinalIgnoreCase) >= 0)) return true;
            if (entry.FormatSelfSubsSummary().IndexOf(search, StringComparison.OrdinalIgnoreCase) >= 0) return true;
            if (entry.FormatGiftedSubsSummary().IndexOf(search, StringComparison.OrdinalIgnoreCase) >= 0) return true;

            return false;
        }

        private ViewerEarningEntry GetSelectedEntry()
        {
            if (grid.SelectedRows.Count != 1)
                return null;

            string entryId = Convert.ToString(grid.SelectedRows[0].Cells["EntryId"].Value);
            if (string.IsNullOrWhiteSpace(entryId))
                return null;

            return visibleEntries.FirstOrDefault(e => string.Equals(e.Id, entryId, StringComparison.OrdinalIgnoreCase));
        }

        private void UpdateActionButtons()
        {
            bool isAllTime = string.Equals(selectedMonthValue, AllTimeSentinel, StringComparison.OrdinalIgnoreCase);
            var selected = GetSelectedEntry();

            detailsButton.Enabled = selected != null;
            mergeButton.Enabled = !isAllTime && selected != null && activeMonthEntries.Count >= 2;
            deleteEntryButton.Enabled = !isAllTime && selected != null;
            exportCsvButton.Enabled = visibleEntries.Count > 0;
        }

        private void OpenSelectedDetails()
        {
            var selected = GetSelectedEntry();
            if (selected == null) return;

            bool isAllTime = string.Equals(selectedMonthValue, AllTimeSentinel, StringComparison.OrdinalIgnoreCase);
            using (var dialog = new ViewerDetailsDialog(store, selected, isAllTime))
            {
                dialog.ShowDialog(FindForm());
                if (dialog.DataChanged)
                {
                    var _ = ReloadAsync();
                }
            }
        }

        private void OpenMergeDialog()
        {
            var selected = GetSelectedEntry();
            if (selected == null) return;

            var candidates = activeMonthEntries
                .Where(e => !string.Equals(e.Id, selected.Id, StringComparison.OrdinalIgnoreCase))
                .ToList();

            if (candidates.Count == 0) return;

            using (var dialog = new MergeViewerDialog(selected, candidates))
            {
                if (dialog.ShowDialog(FindForm()) != DialogResult.OK)
                    return;

                try
                {
                    store.MergeEntries(selected.Id, dialog.SelectedTargetEntryId, dialog.RememberAlias);
                    var _ = ReloadAsync();
                }
                catch (Exception ex)
                {
                    MessageBox.Show(FindForm(), ex.Message, "Merge Failed", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            }
        }

        private void OpenManualEntryDialog()
        {
            string defaultMonth = string.Equals(selectedMonthValue, CurrentMonthSentinel, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(selectedMonthValue, AllTimeSentinel, StringComparison.OrdinalIgnoreCase)
                ? EarningsMonth.CurrentMonthKey()
                : selectedMonthValue;

            using (var dialog = new ManualEarningDialog(defaultMonth, "USD"))
            {
                if (dialog.ShowDialog(FindForm()) != DialogResult.OK || dialog.Result == null)
                    return;

                try
                {
                    store.Record(dialog.Result);
                    var _ = ReloadAsync();
                }
                catch (Exception ex)
                {
                    MessageBox.Show(FindForm(), ex.Message, "Save Failed", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            }
        }

        private void DeleteSelectedEntry()
        {
            var selected = GetSelectedEntry();
            if (selected == null) return;

            var confirm = MessageBox.Show(
                FindForm(),
                "Delete the monthly entry for \"" + selected.DisplayName + "\" (" + EarningsMonth.FormatMonthLabel(selected.MonthKey) + ")? This removes all events logged for this viewer in that month.",
                "Delete Monthly Entry",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Warning);

            if (confirm != DialogResult.Yes)
                return;

            try
            {
                store.DeleteEntry(selected.Id);
                var _ = ReloadAsync();
            }
            catch (Exception ex)
            {
                MessageBox.Show(FindForm(), ex.Message, "Delete Failed", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void ExportVisibleToCsv()
        {
            if (visibleEntries.Count == 0) return;

            string periodSlug = string.Equals(selectedMonthValue, AllTimeSentinel, StringComparison.OrdinalIgnoreCase)
                ? "all-time"
                : string.Equals(selectedMonthValue, CurrentMonthSentinel, StringComparison.OrdinalIgnoreCase)
                    ? EarningsMonth.CurrentMonthKey()
                    : selectedMonthValue;

            using (var dialog = new SaveFileDialog
            {
                Title = "Export Earnings CSV",
                Filter = "CSV files (*.csv)|*.csv|All files (*.*)|*.*",
                FileName = "earnings-" + periodSlug + ".csv"
            })
            {
                if (dialog.ShowDialog(FindForm()) != DialogResult.OK)
                    return;

                try
                {
                    var sb = new StringBuilder();
                    sb.AppendLine("Month,Viewer,CreatedIn,Platforms,SubsAndResubs,GiftedSubs,Bits,Kicks,Donations,SuperChats,LastActivity");

                    foreach (var e in visibleEntries)
                    {
                        string monthText = string.Equals(e.MonthKey, "ALL", StringComparison.OrdinalIgnoreCase)
                            ? "All Time"
                            : EarningsMonth.FormatMonthLabel(e.MonthKey);

                        sb.Append(CsvEscape(monthText)).Append(',');
                        sb.Append(CsvEscape(e.DisplayName)).Append(',');
                        sb.Append(CsvEscape(e.CreatedPlatform)).Append(',');
                        sb.Append(CsvEscape(e.PlatformsDisplay)).Append(',');
                        sb.Append(CsvEscape(e.FormatSelfSubsSummary())).Append(',');
                        sb.Append(CsvEscape(e.FormatGiftedSubsSummary())).Append(',');
                        sb.Append(e.Bits.ToString(CultureInfo.InvariantCulture)).Append(',');
                        sb.Append(e.Kicks.ToString(CultureInfo.InvariantCulture)).Append(',');
                        sb.Append(CsvEscape(ViewerEarningEntry.FormatCurrencyMap(e.DonationsByCurrency))).Append(',');
                        sb.Append(CsvEscape(ViewerEarningEntry.FormatCurrencyMap(e.SuperChatsByCurrency))).Append(',');
                        sb.AppendLine(CsvEscape(e.LastAt == default(DateTimeOffset) ? "" : e.LastAt.ToLocalTime().ToString("s", CultureInfo.InvariantCulture)));
                    }

                    File.WriteAllText(dialog.FileName, sb.ToString(), new UTF8Encoding(false));
                    overviewStatus.ForeColor = Color.DarkGreen;
                    overviewStatus.Text = "Exported " + visibleEntries.Count + " rows to " + Path.GetFileName(dialog.FileName) + ".";
                }
                catch (Exception ex)
                {
                    MessageBox.Show(FindForm(), ex.Message, "Export Failed", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            }
        }

        private void PopulateSettingsUi(EarningsSettings settings)
        {
            if (settings == null) settings = new EarningsSettings();

            ignoreTestsCheck.Checked = settings.IgnoreTestEvents;
            ignoreGiftBombSubsCheck.Checked = settings.IgnoreTwitchGiftSubFromGiftBomb;

            aliasesList.Items.Clear();
            foreach (var kv in settings.ViewerAliases.OrderBy(k => k.Key, StringComparer.OrdinalIgnoreCase))
            {
                aliasesList.Items.Add(new AliasListItem
                {
                    AliasKey = kv.Key,
                    TargetName = kv.Value
                });
            }
            removeAliasButton.Enabled = false;
        }

        private void SaveSettingsFromUi()
        {
            try
            {
                var updated = currentData.Settings.Clone();
                updated.IgnoreTestEvents = ignoreTestsCheck.Checked;
                updated.IgnoreTwitchGiftSubFromGiftBomb = ignoreGiftBombSubsCheck.Checked;
                updated.Normalize();

                store.SaveSettings(updated);
                currentData.Settings = updated;

                settingsStatus.ForeColor = Color.DarkGreen;
                settingsStatus.Text = "Settings saved.";
                RenderMonthView();
            }
            catch (Exception ex)
            {
                settingsStatus.ForeColor = Color.Firebrick;
                settingsStatus.Text = ex.Message;
            }
        }

        private void RemoveSelectedAlias()
        {
            var item = aliasesList.SelectedItem as AliasListItem;
            if (item == null) return;

            try
            {
                if (store.RemoveAlias(item.AliasKey))
                {
                    currentData.Settings.ViewerAliases.Remove(item.AliasKey);
                    PopulateSettingsUi(currentData.Settings);
                    settingsStatus.ForeColor = Color.DarkGreen;
                    settingsStatus.Text = "Removed alias \"" + item.AliasKey + "\".";
                }
            }
            catch (Exception ex)
            {
                settingsStatus.ForeColor = Color.Firebrick;
                settingsStatus.Text = ex.Message;
            }
        }

        private static string CsvEscape(string value)
        {
            string text = value ?? "";
            if (text.IndexOfAny(new[] { ',', '"', '\r', '\n' }) >= 0)
                return "\"" + text.Replace("\"", "\"\"") + "\"";
            return text;
        }

        private static void AddInt(IDictionary<string, int> map, string key, int delta)
        {
            if (delta <= 0) return;
            int current;
            map[key] = map.TryGetValue(key, out current) ? current + delta : delta;
        }

        private static void AddDecimal(IDictionary<string, decimal> map, string key, decimal delta)
        {
            if (delta <= 0m) return;
            decimal current;
            map[key] = map.TryGetValue(key, out current) ? current + delta : delta;
        }
    }
}
