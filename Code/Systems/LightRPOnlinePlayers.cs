using Sandbox;
using LightRP;
using System.Collections.Generic;
using System.Linq;

public static class LightRPOnlinePlayers
{
	public static readonly List<LightRPData> Players = new();

	public static void Add( LightRPData data )
	{
		if ( data == null || string.IsNullOrWhiteSpace( data.SteamId ) )
			return;

		Players.RemoveAll( x => x == null || x.SteamId == data.SteamId );
		Players.Add( data );
	}

	public static LightRPData FindBySteamId( string steamId )
	{
		return Players.FirstOrDefault( x => x != null && x.SteamId == steamId );
	}

	public static void RemoveBySteamId( string steamId )
	{
		Players.RemoveAll( x => x == null || x.SteamId == steamId );
	}

	public static List<LightRPData> GetAll()
	{
		return Players
			.Where( x => x != null && x.IsRealPlayer )
			.ToList();
	}

	public static void Cleanup()
	{
		Players.RemoveAll( x => x == null || !x.IsRealPlayer );
	}
}
