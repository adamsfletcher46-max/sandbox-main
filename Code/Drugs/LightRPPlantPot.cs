using Sandbox;
using System;

namespace LightRP;

public sealed class LightRPPlantPot : Sandbox.Component
{
	public bool HasSeed { get; set; }
	public bool IsReady { get; set; }
	public int GrowthStage { get; set; }
	public string OwnerSteamId { get; set; } = "";

	[Property] public float UseRange { get; set; } = 140f;
	[Property] public float GrowthStageSeconds { get; set; } = 60f;
	[Property] public int WetWeedYield { get; set; } = 3;

	[Property] public Vector3 PlantLocalPosition { get; set; } = new Vector3( 0f, 0f, 1.5f );
	[Property] public Angles PlantLocalRotation { get; set; } = new Angles( 0f, 0f, 0f );
	[Property] public float Stage1Scale { get; set; } = 1.0f;
	[Property] public float Stage2Scale { get; set; } = 1.0f;
	[Property] public float Stage3Scale { get; set; } = 1.0f;

	private GameObject PlantVisual;
	private ModelRenderer PlantRenderer;
	private TimeSince TimeSinceGrowthStage;
	private int LastVisualStage = -999;

	public static LightRPPlantPot SpawnPlantPot( Vector3 eyePosition, Rotation eyeRotation, string ownerSteamId )
	{
		if ( !Networking.IsHost )
			return null;

		var obj = LightRPDrugUtility.SpawnSimpleObject(
			"LightRP Plant Pot",
			LightRPDrugModels.PlantPotModel,
			eyePosition,
			eyeRotation
		);

		if ( !obj.IsValid() )
			return null;

		var pot = obj.Components.Get<LightRPPlantPot>();

		if ( pot == null )
			pot = obj.Components.Create<LightRPPlantPot>();

		pot.OwnerSteamId = ownerSteamId ?? "";

		obj.NetworkSpawn();

		return pot;
	}

	protected override void OnStart()
	{
		if ( Networking.IsHost )
			UpdatePlantVisualHost();
	}

	protected override void OnUpdate()
	{
		if ( Networking.IsHost )
		{
			HandleGrowth();
			UpdatePlantVisualHost();
		}

		if ( !CanLocalPlayerUseThisPot() )
			return;

		if ( LightRPMenu.IsLightRPMenuOpen || LightRPChatbox.IsChatOpen() )
			return;

		if ( Input.Pressed( "use" ) )
		{
			LightRPDrugRpc.RequestUsePlantPot( GameObject, Connection.Local?.SteamId.ToString() ?? "" );
			Input.Clear( "use" );
		}
	}

	private void HandleGrowth()
	{
		if ( !HasSeed || IsReady )
			return;

		if ( TimeSinceGrowthStage < GrowthStageSeconds )
			return;

		TimeSinceGrowthStage = 0f;
		GrowthStage++;

		if ( GrowthStage >= 3 )
		{
			GrowthStage = 3;
			IsReady = true;
		}
	}

	private void UpdatePlantVisualHost()
	{
		if ( !Networking.IsHost )
			return;

		if ( !HasSeed )
		{
			DestroyPlantVisualHost();
			LastVisualStage = -999;
			return;
		}

		if ( PlantVisual.IsValid() && LastVisualStage == GrowthStage )
		{
			ApplyPlantVisualTransform();
			return;
		}

		DestroyPlantVisualHost();

		PlantVisual = new GameObject( false, "Weed Plant Visual" );
		PlantVisual.SetParent( GameObject );
		PlantVisual.Tags.Add( "drug_visual" );
		PlantVisual.Flags |= GameObjectFlags.NotSaved;

		PlantRenderer = PlantVisual.Components.Create<ModelRenderer>();

		var model = Model.Load( GetStageModelPath() );

		if ( model != null && !model.IsError )
			PlantRenderer.Model = model;

		ApplyPlantVisualTransform();

		PlantVisual.NetworkSpawn();

		ApplyPlantVisualTransform();

		LastVisualStage = GrowthStage;
	}

	private void DestroyPlantVisualHost()
	{
		if ( PlantVisual.IsValid() )
			PlantVisual.Destroy();

		PlantVisual = null;
		PlantRenderer = null;
	}

	private void ApplyPlantVisualTransform()
	{
		if ( !PlantVisual.IsValid() )
			return;

		PlantVisual.Transform.LocalPosition = PlantLocalPosition;
		PlantVisual.Transform.LocalRotation = Rotation.From( PlantLocalRotation );
		PlantVisual.Transform.LocalScale = Vector3.One * GetStageScale();
	}

	private string GetStageModelPath()
	{
		if ( GrowthStage <= 1 )
			return LightRPDrugModels.WeedStage1Model;

		if ( GrowthStage == 2 )
			return LightRPDrugModels.WeedStage2Model;

		return LightRPDrugModels.WeedStage3Model;
	}

	private float GetStageScale()
	{
		if ( GrowthStage <= 1 )
			return Stage1Scale;

		if ( GrowthStage == 2 )
			return Stage2Scale;

		return Stage3Scale;
	}

	private bool CanLocalPlayerUseThisPot()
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

		if ( hitObject.Components.Get<LightRPPlantPot>( FindMode.EverythingInSelfAndAncestors ) == this )
			return true;

		if ( hitObject.Components.Get<LightRPPlantPot>( FindMode.EverythingInSelfAndDescendants ) == this )
			return true;

		return false;
	}

	public void UsePotHost( string steamId )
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
			LightRPDrugUtility.SendMessage( steamId, "Drugs", "This plant pot does not belong to you." );
			return;
		}

		if ( !HasSeed )
		{
			if ( !LightRPInventorySystem.GetInventoryItemIds( data ).Contains( "weed_seed" ) )
			{
				LightRPDrugUtility.SendMessage( steamId, "Drugs", "You need a weed seed to plant this pot." );
				return;
			}

			if ( !LightRPInventorySystem.RemoveInventoryItem( data, "weed_seed" ) )
				return;

			HasSeed = true;
			IsReady = false;
			GrowthStage = 0;
			TimeSinceGrowthStage = 0f;
			LastVisualStage = -999;

			UpdatePlantVisualHost();

			_ = WebAPI.SaveInventory( data );

			LightRPDrugUtility.SendMessage( steamId, "Drugs", "You planted a weed seed." );
			return;
		}

		if ( !IsReady )
		{
			LightRPDrugUtility.SendMessage( steamId, "Drugs", $"The plant is still growing. Stage {GrowthStage}/3." );
			return;
		}

		for ( int i = 0; i < WetWeedYield; i++ )
			LightRPInventorySystem.AddInventoryItem( data, "weed_wet" );

		HasSeed = false;
		IsReady = false;
		GrowthStage = 0;
		TimeSinceGrowthStage = 0f;
		LastVisualStage = -999;

		DestroyPlantVisualHost();

		_ = WebAPI.SaveInventory( data );

		LightRPDrugUtility.SendMessage( steamId, "Drugs", $"Harvested {WetWeedYield} wet weed." );
	}

	public string GetStatusText()
	{
		if ( !HasSeed )
			return "Empty";

		if ( IsReady )
			return "Ready to harvest";

		return $"Growing stage {GrowthStage}/3";
	}
}
