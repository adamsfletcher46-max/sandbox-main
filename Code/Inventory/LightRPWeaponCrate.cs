using Sandbox;
using Sandbox.Npcs;
using System;
using System.Linq;

namespace LightRP;

public sealed class LightRPWeaponCrate : Sandbox.Component
{
	const string CrateModel = "models/item_container_weapon_thicc.vmdl";

	// /Assets/weapons/Colt1911/colt1911.prefab
	const string Colt1911PrefabPath = "weapons/Colt1911/colt1911.prefab";
	const string M4A1PrefabPath = "weapons/M4a1/m4a1.prefab";
	const string MP5PrefabPath = "weapons/Mp5/mp5.prefab";
	const string RPGPrefabPath = "weapons/Rpg/rpg.prefab";
	const string ShotgunPrefabPath = "weapons/Shotgun/shotgun.prefab";
	const string SniperPrefabPath = "weapons/Sniper/sniper.prefab";
	const string HandGrenadePrefabPath = "weapons/HandGrenade/handgrenade.prefab";

	[Sync] public string OwnerSteamId { get; set; } = "";
	[Sync] public string OwnerName { get; set; } = "";
	[Sync] public string CrateType { get; set; } = "pistol";
	[Sync] public string CrateName { get; set; } = "Weapon Crate";
	[Sync] public int UsesRemaining { get; set; } = 10;
	[Sync] public int MaxUses { get; set; } = 10;

	[Property] public float UseRange { get; set; } = 140f;

	// Gun spawn point. Local to the crate, so it stays correct even if the crate is moved.
	[Property] public Vector3 WeaponSpawnLocalPosition { get; set; } = new Vector3( 0f, 0f, 42f );

	// Small world-panel display on the crate. Tweak these in the editor if needed.
	[Property] public Vector3 PanelLocalPosition { get; set; } = new Vector3( 0f, 0f, 27f );
	[Property] public Angles PanelLocalRotation { get; set; } = new Angles( -90f, 0f, 0f );
	[Property] public float PanelScale { get; set; } = 1f;
	[Property] public Vector2 PanelSize { get; set; } = new Vector2( 900f, 420f );

	GameObject PanelObject;
	WorldPanel Panel;

	TimeSince TimeSinceEmptied;

	public static LightRPWeaponCrate SpawnCrate(
		Vector3 position,
		Rotation rotation,
		string ownerSteamId,
		string ownerName,
		string crateType,
		string crateName,
		int uses
	)
	{
		if ( !Networking.IsHost )
			return null;

		var obj = new GameObject( false, crateName ?? "Weapon Crate" );
		obj.WorldPosition = position;
		obj.WorldRotation = rotation;

		obj.Tags.Add( "market_item" );
		obj.Tags.Add( "weapon_crate" );
		obj.Tags.Add( "solid" );
		obj.Tags.Add( "removable" );
		obj.Tags.Add( "undo" );
		obj.Tags.Add( "prop" );

		var model = Model.Load( CrateModel );

		var renderer = obj.Components.Create<ModelRenderer>();

		if ( model != null && !model.IsError )
			renderer.Model = model;

		EnsurePhysics( obj, model );

		var crate = obj.Components.Create<LightRPWeaponCrate>();
		crate.OwnerSteamId = ownerSteamId ?? "";
		crate.OwnerName = ownerName ?? "";
		crate.CrateType = string.IsNullOrWhiteSpace( crateType ) ? "pistol" : crateType;
		crate.CrateName = string.IsNullOrWhiteSpace( crateName ) ? "Weapon Crate" : crateName;
		crate.UsesRemaining = Math.Max( 1, uses );
		crate.MaxUses = Math.Max( 1, uses );

		obj.NetworkSpawn();

		obj.WorldPosition = position;
		obj.WorldRotation = rotation;

		EnsurePhysics( obj, model );

		return crate;
	}

	static void EnsurePhysics( GameObject obj, Model model )
	{
		if ( !obj.IsValid() )
			return;

		var hasCollider = obj.Components.Get<Collider>( FindMode.EverythingInSelfAndDescendants ).IsValid();

		if ( !hasCollider )
		{
			var collider = obj.Components.Create<BoxCollider>();

			if ( model != null && !model.IsError )
			{
				collider.Scale = model.Bounds.Size;
				collider.Center = model.Bounds.Center;
			}
			else
			{
				collider.Scale = new Vector3( 48f, 36f, 28f );
				collider.Center = new Vector3( 0f, 0f, 14f );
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

	protected override void OnStart()
	{
		CreatePanel();
	}

	protected override void OnUpdate()
	{
		UpdatePanelTransform();

		if ( Networking.IsHost && UsesRemaining <= 0 && TimeSinceEmptied > 30f )
		{
			GameObject.Destroy();
			return;
		}

		if ( !IsLocalPlayerLookingAtThisCrate() )
			return;

		if ( LightRPMenu.IsLightRPMenuOpen || LightRPChatbox.IsChatOpen() )
			return;

		if ( Input.Pressed( "use" ) )
		{
			RequestUseCrate( GameObject, Connection.Local?.SteamId.ToString() ?? "" );
			Input.Clear( "use" );
		}
	}

	void CreatePanel()
	{
		if ( PanelObject.IsValid() )
			return;

		PanelObject = new GameObject( true, "Weapon Crate Panel" );
		PanelObject.SetParent( GameObject );

		Panel = PanelObject.Components.Create<WorldPanel>();
		Panel.PanelSize = PanelSize;
		Panel.RenderScale = 1f;
		Panel.LookAtCamera = false;
		Panel.InteractionRange = 0f;

		var cratePanel = PanelObject.Components.Create<LightRPWeaponCratePanel>();
		cratePanel.Crate = this;

		UpdatePanelTransform();
	}

	void UpdatePanelTransform()
	{
		if ( !PanelObject.IsValid() )
			return;

		PanelObject.Transform.LocalPosition = PanelLocalPosition;
		PanelObject.Transform.LocalRotation = Rotation.From( PanelLocalRotation );
		PanelObject.Transform.LocalScale = PanelScale;

		if ( Panel.IsValid() )
			Panel.PanelSize = PanelSize;
	}

	bool IsLocalPlayerLookingAtThisCrate()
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
			.UseHitboxes()
			.Run();

		if ( !trace.Hit || !trace.GameObject.IsValid() )
			return false;

		var hit = trace.GameObject;

		// If the trace is hitting a dropped weapon on top of the crate, do NOT also use the crate.
		if ( hit.Components.Get<DroppedWeapon>( FindMode.EverythingInSelfAndAncestors ).IsValid()
			|| hit.Components.Get<BaseCarryable>( FindMode.EverythingInSelfAndAncestors ).IsValid()
			|| hit.Components.Get<BaseWeapon>( FindMode.EverythingInSelfAndAncestors ).IsValid() )
		{
			return false;
		}

		if ( hit == GameObject )
			return true;

		if ( hit.Network.RootGameObject.IsValid() && hit.Network.RootGameObject == GameObject )
			return true;

		return hit.Components.Get<LightRPWeaponCrate>( FindMode.EverythingInSelfAndAncestors ) == this;
	}

	[Rpc.Host]
	public static void RequestUseCrate( GameObject crateObject, string steamId )
	{
		if ( !crateObject.IsValid() )
			return;

		var crate = crateObject.Components.Get<LightRPWeaponCrate>( FindMode.EverythingInSelfAndDescendants );

		if ( crate == null || !crate.IsValid() )
			return;

		crate.UseCrateHost( steamId ?? "" );
	}

	void UseCrateHost( string steamId )
	{
		if ( !Networking.IsHost )
			return;

		if ( UsesRemaining <= 0 )
			return;

		var player = Game.ActiveScene.GetAllComponents<Player>()
			.FirstOrDefault( x => x.SteamId.ToString() == steamId );

		if ( player == null || !player.GameObject.IsValid() )
			return;

		var spawned = CrateType switch
		{
			"pistol" => SpawnWeaponPickup( player, Colt1911PrefabPath, "Dropped Colt 1911" ),
			"m4a1" => SpawnWeaponPickup( player, M4A1PrefabPath, "Dropped M4A1" ),
			"mp5" => SpawnWeaponPickup( player, MP5PrefabPath, "Dropped MP5" ),
			"rpg" => SpawnWeaponPickup( player, RPGPrefabPath, "Dropped RPG" ),
			"shotgun" => SpawnWeaponPickup( player, ShotgunPrefabPath, "Dropped Shotgun" ),
			"sniper" => SpawnWeaponPickup( player, SniperPrefabPath, "Dropped Sniper" ),
			"grenade" => SpawnWeaponPickup( player, HandGrenadePrefabPath, "Dropped Hand Grenade" ),
			"pistol_ammo" => SpawnWeaponPickup( player, Colt1911PrefabPath, "Dropped Colt 1911" ),
			_ => false
		};

		if ( !spawned )
			return;

		UsesRemaining--;

		Log.Info( $"[LightRP Weapon Crate] {CrateName} used by {steamId}. Remaining: {UsesRemaining}." );

		if ( UsesRemaining <= 0 )
			TimeSinceEmptied = 0f;
	}

	bool SpawnWeaponPickup( Player player, string prefabPath, string droppedName )
	{
		var prefab = GameObject.GetPrefab( prefabPath );

		if ( !prefab.IsValid() )
		{
			Log.Warning( $"[LightRP Weapon Crate] Weapon prefab not found: {prefabPath}" );
			return false;
		}

		var pos = GetTopSpawnPosition();
		var rot = WorldRotation;

		var pickup = prefab.Clone( new CloneConfig
		{
			Transform = new Transform( pos, rot ),
			StartEnabled = true
		} );

		if ( !pickup.IsValid() )
		{
			Log.Warning( $"[LightRP Weapon Crate] Failed to clone weapon prefab: {prefabPath}" );
			return false;
		}

		pickup.Name = droppedName;
		pickup.Tags.Add( "dropped_weapon" );
		pickup.Tags.Add( "removable" );
		pickup.Tags.Add( "undo" );
		pickup.Tags.Add( "solid" );

		var body = pickup.Components.Get<Rigidbody>( FindMode.EverythingInSelfAndDescendants );

		if ( !body.IsValid() )
			body = pickup.Components.Create<Rigidbody>();

		body.MotionEnabled = true;
		body.Gravity = true;
		body.Velocity = Vector3.Up * 12f;
		body.AngularVelocity = Vector3.Random * 1.2f;

		if ( !pickup.Components.Get<DroppedWeapon>( FindMode.EverythingInSelfAndDescendants ).IsValid() )
			pickup.Components.Create<DroppedWeapon>();

		pickup.NetworkSpawn();

		pickup.WorldPosition = pos;
		pickup.WorldRotation = rot;

		Log.Info( $"[LightRP Weapon Crate] Spawned {droppedName} pickup on top of crate from prefab {prefabPath}." );

		return true;
	}

	Vector3 GetTopSpawnPosition()
	{
		return WorldPosition
			+ WorldRotation.Forward * WeaponSpawnLocalPosition.x
			+ WorldRotation.Right * WeaponSpawnLocalPosition.y
			+ WorldRotation.Up * WeaponSpawnLocalPosition.z;
	}

	public string GetCrateTitle()
	{
		return string.IsNullOrWhiteSpace( CrateName ) ? "Weapon Crate" : CrateName;
	}

	public string GetContentsText()
	{
		return CrateType switch
		{
			"pistol" => "Colt 1911",
			"m4a1" => "M4A1",
			"mp5" => "MP5",
			"rpg" => "RPG",
			"shotgun" => "Shotgun",
			"sniper" => "Sniper",
			"grenade" => "Hand Grenade",
			"pistol_ammo" => "Pistol Ammo",
			_ => "Unknown"
		};
	}

	public string GetRemainingText()
	{
		return $"{UsesRemaining} left";
	}

	public string GetRemainingClass()
	{
		if ( UsesRemaining <= 0 )
			return "empty";

		if ( MaxUses <= 0 )
			return "";

		var ratio = UsesRemaining / (float)MaxUses;

		if ( ratio <= 0.25f )
			return "low";

		return "";
	}

	public float GetRemainingPercent()
	{
		if ( MaxUses <= 0 )
			return 0f;

		return ((UsesRemaining / (float)MaxUses) * 100f).Clamp( 0f, 100f );
	}

	public string GetProgressStyle()
	{
		return $"width: {GetRemainingPercent()}%;";
	}

	public string GetPanelClass()
	{
		return UsesRemaining <= 0 ? "crate-shell empty" : "crate-shell";
	}

	public string GetStockText()
	{
		return $"{UsesRemaining}/{MaxUses}";
	}

	public string GetOwnerText()
	{
		if ( string.IsNullOrWhiteSpace( OwnerName ) )
			return "Unknown";

		return OwnerName;
	}

	public string GetUseText()
	{
		return UsesRemaining > 0 ? "Press E to dispense" : "OUT OF STOCK";
	}
}
