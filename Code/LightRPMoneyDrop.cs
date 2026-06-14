using Sandbox;
using Sandbox.Npcs;
using Sandbox.Wiremod;
using System;
using System.Linq;

namespace LightRP;

public sealed partial class LightRPMoneyDrop : Sandbox.Component
{
	const string MoneyModelPath = "models/cash.vmdl";

	// Do not use [Sync] here. Your current S&Box build was source-gen failing on
	// synced properties in this component. The object itself is network spawned,
	// and the host handles the pickup RPC.
	[Property] public string DropId { get; set; } = "";
	[Property] public int Amount { get; set; }
	[Property] public string DroppedBySteamId { get; set; } = "";
	[Property] public string DroppedByName { get; set; } = "";
	[Property] public bool PickedUp { get; set; }

	[Property] public float PickupRange { get; set; } = 75f;

	[Property] public Vector3 ModelLocalPosition { get; set; } = new Vector3( 0f, 0f, 2f );
	[Property] public Angles ModelLocalRotation { get; set; } = new Angles( 0f, 0f, 0f );
	[Property] public float ModelScale { get; set; } = 0.70f;

	// Lower label. It sits just above the cash instead of miles in the air.
	[Property] public Vector3 PromptLocalPosition { get; set; } = new Vector3( 0f, 0f, 18f );
	[Property] public float PromptScale { get; set; } = 0.4f;
	[Property] public Vector2 PromptSize { get; set; } = new Vector2( 1400f, 430f );

	[Property, Group( "Hands Pickup" )] public Vector3 PhysicsBoxCenter { get; set; } = new Vector3( 0f, 0f, 6f );
	[Property, Group( "Hands Pickup" )] public Vector3 PhysicsBoxScale { get; set; } = new Vector3( 24f, 14f, 8f );

	GameObject ModelObject;
	GameObject PromptObject;
	WorldPanel PromptPanel;
	Rigidbody DropBody;
	BoxCollider DropCollider;

	public static LightRPMoneyDrop Spawn( int amount, Vector3 position, Rotation rotation, string droppedBySteamId, string droppedByName )
	{
		if ( !Networking.IsHost )
			return null;

		var obj = new GameObject( true, $"LightRP Money Drop - ${amount:n0}" );
		obj.Transform.Position = position;
		obj.Transform.Rotation = rotation;
		obj.Transform.Scale = 1f;
		obj.Tags.Add( "lightrp_money", "pickup", "carryable" );

		var drop = obj.Components.Create<LightRPMoneyDrop>();
		drop.DropId = Guid.NewGuid().ToString( "N" );
		drop.Amount = amount.Clamp( 1, 1000000 );
		drop.DroppedBySteamId = droppedBySteamId ?? "";
		drop.DroppedByName = string.IsNullOrWhiteSpace( droppedByName ) ? "Someone" : droppedByName;
		drop.PickedUp = false;

		obj.NetworkSpawn();

		return drop;
	}

	protected override void OnStart()
	{
		if ( string.IsNullOrWhiteSpace( DropId ) )
			DropId = Guid.NewGuid().ToString( "N" );

		GameObject.Tags.Add( "lightrp_money", "pickup", "carryable" );

		CreatePhysics();
		CreateModel();
		CreatePrompt();
	}

	protected override void OnUpdate()
	{
		if ( PickedUp )
		{
			if ( PromptPanel.IsValid() )
				PromptPanel.Enabled = false;

			return;
		}

		CreatePhysics();
		UpdatePhysics();
		UpdateModel();
		UpdatePrompt();

		if ( !IsClosestLocalUsableDrop() )
			return;

		if ( LightRPMenu.IsLightRPMenuOpen || LightRPChatbox.IsChatOpen() )
			return;

		if ( LightRPBlackjackMenu.IsBlackjackOpen || LightRPBaccaratMenu.IsBaccaratOpen || LightRPRouletteMenu.IsRouletteOpen )
			return;

		if ( Input.Pressed( "use" ) )
		{
			var steamId = Connection.Local?.SteamId.ToString();

			if ( !string.IsNullOrWhiteSpace( steamId ) )
			{
				RequestPickup( steamId );
				Input.Clear( "use" );
			}
		}
	}

	void CreatePhysics()
	{
		DropCollider = Components.Get<BoxCollider>( FindMode.EverythingInSelf );

		if ( DropCollider == null || !DropCollider.IsValid() )
			DropCollider = Components.Create<BoxCollider>();

		DropCollider.Enabled = true;
		DropCollider.IsTrigger = false;

		DropBody = Components.Get<Rigidbody>( FindMode.EverythingInSelf );

		if ( DropBody == null || !DropBody.IsValid() )
			DropBody = Components.Create<Rigidbody>();

		DropBody.MotionEnabled = true;
		DropBody.Gravity = true;
		DropBody.CollisionEventsEnabled = false;
		DropBody.CollisionUpdateEventsEnabled = false;
	}

	void UpdatePhysics()
	{
		if ( DropCollider == null || !DropCollider.IsValid() )
			return;

		DropCollider.Center = PhysicsBoxCenter;
		DropCollider.Scale = PhysicsBoxScale;
	}

	void CreateModel()
	{
		if ( ModelObject.IsValid() )
			return;

		ModelObject = new GameObject( true, "LightRP Money Drop Model" );
		ModelObject.SetParent( GameObject );
		ModelObject.Tags.Add( "lightrp_money", "pickup", "carryable" );

		var renderer = ModelObject.Components.Create<ModelRenderer>();
		renderer.Model = Model.Load( MoneyModelPath );

		UpdateModel();
	}

	void UpdateModel()
	{
		if ( !ModelObject.IsValid() )
			return;

		ModelObject.Transform.LocalPosition = ModelLocalPosition;
		ModelObject.Transform.LocalRotation = Rotation.From( ModelLocalRotation );
		ModelObject.Transform.LocalScale = ModelScale;
	}

	void CreatePrompt()
	{
		if ( PromptObject.IsValid() )
			return;

		PromptObject = new GameObject( true, "LightRP Money Drop Prompt" );
		PromptObject.SetParent( GameObject );

		PromptPanel = PromptObject.Components.Create<WorldPanel>();
		PromptPanel.RenderScale = 1.1f;
		PromptPanel.PanelSize = PromptSize;
		PromptPanel.LookAtCamera = true;
		PromptPanel.InteractionRange = 0f;

		var prompt = PromptObject.Components.Create<LightRPMoneyDropPrompt>();
		prompt.Drop = this;

		UpdatePrompt();
	}

	void UpdatePrompt()
	{
		if ( !PromptObject.IsValid() )
			return;

		PromptObject.Transform.LocalPosition = PromptLocalPosition;
		PromptObject.Transform.LocalRotation = Rotation.Identity;
		PromptObject.Transform.LocalScale = PromptScale;

		if ( PromptPanel.IsValid() )
		{
			PromptPanel.PanelSize = PromptSize;
			PromptPanel.Enabled = !PickedUp;
			PromptPanel.LookAtCamera = true;
		}
	}

	public string GetAmountText()
	{
		return $"${Amount:n0}";
	}

	public bool IsLocalPlayerInRange()
	{
		var player = Player.FindLocalPlayer();

		if ( player == null )
			return false;

		return player.Transform.Position.Distance( Transform.Position ) <= PickupRange;
	}

	bool IsClosestLocalUsableDrop()
	{
		var player = Player.FindLocalPlayer();

		if ( player == null )
			return false;

		var closest = Game.ActiveScene.GetAllComponents<LightRPMoneyDrop>()
			.Where( x => x != null && x.Enabled && !x.PickedUp && x.IsLocalPlayerInRange() )
			.OrderBy( x => x.Transform.Position.Distance( player.Transform.Position ) )
			.FirstOrDefault();

		return closest == this;
	}

	[Rpc.Host]
	public void RequestPickup( string pickerSteamId )
	{
		TryPickupOnHost( pickerSteamId );
	}

	public bool TryPickupOnHost( string pickerSteamId )
	{
		if ( PickedUp )
			return false;

		if ( string.IsNullOrWhiteSpace( pickerSteamId ) )
			return false;

		var player = Scene.GetAllComponents<Player>()
			.FirstOrDefault( x => x.SteamId.ToString() == pickerSteamId );

		if ( player == null )
			return false;

		var distance = player.Transform.Position.Distance( Transform.Position );

		if ( distance > PickupRange + 80f )
			return false;

		var data = Scene.GetAllComponents<LightRPData>()
			.FirstOrDefault( x => x.IsRealPlayer && x.SteamId == pickerSteamId );

		if ( data == null )
			return false;

		PickedUp = true;

		data.Money = (data.Money + Amount).Clamp( 0, 999999999 );
		_ = WebAPI.SavePlayer( data );

		SendPickupMessage( pickerSteamId, $"Picked up ${Amount:n0}." );

		GameObject.Destroy();
		return true;
	}

	[Rpc.Broadcast]
	public void SendPickupMessage( string targetSteamId, string message )
	{
		if ( Connection.Local?.SteamId.ToString() != targetSteamId )
			return;

		LightRPChatbox.AddCoinflipMessage( "Money", message );
	}
}
