using Sandbox;
using Sandbox.Npcs;
using System;
using System.Linq;

namespace LightRP;

public static class LightRPDrugModels
{
	// Replace these with your real compiled .vmdl paths if needed.
	public const string PlantPotModel = "maps/models/props/player_prop/weed/weedmediumempty.vmdl";
	public const string WeedStage1Model = "maps/models/props/player_prop/weed/weedsmall.vmdl";
	public const string WeedStage2Model = "maps/models/props/player_prop/weed/weedmedium.vmdl";
	public const string WeedStage3Model = "maps/models/props/player_prop/weed/weedbig.vmdl";
	public const string WeedHarvestWetModel = "maps/models/props/player_prop/weed/weedrack.vmdl";
	public const string WeedHarvestDriedModel = "maps/models/props/player_prop/weed/weedpile.vmdl";
	public const string DryingRackModel = "maps/models/props/player_prop/usable/bigrack.vmdl";
}

public static class LightRPDrugUtility
{
	public static LightRPData FindData( string steamId )
	{
		if ( string.IsNullOrWhiteSpace( steamId ) )
			return null;

		return Game.ActiveScene.GetAllComponents<LightRPData>()
			.FirstOrDefault( x => x.IsRealPlayer && x.SteamId == steamId );
	}

	public static Player FindPlayer( string steamId )
	{
		if ( string.IsNullOrWhiteSpace( steamId ) )
			return null;

		return Game.ActiveScene.GetAllComponents<Player>()
			.FirstOrDefault( x => x.SteamId.ToString() == steamId );
	}

	public static void SendMessage( string steamId, string title, string message )
	{
		SendMessageClient( steamId, title, message );
	}

	[Rpc.Broadcast]
	static void SendMessageClient( string steamId, string title, string message )
	{
		if ( Connection.Local?.SteamId.ToString() != steamId )
			return;

		LightRPChatbox.AddCoinflipMessage( title, message );
	}

	public static void FreezePhysics( GameObject obj )
	{
		if ( !obj.IsValid() )
			return;

		foreach ( var body in obj.Components.GetAll<Rigidbody>( FindMode.EverythingInSelfAndDescendants ) )
		{
			if ( body == null || !body.IsValid() )
				continue;

			body.MotionEnabled = false;
			body.Gravity = false;
			body.Velocity = Vector3.Zero;
			body.AngularVelocity = Vector3.Zero;
		}
	}

	public static void EnsureBasicPhysics( GameObject obj, Model model )
	{
		if ( !obj.IsValid() )
			return;

		var hasCollider = obj.Components.Get<Collider>( FindMode.EverythingInSelfAndDescendants ).IsValid();

		if ( !hasCollider )
		{
			if ( model != null && !model.IsError )
			{
				var collider = obj.Components.Create<BoxCollider>();
				collider.Scale = model.Bounds.Size;
				collider.Center = model.Bounds.Center;
			}
			else
			{
				var collider = obj.Components.Create<BoxCollider>();
				collider.Scale = new Vector3( 32f, 32f, 32f );
				collider.Center = new Vector3( 0f, 0f, 16f );
			}
		}

		var body = obj.Components.Get<Rigidbody>( FindMode.EverythingInSelfAndDescendants );

		if ( !body.IsValid() )
			body = obj.Components.Create<Rigidbody>();

		body.MotionEnabled = true;
		body.Gravity = true;
		body.Velocity = Vector3.Zero;
		body.AngularVelocity = Vector3.Zero;
	}

	public static GameObject SpawnSimpleObject( string name, string modelPath, Vector3 eyePosition, Rotation eyeRotation )
	{
		var forward = eyeRotation.Forward;
		var start = eyePosition;
		var end = start + forward * 220f;

		var trace = Game.ActiveScene.Trace.Ray( start, end )
			.Run();

		Vector3 spawnPosition;
		Rotation spawnRotation;

		if ( trace.Hit )
		{
			spawnPosition = trace.HitPosition + trace.Normal * 2f;

			var flatForward = -trace.Normal;
			flatForward = new Vector3( flatForward.x, flatForward.y, 0f );

			if ( flatForward.Length < 0.01f )
				flatForward = forward.WithZ( 0f );

			spawnRotation = Rotation.LookAt( flatForward.Normal );
		}
		else
		{
			spawnPosition = eyePosition + forward * 120f;
			spawnRotation = Rotation.FromYaw( eyeRotation.Yaw() );
		}

		var obj = new GameObject( false, name );
		obj.Tags.Add( "removable" );
		obj.Tags.Add( "undo" );
		obj.Tags.Add( "solid" );
		obj.Tags.Add( "drug" );

		obj.WorldPosition = spawnPosition;
		obj.WorldRotation = spawnRotation;

		var model = Model.Load( modelPath );
		var renderer = obj.Components.Create<ModelRenderer>();

		if ( model != null && !model.IsError )
			renderer.Model = model;

		EnsureBasicPhysics( obj, model );

		// Do not NetworkSpawn here.
		// The caller adds the gameplay component first, then network spawns the full object.
		// Spawning before adding LightRPPlantPot/LightRPDryingRack/LightRPWeedHarvest
		// means connected clients receive a plain GameObject without the usable component.
		return obj;
	}

	public static bool IsLocalPlayerInRange( Vector3 position, float range )
	{
		var player = Player.FindLocalPlayer();

		if ( player == null )
			return false;

		return player.Transform.Position.Distance( position ) <= range;
	}
}

public static class LightRPDrugRpc
{
	[Rpc.Host]
	public static void RequestUsePlantPot( GameObject potObject, string steamId )
	{
		if ( !potObject.IsValid() )
			return;

		var pot = potObject.Components.Get<LightRPPlantPot>( FindMode.EverythingInSelfAndDescendants )
			?? potObject.Components.Get<LightRPPlantPot>( FindMode.EverythingInSelfAndAncestors );

		if ( pot == null )
			return;

		pot.UsePotHost( steamId );
	}

	[Rpc.Host]
	public static void RequestUseDryingRack( GameObject rackObject, string steamId )
	{
		if ( !rackObject.IsValid() )
			return;

		var rack = rackObject.Components.Get<LightRPDryingRack>( FindMode.EverythingInSelfAndDescendants )
			?? rackObject.Components.Get<LightRPDryingRack>( FindMode.EverythingInSelfAndAncestors );

		if ( rack == null )
			return;

		rack.UseRackHost( steamId );
	}

	[Rpc.Host]
	public static void RequestPickupWeedHarvest( GameObject harvestObject, string steamId )
	{
		if ( !harvestObject.IsValid() )
			return;

		var harvest = harvestObject.Components.Get<LightRPWeedHarvest>( FindMode.EverythingInSelfAndDescendants )
			?? harvestObject.Components.Get<LightRPWeedHarvest>( FindMode.EverythingInSelfAndAncestors );

		if ( harvest == null )
			return;

		harvest.PickupHost( steamId );
	}
}
