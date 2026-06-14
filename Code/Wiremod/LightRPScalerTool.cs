using Sandbox;
using Sandbox.Npcs;
using System;

public enum LightRPScaleAxis
{
	[Title( "Uniform" )]
	Uniform,

	[Title( "X Only" )]
	XOnly,

	[Title( "Y Only" )]
	YOnly,

	[Title( "Z Only" )]
	ZOnly
}

[Icon( "📏" )]
[Title( "Scaler" )]
[ClassName( "light_rp_scaler" )]
[Group( "LightRP Wire" )]
public sealed class LightRPScalerTool : ToolMode
{
	private float ScaleStepValue = 0.1f;

	[Property, Title( "Scale Step" ), Range( 0.1f, 2f, 0.1f )]
	public float ScaleStep
	{
		get => MathF.Round( ScaleStepValue * 10f ) / 10f;
		set => ScaleStepValue = Math.Clamp( MathF.Round( value * 10f ) / 10f, 0.1f, 2f );
	}

	[Property, Title( "Axis" )]
	public LightRPScaleAxis Axis { get; set; } = LightRPScaleAxis.Uniform;

	public override string Description => "Scale props up or down.";
	public override string PrimaryAction => "Scale Up";
	public override string SecondaryAction => "Scale Down";
	public override string ReloadAction => "Reset Scale";

	public override void OnControl()
	{
		base.OnControl();

		if ( Input.Down( "menu" ) || Input.Pressed( "menu" ) )
		{
			IsValidState = false;
			return;
		}

		var select = TraceSelect();

		IsValidState = select.IsValid() && IsValidScaleTarget( select.GameObject );

		if ( !IsValidState )
			return;

		if ( Input.Pressed( "attack1" ) )
		{
			if ( !FireToolAction( ToolInput.Primary ) )
				return;

			ScaleTargetHost(
				select.GameObject,
				ScaleStep,
				Axis
			);

			ShootEffects( select );
			FirePostToolAction( ToolInput.Primary );
		}

		if ( Input.Pressed( "attack2" ) )
		{
			ScaleTargetHost(
				select.GameObject,
				-ScaleStep,
				Axis
			);

			ShootEffects( select );
		}

		if ( Input.Pressed( "reload" ) )
		{
			ResetScaleHost( select.GameObject );
			ShootEffects( select );
		}
	}

	private bool IsValidScaleTarget( GameObject hitObject )
	{
		var target = GetScaleTarget( hitObject );

		if ( !target.IsValid() )
			return false;

		if ( target.Tags.Has( "player" ) )
			return false;

		if ( target.Tags.Has( "world" ) )
			return false;

		if ( target.Tags.Has( "map" ) )
			return false;

		if ( IsMarketItemTarget( target ) )
			return false;

		return target.Components.GetInChildrenOrSelf<ModelRenderer>( true ).IsValid();
	}

	private GameObject GetScaleTarget( GameObject hitObject )
	{
		if ( !hitObject.IsValid() )
			return null;

		if ( hitObject.Network.RootGameObject.IsValid() )
			return hitObject.Network.RootGameObject;

		return hitObject;
	}

	private static bool IsMarketItemTarget( GameObject target )
	{
		if ( !target.IsValid() )
			return false;

		// Anything players can buy/spawn from the LightRP market must keep its intended size.
		// Check components first so child meshes and hitboxes resolve back to the market entity.
		if ( target.Components.Get<LightRP.LightRPMoneyPrinter>( FindMode.EverythingInSelfAndDescendants ) != null )
			return true;

		if ( target.Components.Get<LightRP.LightRPMoneyPrinter>( FindMode.EverythingInSelfAndAncestors ) != null )
			return true;

		if ( target.Components.Get<LightRP.LightRPPlantPot>( FindMode.EverythingInSelfAndDescendants ) != null )
			return true;

		if ( target.Components.Get<LightRP.LightRPPlantPot>( FindMode.EverythingInSelfAndAncestors ) != null )
			return true;

		if ( target.Components.Get<LightRP.LightRPDryingRack>( FindMode.EverythingInSelfAndDescendants ) != null )
			return true;

		if ( target.Components.Get<LightRP.LightRPDryingRack>( FindMode.EverythingInSelfAndAncestors ) != null )
			return true;

		if ( target.Components.Get<LightRP.LightRPWeedHarvest>( FindMode.EverythingInSelfAndDescendants ) != null )
			return true;

		if ( target.Components.Get<LightRP.LightRPWeedHarvest>( FindMode.EverythingInSelfAndAncestors ) != null )
			return true;

		if ( target.Components.Get<LightRP.LightRPTvComponent>( FindMode.EverythingInSelfAndDescendants ) != null )
			return true;

		if ( target.Components.Get<LightRP.LightRPTvComponent>( FindMode.EverythingInSelfAndAncestors ) != null )
			return true;

		// Fallback for prefab/template objects and network roots where the component may be on
		// a child or added after spawn.
		var name = target.Name ?? "";

		if ( name.Contains( "MoneyPrinter_", StringComparison.OrdinalIgnoreCase )
			|| name.Contains( "Money Printer", StringComparison.OrdinalIgnoreCase )
			|| name.Contains( "LightRP_YouTube_TV", StringComparison.OrdinalIgnoreCase )
			|| name.Contains( "YouTube TV", StringComparison.OrdinalIgnoreCase )
			|| name.Contains( "LightRP_Plant_Pot", StringComparison.OrdinalIgnoreCase )
			|| name.Contains( "Plant Pot", StringComparison.OrdinalIgnoreCase )
			|| name.Contains( "LightRP_Drying_Rack", StringComparison.OrdinalIgnoreCase )
			|| name.Contains( "Drying Rack", StringComparison.OrdinalIgnoreCase )
			|| name.Contains( "LightRP_Wet_Weed", StringComparison.OrdinalIgnoreCase )
			|| name.Contains( "LightRP_Dried_Weed", StringComparison.OrdinalIgnoreCase )
			|| name.Contains( "Weed", StringComparison.OrdinalIgnoreCase ) )
		{
			return true;
		}

		return false;
	}

	[Rpc.Host]
	private void ScaleTargetHost(
		GameObject hitObject,
		float amount,
		LightRPScaleAxis axis
	)
	{
		var target = GetScaleTarget( hitObject );

		if ( !target.IsValid() )
			return;

		if ( IsMarketItemTarget( target ) )
		{
			Log.Info( $"[LightRP Scaler] Blocked scaling market item: {target.Name}." );
			return;
		}

		const float minScale = 0.1f;
		const float maxScale = 2.0f;

		amount = MathF.Round( amount * 10f ) / 10f;

		var scale = target.WorldScale;

		switch ( axis )
		{
			case LightRPScaleAxis.XOnly:
				scale.x += amount;
				break;

			case LightRPScaleAxis.YOnly:
				scale.y += amount;
				break;

			case LightRPScaleAxis.ZOnly:
				scale.z += amount;
				break;

			default:
				scale += new Vector3( amount, amount, amount );
				break;
		}

		scale.x = Math.Clamp( MathF.Round( scale.x * 10f ) / 10f, minScale, maxScale );
		scale.y = Math.Clamp( MathF.Round( scale.y * 10f ) / 10f, minScale, maxScale );
		scale.z = Math.Clamp( MathF.Round( scale.z * 10f ) / 10f, minScale, maxScale );

		target.WorldScale = scale;

		FreezePhysics( target );
		Track( target );

		Log.Info( $"[LightRP Scaler] Scaled {target.Name} to {scale}." );
	}

	[Rpc.Host]
	private void ResetScaleHost( GameObject hitObject )
	{
		var target = GetScaleTarget( hitObject );

		if ( !target.IsValid() )
			return;

		if ( IsMarketItemTarget( target ) )
		{
			Log.Info( $"[LightRP Scaler] Blocked scale reset on market item: {target.Name}." );
			return;
		}

		target.WorldScale = Vector3.One;

		FreezePhysics( target );
		Track( target );

		Log.Info( $"[LightRP Scaler] Reset scale for {target.Name}." );
	}

	private static void FreezePhysics( GameObject target )
	{
		foreach ( var body in target.Components.GetAll<Rigidbody>( FindMode.EverythingInSelfAndDescendants ) )
		{
			if ( !body.IsValid() )
				continue;

			// Do not disable gravity here.
			// The old scaler set body.Gravity = false, which made props become zero-gravity
			// after scaling/resetting and then later being moved/picked up again.
			// Just stop current movement so the scaled prop settles cleanly.
			body.Velocity = Vector3.Zero;
			body.AngularVelocity = Vector3.Zero;
		}
	}
}
