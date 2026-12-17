using System;
using System.Collections.Generic;

namespace StreamTools.Core
{
    public sealed class ToolContext
    {
        public string DataFolder { get; set; }
        public Func<string, ToolUser> FindByLogin { get; set; }
        public Func<string, ToolUser> FindById { get; set; }
        public Func<IList<ToolAction>> GetActions { get; set; }
        public Action<string> LogError { get; set; }
    }
}