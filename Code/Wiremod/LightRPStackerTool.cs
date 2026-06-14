using Sandbox;
using Sandbox.Npcs;
using System;
using System.Collections.Generic;
using System.Linq;

public enum LightRPStackerDirection
{
	[Title( "Left" )]
	Left,

	[Title( "Right" )]
	Right,

	[Title( "Up" )]
	Up,

	[Title( "Down" )]
	Down,

	[Title( "Forward" )]
	Forward,

	[Title( "Backward" )]
	Backward
}

public static class LightRPStackerDirectionExtensions
{
	public static Vector3 GetRelativeNormal( this LightRPStackerDirection direction, Rotation propRotation, Vector3 playerViewDirection )
	{
		var propForward = propRotation.Forward;
		var propRight = propRotation.Right;
		var propUp = propRotation.Up;

		var viewNormal = playerViewDirection.Normal;
		var forwardDot = viewNormal.Dot( propForward );
		var rightDot = viewNormal.Dot( propRight );

		var viewAngle = Math.Atan2( rightDot, forwardDot );
		var angleDegrees = viewAngle * (180.0 / Math.PI);

		if ( angleDegrees < 0.0 )
			angleDegrees += 360.0;

		var quadrant = (int)((angleDegrees + 45.0) / 90.0) % 4;

		Vector3 localForward;
		Vector3 localRight;

		switch ( quadrant )
		{
			case 0:
				localForward = propForward;
				localRight = propRight;
				break;

			case 1:
				localForward = propRight;
				localRight = -propForward;
				break;

			case 2:
				localForward = -propForward;
				localRight = -propRight;
				break;

			case 3:
				localForward = -propRight;
				localRight = propForward;
				break;

			default:
				localForward = propForward;
				localRight = propRight;
				break;
		}

		return direction switch
		{
			LightRPStackerDirection.Forward => localForward,
			LightRPStackerDirection.Backward => -localForward,
			LightRPStackerDirection.Right => localRight,
			LightRPStackerDirection.Left => -localRight,
			LightRPStackerDirection.Up => propUp,
			LightRPStackerDirection.Down => -propUp,
			_ => Vector3.Zero
		};
	}
}

[Icon( "📦" )]
[Title( "Stacker" )]
[ClassName( "light_rp_stacker" )]
[Group( "LightRP Wire" )]
public sealed class LightRPStackerTool : ToolMode
{
	public const float MinOffset = -320f;
	public const float MaxOffset = 320f;

	private float CountValue = 1f;
	private float OffsetValue = 0f;
	private float RotationAmountValue = 15f;

	[Property, Title( "Count" ), Range( 1f, 10f, 1f )]
	public float Count
	{
		get => MathF.Round( CountValue );
		set => CountValue = Math.Clamp( MathF.Round( value ), 1f, 10f );
	}

	[Property, Title( "Offset" ), Range( MinOffset, MaxOffset, 1f )]
	public float Offset
	{
		get => MathF.Round( OffsetValue );
		set => OffsetValue = Math.Clamp( MathF.Round( value ), MinOffset, MaxOffset );
	}

	[Property, Title( "Direction" )]
	public LightRPStackerDirection Direction { get; set; } = LightRPStackerDirection.Right;

	[Property, Title( "Rotate" )]
	public bool Rotate { get; set; } = false;

	[Property, Title( "Rotation Amount" ), Range( 0f, 360f, 1f )]
	public float RotationAmount
	{
		get => MathF.Round( RotationAmountValue );
		set => RotationAmountValue = Math.Clamp( MathF.Round( value ), 0f, 360f );
	}

	public override string Description => "Duplicate a prop in a chosen direction.";
	public override string PrimaryAction => "Stack Prop";

	private readonly List<GameObject> PreviewObjects = new();

	private float LastCount;
	private float LastOffset;
	private LightRPStackerDirection LastDirection;
	private bool LastRotate;
	private float LastRotationAmount;

	protected override void OnDisabled()
	{
		base.OnDisabled();
		ClearPreview();
	}

	public override void OnControl()
	{
		base.OnControl();

		if ( Input.Down( "menu" ) || Input.Pressed( "menu" ) )
		{
			ClearPreview();
			IsValidState = false;
			return;
		}

		var select = TraceSelect();

		IsValidState = select.IsValid() && IsValidStackTarget( select.GameObject );

		if ( !IsValidState )
		{
			ClearPreview();
			return;
		}

		var target = GetStackTarget( select.GameObject );

		if ( !target.IsValid() )
		{
			ClearPreview();
			return;
		}

		UpdatePreview( target );

		if ( Input.Pressed( "attack1" ) )
		{
			if ( !FireToolAction( ToolInput.Primary ) )
				return;

			StackTarget(
				target,
				Math.Clamp( (int)MathF.Round( Count ), 1, 10 ),
				MathF.Round( Offset ),
				Direction,
				Rotate,
				MathF.Round( RotationAmount ),
				Player.EyeTransform.Rotation.Forward
			);

			ShootEffects( select );
			FirePostToolAction( ToolInput.Primary );
		}
	}

	private bool IsValidStackTarget( GameObject hitObject )
	{
		if ( !hitObject.IsValid() )
			return false;

		if ( hitObject.Tags.Has( "player" ) )
			return false;

		var target = GetStackTarget( hitObject );

		if ( !target.IsValid() )
			return false;

		return target.Components.GetInChildrenOrSelf<ModelRenderer>( true ).IsValid();
	}

	private GameObject GetStackTarget( GameObject hitObject )
	{
		if ( !hitObject.IsValid() )
			return null;

		if ( hitObject.Network.RootGameObject.IsValid() )
			return hitObject.Network.RootGameObject;

		return hitObject;
	}


	private readonly struct StackPlacement
	{
		public StackPlacement( Vector3 position, Rotation rotation )
		{
			Position = position;
			Rotation = rotation;
		}

		public Vector3 Position { get; }
		public Rotation Rotation { get; }
	}

	private List<StackPlacement> BuildStackPlacements(
		GameObject sourceObject,
		int count,
		Vector3 stackDirection,
		float stepDistance,
		bool rotate,
		float rotationAmount
	)
	{
		var placements = new List<StackPlacement>();
		var axis = GetStackRotationAxis( sourceObject );

		var currentPosition = sourceObject.WorldPosition;

		for ( var i = 0; i < count; i++ )
		{
			var stepNumber = i + 1;
			var yawRotation = rotate
				? Rotation.FromAxis( axis, rotationAmount * stepNumber )
				: Rotation.Identity;

			var stepDirection = rotate
				? (yawRotation * stackDirection).Normal
				: stackDirection.Normal;

			currentPosition += stepDirection * stepDistance;

			var newRotation = rotate
				? yawRotation * sourceObject.WorldRotation
				: sourceObject.WorldRotation;

			placements.Add( new StackPlacement( currentPosition, newRotation ) );
		}

		return placements;
	}


	private void UpdatePreview( GameObject sourceObject )
	{
		if ( SettingsChanged() )
			LastSettings();

		while ( PreviewObjects.Count > GetPreviewCount() )
		{
			var last = PreviewObjects[^1];

			if ( last.IsValid() )
				last.Destroy();

			PreviewObjects.RemoveAt( PreviewObjects.Count - 1 );
		}

		while ( PreviewObjects.Count < GetPreviewCount() )
		{
			var preview = CreatePreviewObject( sourceObject );

			if ( preview.IsValid() )
				PreviewObjects.Add( preview );
			else
				break;
		}

		var direction = Direction.GetRelativeNormal( sourceObject.WorldRotation, Player.EyeTransform.Rotation.Forward ).Normal;
		var stepDistance = GetStackStepDistance( sourceObject, direction, Offset );
		var placements = BuildStackPlacements(
			sourceObject,
			PreviewObjects.Count,
			direction,
			stepDistance,
			Rotate,
			MathF.Round( RotationAmount )
		);

		for ( var i = 0; i < PreviewObjects.Count; i++ )
		{
			var preview = PreviewObjects[i];

			if ( !preview.IsValid() )
				continue;

			var placement = placements[i];

			preview.WorldPosition = placement.Position;
			preview.WorldRotation = placement.Rotation;
			preview.WorldScale = sourceObject.WorldScale;
			preview.Enabled = true;
		}
	}

	private int GetPreviewCount()
	{
		return Math.Clamp( (int)MathF.Round( Count ), 1, 10 );
	}

	private bool SettingsChanged()
	{
		return Math.Abs( Count - LastCount ) > 0.001f ||
			Math.Abs( Offset - LastOffset ) > 0.001f ||
			Direction != LastDirection ||
			Rotate != LastRotate ||
			Math.Abs( RotationAmount - LastRotationAmount ) > 0.001f;
	}

	private void LastSettings()
	{
		LastCount = MathF.Round( Count );
		LastOffset = MathF.Round( Offset );
		LastDirection = Direction;
		LastRotate = Rotate;
		LastRotationAmount = MathF.Round( RotationAmount );
		ClearPreview();
	}

	private GameObject CreatePreviewObject( GameObject sourceObject )
	{
		var sourceRenderer = sourceObject.Components.GetInChildrenOrSelf<ModelRenderer>( true );

		if ( !sourceRenderer.IsValid() || sourceRenderer.Model == null )
			return null;

		var preview = new GameObject( Scene, false, "LightRP Stacker Preview" );
		preview.Flags |= GameObjectFlags.NotSaved;
		preview.NetworkMode = NetworkMode.Never;

		var previewRenderer = preview.AddComponent<ModelRenderer>();
		previewRenderer.Model = sourceRenderer.Model;
		previewRenderer.Tint = new Color( 0.3f, 1f, 0.35f, 0.38f );

		return preview;
	}

	private void ClearPreview()
	{
		foreach ( var preview in PreviewObjects )
		{
			if ( preview.IsValid() )
				preview.Destroy();
		}

		PreviewObjects.Clear();
	}

	[Rpc.Host]
	private void StackTarget(
		GameObject sourceObject,
		int count,
		float offset,
		LightRPStackerDirection directionMode,
		bool rotate,
		float rotationAmount,
		Vector3 playerViewDirection
	)
	{
		if ( !sourceObject.IsValid() )
			return;

		count = Math.Clamp( count, 1, 10 );
		offset = Math.Clamp( MathF.Round( offset ), MinOffset, MaxOffset );
		rotationAmount = Math.Clamp( MathF.Round( rotationAmount ), 0f, 360f );

		var sourceRenderer = sourceObject.Components.GetInChildrenOrSelf<ModelRenderer>( true );

		if ( !sourceRenderer.IsValid() || sourceRenderer.Model == null )
			return;

		var direction = directionMode.GetRelativeNormal( sourceObject.WorldRotation, playerViewDirection ).Normal;
		var stepDistance = GetStackStepDistance( sourceObject, direction, offset );
		var placements = BuildStackPlacements(
			sourceObject,
			count,
			direction,
			stepDistance,
			rotate,
			rotationAmount
		);

		var createdObjects = new List<GameObject>();

		for ( var i = 0; i < count; i++ )
		{
			var placement = placements[i];

			var stackedObject = CreateStackedObject(
				sourceObject,
				sourceRenderer,
				placement.Position,
				placement.Rotation,
				sourceObject.WorldScale
			);

			if ( !stackedObject.IsValid() )
				continue;

			stackedObject.NetworkSpawn( true, null );
			Track( stackedObject );
			createdObjects.Add( stackedObject );
		}

		if ( createdObjects.Count > 0 && Player.IsValid() )
		{
			var undo = Scene.GetSystem<UndoSystem>();

			if ( undo != null )
			{
				var entry = undo.For( Player.SteamId ).Create();
				entry.Name = "Stack Props";
				entry.Icon = "📦";

				foreach ( var obj in createdObjects )
					entry.Add( obj );
			}
		}
	}

	private Vector3 GetStackRotationAxis( GameObject sourceObject )
	{
		if ( !sourceObject.IsValid() )
			return Vector3.Up;

		var axis = sourceObject.WorldRotation.Up;

		if ( axis.Length < 0.01f )
			return Vector3.Up;

		return axis.Normal;
	}

	private GameObject CreateStackedObject(
		GameObject sourceObject,
		ModelRenderer sourceRenderer,
		Vector3 position,
		Rotation rotation,
		Vector3 scale
	)
	{
		var stackedObject = new GameObject( false, $"{sourceObject.Name} Stack" );

		stackedObject.Tags.Add( "removable" );
		stackedObject.Tags.Add( "undo" );
		stackedObject.Tags.Add( "solid" );

		stackedObject.WorldPosition = position;
		stackedObject.WorldRotation = rotation;
		stackedObject.WorldScale = scale;

		var renderer = stackedObject.AddComponent<ModelRenderer>();
		renderer.Model = sourceRenderer.Model;
		renderer.Tint = sourceRenderer.Tint;

		CreateColliderFromModel( stackedObject, sourceRenderer.Model );

		var body = stackedObject.AddComponent<Rigidbody>();
		body.MotionEnabled = false;
		body.Gravity = false;

		return stackedObject;
	}

	private void CreateColliderFromModel( GameObject targetObject, Model model )
	{
		if ( model == null )
			return;

		var bounds = model.Bounds;

		if ( bounds.Size.Length <= 0.1f )
			return;

		var collider = targetObject.AddComponent<BoxCollider>();
		collider.Scale = bounds.Size;
		collider.Center = bounds.Center;
	}

	private float GetStackStepDistance( GameObject sourceObject, Vector3 direction, float surfaceGap )
	{
		var projectedSize = GetProjectedSizeAlongDirection( sourceObject, direction.Normal );
		return Math.Max( 0f, projectedSize + surfaceGap );
	}

	private float GetProjectedSizeAlongDirection( GameObject sourceObject, Vector3 direction )
	{
		var renderer = sourceObject.Components.GetInChildrenOrSelf<ModelRenderer>( true );

		if ( !renderer.IsValid() || renderer.Model == null )
			return 1f;

		var bounds = renderer.Model.Bounds;

		if ( bounds.Size.Length <= 0.1f )
			return 1f;

		var halfExtents = bounds.Size * 0.5f * sourceObject.WorldScale;
		var rotation = sourceObject.WorldRotation;

		var ax = rotation * new Vector3( 1f, 0f, 0f );
		var ay = rotation * new Vector3( 0f, 1f, 0f );
		var az = rotation * new Vector3( 0f, 0f, 1f );

		var projectedHalfExtent =
			MathF.Abs( halfExtents.x * Vector3.Dot( ax, direction ) ) +
			MathF.Abs( halfExtents.y * Vector3.Dot( ay, direction ) ) +
			MathF.Abs( halfExtents.z * Vector3.Dot( az, direction ) );

		return projectedHalfExtent * 2f;
	}
}
