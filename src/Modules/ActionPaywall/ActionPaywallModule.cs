using System.Windows.Forms;
using StreamTools.Core;

namespace StreamTools.Modules.ActionPaywall
{
    public sealed class ActionPaywallModule : IToolModule
    {
        public ModuleManifest Manifest { get; } = ModuleManifest.LoadFor(typeof(ActionPaywallModule));
        public string Title => Manifest.Name ?? "Action Paywall";
        public Control CreateView(ToolContext context) => new ActionPaywallView(context);
    }
}
