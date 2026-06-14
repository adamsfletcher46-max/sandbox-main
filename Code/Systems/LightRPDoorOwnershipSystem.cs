using Sandbox;
using Sandbox.Npcs;
using System;
using System.Collections.Generic;
using System.Linq;

namespace LightRP;

/// <summary>
/// Runtime-only door ownership.
/// Ownership is synced through static RPC wrappers because instance RPC methods cause S&Box wrapper compile errors.
/// Door IDs are auto-assigned at runtime from the "doors" prefab/object where possible.
/// </summary>
public sealed class LightRPDoorOwnershipSystem : Sandbox.Component, Sandbox.Component.INetworkListener
{
	public static LightRPDoorOwnershipSystem Instance { get; private set; }

	// Format: doorId|ownerSteamId|ownerName;doorId|ownerSteamId|ownerName
	public string OwnershipData { get; set; } = "";

	// Format: doorId|1|direction;doorId|0|direction
	public string DoorStateData { get; set; } = "";

	// Format: doorId;doorId;doorId
	// If a door id is in this set, it is unlocked. If not, it is locked.
	public string DoorLockData { get; set; } = "";

	Dictionary<string, DoorOwnerInfo> Ownership = new();
	Dictionary<string, DoorVisualInfo> DoorVisuals = new();
	HashSet<string> UnlockedDoors = new();
	HashSet<string> LockedGovernmentDoors = new();

	bool AutoDoorIdsAssigned;
	bool RuntimeDoorResetApplied;

	[Property, Group( "LightRP" )] public bool ClearAllDoorsOnStart { get; set; } = true;

	protected override void OnStart()
	{
		Instance = this;

		// Force this back on. Serialized scene values can override the code default.
		ClearAllDoorsOnStart = true;

		AssignAutomaticDoorIds();

		// Clear on EVERY local instance, not just Networking.IsHost.
		// In the editor/client preview the UI can read from a local receiver instance,
		// so host-only clearing can leave old serialized owners visible.
		if ( ClearAllDoorsOnStart )
		{
			ResetAllDoorsRuntime();
			RuntimeDoorResetApplied = true;
			ApplyVisualStatesToAllDoors();
			return;
		}

		ParseOwnershipData();
		ParseDoorStateData();
		ParseDoorLockData();
		ApplyVisualStatesToAllDoors();
	}

	protected override void OnUpdate()
	{
		if ( Instance == null )
			Instance = this;

		// Force this back on. Serialized scene values can override the code default.
		ClearAllDoorsOnStart = true;

		if ( !AutoDoorIdsAssigned )
			AssignAutomaticDoorIds();

		// Only reset once per local instance. Do not keep clearing every update,
		// otherwise nobody can buy/own normal doors during the current session.
		if ( ClearAllDoorsOnStart && !RuntimeDoorResetApplied )
		{
			ResetAllDoorsRuntime();
			RuntimeDoorResetApplied = true;
			ApplyVisualStatesToAllDoors();
			return;
		}

		ParseOwnershipData();
		ParseDoorStateData();
		ParseDoorLockData();
	}

	public void OnDisconnected( Connection connection )
	{
		if ( !Networking.IsHost || connection == null )
			return;

		ClearDoorsOwnedBy( connection.SteamId.ToString() );
	}

	public static LightRPDoorOwnershipSystem Get()
	{
		if ( Instance != null )
			return Instance;

		var scene = Game.ActiveScene;

		if ( scene == null )
			return null;

		var existing = scene.GetAllComponents<LightRPDoorOwnershipSystem>().FirstOrDefault();

		if ( existing != null )
		{
			Instance = existing;
			return existing;
		}

		// Clients also need a local receiver for the broadcast ownership strings.
		// Without this, buying works on the host but clients keep showing "For Sale".
		var obj = new GameObject( true, Networking.IsHost ? "LightRP Door Ownership System" : "LightRP Door Ownership System Client" );
		var system = obj.Components.Create<LightRPDoorOwnershipSystem>();

		if ( Networking.IsHost )
			obj.NetworkSpawn();

		Instance = system;
		return system;
	}

	public static LightRPDoorOwnershipSystem GetOrCreate()
	{
		return Get();
	}

	public void AssignAutomaticDoorIds()
	{
		AssignSceneDoorIds( Scene ?? Game.ActiveScene );
		AutoDoorIdsAssigned = true;
	}

	public static void AssignSceneDoorIds( Scene scene )
	{
		if ( scene == null )
			return;

		var allDoors = scene.GetAllComponents<LightRPOwnableDoor>()
			.Where( x => x != null && x.GameObject != null && x.GameObject.IsValid() )
			.ToList();

		if ( allDoors.Count <= 0 )
			return;

		var doorRoots = scene.GetAllObjects( true )
			.Where( x => x.IsValid() && IsDoorsRootName( x.Name ) )
			.ToList();

		var doorsToNumber = allDoors;

		if ( doorRoots.Count > 0 )
		{
			doorsToNumber = allDoors
				.Where( door => doorRoots.Any( root => IsChildOfOrSelf( door.GameObject, root ) ) )
				.ToList();
		}

		if ( doorsToNumber.Count <= 0 )
			doorsToNumber = allDoors;

		var orderedDoors = doorsToNumber
			.OrderBy( GetDoorSortKey )
			.ThenBy( x => x.Transform.Position.x )
			.ThenBy( x => x.Transform.Position.y )
			.ThenBy( x => x.Transform.Position.z )
			.ToList();

		var usedIds = new HashSet<string>(
			allDoors
				.Where( x => !string.IsNullOrWhiteSpace( x.DoorId ) )
				.Select( x => x.DoorId.Trim() )
		);

		var index = 1;

		foreach ( var door in orderedDoors )
		{
			if ( !string.IsNullOrWhiteSpace( door.DoorId ) )
				continue;

			string doorId;

			do
			{
				doorId = $"door_{index:000}";
				index++;
			}
			while ( usedIds.Contains( doorId ) );

			door.DoorId = doorId;
			usedIds.Add( doorId );

			Log.Info( $"[LightRP Doors] Auto assigned {doorId} to {GetDoorSortKey( door )}" );
		}
	}

	static bool IsDoorsRootName( string name )
	{
		if ( string.IsNullOrWhiteSpace( name ) )
			return false;

		name = name.Trim().ToLowerInvariant();

		return name == "doors" ||
			name == "door" ||
			name.Contains( "doors prefab" ) ||
			name.Contains( "door prefab" );
	}

	static bool IsChildOfOrSelf( GameObject child, GameObject possibleParent )
	{
		if ( child == null || possibleParent == null )
			return false;

		if ( !child.IsValid() || !possibleParent.IsValid() )
			return false;

		var current = child;

		while ( current != null && current.IsValid() )
		{
			if ( current == possibleParent )
				return true;

			current = current.Parent;
		}

		return false;
	}

	static string GetDoorSortKey( LightRPOwnableDoor door )
	{
		if ( door == null || door.GameObject == null || !door.GameObject.IsValid() )
			return "";

		var names = new List<string>();
		var current = door.GameObject;

		while ( current != null && current.IsValid() )
		{
			names.Add( current.Name ?? "" );
			current = current.Parent;
		}

		names.Reverse();

		var path = string.Join( "/", names );
		var p = door.Transform.Position;

		return $"{path}_{p.x:000000.00}_{p.y:000000.00}_{p.z:000000.00}";
	}


	void ResetAllDoorsRuntime()
	{
		Ownership = new Dictionary<string, DoorOwnerInfo>();
		DoorVisuals = new Dictionary<string, DoorVisualInfo>();
		UnlockedDoors = new HashSet<string>();
		LockedGovernmentDoors = new HashSet<string>();

		OwnershipData = "";
		DoorStateData = "";
		DoorLockData = "";

		var scene = Scene ?? Game.ActiveScene;

		if ( scene != null )
		{
			foreach ( var door in scene.GetAllComponents<LightRPOwnableDoor>() )
			{
				if ( door == null || door.GameObject == null || !door.GameObject.IsValid() )
					continue;

				door.SetNetworkVisualState( false, 1f );
			}
		}

		// Broadcast blank data when host, and also clear this local instance immediately.
		LightRPDoorOwnershipRpc.ReceiveOwnershipData( "" );
		LightRPDoorOwnershipRpc.ReceiveDoorStateData( "" );
		LightRPDoorOwnershipRpc.ReceiveDoorLockData( "" );

		Log.Info( "[LightRP Doors] Cleared all runtime door ownership/state/locks on start." );
	}

	void ParseOwnershipData()
	{
		var parsed = new Dictionary<string, DoorOwnerInfo>();

		if ( !string.IsNullOrWhiteSpace( OwnershipData ) )
		{
			var entries = OwnershipData.Split( ';', StringSplitOptions.RemoveEmptyEntries );

			foreach ( var entry in entries )
			{
				var bits = entry.Split( '|', StringSplitOptions.None );

				if ( bits.Length < 3 )
					continue;

				var doorId = bits[0];
				var ownerSteamId = bits[1];
				var ownerName = bits[2];

				if ( string.IsNullOrWhiteSpace( doorId ) || string.IsNullOrWhiteSpace( ownerSteamId ) )
					continue;

				parsed[doorId] = new DoorOwnerInfo
				{
					DoorId = doorId,
					OwnerSteamId = ownerSteamId,
					OwnerName = ownerName
				};
			}
		}

		Ownership = parsed;
	}

	void ParseDoorStateData()
	{
		var parsed = new Dictionary<string, DoorVisualInfo>();

		if ( !string.IsNullOrWhiteSpace( DoorStateData ) )
		{
			var entries = DoorStateData.Split( ';', StringSplitOptions.RemoveEmptyEntries );

			foreach ( var entry in entries )
			{
				var bits = entry.Split( '|', StringSplitOptions.None );

				if ( bits.Length < 3 )
					continue;

				var doorId = bits[0];

				if ( string.IsNullOrWhiteSpace( doorId ) )
					continue;

				var isOpen = bits[1] == "1";
				var direction = 1f;

				if ( float.TryParse( bits[2], out var parsedDirection ) )
					direction = parsedDirection >= 0f ? 1f : -1f;

				parsed[doorId] = new DoorVisualInfo
				{
					DoorId = doorId,
					IsOpen = isOpen,
					Direction = direction
				};
			}
		}

		DoorVisuals = parsed;
	}

	void ParseDoorLockData()
	{
		var parsedUnlocked = new HashSet<string>();
		var parsedLockedGovernment = new HashSet<string>();

		if ( !string.IsNullOrWhiteSpace( DoorLockData ) )
		{
			var entries = DoorLockData.Split( ';', StringSplitOptions.RemoveEmptyEntries );

			foreach ( var entry in entries )
			{
				if ( string.IsNullOrWhiteSpace( entry ) )
					continue;

				var value = entry.Trim();

				if ( value.StartsWith( "!" ) )
				{
					var governmentDoorId = value.Substring( 1 );

					if ( !string.IsNullOrWhiteSpace( governmentDoorId ) )
						parsedLockedGovernment.Add( governmentDoorId );

					continue;
				}

				parsedUnlocked.Add( value );
			}
		}

		UnlockedDoors = parsedUnlocked;
		LockedGovernmentDoors = parsedLockedGovernment;
	}

	void RebuildOwnershipData()
	{
		var entries = new List<string>();

		foreach ( var pair in Ownership.OrderBy( x => x.Key ) )
		{
			var safeName = (pair.Value.OwnerName ?? "").Replace( "|", "" ).Replace( ";", "" );
			entries.Add( $"{pair.Key}|{pair.Value.OwnerSteamId}|{safeName}" );
		}

		OwnershipData = string.Join( ";", entries );
	}

	void RebuildDoorStateData()
	{
		var entries = new List<string>();

		foreach ( var pair in DoorVisuals.OrderBy( x => x.Key ) )
			entries.Add( $"{pair.Key}|{(pair.Value.IsOpen ? "1" : "0")}|{pair.Value.Direction:0}" );

		DoorStateData = string.Join( ";", entries );
	}

	void RebuildDoorLockData()
	{
		var entries = new List<string>();

		entries.AddRange( UnlockedDoors.OrderBy( x => x ) );
		entries.AddRange( LockedGovernmentDoors.OrderBy( x => x ).Select( x => "!" + x ) );

		DoorLockData = string.Join( ";", entries );
	}

	public bool IsOwned( string doorId )
	{
		if ( string.IsNullOrWhiteSpace( doorId ) )
			return false;

		ParseOwnershipData();
		return Ownership.ContainsKey( doorId );
	}

	public bool IsDoorUnlocked( string doorId )
	{
		if ( string.IsNullOrWhiteSpace( doorId ) )
			return false;

		ParseDoorLockData();

		if ( IsGovernmentDoorId( doorId ) )
			return !LockedGovernmentDoors.Contains( doorId );

		return UnlockedDoors.Contains( doorId );
	}

	public string GetOwnerSteamId( string doorId )
	{
		if ( string.IsNullOrWhiteSpace( doorId ) )
			return "";

		ParseOwnershipData();

		return Ownership.TryGetValue( doorId, out var info ) ? info.OwnerSteamId : "";
	}

	public string GetOwnerName( string doorId )
	{
		if ( string.IsNullOrWhiteSpace( doorId ) )
			return "";

		ParseOwnershipData();

		return Ownership.TryGetValue( doorId, out var info ) ? info.OwnerName : "";
	}

	public void RequestBuyDoor( string steamId, string doorId )
	{
		if ( Networking.IsHost )
			HandleBuyDoor( steamId, doorId );
		else
			LightRPDoorOwnershipRpc.RequestBuyDoor( steamId, doorId );
	}

	public void RequestSellDoor( string steamId, string doorId )
	{
		if ( Networking.IsHost )
			HandleSellDoor( steamId, doorId );
		else
			LightRPDoorOwnershipRpc.RequestSellDoor( steamId, doorId );
	}

	public void RequestSetDoorUnlocked( string steamId, string doorId, bool unlocked )
	{
		if ( Networking.IsHost )
			HandleSetDoorUnlocked( steamId, doorId, unlocked );
		else
			LightRPDoorOwnershipRpc.RequestSetDoorUnlocked( steamId, doorId, unlocked );
	}

	public void RequestUseDoor( string steamId, string doorId, float openDirection )
	{
		if ( Networking.IsHost )
			HandleUseDoor( steamId, doorId, openDirection );
		else
			LightRPDoorOwnershipRpc.RequestUseDoor( steamId, doorId, openDirection );
	}


	bool IsGovernmentDoorId( string doorId )
	{
		if ( string.IsNullOrWhiteSpace( doorId ) )
			return false;

		var normalised = doorId.Trim().ToLowerInvariant();

		if ( normalised == "g" ||
			normalised.StartsWith( "g_" ) ||
			normalised.StartsWith( "g-" ) ||
			normalised.StartsWith( "g" ) ||
			normalised.StartsWith( "government_door_" ) ||
			normalised.Contains( "government" ) )
		{
			return true;
		}

		var door = FindDoor( doorId );

		return door != null && door.IsGovernmentDoor();
	}

	bool PlayerCanLockGovernmentDoor( string steamId )
	{
		if ( string.IsNullOrWhiteSpace( steamId ) )
			return false;

		var scene = Scene ?? Game.ActiveScene;

		if ( scene == null )
			return false;

		var data = scene.GetAllComponents<LightRPData>()
			.FirstOrDefault( x => x != null && x.IsRealPlayer && x.SteamId == steamId );

		return LightRPOwnableDoor.IsGovernmentJob( data?.Job );
	}

	public bool PlayerCanUseDoor( string doorId, string steamId )
	{
		if ( string.IsNullOrWhiteSpace( steamId ) )
			return false;

		ParseOwnershipData();
		ParseDoorLockData();

		// Government doors can be opened by anyone while they are not explicitly locked.
		if ( IsGovernmentDoorId( doorId ) )
			return IsDoorUnlocked( doorId );

		if ( !Ownership.ContainsKey( doorId ) )
			return true;

		return UnlockedDoors.Contains( doorId );
	}

	public void HandleBuyDoor( string steamId, string doorId )
	{
		if ( !Networking.IsHost )
			return;

		if ( string.IsNullOrWhiteSpace( steamId ) || string.IsNullOrWhiteSpace( doorId ) )
			return;

		AssignAutomaticDoorIds();

		// Government doors are never buyable.
		if ( IsGovernmentDoorId( doorId ) )
			return;

		ParseOwnershipData();

		if ( Ownership.ContainsKey( doorId ) )
			return;

		var door = FindDoor( doorId );

		if ( door == null || door.GameObject == null || !door.GameObject.IsValid() )
		{
			Log.Warning( $"[LightRP Doors] Tried to buy invalid door: {doorId}" );
			return;
		}

		var scene = Scene ?? Game.ActiveScene;

		if ( scene == null )
			return;

		var data = scene.GetAllComponents<LightRPData>()
			.FirstOrDefault( x => x.IsRealPlayer && x.SteamId == steamId );

		if ( data == null )
			return;

		if ( data.Money < door.Price )
			return;

		data.Money -= door.Price;

		Ownership[doorId] = new DoorOwnerInfo
		{
			DoorId = doorId,
			OwnerSteamId = data.SteamId,
			OwnerName = data.PlayerName
		};

		// Newly bought normal doors start unlocked.
		UnlockedDoors.Add( doorId );

		RebuildOwnershipData();
		RebuildDoorLockData();

		LightRPDoorOwnershipRpc.ReceiveOwnershipData( OwnershipData );
		LightRPDoorOwnershipRpc.ReceiveDoorLockData( DoorLockData );

		_ = WebAPI.SavePlayer( data );

		Log.Info( $"[LightRP Doors] {data.PlayerName} bought {doorId} for ${door.Price:N0}" );
	}

	public void HandleSellDoor( string steamId, string doorId )
	{
		if ( !Networking.IsHost )
			return;

		if ( string.IsNullOrWhiteSpace( steamId ) || string.IsNullOrWhiteSpace( doorId ) )
			return;

		AssignAutomaticDoorIds();
		ParseOwnershipData();
		ParseDoorLockData();
		ParseDoorStateData();

		if ( !Ownership.TryGetValue( doorId, out var owner ) )
			return;

		if ( owner.OwnerSteamId != steamId )
			return;

		var door = FindDoor( doorId );

		if ( door == null || door.GameObject == null || !door.GameObject.IsValid() )
			return;

		var scene = Scene ?? Game.ActiveScene;

		if ( scene == null )
			return;

		var data = scene.GetAllComponents<LightRPData>()
			.FirstOrDefault( x => x.IsRealPlayer && x.SteamId == steamId );

		if ( data != null )
		{
			data.Money += door.Price / 2;
			_ = WebAPI.SavePlayer( data );
		}

		Ownership.Remove( doorId );
		UnlockedDoors.Remove( doorId );

		DoorVisuals[doorId] = new DoorVisualInfo
		{
			DoorId = doorId,
			IsOpen = false,
			Direction = DoorVisuals.TryGetValue( doorId, out var oldState ) ? oldState.Direction : 1f
		};

		RebuildOwnershipData();
		RebuildDoorLockData();
		RebuildDoorStateData();

		LightRPDoorOwnershipRpc.ReceiveOwnershipData( OwnershipData );
		LightRPDoorOwnershipRpc.ReceiveDoorLockData( DoorLockData );
		LightRPDoorOwnershipRpc.ReceiveDoorVisualState( doorId, false, DoorVisuals[doorId].Direction, DoorStateData );
	}

	public void HandleSetDoorUnlocked( string steamId, string doorId, bool unlocked )
	{
		if ( !Networking.IsHost )
			return;

		if ( string.IsNullOrWhiteSpace( steamId ) || string.IsNullOrWhiteSpace( doorId ) )
			return;

		AssignAutomaticDoorIds();
		ParseOwnershipData();
		ParseDoorLockData();

		if ( IsGovernmentDoorId( doorId ) )
		{
			// Only Police/Mayor can lock or unlock government doors.
			if ( !PlayerCanLockGovernmentDoor( steamId ) )
				return;

			if ( unlocked )
				LockedGovernmentDoors.Remove( doorId );
			else
				LockedGovernmentDoors.Add( doorId );

			RebuildDoorLockData();
			LightRPDoorOwnershipRpc.ReceiveDoorLockData( DoorLockData );
			return;
		}

		if ( !Ownership.TryGetValue( doorId, out var owner ) )
			return;

		if ( owner.OwnerSteamId != steamId )
			return;

		if ( unlocked )
			UnlockedDoors.Add( doorId );
		else
			UnlockedDoors.Remove( doorId );

		RebuildDoorLockData();
		LightRPDoorOwnershipRpc.ReceiveDoorLockData( DoorLockData );
	}

	public void HandleUseDoor( string steamId, string doorId, float openDirection )
	{
		if ( !Networking.IsHost )
			return;

		if ( string.IsNullOrWhiteSpace( steamId ) || string.IsNullOrWhiteSpace( doorId ) )
			return;

		AssignAutomaticDoorIds();

		var doors = FindDoors( doorId ).ToList();

		if ( doors.Count <= 0 )
			return;

		if ( !doors.Any( x => x.HostCanUseDoor( steamId ) ) )
			return;

		ParseDoorStateData();

		var currentlyOpen = DoorVisuals.TryGetValue( doorId, out var state ) && state.IsOpen;
		var newOpen = !currentlyOpen;
		var direction = openDirection >= 0f ? 1f : -1f;

		if ( !newOpen && state != null )
			direction = state.Direction;

		DoorVisuals[doorId] = new DoorVisualInfo
		{
			DoorId = doorId,
			IsOpen = newOpen,
			Direction = direction
		};

		RebuildDoorStateData();
		LightRPDoorOwnershipRpc.ReceiveDoorVisualState( doorId, newOpen, direction, DoorStateData );
	}

	void ClearDoorsOwnedBy( string steamId )
	{
		if ( string.IsNullOrWhiteSpace( steamId ) )
			return;

		ParseOwnershipData();
		ParseDoorStateData();
		ParseDoorLockData();

		var removedAny = false;

		foreach ( var key in Ownership
			.Where( x => x.Value.OwnerSteamId == steamId )
			.Select( x => x.Key )
			.ToList() )
		{
			Ownership.Remove( key );
			UnlockedDoors.Remove( key );

			if ( DoorVisuals.ContainsKey( key ) )
			{
				DoorVisuals[key] = new DoorVisualInfo
				{
					DoorId = key,
					IsOpen = false,
					Direction = DoorVisuals[key].Direction
				};
			}

			removedAny = true;
		}

		if ( !removedAny )
			return;

		RebuildOwnershipData();
		RebuildDoorStateData();
		RebuildDoorLockData();

		LightRPDoorOwnershipRpc.ReceiveOwnershipData( OwnershipData );
		LightRPDoorOwnershipRpc.ReceiveDoorStateData( DoorStateData );
		LightRPDoorOwnershipRpc.ReceiveDoorLockData( DoorLockData );
	}

	public void ApplyOwnershipData( string ownershipData )
	{
		OwnershipData = ownershipData ?? "";

		if ( string.IsNullOrWhiteSpace( OwnershipData ) )
		{
			Ownership = new Dictionary<string, DoorOwnerInfo>();
			return;
		}

		ParseOwnershipData();
	}

	public void ApplyDoorLockData( string doorLockData )
	{
		DoorLockData = doorLockData ?? "";

		if ( string.IsNullOrWhiteSpace( DoorLockData ) )
		{
			UnlockedDoors = new HashSet<string>();
			return;
		}

		ParseDoorLockData();
	}

	public void ApplyDoorStateData( string doorStateData )
	{
		DoorStateData = doorStateData ?? "";

		if ( string.IsNullOrWhiteSpace( DoorStateData ) )
			DoorVisuals = new Dictionary<string, DoorVisualInfo>();
		else
			ParseDoorStateData();

		ApplyVisualStatesToAllDoors();
	}

	public void ApplyDoorVisualState( string doorId, bool open, float direction, string doorStateData )
	{
		DoorStateData = doorStateData ?? "";

		if ( string.IsNullOrWhiteSpace( DoorStateData ) )
			DoorVisuals = new Dictionary<string, DoorVisualInfo>();
		else
			ParseDoorStateData();

		foreach ( var door in FindDoors( doorId ) )
		{
			if ( door == null )
				continue;

			door.SetNetworkVisualState(
				open,
				direction * door.GetDoubleDoorVisualDirectionMultiplier()
			);
		}
	}

	void ApplyVisualStatesToAllDoors()
	{
		AssignAutomaticDoorIds();
		ParseDoorStateData();

		var scene = Scene ?? Game.ActiveScene;

		if ( scene == null )
			return;

		foreach ( var door in scene.GetAllComponents<LightRPOwnableDoor>() )
		{
			if ( door == null || door.GameObject == null || !door.GameObject.IsValid() )
				continue;

			var doorId = door.GetResolvedDoorId();

			if ( DoorVisuals.TryGetValue( doorId, out var info ) )
				door.SetNetworkVisualState( info.IsOpen, info.Direction * door.GetDoubleDoorVisualDirectionMultiplier() );
			else
				door.SetNetworkVisualState( false, 1f );
		}
	}

	LightRPOwnableDoor FindDoor( string doorId )
	{
		return FindDoors( doorId ).FirstOrDefault();
	}

	IEnumerable<LightRPOwnableDoor> FindDoors( string doorId )
	{
		if ( string.IsNullOrWhiteSpace( doorId ) )
			return Enumerable.Empty<LightRPOwnableDoor>();

		AssignAutomaticDoorIds();

		var scene = Scene ?? Game.ActiveScene;

		if ( scene == null )
			return Enumerable.Empty<LightRPOwnableDoor>();

		return scene.GetAllComponents<LightRPOwnableDoor>()
			.Where( x => x != null && x.GameObject != null && x.GameObject.IsValid() && x.GetResolvedDoorId() == doorId );
	}

	public class DoorOwnerInfo
	{
		public string DoorId { get; set; }
		public string OwnerSteamId { get; set; }
		public string OwnerName { get; set; }
	}

	public class DoorVisualInfo
	{
		public string DoorId { get; set; }
		public bool IsOpen { get; set; }
		public float Direction { get; set; }
	}
}

public static class LightRPDoorOwnershipRpc
{
	[Rpc.Host]
	public static void RequestBuyDoor( string steamId, string doorId )
	{
		var system = LightRPDoorOwnershipSystem.GetOrCreate();

		if ( system == null )
			return;

		system.HandleBuyDoor( steamId, doorId );
	}

	[Rpc.Host]
	public static void RequestSellDoor( string steamId, string doorId )
	{
		var system = LightRPDoorOwnershipSystem.GetOrCreate();

		if ( system == null )
			return;

		system.HandleSellDoor( steamId, doorId );
	}

	[Rpc.Host]
	public static void RequestSetDoorUnlocked( string steamId, string doorId, bool unlocked )
	{
		var system = LightRPDoorOwnershipSystem.GetOrCreate();

		if ( system == null )
			return;

		system.HandleSetDoorUnlocked( steamId, doorId, unlocked );
	}

	[Rpc.Host]
	public static void RequestUseDoor( string steamId, string doorId, float openDirection )
	{
		var system = LightRPDoorOwnershipSystem.GetOrCreate();

		if ( system == null )
			return;

		system.HandleUseDoor( steamId, doorId, openDirection );
	}

	[Rpc.Broadcast]
	public static void ReceiveOwnershipData( string ownershipData )
	{
		var system = LightRPDoorOwnershipSystem.Get();

		if ( system == null )
			return;

		system.ApplyOwnershipData( ownershipData );
	}

	[Rpc.Broadcast]
	public static void ReceiveDoorLockData( string doorLockData )
	{
		var system = LightRPDoorOwnershipSystem.Get();

		if ( system == null )
			return;

		system.ApplyDoorLockData( doorLockData );
	}

	[Rpc.Broadcast]
	public static void ReceiveDoorStateData( string doorStateData )
	{
		var system = LightRPDoorOwnershipSystem.Get();

		if ( system == null )
			return;

		system.ApplyDoorStateData( doorStateData );
	}

	[Rpc.Broadcast]
	public static void ReceiveDoorVisualState( string doorId, bool open, float direction, string doorStateData )
	{
		var system = LightRPDoorOwnershipSystem.Get();

		if ( system == null )
			return;

		system.ApplyDoorVisualState( doorId, open, direction, doorStateData );
	}
}
