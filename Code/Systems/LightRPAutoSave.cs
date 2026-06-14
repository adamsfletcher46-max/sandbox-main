using Sandbox;
using LightRP;
public sealed class LightRPAutoSave : Component
{
	[Property] public float AutoSaveSeconds { get; set; } = 300f; // 5 mins
	[Property] public float SalarySeconds { get; set; } = 60f;

	private LightRPData Data;
	private TimeUntil NextSave;
	private TimeUntil NextSalary;

	protected override void OnStart()
	{
		Data = Components.Get<LightRPData>( true );

		NextSave = AutoSaveSeconds;
		NextSalary = SalarySeconds;

		Log.Info( "[LightRP] AutoSave started." );
	}

	protected override async void OnUpdate()
	{
		if ( Data == null || !Data.IsRealPlayer )
			return;

		// 💰 Salary (NO DB SAVE HERE)
		if ( NextSalary )
		{
			var salary = Data.GetSalary();
			Data.Money += salary;

			Log.Info( $"[LightRP] Salary +${salary} → {Data.PlayerName} (${Data.Money})" );

			NextSalary = SalarySeconds;
		}

		// 💾 Autosave (ONLY SAVE HERE)
		if ( NextSave )
		{
			Log.Info( $"[LightRP] Autosaving {Data.PlayerName} (${Data.Money})" );

			await WebAPI.SavePlayer( Data );

			NextSave = AutoSaveSeconds;
		}
	}

	protected override async void OnDestroy()
	{
		if ( Data != null && Data.IsRealPlayer )
		{
			Log.Info( $"[LightRP] Saving on disconnect: {Data.PlayerName}" );
			LightRPOnlinePlayers.RemoveBySteamId( Data.SteamId ); 
			await WebAPI.SavePlayer( Data );
		}
	}
}
