using Sandbox;
using System.Collections.Generic;
using System.Linq;

namespace LightRP;

/// <summary>
/// Shared build/access whitelist.
/// This is intentionally generic so it can be reused later for doors, props, bases and other owned systems.
/// </summary>
public sealed class LightRPBuildAccessSystem : Component
{
	public static LightRPBuildAccessSystem Instance { get; private set; }

	[Sync] public string AccessData { get; set; } = "";

	Dictionary<string, HashSet<string>> Access = new();

	protected override void OnStart()
	{
		Instance = this;
		ParseAccessData();
	}

	protected override void OnUpdate()
	{
		if ( Instance == null )
			Instance = this;

		ParseAccessData();
	}

	public static LightRPBuildAccessSystem GetOrCreate()
	{
		if ( Instance.IsValid() )
			return Instance;

		var existing = Game.ActiveScene.GetAllComponents<LightRPBuildAccessSystem>().FirstOrDefault();
		if ( existing.IsValid() )
		{
			Instance = existing;
			return existing;
		}

		var obj = new GameObject( true, "LightRP Build Access System" );
		var system = obj.Components.Create<LightRPBuildAccessSystem>();
		obj.NetworkSpawn();

		Instance = system;
		return system;
	}

	void ParseAccessData()
	{
		var parsed = new Dictionary<string, HashSet<string>>();

		if ( !string.IsNullOrWhiteSpace( AccessData ) )
		{
			var entries = AccessData.Split( ';', System.StringSplitOptions.RemoveEmptyEntries );

			foreach ( var entry in entries )
			{
				var bits = entry.Split( ':', System.StringSplitOptions.RemoveEmptyEntries );

				if ( bits.Length != 2 )
					continue;

				var owner = bits[0];
				var target = bits[1];

				if ( string.IsNullOrWhiteSpace( owner ) || string.IsNullOrWhiteSpace( target ) )
					continue;

				if ( !parsed.ContainsKey( owner ) )
					parsed[owner] = new HashSet<string>();

				parsed[owner].Add( target );
			}
		}

		Access = parsed;
	}

	void RebuildAccessData()
	{
		var entries = new List<string>();

		foreach ( var owner in Access )
		{
			foreach ( var target in owner.Value )
			{
				if ( !string.IsNullOrWhiteSpace( owner.Key ) && !string.IsNullOrWhiteSpace( target ) )
					entries.Add( $"{owner.Key}:{target}" );
			}
		}

		AccessData = string.Join( ";", entries );
	}

	public bool HasAccess( string ownerSteamId, string targetSteamId )
	{
		if ( string.IsNullOrWhiteSpace( ownerSteamId ) || string.IsNullOrWhiteSpace( targetSteamId ) )
			return false;

		if ( ownerSteamId == targetSteamId )
			return true;

		if ( !Access.TryGetValue( ownerSteamId, out var list ) )
			return false;

		return list.Contains( targetSteamId );
	}

	public bool IsWhitelisted( string ownerSteamId, string targetSteamId )
	{
		return HasAccess( ownerSteamId, targetSteamId ) && ownerSteamId != targetSteamId;
	}

	[Rpc.Host]
	public void ToggleWhitelist( string ownerSteamId, string targetSteamId )
	{
		if ( string.IsNullOrWhiteSpace( ownerSteamId ) || string.IsNullOrWhiteSpace( targetSteamId ) )
			return;

		if ( ownerSteamId == targetSteamId )
			return;

		ParseAccessData();

		if ( !Access.ContainsKey( ownerSteamId ) )
			Access[ownerSteamId] = new HashSet<string>();

		if ( Access[ownerSteamId].Contains( targetSteamId ) )
			Access[ownerSteamId].Remove( targetSteamId );
		else
			Access[ownerSteamId].Add( targetSteamId );

		RebuildAccessData();
	}

	public static bool PlayerHasAccess( string ownerSteamId, string targetSteamId )
	{
		var system = GetOrCreate();
		return system.HasAccess( ownerSteamId, targetSteamId );
	}

	public static bool PlayerIsWhitelisted( string ownerSteamId, string targetSteamId )
	{
		var system = GetOrCreate();
		return system.IsWhitelisted( ownerSteamId, targetSteamId );
	}
}
