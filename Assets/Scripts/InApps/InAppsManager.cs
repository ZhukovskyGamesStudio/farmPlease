using Abstract;

public class InAppsManager : PreloadableSingleton<InAppsManager> {
    public IInAppsProvider InAppsProvider { get; private set; }

    protected override void OnFirstInit()
    {
        base.OnFirstInit();

        InAppsProvider = new InAppsProviderMock();
        
       
        InAppsProvider.Init();
    }
}
