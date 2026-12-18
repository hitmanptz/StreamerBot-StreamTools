using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace StreamTools.Core
{
    public sealed class StreamToolsWindow : Form
    {
        public StreamToolsWindow(ToolContext context, IEnumerable<IToolModule> modules)
        {
            Text = "Stream Tools";
            Font = new Font("Segoe UI", 10F);
            AutoScaleMode = AutoScaleMode.Dpi;
            ClientSize = new Size(1060, 620);
            MinimumSize = new Size(640, 440);
            StartPosition = FormStartPosition.CenterScreen;

            var moduleList = modules.ToList();
            var tabs = new TabControl { Dock = DockStyle.Fill, Padding = new Point(16, 8) };

            foreach (var module in moduleList)
            {
                var page = new TabPage(module.Title) { Padding = new Padding(16) };
                var view = module.CreateView(context);
                view.Dock = DockStyle.Fill;
                page.Controls.Add(view);
                tabs.TabPages.Add(page);
            }

            var aboutPage = new TabPage("About") { Padding = new Padding(16) };
            var aboutView = new AboutModulesView(moduleList) { Dock = DockStyle.Fill };
            aboutPage.Controls.Add(aboutView);
            tabs.TabPages.Add(aboutPage);

            Controls.Add(tabs);
        }
    }
}