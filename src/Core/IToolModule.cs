using System.Windows.Forms;

namespace StreamTools.Core
{
    public interface IToolModule
    {
        ModuleManifest Manifest { get; }
        string Title { get; }
        Control CreateView(ToolContext context);
    }
}