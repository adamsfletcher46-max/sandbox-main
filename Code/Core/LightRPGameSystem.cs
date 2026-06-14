using Sandbox;

public sealed class LightRPGameSystem : GameObjectSystem<LightRPGameSystem>, ISceneStartup
{
	public LightRPGameSystem( Scene scene ) : base( scene )
	{
	}

	void ISceneStartup.OnHostInitialize()
	{
		Log.Info( "[LightRP] Host initialized." );

		Networking.CreateLobby( new Sandbox.Network.LobbyConfig
		{
			MaxPlayers = 32,
			Privacy = Sandbox.Network.LobbyPrivacy.Public,
			Name = "Light Roleplay"
		} );

		Log.Info( "[LightRP] Public lobby requested." );
	}

	void ISceneStartup.OnClientInitialize()
	{
		Log.Info( "[LightRP] Client initialized." );
	}
}
