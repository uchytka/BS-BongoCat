using Zenject;

namespace NoteCutKeypress.Installers
{
    internal class GameplayInstaller : Installer
    {
        public override void InstallBindings()
        {
            Container.BindInterfacesTo<NoteCutKeyListener>().AsSingle();
        }
    }
}
