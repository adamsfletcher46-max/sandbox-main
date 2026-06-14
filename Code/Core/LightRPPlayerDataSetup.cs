using Sandbox;
using System.Linq;
using System.Threading.Tasks;

namespace LightRP;

public sealed class LightRPPlayerDataSetup : Component, Component.INetworkListener
{
	public async void OnActive( Connection connection )
	{
		await Task.Delay( 500 );

		if ( Networking.IsHost )
		{
			LightRPJobSystem.GetOrCreate();
		}

		var steamId = connection.SteamId.ToString();

		var existing = Scene.GetAllComponents<LightRPData>()
			.FirstOrDefault( x => x.SteamId == steamId );

		if ( existing != null )
			return;

		var dataObject = new GameObject( false, $"LightRP Data - {connection.DisplayName}" );

		var data = dataObject.Components.GetOrCreate<LightRPData>();

		data.IsRealPlayer = true;
		data.SteamId = steamId;
		data.PlayerName = string.IsNullOrWhiteSpace( connection.DisplayName )
			? "Player"
			: connection.DisplayName;

		await WebAPI.LoadPlayer( data, data.SteamId );

		if ( string.IsNullOrWhiteSpace( data.PlayerName ) || data.PlayerName == "Player" )
			data.PlayerName = connection.DisplayName ?? "Player";

		// LightRP rule:
		// Players always spawn back as Citizen when joining the server.
		// Money, bank, rank, avatar, forum data etc still load normally.
		// This prevents vote-locked/restricted jobs being kept between sessions.
		data.Job = "Citizen";

		dataObject.NetworkSpawn();

		// Save it back so the website/database also knows they are no longer in the old job.
		_ = WebAPI.SavePlayer( data );

		Log.Info( $"[LightRP] Loaded {data.PlayerName} ({data.Job}, ${data.Money})" );
	}

	public async void OnDisconnected( Connection connection )
	{
		var steamId = connection.SteamId.ToString();

		var data = Scene.GetAllComponents<LightRPData>()
			.FirstOrDefault( x => x.SteamId == steamId );

		if ( data != null )
		{
			await WebAPI.SavePlayer( data );
			data.GameObject.Destroy();
		}
	}
}
