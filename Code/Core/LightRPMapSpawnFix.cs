using Sandbox;
using System.Linq;
using System.Threading.Tasks;

namespace LightRP;

public sealed class LightRPMapSpawnFix : Component, Component.INetworkListener
{
	public async void OnActive( Connection connection )
	{
		await Task.Delay( 250 );

		var playerObject = Scene.GetAllObjects( true )
			.FirstOrDefault( x => x.Network?.Owner == connection );

		if ( playerObject == null )
		{
			Log.Warning( $"[LightRP] Could not find spawned player for {connection.DisplayName}" );
			return;
		}

		var spawns = Scene.GetAllObjects( true )
			.Where( x =>
				x.Name.ToLower().Contains( "info_player_start" ) ||
				x.Name.ToLower().Contains( "player_start" ) ||
				x.Name.ToLower().Contains( "spawn" )
			)
			.ToList();

		if ( spawns.Count <= 0 )
		{
			Log.Warning( "[LightRP] No map spawns found." );
			return;
		}

		var spawn = spawns[Game.Random.Int( 0, spawns.Count - 1 )];

		playerObject.WorldPosition = spawn.WorldPosition;
		playerObject.WorldRotation = spawn.WorldRotation;

		Log.Info( $"[LightRP] Spawned {connection.DisplayName} at {spawn.Name}" );
	}
}
