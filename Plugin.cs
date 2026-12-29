using IPA;
using IPA.Config.Stores;
using NoteCutKeypress.Installers;
using SiraUtil.Zenject;
using IPALogger = IPA.Logging.Logger;

namespace NoteCutKeypress
{
    [Plugin(RuntimeOptions.SingleStartInit)]
    public class Plugin
    {
        internal static IPALogger Log { get; private set; }
        internal static PluginConfig ModConfig { get; private set; }
        internal static BongoTapService Taps { get; private set; }

        [Init]
        public void Init(IPALogger logger, IPA.Config.Config conf, Zenjector zenjector)
        {
            Log = logger;
            ModConfig = conf.Generated<PluginConfig>();
            zenjector.UseLogger(logger);
            zenjector.Install<GameplayInstaller>(Location.Player);
        }

        [OnStart]
        public void OnApplicationStart()
        {
            Taps = new BongoTapService();
            Taps.Start();
            Log?.Info("NoteCutKeypress started. Cuts are counted off the render path.");
        }

        [OnExit]
        public void OnApplicationQuit()
        {
            Taps?.Dispose();
            Taps = null;
        }
    }
}
