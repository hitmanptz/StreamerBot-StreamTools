using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows.Forms;
using StreamTools.Core;

namespace StreamTools.Modules.AutoShoutouts
{
    public sealed class AutoShoutoutsView : UserControl
    {
        private readonly ToolContext context;
        private readonly AutoShoutoutsStore store;
        private readonly TextBox login = new TextBox { Dock = DockStyle.Fill, MaxLength = 26 };
        private readonly Button add = new Button { Text = "Add", AutoSize = true };
        private readonly Button remove = new Button { Text = "Remove selected", AutoSize = true, Enabled = false };
        private readonly Button refresh = new Button { Text = "Refresh", AutoSize = true };
        private readonly Label count = new Label { AutoSize = true, Anchor = AnchorStyles.Left };
        private readonly Label status = new Label { AutoSize = true, Dock = DockStyle.Fill };
        private readonly ListView list = new ListView
        {
            Dock = DockStyle.Fill,
            View = View.Details,
            FullRowSelect = true,
            MultiSelect = false,
            HideSelection = false
        };
        private bool busy;
        private string successMessage;

        public AutoShoutoutsView(ToolContext context)
        {
            this.context = context;
            store = new AutoShoutoutsStore(Path.Combine(context.DataFolder, "PeterTTX_Data", "auto_shoutout.json"));
            list.Columns.Add("Streamer", 340);
            list.Columns.Add("Twitch user ID", 180);

            var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 5 };
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            layout.Controls.Add(new Label
            {
                Text = "Give your regulars an automatic shoutout. Changes save immediately.",
                AutoSize = true,
                Margin = new Padding(0, 0, 0, 12)
            }, 0, 0);

            var entry = new TableLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, ColumnCount = 3 };
            entry.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            entry.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            entry.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            entry.Controls.Add(new Label { Text = "Twitch username", AutoSize = true, Anchor = AnchorStyles.Left }, 0, 0);
            login.AccessibleName = "Twitch username";
            entry.Controls.Add(login, 1, 0);
            entry.Controls.Add(add, 2, 0);
            layout.Controls.Add(entry, 0, 1);

            layout.Controls.Add(list, 0, 2);

            var actions = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true };
            actions.Controls.Add(remove);
            actions.Controls.Add(refresh);
            actions.Controls.Add(count);
            layout.Controls.Add(actions, 0, 3);

            status.Text = "Loading...";
            status.Margin = new Padding(3, 10, 3, 3);
            layout.Controls.Add(status, 0, 4);
            Controls.Add(layout);

            Load += async (sender, e) => await RunAsync(() => ReloadAsync(), "Loading...");
            refresh.Click += async (sender, e) => await RunAsync(() => ReloadAsync(), "Refreshing...");
            add.Click += async (sender, e) => await AddAsync();
            login.KeyDown += async (sender, e) =>
            {
                if (e.KeyCode != Keys.Enter) return;
                e.SuppressKeyPress = true;
                if (!busy) await AddAsync();
            };
            list.SelectedIndexChanged += (sender, e) => remove.Enabled = !busy && list.SelectedItems.Count == 1;
            remove.Click += async (sender, e) =>
            {
                if (list.SelectedItems.Count != 1) return;
                var selected = list.SelectedItems[0];
                if (MessageBox.Show(this, "Remove " + selected.Text + " from Auto Shoutouts?",
                    "Remove streamer", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
                string id = (string)selected.Tag;
                await RunAsync(async () =>
                {
                    bool changed = await Task.Run(() => store.Remove(id));
                    await ReloadAsync();
                    successMessage = changed ? "Streamer removed." : "Streamer was already removed.";
                }, "Removing...");
            };
        }

        private async Task AddAsync()
        {
            string input = login.Text.Trim().TrimStart('@').ToLowerInvariant();
            await RunAsync(async () =>
            {
                if (!Regex.IsMatch(input, "^[a-z0-9_]{1,25}$"))
                    throw new InvalidOperationException("Enter a Twitch username, such as PeterTTX (not a URL).");
                var user = await Task.Run(() => context.FindByLogin(input));
                if (user == null || string.IsNullOrWhiteSpace(user.Id))
                    throw new InvalidOperationException("Twitch user not found. Check the name and your Twitch connection.");
                bool changed = await Task.Run(() => store.Add(user.Id));
                if (!IsDisposed) login.Clear();
                await ReloadAsync();
                successMessage = changed ? "Added " + user.Name + "." : user.Name + " is already on the list.";
            }, "Adding...");
            if (!IsDisposed) login.Focus();
        }

        private async Task ReloadAsync()
        {
            var rows = await Task.Run(() =>
            {
                var users = new List<ToolUser>();
                foreach (string id in store.Load())
                {
                    ToolUser user = null;
                    try { user = context.FindById(id); }
                    catch (Exception ex) { context.LogError("Name lookup failed for " + id + ": " + ex.Message); }
                    users.Add(new ToolUser(id, user == null || string.IsNullOrWhiteSpace(user.Name)
                        ? "[Name unavailable]" : user.Name));
                }
                return users.OrderBy(user => user.Name, StringComparer.OrdinalIgnoreCase).ToList();
            });
            if (IsDisposed) return;

            list.BeginUpdate();
            list.Items.Clear();
            foreach (var user in rows)
            {
                var item = new ListViewItem(user.Name) { Tag = user.Id };
                item.SubItems.Add(user.Id);
                list.Items.Add(item);
            }
            list.EndUpdate();

            count.Text = rows.Count + (rows.Count == 1 ? " streamer" : " streamers");
            successMessage = rows.Count == 0 ? "Your list is empty. Add a streamer above." : "List is up to date.";
        }

        private async Task RunAsync(Func<Task> operation, string message)
        {
            if (busy || IsDisposed) return;
            busy = true;
            add.Enabled = remove.Enabled = refresh.Enabled = login.Enabled = false;
            status.ForeColor = SystemColors.ControlText;
            status.Text = message;
            successMessage = "Done.";
            try
            {
                await operation();
                if (!IsDisposed) status.Text = successMessage;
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
                if (!IsDisposed)
                {
                    add.Enabled = refresh.Enabled = login.Enabled = true;
                    remove.Enabled = list.SelectedItems.Count == 1;
                }
            }
        }
    }
}