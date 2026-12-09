using System.Collections.Generic;
using Abstract;

public class ZhukovskyAnalyticsManager : PreloadableSingleton<ZhukovskyAnalyticsManager> {
	
	public IAnalyticsProvider AnalyticProvider { get; private set; }
	protected override void OnFirstInit() {
		base.OnFirstInit();
		AnalyticProvider = new AnalyticsProviderMock();
	}


	public void SendCustomEvent(string eventName, Dictionary<string, object> data, bool bSendEventBuffer = false) {
		AnalyticProvider.SendEvent(eventName, data, bSendEventBuffer);
	}
}