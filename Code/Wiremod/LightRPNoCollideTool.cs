using Sandbox;
using Sandbox.Npcs;
using System.Collections.Generic;
using System.Linq;

[Icon( "🚫" )]
[Title( "No Collide" )]
[ClassName( "light_rp_no_collide" )]
[Group( "LightRP Wire" )]
public sealed class LightRPNoCollideTool : ToolMode
{
	public override string Description => "Toggle collision on one owned prop.";
	public override string PrimaryAction => "Disable Collision";
	public override string SecondaryAction => "Enable Collision Nearby";
	public override string ReloadAction => "Enable Collision Nearby";

	private const float ReEnableSearchRadius = 350f;

	public override void OnControl()
	{
		base.OnControl();

		if ( Input.Down( "menu" ) || Input.Pressed( "menu" ) )
		{
			IsValidState = false;
			return;
		}

		var select = TraceSelect();
		var hasValidTarget = select.IsValid() && IsValidNoCollideTarget( select.GameObject );

		IsValidState = hasValidTarget || Input.Pressed( "attack2" ) || Input.Pressed( "reload" );

		if ( Input.Pressed( "attack1" ) )
		{
			if ( !hasValidTarget )
				return;

			if ( !FireToolAction( ToolInput.Primary ) )
				return;

			SetNoCollideHost( select.GameObject, true, Player.SteamId );
			ShootEffects( select );
			FirePostToolAction( ToolInput.Primary );
			return;
		}

		if ( Input.Pressed( "attack2" ) || Input.Pressed( "reload" ) )
		{
			if ( hasValidTarget )
			{
				SetNoCollideHost( select.GameObject, false, Player.SteamId );
				ShootEffects( select );
				return;
			}

			// If collision is disabled, the ray cannot hit the prop anymore.
			// So right click / reload re-enables no-collided props near where you are looking.
			var eye = Player.EyeTransform;
			var searchPosition = eye.Position + eye.Forward * 180f;

			ReEnableNearbyNoCollideHost( searchPosition, ReEnableSearchRadius, Player.SteamId );
		}
	}

	private bool IsValidNoCollideTarget( GameObject hitObject )
	{
		var target = GetNoCollideTarget( hitObject );

		if ( !target.IsValid() )
			return false;

		if ( target.Tags.Has( "player" ) )
			return false;

		if ( target.Tags.Has( "world" ) )
			return false;

		if ( target.Tags.Has( "map" ) )
			return false;

		return target.Components.GetInChildrenOrSelf<Collider>( true ).IsValid() ||
			target.Components.GetInChildrenOrSelf<ModelRenderer>( true ).IsValid();
	}

	private GameObject GetNoCollideTarget( GameObject hitObject )
	{
		if ( !hitObject.IsValid() )
			return null;

		if ( hitObject.Network.RootGameObject.IsValid() )
			return hitObject.Network.RootGameObject;

		return hitObject;
	}

	[Rpc.Host]
	private void SetNoCollideHost( GameObject hitObject, bool noCollide, SteamId playerSteamId )
	{
		var target = GetNoCollideTarget( hitObject );

		if ( !target.IsValid() )
			return;

		if ( !PlayerCanUseTarget( target, playerSteamId ) )
		{
			Log.Warning( "[LightRP No Collide] You can only use this on your own props." );
			return;
		}

		SetCollisionState( target, !noCollide );

		if ( noCollide )
			target.Tags.Add( "no_collide" );
		else
			target.Tags.Remove( "no_collide" );

		Log.Info( noCollide
			? $"[LightRP No Collide] Disabled collisions on {target.Name}."
			: $"[LightRP No Collide] Enabled collisions on {target.Name}." );
	}

	[Rpc.Host]
	private void ReEnableNearbyNoCollideHost( Vector3 searchPosition, float radius, SteamId playerSteamId )
	{
		radius = Math.Clamp( radius, 50f, 1000f );

		var fixedCount = 0;
		var seenObjects = new HashSet<GameObject>();

		foreach ( var renderer in Game.ActiveScene.GetAllComponents<ModelRenderer>() )
		{
			if ( !renderer.IsValid() )
				continue;

			var target = GetNoCollideTarget( renderer.GameObject );

			if ( !target.IsValid() )
				continue;

			if ( !seenObjects.Add( target ) )
				continue;

			if ( !target.Tags.Has( "no_collide" ) )
				continue;

			if ( target.WorldPosition.Distance( searchPosition ) > radius )
				continue;

			if ( !PlayerCanUseTarget( target, playerSteamId ) )
				continue;

			SetCollisionState( target, true );
			target.Tags.Remove( "no_collide" );
			fixedCount++;
		}

		Log.Info( $"[LightRP No Collide] Re-enabled collisions on {fixedCount} nearby prop(s)." );
	}

	private void SetCollisionState( GameObject target, bool enabled )
	{
		if ( !target.IsValid() )
			return;

		foreach ( var collider in target.Components.GetAll<Collider>( FindMode.EverythingInSelfAndDescendants ) )
		{
			if ( !collider.IsValid() )
				continue;

			collider.Enabled = enabled;
		}

		foreach ( var body in target.Components.GetAll<Rigidbody>( FindMode.EverythingInSelfAndDescendants ) )
		{
			if ( !body.IsValid() )
				continue;

			body.MotionEnabled = false;
			body.Gravity = false;
			body.Velocity = Vector3.Zero;
			body.AngularVelocity = Vector3.Zero;
		}
	}

	private bool PlayerCanUseTarget( GameObject target, SteamId playerSteamId )
	{
		if ( !target.IsValid() )
			return false;

		var ownerSteamId = playerSteamId.ToString();

		var tv = target.Components.GetInChildrenOrSelf<LightRP.LightRPTvComponent>( true );

		if ( tv.IsValid() )
			return tv.OwnerSteamId == ownerSteamId;

		// Build-menu props do not currently have a universal owner component,
		// so keep this permissive for normal props until we add one.
		return true;
	}
}
