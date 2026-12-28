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

            Log.Info("NoteCutKeypress initializing (target BS 1.40.8).");
        }

        [OnStart]
        public void OnApplicationStart()
        {
            Taps = new BongoTapService();
            Taps.Start();

            Log.Info(
                $"NoteCutKeypress started. Enabled={ModConfig?.Enabled}, " +
                $"keys L={ModConfig?.LeftHandKey}/R={ModConfig?.RightHandKey} " +
                "(used only as keyboard fallback; prefer Bongo named pipe).");
        }

        [OnExit]
        public void OnApplicationQuit()
        {
            Taps?.Dispose();
            Taps = null;
        }
    }
}
