using System.Collections.Generic;
using System.Data;
using System.Drawing;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;

namespace StreamTools.Core
{
    public sealed class AboutModulesView : UserControl
    {
        public AboutModulesView(IEnumerable<IToolModule> modules)
        {
            var moduleList = modules.ToList();

            var layout = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 3
            };
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            layout.Controls.Add(new Label
            {
                Text = "Loaded modules and contributor credits embedded in StreamTools.dll.",
                AutoSize = true,
                Margin = new Padding(0, 0, 0, 12)
            }, 0, 0);

            var grid = new DataGridView
            {
                Dock = DockStyle.Fill,
                ReadOnly = true,
                AllowUserToAddRows = false,
                AllowUserToDeleteRows = false,
                AllowUserToResizeRows = false,
                RowHeadersVisible = false,
                SelectionMode = DataGridViewSelectionMode.FullRowSelect,
                AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
                BackgroundColor = SystemColors.Window,
                BorderStyle = BorderStyle.FixedSingle,
                DataSource = BuildTable(moduleList)
            };

            grid.DataBindingComplete += (sender, e) =>
            {
                if (grid.Columns["Version"] != null)
                {
                    grid.Columns["Version"].AutoSizeMode = DataGridViewAutoSizeColumnMode.AllCells;
                }
            };

            layout.Controls.Add(grid, 0, 1);

            var assemblyVersion = Assembly.GetExecutingAssembly().GetName().Version;
            layout.Controls.Add(new Label
            {
                Text = $"StreamTools Host v{assemblyVersion} · {moduleList.Count} module(s) loaded",
                AutoSize = true,
                ForeColor = SystemColors.GrayText,
                Margin = new Padding(0, 10, 0, 0)
            }, 0, 2);

            Controls.Add(layout);
        }

        private static DataTable BuildTable(IEnumerable<IToolModule> modules)
        {
            var table = new DataTable();
            table.Columns.Add("Module", typeof(string));
            table.Columns.Add("Version", typeof(string));
            table.Columns.Add("Author", typeof(string));
            table.Columns.Add("Collaborators", typeof(string));

            foreach (var module in modules)
            {
                var manifest = module.Manifest ?? new ModuleManifest { Name = module.Title };
                var collaborators = (manifest.Collaborators != null && manifest.Collaborators.Count > 0)
                    ? string.Join(", ", manifest.Collaborators)
                    : "—";

                table.Rows.Add(
                    string.IsNullOrWhiteSpace(manifest.Name) ? module.Title : manifest.Name,
                    string.IsNullOrWhiteSpace(manifest.Version) ? "—" : manifest.Version,
                    string.IsNullOrWhiteSpace(manifest.Author) ? "—" : manifest.Author,
                    collaborators
                );
            }

            return table;
        }
    }
}