using Abstract;

public class AdsFreeManager : PreloadableSingleton<AdsFreeManager> {
    public IAdsFreeProvider AdsFreeProvider { get; private set; }

    protected override void OnFirstInit() {
        base.OnFirstInit();
        
        AdsFreeProvider = new AdsFreeProviderMock();
       
        
        AdsFreeProvider.Init();
    }
}
