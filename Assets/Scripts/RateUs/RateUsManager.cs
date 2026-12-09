using System;
using System.Globalization;
using Abstract;
using Managers;
using UnityEngine;

public class RateUsManager : PreloadableSingleton<RateUsManager> {
	public static int RateUsCooldown = 3;
	
	public IRateUsProvider Provider;
    [HideInInspector] public string RateUsSource;

    protected override void OnFirstInit() {
        base.OnFirstInit();

        Provider = new RateUsMockProvider();

    }

    public void TryShowDialog(string rateUsSource) {
	    var lastRateUsShowed = DateTime.Parse(SaveLoadManager.CurrentSave.LastTimeRateUsShowed, CultureInfo.InvariantCulture);
	    var wasRated = SaveLoadManager.CurrentSave.WasRated;
	    if (wasRated) return;
	    if ((DateTime.Now - lastRateUsShowed).Days < RateUsCooldown) return;
	    RateUsSource = rateUsSource;
        DialogsManager.Instance.ShowDialog(typeof(RateUsDialog));
    }
}