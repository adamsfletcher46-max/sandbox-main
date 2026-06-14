using Sandbox;
using System.Linq;
using System.Threading.Tasks;

namespace LightRP;

public sealed class LightRPPlayerSetup : Component
{
	protected override async void OnStart()
	{
		await Task.Delay( 500 );

		foreach ( var connection in Connection.All )
		{
			var existing = Scene.GetAllComponents<LightRPData>()
				.FirstOrDefault( x => x.SteamId == connection.SteamId.ToString() );

			if ( existing != null )
				continue;

			var playerObject = Scene.GetAllObjects( true )
				.FirstOrDefault( x =>
					x.Network?.Owner == connection &&
					x.Components.Get<LightRPData>() == null &&
					x.Components.Get<SkinnedModelRenderer>() != null
				);

			if ( playerObject == null )
			{
				Log.Warning( $"[LightRP] Could not find player object for {connection.DisplayName}" );
				continue;
			}

			var data = playerObject.Components.GetOrCreate<LightRPData>();

			data.IsRealPlayer = true;
			data.SteamId = connection.SteamId.ToString();
			data.PlayerName = string.IsNullOrWhiteSpace( connection.DisplayName )
				? "Player"
				: connection.DisplayName;

			await WebAPI.LoadPlayer( data, data.SteamId );

			Log.Info( $"[LightRP] Loaded {data.PlayerName} ({data.Job}, ${data.Money})" );
		}
	}
}
