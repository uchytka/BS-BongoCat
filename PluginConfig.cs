using System.Runtime.CompilerServices;
using IPA.Config.Stores;

[assembly: InternalsVisibleTo(GeneratedStore.AssemblyVisibilityTarget)]

namespace NoteCutKeypress
{
    internal class PluginConfig
    {
        public virtual bool Enabled { get; set; } = true;

        /// <summary>Also count chain heads. Chain links are never counted.</summary>
        public virtual bool IncludeBurstSliderHeads { get; set; } = true;
    }
}
