using System;
using System.Collections.Generic;
using System.Data;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using StreamTools.Core;

namespace StreamTools.Modules.RaidStats
{
    public sealed class RaidStatsView : UserControl
    {
        private readonly ToolContext context;
        private readonly RaidHistoryStore store;
        private readonly Button refresh = new Button { Text = "Refresh", AutoSize = true };
        private readonly TextBox search = new TextBox { Width = 200, AccessibleName = "Find streamer" };
        private readonly Label status = new Label { AutoSize = true, Dock = DockStyle.Fill };
        private readonly DataGridView grid = new DataGridView
        {
            Dock = DockStyle.Fill,
            ReadOnly = true,
            AllowUserToAddRows = false,
            AllowUserToDeleteRows = false,
            AllowUserToResizeRows = false,
            RowHeadersVisible = false,
            SelectionMode = DataGridViewSelectionMode.FullRowSelect,
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.AllCells,
            BackgroundColor = SystemColors.Window,
            BorderStyle = BorderStyle.FixedSingle,
            AutoGenerateColumns = true
        };
        private List<RaidSummary> summaries = new List<RaidSummary>();
        private bool busy;

        public RaidStatsView(ToolContext context)
        {
            this.context = context;
            store = new RaidHistoryStore(Path.Combine(context.DataFolder, "raid_history.json"));

            var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 4 };
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            layout.Controls.Add(new Label
            {
                Text = "Lifetime raid history · private to this window. Click a column heading to sort.",
                AutoSize = true,
                Margin = new Padding(0, 0, 0, 12)
            }, 0, 0);

            var actions = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true };
            actions.Controls.Add(new Label { Text = "Find streamer", AutoSize = true, Margin = new Padding(3, 6, 6, 3) });
            actions.Controls.Add(search);
            actions.Controls.Add(refresh);
            layout.Controls.Add(actions, 0, 1);

            layout.Controls.Add(grid, 0, 2);

            status.Margin = new Padding(3, 10, 3, 3);
            layout.Controls.Add(status, 0, 3);
            Controls.Add(layout);

            Load += async (sender, e) => await ReloadAsync();
            refresh.Click += async (sender, e) => await ReloadAsync();
            search.TextChanged += (sender, e) => RenderRows();
        }

        private async Task ReloadAsync()
        {
            if (busy) return;
            busy = true;
            refresh.Enabled = false;
            status.ForeColor = SystemColors.ControlText;
            status.Text = "Loading raid history...";
            try
            {
                var records = await Task.Run(() => store.Load());
                if (IsDisposed) return;
                summaries = RaidSummary.FromRecords(records);
                RenderRows();
                status.Text = records.Count == 0
                    ? "No raids recorded yet. Connect your Incoming Raid and Raid Ended actions to start tracking."
                    : summaries.Count + " streamers · " + records.Count + " raids recorded since " +
                        records.Min(record => record.At).ToLocalTime().ToString("g") + ". Viewers are totals, not unique people.";
            }
            catch (Exception ex)
            {
                context.LogError(ex.ToString());
                if (!IsDisposed)
                {
                    status.ForeColor = Color.Firebrick;
                    status.Text = ex.Message;
                }
            }
            finally
            {
                busy = false;
                if (!IsDisposed) refresh.Enabled = true;
            }
        }

        private void RenderRows()
        {
            var table = new DataTable();
            table.Columns.Add("Streamer", typeof(string));
            table.Columns.Add("Raids sent", typeof(long));
            table.Columns.Add("Raids received", typeof(long));
            table.Columns.Add("Viewers sent", typeof(long));
            table.Columns.Add("Viewers received", typeof(long));
            table.Columns.Add("Last sent", typeof(DateTime));
            table.Columns.Add("Last received", typeof(DateTime));
            table.Columns.Add("Twitch ID", typeof(string));

            string filter = search.Text.Trim();
            foreach (var row in summaries.Where(row =>
                row.Name.IndexOf(filter, StringComparison.OrdinalIgnoreCase) >= 0 ||
                row.UserId.IndexOf(filter, StringComparison.Ordinal) >= 0))
            {
                table.Rows.Add(
                    row.Name,
                    row.Sent,
                    row.Received,
                    row.ViewersSent,
                    row.ViewersReceived,
                    row.LastSent.HasValue ? (object)row.LastSent.Value.LocalDateTime : DBNull.Value,
                    row.LastReceived.HasValue ? (object)row.LastReceived.Value.LocalDateTime : DBNull.Value,
                    row.UserId
                );
            }

            var oldTable = grid.DataSource as DataTable;
            grid.DataSource = table;
            if (oldTable != null) oldTable.Dispose();

            foreach (DataGridViewColumn column in grid.Columns)
            {
                column.DefaultCellStyle.NullValue = "—";
                if (column.ValueType == typeof(long)) column.DefaultCellStyle.Format = "N0";
                if (column.ValueType == typeof(DateTime)) column.DefaultCellStyle.Format = "g";
            }
        }
    }
}