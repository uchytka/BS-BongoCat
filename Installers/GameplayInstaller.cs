using Zenject;

namespace NoteCutKeypress.Installers
{
    /// <summary>
    /// SiraUtil gameplay installer – runs when a local player starts a map.
    /// </summary>
    internal class GameplayInstaller : Installer
    {
        public override void InstallBindings()
        {
            // IInitializable + IDisposable so we subscribe/unsubscribe cleanly.
            Container.BindInterfacesTo<NoteCutKeyListener>().AsSingle();
        }
    }
}
