using Sandbox;

namespace LightRP;

public sealed class LightRPWeedHarvest : Sandbox.Component
{
	public bool Dried { get; set; }
	[Property] public float UseRange { get; set; } = 120f;

	public bool CanBePlacedOnDryingRack()
	{
		return !Dried;
	}

	public static LightRPWeedHarvest SpawnWeedHarvest( Vector3 eyePosition, Rotation eyeRotation, bool dried )
	{
		if ( !Networking.IsHost )
			return null;

		var obj = LightRPDrugUtility.SpawnSimpleObject(
			dried ? "Dried Weed" : "Wet Weed",
			dried ? LightRPDrugModels.WeedHarvestDriedModel : LightRPDrugModels.WeedHarvestWetModel,
			eyePosition,
			eyeRotation
		);

		if ( !obj.IsValid() )
			return null;

		var harvest = obj.Components.Get<LightRPWeedHarvest>();

		if ( harvest == null )
			harvest = obj.Components.Create<LightRPWeedHarvest>();

		harvest.Dried = dried;

		obj.NetworkSpawn();

		return harvest;
	}

	protected override void OnUpdate()
	{
		if ( !CanLocalPlayerUseThisHarvest() )
			return;

		if ( LightRPMenu.IsLightRPMenuOpen || LightRPChatbox.IsChatOpen() )
			return;

		if ( Input.Pressed( "use" ) )
		{
			LightRPDrugRpc.RequestPickupWeedHarvest( GameObject, Connection.Local?.SteamId.ToString() ?? "" );
			Input.Clear( "use" );
		}
	}

	private bool CanLocalPlayerUseThisHarvest()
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

		var hitObject = trace.GameObject;

		if ( hitObject == GameObject )
			return true;

		if ( hitObject.Network.RootGameObject.IsValid() && hitObject.Network.RootGameObject == GameObject )
			return true;

		if ( hitObject.Components.Get<LightRPWeedHarvest>( FindMode.EverythingInSelfAndAncestors ) == this )
			return true;

		if ( hitObject.Components.Get<LightRPWeedHarvest>( FindMode.EverythingInSelfAndDescendants ) == this )
			return true;

		return false;
	}

	public void PickupHost( string steamId )
	{
		if ( !Networking.IsHost )
			return;

		var data = LightRPDrugUtility.FindData( steamId );

		if ( data == null )
			return;

		LightRPInventorySystem.AddInventoryItem( data, Dried ? "weed_dried" : "weed_wet" );

		_ = WebAPI.SaveInventory( data );

		LightRPDrugUtility.SendMessage( steamId, "Drugs", Dried ? "Picked up dried weed." : "Picked up wet weed." );

		GameObject.Destroy();
	}
}
