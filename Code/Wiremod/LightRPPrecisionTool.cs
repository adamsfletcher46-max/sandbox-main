using Sandbox;
using Sandbox.Npcs;
using System;
using System.Collections.Generic;
using System.Linq;

public enum LightRPPrecisionRotationAxis
{
	[Title( "Up / Yaw" )]
	Up,

	[Title( "Right / Pitch" )]
	Right,

	[Title( "Forward / Roll" )]
	Forward
}

public enum LightRPPrecisionAxisLock
{
	[Title( "None" )]
	None,

	[Title( "X Only" )]
	XOnly,

	[Title( "Y Only" )]
	YOnly,

	[Title( "Z Only" )]
	ZOnly
}

[Icon( "🎯" )]
[Title( "Precision" )]
[ClassName( "light_rp_precision" )]
[Group( "LightRP Wire" )]
public sealed class LightRPPrecisionTool : ToolMode
{
	private const float MinHoldDistance = 50f;
	private const float MaxHoldDistance = 500f;

	[Property, Title( "Offset" ), Range( 1f, 200f, 1f )]
	public float Offset
	{
		get => MathF.Round( OffsetValue );
		set => OffsetValue = Math.Clamp( MathF.Round( value ), 1f, 200f );
	}

	[Property, Title( "Precise Mode" )]
	public bool PreciseMode { get; set; } = false;

	[Property, Title( "Precise Offset" ), Range( 0.1f, 10f, 0.1f )]
	public float PreciseOffset
	{
		get => MathF.Round( PreciseOffsetValue * 10f ) / 10f;
		set => PreciseOffsetValue = Math.Clamp( MathF.Round( value * 10f ) / 10f, 0.1f, 10f );
	}

	[Property, Title( "Rotation Degrees" ), Range( -360f, 360f, 1f )]
	public float RotationDegrees
	{
		get => MathF.Round( RotationDegreesValue );
		set => RotationDegreesValue = Math.Clamp( MathF.Round( value ), -360f, 360f );
	}

	[Property, Title( "Rotation Axis" )]
	public LightRPPrecisionRotationAxis RotationAxis { get; set; } = LightRPPrecisionRotationAxis.Up;

	[Property, Title( "Snap Position" )]
	public bool SnapPosition { get; set; } = false;

	[Property, Title( "Position Snap Units" ), Range( 1f, 100f, 1f )]
	public float PositionSnapUnits
	{
		get => MathF.Round( PositionSnapUnitsValue );
		set => PositionSnapUnitsValue = Math.Clamp( MathF.Round( value ), 1f, 100f );
	}

	[Property, Title( "Ghost Opacity" ), Range( 0.1f, 1f, 0.05f )]
	public float GhostOpacity { get; set; } = 0.5f;

	[Property, Title( "Axis Lock" )]
	public LightRPPrecisionAxisLock AxisLock { get; set; } = LightRPPrecisionAxisLock.None;

	public override string Description => "Grab, move, rotate and nudge props precisely.";
	public override string PrimaryAction => IsGhosting ? "Place Prop" : "Grab Prop";
	public override string SecondaryAction => IsGhosting ? "Rotate Prop" : "Push Prop";
	public override string ReloadAction => IsGhosting ? "Cycle Axis" : "Pull Prop";

	private float OffsetValue = 25f;
	private float PreciseOffsetValue = 0.1f;
	private float RotationDegreesValue = 90f;
	private float PositionSnapUnitsValue = 5f;

	private GameObject TargetObject;
	private Vector3 GrabOffset;
	private float HoldDistance = 120f;
	private Vector3 OriginalPosition;
	private Rotation OriginalRotation;
	private bool IsGhosting => TargetObject.IsValid();

	private readonly List<(ModelRenderer Renderer, Color OriginalTint)> OriginalTints = new();

	protected override void OnDisabled()
	{
		base.OnDisabled();
		CancelGhost();
	}

	public override void OnControl()
	{
		base.OnControl();

		if ( Input.Down( "menu" ) || Input.Pressed( "menu" ) )
		{
			IsValidState = false;
			return;
		}

		if ( IsGhosting )
		{
			IsValidState = true;

			if ( Input.Pressed( "use" ) )
			{
				CancelGhost();
				return;
			}

			HandleMouseWheel();
			UpdateGhostPosition();

			if ( Input.Pressed( "attack1" ) )
			{
				CompleteGhost();
				return;
			}

			if ( Input.Pressed( "attack2" ) )
			{
				RotateGhost();
				return;
			}

			if ( Input.Pressed( "reload" ) )
			{
				CycleAxis();
				return;
			}

			return;
		}

		var select = TraceSelect();

		IsValidState = select.IsValid() && IsValidPrecisionTarget( select.GameObject );

		if ( !IsValidState )
			return;

		var eye = Player.EyeTransform;

		var trace = Scene.Trace
			.Ray( eye.Position, eye.Position + eye.Forward * 5000f )
			.WithoutTags( "player" )
			.Run();

		if ( !trace.Hit )
			return;

		if ( Input.Pressed( "attack1" ) )
		{
			if ( !FireToolAction( ToolInput.Primary ) )
				return;

			StartGhost( select.GameObject, trace.EndPosition );
			ShootEffects( select );
			FirePostToolAction( ToolInput.Primary );
		}

		if ( Input.Pressed( "attack2" ) )
		{
			NudgeTarget( select.GameObject, true, Offset, PreciseMode, PreciseOffset, SnapPosition, PositionSnapUnits, AxisLock, trace.Normal );
			ShootEffects( select );
		}

		if ( Input.Pressed( "reload" ) )
		{
			NudgeTarget( select.GameObject, false, Offset, PreciseMode, PreciseOffset, SnapPosition, PositionSnapUnits, AxisLock, trace.Normal );
			ShootEffects( select );
		}
	}

	private bool IsValidPrecisionTarget( GameObject hitObject )
	{
		var target = GetPrecisionTarget( hitObject );

		if ( !target.IsValid() )
			return false;

		if ( target.Tags.Has( "player" ) )
			return false;

		if ( target.Tags.Has( "world" ) )
			return false;

		if ( target.Tags.Has( "map" ) )
			return false;

		return target.Components.GetInChildrenOrSelf<ModelRenderer>( true ).IsValid();
	}

	private GameObject GetPrecisionTarget( GameObject hitObject )
	{
		if ( !hitObject.IsValid() )
			return null;

		if ( hitObject.Network.RootGameObject.IsValid() )
			return hitObject.Network.RootGameObject;

		return hitObject;
	}

	private void StartGhost( GameObject hitObject, Vector3 hitPosition )
	{
		var target = GetPrecisionTarget( hitObject );

		if ( !target.IsValid() )
			return;

		TargetObject = target;
		OriginalPosition = target.WorldPosition;
		OriginalRotation = target.WorldRotation;
		GrabOffset = target.WorldTransform.PointToLocal( hitPosition );

		var eye = Player.EyeTransform;
		HoldDistance = Math.Clamp( eye.Position.Distance( hitPosition ), MinHoldDistance, MaxHoldDistance );

		ApplyGhostAppearance();

		SetPhysicsFrozen( target, true );

		Log.Info( "[LightRP Precision] Grabbed prop." );
	}

	private void UpdateGhostPosition()
	{
		if ( !TargetObject.IsValid() )
			return;

		var eye = Player.EyeTransform;
		var targetPoint = eye.Position + eye.Rotation.Forward * HoldDistance;

		var currentGrabPosition = TargetObject.WorldTransform.PointToWorld( GrabOffset );
		var offsetFromCenter = currentGrabPosition - TargetObject.WorldPosition;

		var newPosition = targetPoint - offsetFromCenter;
		newPosition = ApplyAxisLock( newPosition, TargetObject.WorldPosition );

		if ( SnapPosition )
			newPosition = Snap( newPosition, PositionSnapUnits );

		TargetObject.WorldPosition = newPosition;
	}

	private void RotateGhost()
	{
		if ( !TargetObject.IsValid() )
			return;

		var direction = Input.Down( "run" ) ? -1f : 1f;
		var degrees = RotationDegrees * direction;
		var axis = GetRotationAxisVector( TargetObject.WorldRotation, RotationAxis );

		TargetObject.WorldRotation = Rotation.FromAxis( axis, degrees ) * TargetObject.WorldRotation;
	}

	private void CompleteGhost()
	{
		if ( !TargetObject.IsValid() )
		{
			CancelGhost();
			return;
		}

		var finalPosition = TargetObject.WorldPosition;
		var finalRotation = TargetObject.WorldRotation;
		var target = TargetObject;

		RestoreGhostAppearance();
		SetPhysicsFrozen( target, true );

		SetObjectTransformHost( target, finalPosition, finalRotation );

		TargetObject = null;
		Log.Info( "[LightRP Precision] Placed prop." );
	}

	private void CancelGhost()
	{
		if ( TargetObject.IsValid() )
		{
			TargetObject.WorldPosition = OriginalPosition;
			TargetObject.WorldRotation = OriginalRotation;
			RestoreGhostAppearance();
			SetPhysicsFrozen( TargetObject, true );
			SetObjectTransformHost( TargetObject, OriginalPosition, OriginalRotation );
			Log.Info( "[LightRP Precision] Cancelled grab." );
		}

		TargetObject = null;
		OriginalTints.Clear();
	}

	private void ApplyGhostAppearance()
	{
		if ( !TargetObject.IsValid() )
			return;

		OriginalTints.Clear();

		foreach ( var renderer in TargetObject.Components.GetAll<ModelRenderer>( FindMode.EverythingInSelfAndDescendants ) )
		{
			if ( !renderer.IsValid() )
				continue;

			OriginalTints.Add( (renderer, renderer.Tint) );
			renderer.Tint = new Color( renderer.Tint.r, renderer.Tint.g, renderer.Tint.b, GhostOpacity );
		}
	}

	private void RestoreGhostAppearance()
	{
		foreach ( var entry in OriginalTints )
		{
			if ( entry.Renderer.IsValid() )
				entry.Renderer.Tint = entry.OriginalTint;
		}

		OriginalTints.Clear();
	}

	private void HandleMouseWheel()
	{
		if ( Math.Abs( Input.MouseWheel.y ) < 0.001f )
			return;

		var step = PreciseMode ? PreciseOffset * 10f : 5f;

		if ( Input.Down( "run" ) )
			step = PreciseMode ? PreciseOffset : 2f;

		HoldDistance = Math.Clamp( HoldDistance + Input.MouseWheel.y * step, MinHoldDistance, MaxHoldDistance );
	}

	private void CycleAxis()
	{
		RotationAxis = (LightRPPrecisionRotationAxis)(((int)RotationAxis + 1) % 3);
		Log.Info( $"[LightRP Precision] Rotation axis: {RotationAxis}" );
	}

	[Rpc.Host]
	private void SetObjectTransformHost( GameObject target, Vector3 position, Rotation rotation )
	{
		target = GetPrecisionTarget( target );

		if ( !target.IsValid() )
			return;

		target.WorldPosition = position;
		target.WorldRotation = rotation;

		SetPhysicsFrozen( target, true );
	}

	[Rpc.Host]
	private void NudgeTarget(
		GameObject hitObject,
		bool push,
		float offset,
		bool preciseMode,
		float preciseOffset,
		bool snapPosition,
		float positionSnapUnits,
		LightRPPrecisionAxisLock axisLock,
		Vector3 hitNormal
	)
	{
		var target = GetPrecisionTarget( hitObject );

		if ( !target.IsValid() )
			return;

		var direction = push ? -hitNormal : hitNormal;
		direction = ApplyAxisLockToDirection( direction, axisLock );

		if ( direction.Length < 0.001f )
			return;

		var amount = preciseMode ? preciseOffset : offset;
		var newPosition = target.WorldPosition + direction.Normal * amount;

		if ( snapPosition )
			newPosition = Snap( newPosition, positionSnapUnits );

		target.WorldPosition = newPosition;

		SetPhysicsFrozen( target, true );
	}

	private static void SetPhysicsFrozen( GameObject target, bool frozen )
	{
		if ( !target.IsValid() )
			return;

		foreach ( var body in target.Components.GetAll<Rigidbody>( FindMode.EverythingInSelfAndDescendants ) )
		{
			if ( !body.IsValid() )
				continue;

			body.MotionEnabled = !frozen;
			body.Gravity = !frozen;
			body.Velocity = Vector3.Zero;
			body.AngularVelocity = Vector3.Zero;
		}
	}

	private static Vector3 ApplyAxisLock( Vector3 position, Vector3 originalPosition, LightRPPrecisionAxisLock axisLock )
	{
		return axisLock switch
		{
			LightRPPrecisionAxisLock.XOnly => new Vector3( position.x, originalPosition.y, originalPosition.z ),
			LightRPPrecisionAxisLock.YOnly => new Vector3( originalPosition.x, position.y, originalPosition.z ),
			LightRPPrecisionAxisLock.ZOnly => new Vector3( originalPosition.x, originalPosition.y, position.z ),
			_ => position
		};
	}

	private Vector3 ApplyAxisLock( Vector3 position, Vector3 originalPosition )
	{
		return ApplyAxisLock( position, originalPosition, AxisLock );
	}

	private static Vector3 ApplyAxisLockToDirection( Vector3 direction, LightRPPrecisionAxisLock axisLock )
	{
		return axisLock switch
		{
			LightRPPrecisionAxisLock.XOnly => Vector3.Right * direction.Dot( Vector3.Right ),
			LightRPPrecisionAxisLock.YOnly => Vector3.Up * direction.Dot( Vector3.Up ),
			LightRPPrecisionAxisLock.ZOnly => Vector3.Forward * direction.Dot( Vector3.Forward ),
			_ => direction
		};
	}

	private static Vector3 Snap( Vector3 value, float units )
	{
		units = Math.Clamp( units, 0.1f, 100f );

		return new Vector3(
			MathF.Round( value.x / units ) * units,
			MathF.Round( value.y / units ) * units,
			MathF.Round( value.z / units ) * units
		);
	}

	private static Vector3 GetRotationAxisVector( Rotation rotation, LightRPPrecisionRotationAxis axis )
	{
		return axis switch
		{
			LightRPPrecisionRotationAxis.Up => rotation.Up,
			LightRPPrecisionRotationAxis.Right => rotation.Right,
			_ => rotation.Forward
		};
	}
}
