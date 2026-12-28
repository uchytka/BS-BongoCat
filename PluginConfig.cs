using System.Runtime.CompilerServices;
using IPA.Config.Stores;

[assembly: InternalsVisibleTo(GeneratedStore.AssemblyVisibilityTarget)]

namespace NoteCutKeypress
{
    /// <summary>
    /// User-editable settings written to UserData/NoteCutKeypress.json
    /// </summary>
    internal class PluginConfig
    {
        /// <summary>Master enable switch.</summary>
        public virtual bool Enabled { get; set; } = true;

        /// <summary>
        /// Keyboard fallback only (when Bongo Cat named pipe is not connected).
        /// Primary path uses pipe BongoCatxTheFarmerWasReplaced.
        /// </summary>
        public virtual string LeftHandKey { get; set; } = "F13";

        /// <summary>Keyboard fallback for right-hand notes.</summary>
        public virtual string RightHandKey { get; set; } = "F14";

        /// <summary>
        /// Also fire on burst-slider head notes (chain heads).
        /// Slider element beads are never counted.
        /// </summary>
        public virtual bool IncludeBurstSliderHeads { get; set; } = true;
    }
}
