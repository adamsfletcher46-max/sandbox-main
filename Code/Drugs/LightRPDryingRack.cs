using Sandbox;
using System;
using System.Collections.Generic;
using System.Linq;

namespace LightRP;

public sealed class LightRPDryingRack : Sandbox.Component
{
	public int WetWeedCount { get; set; }
	public int DriedWeedReady { get; set; }
	public string OwnerSteamId { get; set; } = "";

	[Property] public float UseRange { get; set; } = 140f;
	[Property] public int MaxSlots { get; set; } = 6;
	[Property] public float DrySeconds { get; set; } = 120f;
	[Property] public float AttachRadius { get; set; } = 95f;

	/*
		Visual placement fixes:
		- Top row raised slightly.
		- Bottom row lowered slightly.
		- Wet weed scale restored larger.
		- Dried weed now sits properly on the bottom shelf/tray in a 3x2 layout.
	*/

	[Property] public float TopRailZ { get; set; } = 76f;
	[Property] public float BottomRailZ { get; set; } = 42f;
	[Property] public float TopRailY { get; set; } = 0f;
	[Property] public float BottomRailY { get; set; } = 0f;
	[Property] public float SlotXSpacing { get; set; } = 30f;
	[Property] public float WeedHangDownOffset { get; set; } = -10f;
	[Property] public Angles SlotLocalRotation { get; set; } = new Angles( 0f, 0f, 0f );
	[Property] public float SlotScale { get; set; } = 0.78f;

	[Property] public Vector3 DriedGridStartLocalPosition { get; set; } = new Vector3( -24f, -18f, 3f );
	[Property] public float DriedGridXSpacing { get; set; } = 24f;
	[Property] public float DriedGridYSpacing { get; set; } = 20f;
	[Property] public Angles DriedLocalRotation { get; set; } = new Angles( 0f, 0f, 0f );
	[Property] public float DriedSlotScale { get; set; } = 0.50f;

	private readonly List<TimeUntil> DryTimers = new();
	private readonly List<GameObject> SlotVisuals = new();

	private TimeUntil NextAttachCheck;
	private int LastVisualWetCount = -1;
	private int LastVisualDriedCount = -1;

	public static LightRPDryingRack SpawnDryingRack( Vector3 eyePosition, Rotation eyeRotation, string ownerSteamId )
	{
		if ( !Networking.IsHost )
			return null;

		var obj = LightRPDrugUtility.SpawnSimpleObject(
			"LightRP Drying Rack",
			LightRPDrugModels.DryingRackModel,
			eyePosition,
			eyeRotation
		);

		if ( !obj.IsValid() )
			return null;

		var rack = obj.Components.Get<LightRPDryingRack>();

		if ( rack == null )
			rack = obj.Components.Create<LightRPDryingRack>();

		rack.OwnerSteamId = ownerSteamId ?? "";
		rack.MaxSlots = 6;

		obj.NetworkSpawn();

		return rack;
	}

	protected override void OnStart()
	{
		if ( Networking.IsHost )
			RebuildSlotVisualsHost();
	}

	protected override void OnUpdate()
	{
		if ( Networking.IsHost )
		{
			HandleDrying();
			HandleNearbyWetWeed();
			UpdateRackVisualsHost();
		}

		if ( !CanLocalPlayerUseThisRack() )
			return;

		if ( LightRPMenu.IsLightRPMenuOpen || LightRPChatbox.IsChatOpen() )
			return;

		if ( Input.Pressed( "use" ) )
		{
			LightRPDrugRpc.RequestUseDryingRack( GameObject, Connection.Local?.SteamId.ToString() ?? "" );
			Input.Clear( "use" );
		}
	}

	private void HandleDrying()
	{
		for ( int i = DryTimers.Count - 1; i >= 0; i-- )
		{
			if ( DryTimers[i] > 0f )
				continue;

			DryTimers.RemoveAt( i );

			WetWeedCount = Math.Max( 0, WetWeedCount - 1 );
			DriedWeedReady++;
		}
	}

	private void HandleNearbyWetWeed()
	{
		if ( NextAttachCheck > 0f )
			return;

		NextAttachCheck = 0.15f;

		if ( WetWeedCount + DriedWeedReady >= MaxSlots )
			return;

		var wetWeed = Scene.GetAllComponents<LightRPWeedHarvest>()
			.Where( x => x != null && x.CanBePlacedOnDryingRack() )
			.OrderBy( x => x.Transform.Position.Distance( Transform.Position ) )
			.FirstOrDefault( x => x.Transform.Position.Distance( Transform.Position ) <= AttachRadius );

		if ( wetWeed == null )
			return;

		AttachWetWeedObjectHost( wetWeed );
	}

	private void AttachWetWeedObjectHost( LightRPWeedHarvest wetWeed )
	{
		if ( !Networking.IsHost )
			return;

		if ( wetWeed == null )
			return;

		if ( WetWeedCount + DriedWeedReady >= MaxSlots )
			return;

		WetWeedCount++;
		DryTimers.Add( DrySeconds );

		wetWeed.GameObject.Destroy();

		UpdateRackVisualsHost();
	}

	public void UseRackHost( string steamId )
	{
		if ( !Networking.IsHost )
			return;

		var data = LightRPDrugUtility.FindData( steamId );

		if ( data == null )
			return;

		if ( string.IsNullOrWhiteSpace( OwnerSteamId ) )
			OwnerSteamId = steamId;

		if ( OwnerSteamId != steamId )
		{
			LightRPDrugUtility.SendMessage( steamId, "Drugs", "This drying rack does not belong to you." );
			return;
		}

		if ( DriedWeedReady > 0 )
		{
			int amount = DriedWeedReady;

			for ( int i = 0; i < amount; i++ )
				LightRPInventorySystem.AddInventoryItem( data, "weed_dried" );

			DriedWeedReady = 0;

			_ = WebAPI.SaveInventory( data );

			UpdateRackVisualsHost();

			LightRPDrugUtility.SendMessage( steamId, "Drugs", $"Collected {amount} dried weed." );
			return;
		}

		if ( WetWeedCount >= MaxSlots )
		{
			LightRPDrugUtility.SendMessage( steamId, "Drugs", "The drying rack is full." );
			return;
		}

		if ( !LightRPInventorySystem.GetInventoryItemIds( data ).Contains( "weed_wet" ) )
		{
			LightRPDrugUtility.SendMessage( steamId, "Drugs", "Drag wet weed onto the rack, or carry wet weed in your inventory and press E." );
			return;
		}

		if ( !LightRPInventorySystem.RemoveInventoryItem( data, "weed_wet" ) )
			return;

		WetWeedCount++;
		DryTimers.Add( DrySeconds );

		_ = WebAPI.SaveInventory( data );

		UpdateRackVisualsHost();

		LightRPDrugUtility.SendMessage( steamId, "Drugs", $"Placed wet weed on rack. {WetWeedCount}/{MaxSlots} drying." );
	}

	private bool CanLocalPlayerUseThisRack()
	{
		var player = Player.FindLocalPlayer();

		if ( player == null )
			return false;

		if ( player.Transform.Position.Distance( Transform.Position ) > UseRange )
			return false;

		var eye = player.EyeTransform;

		var trace = Scene.Trace
			.Ray( eye.Position, eye.Position + eye.Rotation.Forward * UseRange )
			.IgnoreGameObjectHierarchy( player.GameObject )
			.WithoutTags( "player", "trigger", "invisible" )
			.Run();

		if ( !trace.Hit || !trace.GameObject.IsValid() )
			return false;

		return IsHitPartOfThisRack( trace.GameObject );
	}

	private bool IsHitPartOfThisRack( GameObject hitObject )
	{
		if ( !hitObject.IsValid() )
			return false;

		if ( hitObject == GameObject )
			return true;

		if ( hitObject.Network.RootGameObject.IsValid() && hitObject.Network.RootGameObject == GameObject )
			return true;

		if ( hitObject.Components.Get<LightRPDryingRack>( FindMode.EverythingInSelfAndAncestors ) == this )
			return true;

		if ( hitObject.Components.Get<LightRPDryingRack>( FindMode.EverythingInSelfAndDescendants ) == this )
			return true;

		// Network-spawned weed visuals can exist on clients without this component's SlotVisuals list
		// being populated. Treat nearby rack visual hits as this rack too, so E works for clients.
		var name = hitObject.Name ?? "";

		if ( hitObject.Tags.Contains( "drug_visual" )
			|| name.Contains( "Dried Weed Rack Visual", StringComparison.OrdinalIgnoreCase )
			|| name.Contains( "Wet Weed Rack Visual", StringComparison.OrdinalIgnoreCase ) )
		{
			if ( hitObject.Transform.Position.Distance( Transform.Position ) <= UseRange )
				return true;
		}

		var parent = hitObject.Parent;

		while ( parent.IsValid() )
		{
			if ( parent == GameObject )
				return true;

			name = parent.Name ?? "";

			if ( parent.Tags.Contains( "drug_visual" )
				|| name.Contains( "Dried Weed Rack Visual", StringComparison.OrdinalIgnoreCase )
				|| name.Contains( "Wet Weed Rack Visual", StringComparison.OrdinalIgnoreCase ) )
			{
				if ( parent.Transform.Position.Distance( Transform.Position ) <= UseRange )
					return true;
			}

			parent = parent.Parent;
		}

		return false;
	}

	private void UpdateRackVisualsHost()
	{
		if ( !Networking.IsHost )
			return;

		if ( LastVisualWetCount == WetWeedCount && LastVisualDriedCount == DriedWeedReady )
		{
			ApplySlotVisualTransformsHost();
			return;
		}

		RebuildSlotVisualsHost();

		LastVisualWetCount = WetWeedCount;
		LastVisualDriedCount = DriedWeedReady;
	}

	private void RebuildSlotVisualsHost()
	{
		if ( !Networking.IsHost )
			return;

		foreach ( var visual in SlotVisuals.ToArray() )
		{
			if ( visual.IsValid() )
				visual.Destroy();
		}

		SlotVisuals.Clear();

		var driedToShow = Math.Clamp( DriedWeedReady, 0, MaxSlots );
		var wetToShow = Math.Clamp( WetWeedCount, 0, MaxSlots - driedToShow );

		for ( int i = 0; i < driedToShow; i++ )
			CreateSlotVisualHost( true, i );

		for ( int i = 0; i < wetToShow; i++ )
			CreateSlotVisualHost( false, i );
	}

	private void CreateSlotVisualHost( bool dried, int slot )
	{
		var visual = new GameObject( false, dried ? "Dried Weed Rack Visual" : "Wet Weed Rack Visual" );
		visual.SetParent( GameObject );
		visual.Tags.Add( "drug_visual" );
		visual.Flags |= GameObjectFlags.NotSaved;

		var renderer = visual.Components.Create<ModelRenderer>();

		var model = Model.Load( dried ? LightRPDrugModels.WeedHarvestDriedModel : LightRPDrugModels.WeedHarvestWetModel );

		if ( model != null && !model.IsError )
			renderer.Model = model;

		ApplySlotVisualTransformHost( visual, dried, slot );

		visual.NetworkSpawn();

		ApplySlotVisualTransformHost( visual, dried, slot );

		SlotVisuals.Add( visual );
	}

	private void ApplySlotVisualTransformsHost()
	{
		int driedIndex = 0;
		int wetIndex = 0;

		foreach ( var visual in SlotVisuals )
		{
			if ( !visual.IsValid() )
				continue;

			bool dried = visual.Name.Contains( "Dried" );

			if ( dried )
			{
				ApplySlotVisualTransformHost( visual, true, driedIndex );
				driedIndex++;
			}
			else
			{
				ApplySlotVisualTransformHost( visual, false, wetIndex );
				wetIndex++;
			}
		}
	}

	private void ApplySlotVisualTransformHost( GameObject visual, bool dried, int slot )
	{
		if ( !visual.IsValid() )
			return;

		if ( dried )
		{
			visual.Transform.LocalPosition = GetDriedSlotLocalPosition( slot );
			visual.Transform.LocalRotation = Rotation.From( DriedLocalRotation );
			visual.Transform.LocalScale = Vector3.One * DriedSlotScale;
		}
		else
		{
			visual.Transform.LocalPosition = GetWetSlotLocalPosition( slot );
			visual.Transform.LocalRotation = Rotation.From( SlotLocalRotation );
			visual.Transform.LocalScale = Vector3.One * SlotScale;
		}
	}

	private Vector3 GetWetSlotLocalPosition( int slot )
	{
		slot = Math.Clamp( slot, 0, MaxSlots - 1 );

		int row = slot < 3 ? 0 : 1;
		int index = slot % 3;

		float x = (index - 1) * SlotXSpacing;
		float y = row == 0 ? TopRailY : BottomRailY;
		float z = row == 0 ? TopRailZ : BottomRailZ;

		return new Vector3( x, y, z + WeedHangDownOffset );
	}

	private Vector3 GetDriedSlotLocalPosition( int slot )
	{
		slot = Math.Clamp( slot, 0, MaxSlots - 1 );

		int row = slot / 3;
		int column = slot % 3;

		return DriedGridStartLocalPosition + new Vector3(
			column * DriedGridXSpacing,
			row * DriedGridYSpacing,
			0f
		);
	}

	protected override void OnDestroy()
	{
		if ( Networking.IsHost )
		{
			foreach ( var visual in SlotVisuals.ToArray() )
			{
				if ( visual.IsValid() )
					visual.Destroy();
			}

			SlotVisuals.Clear();
		}
	}
}
