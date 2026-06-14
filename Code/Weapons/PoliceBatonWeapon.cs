using Sandbox;
using Sandbox.Citizen;
using Sandbox.Npcs;
using Sandbox.Rendering;
using Sandbox.Wiremod;

/// <summary>
/// LightRP police baton.
/// This version does NOT spawn any manual camera models and does NOT use DXRP's ViewModel prefab.
/// It uses your normal BaseCarryable system exactly like the crowbar.
///
/// Required prefab setup:
/// - weapons/baton/w_baton.prefab: inventory item root with PoliceBatonWeapon on the root.
/// - weapons/baton/lightrp_vm_baton.prefab: duplicate of your WORKING crowbar VM prefab, with only the crowbar mesh swapped to the baton model.
/// - weapons/baton/lightrp_wm_baton.prefab: visual-only world model prefab. It must NOT contain PoliceBatonWeapon.
/// </summary>
public sealed class PoliceBatonWeapon : MeleeWeapon
{
	public const string WeaponPrefabPath = "weapons/baton/w_baton.prefab";
	public const string ViewModelPrefabPath = "weapons/baton/lightrp_vm_baton.prefab";
	public const string WorldModelPrefabPath = "weapons/baton/lightrp_wm_baton.prefab";
	public const string BatonModelPath = "models/3dmodelscc0/meleeweaponspack/policebaton/policebaton.vmdl";

	[Sync( SyncFlags.FromHost )] public string OwnerSteamId { get; set; } = "";

	[Property, Feature( "LightRP Police" )] public bool UseBatonArrest { get; set; } = true;
	[Property, Feature( "LightRP Police" )] public float ArrestTraceRange { get; set; } = 125f;
	[Property, Feature( "LightRP Police" )] public float ArrestTraceRadius { get; set; } = 12f;

	protected override void OnStart()
	{
		base.OnStart();
		ConfigureBaton();
	}

	protected override void OnEnabled()
	{
		ConfigureBaton();
		base.OnEnabled();
	}

	public override void OnAdded( Player player )
	{
		ConfigureBaton();
		base.OnAdded( player );
	}

	public override void OnFrameUpdate( Player player )
	{
		ConfigureBaton();
		base.OnFrameUpdate( player );

		// Hide only the inventory prefab's own renderers. Do not hide the cloned ViewModel or WorldModel.
		HideRootInventoryVisualsOnly();
	}

	public override void OnControl( Player player )
	{
		base.OnControl( player );

		if ( !UseBatonArrest )
			return;

		if ( Input.Pressed( "attack1" ) )
			TryArrestFromClient();

		if ( Input.Pressed( "attack2" ) )
			TryReleaseFromClient();
	}

	void ConfigureBaton()
	{
		DisplayName = "Baton";
		Value = Math.Max( Value, 10 );
		Damage = Math.Max( Damage, 8f );
		Range = Math.Max( Range, ArrestTraceRange );
		SwingRadius = Math.Max( SwingRadius, ArrestTraceRadius );
		HoldType = CitizenAnimationHelper.HoldTypes.HoldItem;
		ParentBone = "hold_r";

		var itemPrefab = GameObject.GetPrefab( WeaponPrefabPath );
		if ( itemPrefab.IsValid() )
			ItemPrefab = itemPrefab;

		var vmPrefab = GameObject.GetPrefab( ViewModelPrefabPath );
		if ( vmPrefab.IsValid() )
			ViewModelPrefab = vmPrefab;
		else
			Log.Warning( $"[LightRP Police] Missing baton VM prefab: {ViewModelPrefabPath}. Duplicate your crowbar_vm.prefab to this path." );

		var wmPrefab = GameObject.GetPrefab( WorldModelPrefabPath );
		if ( wmPrefab.IsValid() )
			WorldModelPrefab = wmPrefab;
		else if ( WorldModelPrefab is not null )
			WorldModelPrefab = null;
	}

	void HideRootInventoryVisualsOnly()
	{
		foreach ( var renderer in Components.GetAll<ModelRenderer>( FindMode.EverythingInSelfAndDescendants ) )
		{
			if ( IsInsideRuntimeVisual( renderer.GameObject ) )
				continue;

			renderer.Enabled = false;
		}

		foreach ( var renderer in Components.GetAll<SkinnedModelRenderer>( FindMode.EverythingInSelfAndDescendants ) )
		{
			if ( IsInsideRuntimeVisual( renderer.GameObject ) )
				continue;

			renderer.Enabled = false;
		}
	}

	bool IsInsideRuntimeVisual( GameObject child )
	{
		return IsSameOrChildOf( child, ViewModel ) || IsSameOrChildOf( child, WorldModel );
	}

	static bool IsSameOrChildOf( GameObject child, GameObject parent )
	{
		if ( !child.IsValid() || !parent.IsValid() )
			return false;

		var current = child;
		while ( current.IsValid() )
		{
			if ( current == parent )
				return true;

			current = current.Parent;
		}

		return false;
	}

	void TryArrestFromClient()
	{
		if ( string.IsNullOrWhiteSpace( OwnerSteamId ) )
			return;

		var target = FindTargetPlayerSteamId();
		if ( string.IsNullOrWhiteSpace( target ) )
			return;

		HostTryArrest( OwnerSteamId, target );
	}

	void TryReleaseFromClient()
	{
		if ( string.IsNullOrWhiteSpace( OwnerSteamId ) )
			return;

		var target = FindTargetPlayerSteamId();
		if ( string.IsNullOrWhiteSpace( target ) )
			return;

		HostTryRelease( OwnerSteamId, target );
	}

	string FindTargetPlayerSteamId()
	{
		var player = Owner;
		if ( player == null || !player.IsValid() )
			return "";

		var tr = Scene.Trace.Ray( AimRay, ArrestTraceRange )
			.IgnoreGameObjectHierarchy( AimIgnoreRoot )
			.WithoutTags( "playercontroller" )
			.Radius( ArrestTraceRadius )
			.UseHitboxes()
			.Run();

		if ( !tr.GameObject.IsValid() )
			return "";

		var hitPlayer = tr.GameObject.Components.Get<Player>( FindMode.EverythingInSelfAndAncestors )
			?? tr.GameObject.Components.Get<Player>( FindMode.EverythingInSelfAndDescendants );

		if ( hitPlayer == null || !hitPlayer.IsValid() )
			return "";

		return hitPlayer.SteamId.ToString();
	}

	[Rpc.Host]
	static void HostTryArrest( string officerSteamId, string targetSteamId )
	{
		LightRP.LightRPPoliceSystem.TryArrest( officerSteamId, targetSteamId );
	}

	[Rpc.Host]
	static void HostTryRelease( string officerSteamId, string targetSteamId )
	{
		LightRP.LightRPPoliceSystem.TryRelease( officerSteamId, targetSteamId );
	}
}
