namespace StreamTools.Core
{
    public sealed class ToolAction
    {
        public string Id { get; private set; }
        public string Name { get; private set; }
        public string Group { get; private set; }
        public bool Enabled { get; private set; }

        public ToolAction(string id, string name, string group, bool enabled)
        {
            Id = id ?? "";
            Name = name ?? "";
            Group = group ?? "";
            Enabled = enabled;
        }
    }
}
