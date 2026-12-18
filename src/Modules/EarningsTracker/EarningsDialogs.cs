using System;
using System.Collections.Generic;
using System.Data;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;

namespace StreamTools.Modules.EarningsTracker
{
    internal sealed class ViewerDetailsDialog : Form
    {
        private readonly EarningsStore store;
        private readonly string entryId;
        private readonly bool readOnlyMode;
        private readonly Label headerLabel = new Label { AutoSize = true, Dock = DockStyle.Fill };
        private readonly Label metaLabel = new Label { AutoSize = true, Dock = DockStyle.Fill, ForeColor = SystemColors.GrayText };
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
        private readonly Button deleteEventButton = new Button { Text = "Delete Selected Event", AutoSize = true, Enabled = false };
        private readonly Button closeButton = new Button { Text = "Close", AutoSize = true, DialogResult = DialogResult.OK };

        private ViewerEarningEntry entry;
        private EarningsSettings settings;

        public bool DataChanged { get; private set; }

        public ViewerDetailsDialog(EarningsStore store, ViewerEarningEntry entry, EarningsSettings settings, bool readOnlyMode)
        {
            this.store = store;
            this.entry = entry.Clone();
            this.entryId = entry.Id;
            this.settings = settings ?? new EarningsSettings();
            this.readOnlyMode = readOnlyMode;

            Text = "Viewer Details — " + entry.DisplayName;
            Font = new Font("Segoe UI", 9.5F);
            StartPosition = FormStartPosition.CenterParent;
            ClientSize = new Size(860, 480);
            MinimumSize = new Size(640, 360);
            AcceptButton = closeButton;
            CancelButton = closeButton;

            var layout = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                Padding = new Padding(14),
                ColumnCount = 1,
                RowCount = 4
            };
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            headerLabel.Font = new Font("Segoe UI", 11F, FontStyle.Bold);
            headerLabel.Margin = new Padding(0, 0, 0, 4);
            layout.Controls.Add(headerLabel, 0, 0);

            metaLabel.Margin = new Padding(0, 0, 0, 10);
            layout.Controls.Add(metaLabel, 0, 1);

            layout.Controls.Add(grid, 0, 2);

            var buttons = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                FlowDirection = FlowDirection.RightToLeft,
                AutoSize = true,
                Margin = new Padding(0, 10, 0, 0)
            };
            buttons.Controls.Add(closeButton);
            if (!readOnlyMode)
                buttons.Controls.Add(deleteEventButton);
            layout.Controls.Add(buttons, 0, 3);

            Controls.Add(layout);

            grid.SelectionChanged += (s, e) => UpdateButtons();
            deleteEventButton.Click += (s, e) => DeleteSelectedEvent();

            BindEntry();
        }

        private void BindEntry()
        {
            string monthLabel = string.Equals(entry.MonthKey, "ALL", StringComparison.OrdinalIgnoreCase)
                ? "All Time"
                : EarningsMonth.FormatMonthLabel(entry.MonthKey);

            string estText = settings.ShowEstimatedEarnings
                ? "  ·  Est. " + ViewerEarningEntry.FormatCurrencyAmount(settings.EstimateEntryValue(entry), settings.DisplayCurrency)
                : "";

            headerLabel.Text = entry.DisplayName + "  (" + monthLabel + ")" + estText;

            var metaParts = new List<string>
            {
                "Created in: " + entry.CreatedPlatform,
                "Platforms: " + entry.PlatformsDisplay
            };

            if (entry.PlatformUserIds != null && entry.PlatformUserIds.Count > 0)
            {
                string ids = string.Join(", ", entry.PlatformUserIds.Select(kv => kv.Key + "=" + kv.Value));
                metaParts.Add("IDs: " + ids);
            }

            if (entry.NormalizedNames != null && entry.NormalizedNames.Count > 1)
            {
                metaParts.Add("Matched names: " + string.Join(", ", entry.NormalizedNames));
            }

            metaLabel.Text = string.Join("   |   ", metaParts);

            var table = new DataTable();
            table.Columns.Add("EventId", typeof(string));
            table.Columns.Add("Date / Time", typeof(DateTime));
            table.Columns.Add("Platform", typeof(string));
            table.Columns.Add("Event", typeof(string));
            table.Columns.Add("Tier", typeof(string));
            table.Columns.Add("Qty / Months", typeof(object));
            table.Columns.Add("Bits / Kicks", typeof(string));
            table.Columns.Add("Amount", typeof(string));
            table.Columns.Add("Source Name", typeof(string));
            table.Columns.Add("Note", typeof(string));

            foreach (var ev in entry.Events.OrderByDescending(e => e.At))
            {
                object qtyCell = ev.Quantity > 0 ? (object)ev.Quantity : DBNull.Value;
                string currencyBits = "";
                if (ev.Bits > 0) currencyBits = ev.Bits.ToString("N0", CultureInfo.CurrentCulture) + " bits";
                else if (ev.Kicks > 0) currencyBits = ev.Kicks.ToString("N0", CultureInfo.CurrentCulture) + " kicks";

                string amountText = ev.Amount > 0m
                    ? ViewerEarningEntry.FormatCurrencyAmount(ev.Amount, ev.Currency)
                    : "";

                table.Rows.Add(
                    ev.Id,
                    ev.At.LocalDateTime,
                    ev.Platform,
                    FormatKindLabel(ev.Kind),
                    string.IsNullOrWhiteSpace(ev.Tier) ? (object)DBNull.Value : ev.Tier,
                    qtyCell,
                    string.IsNullOrWhiteSpace(currencyBits) ? (object)DBNull.Value : currencyBits,
                    string.IsNullOrWhiteSpace(amountText) ? (object)DBNull.Value : amountText,
                    string.IsNullOrWhiteSpace(ev.SourceUserName) ? (object)DBNull.Value : ev.SourceUserName,
                    string.IsNullOrWhiteSpace(ev.Note) ? (object)DBNull.Value : ev.Note
                );
            }

            var old = grid.DataSource as DataTable;
            grid.DataSource = table;
            if (old != null) old.Dispose();

            if (grid.Columns.Contains("EventId"))
                grid.Columns["EventId"].Visible = false;

            foreach (DataGridViewColumn col in grid.Columns)
            {
                col.DefaultCellStyle.NullValue = "—";
                if (col.ValueType == typeof(DateTime))
                    col.DefaultCellStyle.Format = "g";
            }

            UpdateButtons();
        }

        private void UpdateButtons()
        {
            deleteEventButton.Enabled = !readOnlyMode && grid.SelectedRows.Count == 1;
        }

        private void DeleteSelectedEvent()
        {
            if (readOnlyMode || grid.SelectedRows.Count != 1)
                return;

            string eventId = Convert.ToString(grid.SelectedRows[0].Cells["EventId"].Value);
            if (string.IsNullOrWhiteSpace(eventId))
                return;

            var confirm = MessageBox.Show(
                this,
                "Delete this recorded event and recalculate the viewer's monthly totals?",
                "Delete Event",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Warning);

            if (confirm != DialogResult.Yes)
                return;

            try
            {
                if (!store.DeleteEvent(entryId, eventId))
                    return;

                DataChanged = true;
                var refreshed = store.Load();
                var updated = refreshed.Entries.FirstOrDefault(e => string.Equals(e.Id, entryId, StringComparison.OrdinalIgnoreCase));
                if (updated == null)
                {
                    DialogResult = DialogResult.OK;
                    Close();
                    return;
                }

                entry = updated;
                settings = refreshed.Settings;
                BindEntry();
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, ex.Message, "Delete Failed", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private static string FormatKindLabel(string kind)
        {
            if (string.Equals(kind, EarningsEventKind.Sub, StringComparison.OrdinalIgnoreCase)) return "Sub";
            if (string.Equals(kind, EarningsEventKind.Resub, StringComparison.OrdinalIgnoreCase)) return "Resub";
            if (string.Equals(kind, EarningsEventKind.GiftedSub, StringComparison.OrdinalIgnoreCase)) return "Gifted Sub";
            if (string.Equals(kind, EarningsEventKind.Bits, StringComparison.OrdinalIgnoreCase)) return "Bits";
            if (string.Equals(kind, EarningsEventKind.Kicks, StringComparison.OrdinalIgnoreCase)) return "Kicks";
            if (string.Equals(kind, EarningsEventKind.Donation, StringComparison.OrdinalIgnoreCase)) return "Donation";
            if (string.Equals(kind, EarningsEventKind.SuperChat, StringComparison.OrdinalIgnoreCase)) return "Super Chat";
            if (string.Equals(kind, EarningsEventKind.SuperSticker, StringComparison.OrdinalIgnoreCase)) return "Super Sticker";
            return kind ?? "";
        }
    }

    internal sealed class MergeViewerDialog : Form
    {
        private sealed class TargetOption
        {
            public string EntryId { get; set; }
            public string Label { get; set; }
            public override string ToString() => Label;
        }

        private readonly ComboBox targetCombo = new ComboBox
        {
            DropDownStyle = ComboBoxStyle.DropDownList,
            Dock = DockStyle.Fill
        };
        private readonly CheckBox rememberAliasCheck = new CheckBox
        {
            Text = "Remember this username alias so future months auto-merge automatically",
            Checked = true,
            AutoSize = true
        };
        private readonly Button mergeButton = new Button { Text = "Merge", AutoSize = true, DialogResult = DialogResult.OK };
        private readonly Button cancelButton = new Button { Text = "Cancel", AutoSize = true, DialogResult = DialogResult.Cancel };

        public string SelectedTargetEntryId
        {
            get
            {
                var item = targetCombo.SelectedItem as TargetOption;
                return item == null ? "" : item.EntryId;
            }
        }

        public bool RememberAlias => rememberAliasCheck.Checked;

        public MergeViewerDialog(ViewerEarningEntry source, IList<ViewerEarningEntry> candidates)
        {
            Text = "Merge Viewer Entry";
            Font = new Font("Segoe UI", 9.5F);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            StartPosition = FormStartPosition.CenterParent;
            ClientSize = new Size(520, 220);
            AcceptButton = mergeButton;
            CancelButton = cancelButton;

            var layout = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                Padding = new Padding(14),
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
                Text = "Merge \"" + source.DisplayName + "\" (" + source.PlatformsDisplay + ") into an existing viewer for " +
                    EarningsMonth.FormatMonthLabel(source.MonthKey) + ":",
                AutoSize = true,
                MaximumSize = new Size(490, 0),
                Margin = new Padding(0, 0, 0, 10)
            }, 0, 0);

            foreach (var candidate in candidates.OrderBy(c => c.IsUnmatchedDonation ? 1 : 0).ThenBy(c => c.DisplayName, StringComparer.OrdinalIgnoreCase))
            {
                targetCombo.Items.Add(new TargetOption
                {
                    EntryId = candidate.Id,
                    Label = candidate.DisplayName + "  [" + candidate.PlatformsDisplay + "]"
                });
            }
            if (targetCombo.Items.Count > 0)
                targetCombo.SelectedIndex = 0;

            layout.Controls.Add(targetCombo, 0, 1);

            rememberAliasCheck.Margin = new Padding(0, 12, 0, 6);
            layout.Controls.Add(rememberAliasCheck, 0, 2);

            layout.Controls.Add(new Label
            {
                Text = "The target viewer keeps its display name and original creation platform. All subs, gifted subs, bits, kicks, donations, and events will be combined.",
                AutoSize = true,
                MaximumSize = new Size(490, 0),
                ForeColor = SystemColors.GrayText,
                Margin = new Padding(0, 4, 0, 0)
            }, 0, 3);

            var buttons = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                FlowDirection = FlowDirection.RightToLeft,
                AutoSize = true
            };
            buttons.Controls.Add(cancelButton);
            buttons.Controls.Add(mergeButton);
            layout.Controls.Add(buttons, 0, 4);

            Controls.Add(layout);
        }
    }

    internal sealed class ManualEarningDialog : Form
    {
        private readonly TextBox viewerBox = new TextBox { Dock = DockStyle.Fill };
        private readonly ComboBox platformCombo = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Dock = DockStyle.Fill };
        private readonly ComboBox kindCombo = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Dock = DockStyle.Fill };
        private readonly ComboBox tierCombo = new ComboBox { DropDownStyle = ComboBoxStyle.DropDown, Dock = DockStyle.Fill };
        private readonly NumericUpDown quantityUpDown = new NumericUpDown { Minimum = 1, Maximum = 1000000, Value = 1, Dock = DockStyle.Fill };
        private readonly NumericUpDown amountUpDown = new NumericUpDown { Minimum = 0.01m, Maximum = 1000000m, DecimalPlaces = 2, Value = 5.00m, Dock = DockStyle.Fill };
        private readonly TextBox currencyBox = new TextBox { Text = "USD", Width = 80 };
        private readonly DateTimePicker datePicker = new DateTimePicker { Format = DateTimePickerFormat.Short, Dock = DockStyle.Fill };
        private readonly TextBox noteBox = new TextBox { Dock = DockStyle.Fill };

        private readonly Label tierLabel = new Label { Text = "Tier / Level", AutoSize = true, Anchor = AnchorStyles.Left };
        private readonly Label quantityLabel = new Label { Text = "Quantity / Months", AutoSize = true, Anchor = AnchorStyles.Left };
        private readonly Label amountLabel = new Label { Text = "Amount", AutoSize = true, Anchor = AnchorStyles.Left };
        private readonly Label currencyLabel = new Label { Text = "Currency", AutoSize = true, Anchor = AnchorStyles.Left };

        private readonly Button saveButton = new Button { Text = "Record Entry", AutoSize = true };
        private readonly Button cancelButton = new Button { Text = "Cancel", AutoSize = true, DialogResult = DialogResult.Cancel };

        public IncomingEarning Result { get; private set; }

        public ManualEarningDialog(string defaultMonthKey, string defaultCurrency)
        {
            Text = "Add Manual Earning Entry";
            Font = new Font("Segoe UI", 9.5F);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            StartPosition = FormStartPosition.CenterParent;
            ClientSize = new Size(460, 390);
            AcceptButton = saveButton;
            CancelButton = cancelButton;

            if (!string.IsNullOrWhiteSpace(defaultCurrency))
                currencyBox.Text = defaultCurrency.Trim().ToUpperInvariant();

            DateTime parsedMonth;
            if (EarningsMonth.TryParseMonthKey(defaultMonthKey, out parsedMonth))
            {
                var today = DateTime.Today;
                if (today.Year == parsedMonth.Year && today.Month == parsedMonth.Month)
                    datePicker.Value = today;
                else
                    datePicker.Value = new DateTime(parsedMonth.Year, parsedMonth.Month, 1);
            }

            platformCombo.Items.AddRange(new object[]
            {
                EarningsPlatform.Twitch,
                EarningsPlatform.Kick,
                EarningsPlatform.YouTube,
                EarningsPlatform.Streamlabs,
                EarningsPlatform.StreamElements,
                EarningsPlatform.Kofi,
                EarningsPlatform.Patreon
            });
            platformCombo.SelectedIndex = 0;

            kindCombo.Items.AddRange(new object[]
            {
                EarningsEventKind.Sub,
                EarningsEventKind.Resub,
                EarningsEventKind.GiftedSub,
                EarningsEventKind.Bits,
                EarningsEventKind.Kicks,
                EarningsEventKind.Donation,
                EarningsEventKind.SuperChat,
                EarningsEventKind.SuperSticker
            });
            kindCombo.SelectedIndex = 0;

            tierCombo.Items.AddRange(new object[]
            {
                EarningsTier.Prime,
                EarningsTier.Tier1,
                EarningsTier.Tier2,
                EarningsTier.Tier3,
                EarningsTier.KickSub,
                EarningsTier.YouTubeMember,
                EarningsTier.KofiSub,
                EarningsTier.PatreonTier
            });
            tierCombo.Text = EarningsTier.Tier1;

            var layout = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                Padding = new Padding(14),
                ColumnCount = 2,
                RowCount = 10
            };
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));

            AddRow(layout, 0, new Label { Text = "Viewer name", AutoSize = true, Anchor = AnchorStyles.Left }, viewerBox);
            AddRow(layout, 1, new Label { Text = "Platform / Source", AutoSize = true, Anchor = AnchorStyles.Left }, platformCombo);
            AddRow(layout, 2, new Label { Text = "Event type", AutoSize = true, Anchor = AnchorStyles.Left }, kindCombo);
            AddRow(layout, 3, tierLabel, tierCombo);
            AddRow(layout, 4, quantityLabel, quantityUpDown);
            AddRow(layout, 5, amountLabel, amountUpDown);
            AddRow(layout, 6, currencyLabel, currencyBox);
            AddRow(layout, 7, new Label { Text = "Date", AutoSize = true, Anchor = AnchorStyles.Left }, datePicker);
            AddRow(layout, 8, new Label { Text = "Note (optional)", AutoSize = true, Anchor = AnchorStyles.Left }, noteBox);

            var buttons = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                FlowDirection = FlowDirection.RightToLeft,
                AutoSize = true,
                Margin = new Padding(0, 12, 0, 0)
            };
            buttons.Controls.Add(cancelButton);
            buttons.Controls.Add(saveButton);
            layout.SetColumnSpan(buttons, 2);
            layout.Controls.Add(buttons, 0, 9);

            Controls.Add(layout);

            platformCombo.SelectedIndexChanged += (s, e) => SyncDefaultsForPlatform();
            kindCombo.SelectedIndexChanged += (s, e) => UpdateFieldStates();
            saveButton.Click += (s, e) => OnSave();

            UpdateFieldStates();
        }

        private static void AddRow(TableLayoutPanel layout, int row, Control label, Control input)
        {
            label.Margin = new Padding(0, 6, 12, 6);
            input.Margin = new Padding(0, 3, 0, 3);
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.Controls.Add(label, 0, row);
            layout.Controls.Add(input, 1, row);
        }

        private void SyncDefaultsForPlatform()
        {
            string platform = Convert.ToString(platformCombo.SelectedItem);
            if (string.Equals(platform, EarningsPlatform.Streamlabs, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(platform, EarningsPlatform.StreamElements, StringComparison.OrdinalIgnoreCase))
            {
                kindCombo.SelectedItem = EarningsEventKind.Donation;
            }
            else if (string.Equals(platform, EarningsPlatform.Kofi, StringComparison.OrdinalIgnoreCase))
            {
                kindCombo.SelectedItem = EarningsEventKind.Donation;
                tierCombo.Text = EarningsTier.KofiSub;
            }
            else if (string.Equals(platform, EarningsPlatform.Patreon, StringComparison.OrdinalIgnoreCase))
            {
                kindCombo.SelectedItem = EarningsEventKind.Sub;
                tierCombo.Text = EarningsTier.PatreonTier;
            }
            else if (string.Equals(platform, EarningsPlatform.Kick, StringComparison.OrdinalIgnoreCase))
            {
                tierCombo.Text = EarningsTier.KickSub;
            }
            else if (string.Equals(platform, EarningsPlatform.YouTube, StringComparison.OrdinalIgnoreCase))
            {
                tierCombo.Text = EarningsTier.YouTubeMember;
            }
            else if (string.Equals(platform, EarningsPlatform.Twitch, StringComparison.OrdinalIgnoreCase))
            {
                if (tierCombo.Text == EarningsTier.KickSub || tierCombo.Text == EarningsTier.YouTubeMember)
                    tierCombo.Text = EarningsTier.Tier1;
            }

            UpdateFieldStates();
        }

        private void UpdateFieldStates()
        {
            string platform = Convert.ToString(platformCombo.SelectedItem);
            string kind = Convert.ToString(kindCombo.SelectedItem);
            bool isSubKind = kind == EarningsEventKind.Sub || kind == EarningsEventKind.Resub || kind == EarningsEventKind.GiftedSub;
            bool isBitsOrKicks = kind == EarningsEventKind.Bits || kind == EarningsEventKind.Kicks;
            bool isPricedSub = isSubKind && (string.Equals(platform, EarningsPlatform.Kofi, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(platform, EarningsPlatform.Patreon, StringComparison.OrdinalIgnoreCase));
            bool isMoney = isPricedSub || kind == EarningsEventKind.Donation || kind == EarningsEventKind.SuperChat || kind == EarningsEventKind.SuperSticker;

            tierLabel.Enabled = isSubKind;
            tierCombo.Enabled = isSubKind;

            quantityLabel.Text = kind == EarningsEventKind.Bits
                ? "Bits amount"
                : kind == EarningsEventKind.Kicks
                    ? "Kicks amount"
                    : "Subs / Months";
            quantityLabel.Enabled = isSubKind || isBitsOrKicks;
            quantityUpDown.Enabled = isSubKind || isBitsOrKicks;
            if (isBitsOrKicks && quantityUpDown.Value < 10)
                quantityUpDown.Value = 100;

            amountLabel.Enabled = isMoney;
            amountUpDown.Enabled = isMoney;
            currencyLabel.Enabled = isMoney;
            currencyBox.Enabled = isMoney;
        }

        private void OnSave()
        {
            string viewer = viewerBox.Text.Trim();
            if (string.IsNullOrWhiteSpace(viewer))
            {
                MessageBox.Show(this, "Enter a viewer or donor username.", "Validation", MessageBoxButtons.OK, MessageBoxIcon.Information);
                viewerBox.Focus();
                return;
            }

            string platform = Convert.ToString(platformCombo.SelectedItem);
            string kind = Convert.ToString(kindCombo.SelectedItem);
            bool isAnon = string.Equals(viewer, "anonymous", StringComparison.OrdinalIgnoreCase);

            var localDate = datePicker.Value.Date.Add(DateTime.Now.TimeOfDay);
            var timestamp = new DateTimeOffset(localDate, TimeZoneInfo.Local.GetUtcOffset(localDate));

            var incoming = new IncomingEarning
            {
                Platform = platform,
                Kind = kind,
                DisplayName = isAnon ? "Anonymous" : viewer,
                UserLogin = isAnon ? "" : viewer,
                Note = noteBox.Text.Trim(),
                At = timestamp,
                IsAnonymous = isAnon
            };

            if (kind == EarningsEventKind.Sub || kind == EarningsEventKind.Resub || kind == EarningsEventKind.GiftedSub)
            {
                incoming.Tier = EarningsTier.Normalize(platform, tierCombo.Text);
                incoming.Quantity = (int)quantityUpDown.Value;
                if (string.Equals(platform, EarningsPlatform.Kofi, StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(platform, EarningsPlatform.Patreon, StringComparison.OrdinalIgnoreCase))
                {
                    incoming.Amount = amountUpDown.Value;
                    incoming.Currency = string.IsNullOrWhiteSpace(currencyBox.Text) ? "USD" : currencyBox.Text.Trim().ToUpperInvariant();
                }
            }
            else if (kind == EarningsEventKind.Bits)
            {
                incoming.Bits = (long)quantityUpDown.Value;
            }
            else if (kind == EarningsEventKind.Kicks)
            {
                incoming.Kicks = (long)quantityUpDown.Value;
            }
            else
            {
                incoming.Amount = amountUpDown.Value;
                incoming.Currency = string.IsNullOrWhiteSpace(currencyBox.Text) ? "USD" : currencyBox.Text.Trim().ToUpperInvariant();
            }

            Result = incoming;
            DialogResult = DialogResult.OK;
            Close();
        }
    }
}
