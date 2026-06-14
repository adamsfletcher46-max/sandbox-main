using Sandbox;
using Sandbox.Npcs;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace LightRP;

/// <summary>
/// LightRP police arrest/jail system.
/// Police kit gives the baton from Assets/weapons/baton/w_baton.prefab.
/// The PoliceBatonWeapon component now handles DXRP's vm_baton.prefab locally,
/// so the carried world prefab is hidden instead of appearing at the player's feet.
/// </summary>
public static class LightRPPoliceSystem
{
	public const float ArrestRange = 125f;
	public const float JailSeconds = 120f;

	static readonly Dictionary<string, float> JailedUntil = new();

	public static bool IsPoliceJob( string job )
	{
		return string.Equals( job, "Police Officer", StringComparison.OrdinalIgnoreCase )
			|| string.Equals( job, "Police", StringComparison.OrdinalIgnoreCase );
	}

	public static bool IsJailed( string steamId )
	{
		return !string.IsNullOrWhiteSpace( steamId )
			&& JailedUntil.TryGetValue( steamId, out var until )
			&& RealTime.Now < until;
	}

	public static void ReleaseIfChangingJob( string steamId )
	{
		if ( string.IsNullOrWhiteSpace( steamId ) )
			return;

		JailedUntil.Remove( steamId );
	}

	public static bool TryArrest( string officerSteamId, string targetSteamId )
	{
		if ( string.IsNullOrWhiteSpace( officerSteamId ) || string.IsNullOrWhiteSpace( targetSteamId ) )
			return false;

		if ( officerSteamId == targetSteamId )
			return false;

		var officerData = FindData( officerSteamId );
		var targetData = FindData( targetSteamId );

		if ( officerData == null || targetData == null )
			return false;

		if ( !IsPoliceJob( officerData.Job ) )
		{
			Log.Info( $"[LightRP Police] {officerData.PlayerName} tried to arrest but is not police." );
			return false;
		}

		if ( IsPoliceJob( targetData.Job ) )
		{
			Log.Info( $"[LightRP Police] {officerData.PlayerName} tried to arrest another police officer." );
			return false;
		}

		var officerPlayer = FindPlayer( officerSteamId );
		var targetPlayer = FindPlayer( targetSteamId );

		if ( officerPlayer == null || targetPlayer == null )
			return false;

		var distance = Vector3.DistanceBetween( officerPlayer.GameObject.WorldPosition, targetPlayer.GameObject.WorldPosition );

		if ( distance > ArrestRange )
			return false;

		JailedUntil[targetSteamId] = RealTime.Now + JailSeconds;

		SendToJail( targetData );

		Log.Info( $"[LightRP Police] {officerData.PlayerName} arrested {targetData.PlayerName} for {JailSeconds:0} seconds." );

		return true;
	}

	public static bool TryRelease( string officerSteamId, string targetSteamId )
	{
		if ( string.IsNullOrWhiteSpace( officerSteamId ) || string.IsNullOrWhiteSpace( targetSteamId ) )
			return false;

		var officerData = FindData( officerSteamId );
		var targetData = FindData( targetSteamId );

		if ( officerData == null || targetData == null )
			return false;

		if ( !IsPoliceJob( officerData.Job ) )
			return false;

		if ( !JailedUntil.Remove( targetSteamId ) )
			return false;

		var system = LightRPJobSystem.GetOrCreate();

		if ( system != null )
			system.RespawnAtSceneSpawn( targetData );

		Log.Info( $"[LightRP Police] {officerData.PlayerName} released {targetData.PlayerName} from jail." );

		return true;
	}

	public static void UpdateJails()
	{
		if ( !Networking.IsHost )
			return;

		if ( JailedUntil.Count <= 0 )
			return;

		var now = RealTime.Now;
		var expired = new List<string>();

		foreach ( var pair in JailedUntil.ToArray() )
		{
			var data = FindData( pair.Key );

			if ( data == null )
			{
				expired.Add( pair.Key );
				continue;
			}

			if ( now >= pair.Value )
			{
				expired.Add( pair.Key );

				var system = LightRPJobSystem.GetOrCreate();

				if ( system != null )
					system.RespawnAtSceneSpawn( data );

				continue;
			}

			SendToJail( data );
		}

		foreach ( var steamId in expired )
			JailedUntil.Remove( steamId );
	}

	static void SendToJail( LightRPData data )
	{
		if ( data == null )
			return;

		var jailSpawn = LightRPSceneSpawnFinder.GetJailSpawn();
		var player = FindPlayer( data.SteamId );

		if ( player != null && player.GameObject.IsValid() )
		{
			player.GameObject.WorldPosition = jailSpawn.Position;
			player.GameObject.WorldRotation = jailSpawn.Rotation;
			ClearVelocity( player.GameObject );
		}

		if ( data.GameObject.IsValid() )
		{
			data.GameObject.WorldPosition = jailSpawn.Position;
			data.GameObject.WorldRotation = jailSpawn.Rotation;
			ClearVelocity( data.GameObject );
		}
	}

	public static LightRPData FindData( string steamId )
	{
		return Game.ActiveScene
			.GetAllComponents<LightRPData>()
			.FirstOrDefault( x => x.IsRealPlayer && x.SteamId == steamId );
	}

	public static Player FindPlayer( string steamId )
	{
		return Game.ActiveScene
			.GetAllComponents<Player>()
			.FirstOrDefault( x => x.SteamId.ToString() == steamId );
	}

	static void ClearVelocity( GameObject obj )
	{
		if ( obj == null || !obj.IsValid() )
			return;

		var rb = obj.Components.Get<Rigidbody>( FindMode.EverythingInSelfAndDescendants );

		if ( rb != null )
		{
			rb.Velocity = Vector3.Zero;
			rb.AngularVelocity = Vector3.Zero;
		}
	}
}

public static class LightRPPoliceEquipment
{
	// DXRP baton folder from GitHub:
	// your local Assets/weapons/baton
	// Files in that folder are vm_baton.prefab and w_baton.prefab.
	// In S&Box code, paths are relative to Assets/, so the world/tool prefab is:
	public const string PoliceBatonPrefab = "weapons/baton/w_baton.prefab";
	public const string PoliceBatonViewModelPrefab = "weapons/baton/vm_baton.prefab";

	public const string Mp5Prefab = "weapons/mp5/mp5.prefab";

	public static void GivePoliceKit( GameObject playerObject, string ownerSteamId )
	{
		if ( playerObject == null || !playerObject.IsValid() )
			return;

		LightRPPoliceAppearance.ApplyPoliceAppearance( playerObject );

		var inventory = playerObject.Components.Get<PlayerInventory>( FindMode.EverythingInSelfAndDescendants );

		if ( inventory == null || !inventory.IsValid() )
		{
			Log.Warning( "[LightRP Police] Could not give police kit. PlayerInventory was not found on the player." );
			return;
		}

		var baton = GivePoliceBaton( inventory, ownerSteamId, 1 );
		GiveInventoryItem( inventory, Mp5Prefab, 2, "MP5" );

		if ( baton.IsValid() )
		{
			baton.OwnerSteamId = ownerSteamId;
			inventory.SwitchWeapon( baton );
		}
	}

	public static void RemovePoliceKit( GameObject playerObject )
	{
		if ( playerObject == null || !playerObject.IsValid() )
			return;

		LightRPPoliceAppearance.ClearPoliceAppearance( playerObject );

		var inventory = playerObject.Components.Get<PlayerInventory>( FindMode.EverythingInSelfAndDescendants );

		if ( inventory == null || !inventory.IsValid() )
			return;

		foreach ( var item in inventory.Weapons.ToArray() )
		{
			if ( item is PoliceBatonWeapon || item is Mp5Weapon )
				inventory.Remove( item );
		}
	}

	static PoliceBatonWeapon GivePoliceBaton( PlayerInventory inventory, string ownerSteamId, int preferredSlot )
	{
		if ( !Networking.IsHost )
			return null;

		if ( inventory == null || !inventory.IsValid() )
			return null;

		var existing = inventory.GetWeapon<PoliceBatonWeapon>();
		if ( existing.IsValid() )
		{
			existing.OwnerSteamId = ownerSteamId;
			return existing;
		}

		var prefab = GameObject.GetPrefab( PoliceBatonPrefab );
		if ( prefab == null || !prefab.IsValid() )
		{
			Log.Warning( $"[LightRP Police] Missing DXRP baton prefab: {PoliceBatonPrefab}. Put the DXRP baton folder under Assets/weapons/baton." );
			return null;
		}

		var prefabBaton = prefab.Components.Get<PoliceBatonWeapon>( FindMode.EverythingInSelfAndDescendants );
		if ( !prefabBaton.IsValid() )
		{
			Log.Warning( $"[LightRP Police] {PoliceBatonPrefab} exists, but it has no PoliceBatonWeapon component. Open w_baton.prefab, click the TOP/root object, remove DXRP-only weapon/equipment code if needed, then add PoliceBatonWeapon to that root object." );
			return null;
		}

		var slot = preferredSlot;
		if ( slot < 0 || slot >= inventory.MaxSlots || inventory.GetSlot( slot ).IsValid() )
			slot = inventory.FindEmptySlot();

		if ( slot < 0 )
		{
			Log.Warning( "[LightRP Police] Could not give police baton. Inventory is full." );
			return null;
		}

		if ( !inventory.Pickup( prefab, slot, false ) )
		{
			Log.Warning( $"[LightRP Police] PlayerInventory rejected {PoliceBatonPrefab}. Check the root of w_baton.prefab has PoliceBatonWeapon, because PlayerInventory only accepts BaseCarryable-derived components." );
			return null;
		}

		var baton = inventory.GetWeapon<PoliceBatonWeapon>();
		if ( !baton.IsValid() )
		{
			Log.Warning( $"[LightRP Police] Baton pickup succeeded but PoliceBatonWeapon was not found afterwards. Make sure PoliceBatonWeapon is on the root object of {PoliceBatonPrefab}, not only inside vm_baton.prefab/model children." );
			return null;
		}

		baton.OwnerSteamId = ownerSteamId;
		return baton;
	}

	static void GiveInventoryItem( PlayerInventory inventory, string prefabPath, int preferredSlot, string displayName )
	{
		if ( !Networking.IsHost )
			return;

		if ( string.IsNullOrWhiteSpace( prefabPath ) )
			return;

		var prefab = GameObject.GetPrefab( prefabPath );

		if ( prefab == null || !prefab.IsValid() )
		{
			Log.Warning( $"[LightRP Police] Missing {displayName} prefab: {prefabPath}" );
			return;
		}

		var carryable = prefab.Components.Get<BaseCarryable>( FindMode.EverythingInSelfAndDescendants );

		if ( carryable == null || !carryable.IsValid() )
		{
			Log.Warning( $"[LightRP Police] {displayName} prefab exists but has no BaseCarryable weapon/tool component: {prefabPath}" );
			return;
		}

		if ( inventory.HasWeapon( prefab ) )
			return;

		if ( preferredSlot >= 0 && preferredSlot < inventory.MaxSlots && !inventory.GetSlot( preferredSlot ).IsValid() )
		{
			inventory.Pickup( prefab, preferredSlot, false );
			return;
		}

		inventory.Pickup( prefab, false );
	}
}

public static class LightRPPoliceAppearance
{
	const string PoliceHelmetMarkerObjectName = "LightRP Police Riot Helmet Marker";

	// This is a clothing package, not a .vmdl path.
	// Do not Model.Load("littleranger/policeriothelmet") or the engine will look for littleranger/policeriothelmet.vmdl_c and error.
	const string PoliceRiotHelmetClothingIdent = "littleranger/policeriothelmet";

	public static void ApplyPoliceAppearance( GameObject playerObject )
	{
		if ( playerObject == null || !playerObject.IsValid() )
			return;

		if ( playerObject.Children.Any( x => x.Name == PoliceHelmetMarkerObjectName ) )
			return;

		var marker = new GameObject( true, PoliceHelmetMarkerObjectName );
		marker.SetParent( playerObject );
		marker.LocalPosition = Vector3.Zero;
		marker.LocalRotation = Rotation.Identity;
		marker.LocalScale = Vector3.One;
		marker.NetworkSpawn();

		_ = ApplyHelmetClothingAsync( playerObject );
	}

	public static void ClearPoliceAppearance( GameObject playerObject )
	{
		if ( playerObject == null || !playerObject.IsValid() )
			return;

		foreach ( var child in playerObject.Children.Where( x => x.Name == PoliceHelmetMarkerObjectName ).ToArray() )
			child.Destroy();

		// We deliberately don't reset the whole clothing container here because that would wipe the player's normal outfit.
		// The marker prevents duplicate application. If you want full removal/restoration, we can add saved clothing json next.
	}

	static async Task ApplyHelmetClothingAsync( GameObject playerObject )
	{
		try
		{
			var body = playerObject.Components.Get<SkinnedModelRenderer>( FindMode.EverythingInSelfAndDescendants );

			if ( body == null || !body.IsValid() )
			{
				Log.Warning( "[LightRP Police] Could not find SkinnedModelRenderer on player to apply police helmet clothing." );
				return;
			}

			var clothing = ResourceLibrary.Get<Clothing>( PoliceRiotHelmetClothingIdent );

			if ( clothing == null )
			{
				Log.Warning( "[LightRP Police] Police riot helmet clothing is not mounted/available. Add littleranger/policeriothelmet to the project first." );
				return;
			}

			var container = new ClothingContainer();
			container.Add( clothing );

			await container.ApplyAsync( body, CancellationToken.None );
		}
		catch ( Exception exception )
		{
			Log.Warning( $"[LightRP Police] Failed to apply police riot helmet clothing: {exception.Message}" );
		}
	}
}

public static class LightRPSceneSpawnFinder
{
	public static LightRPSceneSpawn GetRandomPlayerSpawn()
	{
		var spawns = GetSpawnPoints()
			.Where( x => !LooksLikeJailSpawn( x.GameObject.Name ) )
			.Select( x => new LightRPSceneSpawn( x.GameObject.WorldPosition, x.GameObject.WorldRotation ) )
			.ToList();

		if ( spawns.Count > 0 )
			return spawns[Random.Shared.Int( 0, spawns.Count - 1 )];

		Log.Warning( "[LightRP Spawns] No scene spawn points found. Add SpawnPoint components to your map/scene." );
		return new LightRPSceneSpawn( new Vector3( 0f, 0f, 80f ), Rotation.Identity );
	}

	public static LightRPSceneSpawn GetJailSpawn()
	{
		var jailSpawn = GetSpawnPoints()
			.FirstOrDefault( x => LooksLikeJailSpawn( x.GameObject.Name ) );

		if ( jailSpawn != null )
			return new LightRPSceneSpawn( jailSpawn.GameObject.WorldPosition, jailSpawn.GameObject.WorldRotation );

		var namedObject = Game.ActiveScene.GetAllObjects( true )
			.FirstOrDefault( x => LooksLikeJailSpawn( x.Name ) );

		if ( namedObject != null && namedObject.IsValid() )
			return new LightRPSceneSpawn( namedObject.WorldPosition, namedObject.WorldRotation );

		Log.Warning( "[LightRP Police] No jail spawn found. Create/name a scene object 'LightRP Jail Spawn'." );
		return GetRandomPlayerSpawn();
	}

	static IEnumerable<SpawnPoint> GetSpawnPoints()
	{
		return Game.ActiveScene.GetAllComponents<SpawnPoint>();
	}

	static bool LooksLikeJailSpawn( string name )
	{
		if ( string.IsNullOrWhiteSpace( name ) )
			return false;

		name = name.ToLowerInvariant();

		return name.Contains( "jail" ) || name.Contains( "prison" ) || name.Contains( "cell" );
	}
}

public readonly record struct LightRPSceneSpawn( Vector3 Position, Rotation Rotation );
