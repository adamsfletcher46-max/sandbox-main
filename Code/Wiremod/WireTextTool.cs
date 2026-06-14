using Sandbox;
using Sandbox.Npcs;
using System;

[Icon( "🔤" )]
[Title( "Wire Text" )]
[ClassName( "wire_text" )]
[Group( "LightRP Wire" )]
public sealed class WireTextTool : ToolMode
{
	[Property, TextArea] public string Text { get; set; } = "LightRP Text";
	[Property] public Color TextColor { get; set; } = Color.White;

	[Property, Range( 8f, 500f, 1f )]
	public float FontSize { get; set; } = 120f;

	[Property] public bool Italic { get; set; } = false;

	[Property, Range( 100, 900, 100 )]
	public int FontWeight { get; set; } = 800;

	[Property] public bool Outline { get; set; } = true;
	[Property] public Color OutlineColor { get; set; } = Color.Black;

	[Property, Range( 0f, 10f, 0.5f )]
	public float OutlineSize { get; set; } = 2.5f;

	[Property] public bool Visible { get; set; } = true;

	[Property, Range( -180f, 180f, 5f )]
	public float RotationOffset { get; set; } = 0f;

	public override string Description => "Spawn or update clean world text.";
	public override string PrimaryAction => "Spawn Text";
	public override string SecondaryAction => "Update Text";

	private GameObject PreviewObject;
	private LightRPWireTextComponent PreviewText;

	private const float TextSurfaceOffset = 1.5f;

	protected override void OnDisabled()
	{
		base.OnDisabled();
		DestroyPreview();
	}

	public override void OnControl()
	{
		base.OnControl();

		// Stop the trace hitting the preview itself. That was why the text kept walking
		// towards you until it hit the player.
		if ( PreviewObject.IsValid() )
			PreviewObject.Enabled = false;

		var eye = Player.EyeTransform;

		var trace = Scene.Trace
			.Ray( eye.Position, eye.Position + eye.Forward * 5000f )
			.WithoutTags( "player" )
			.Run();

		IsValidState = trace.Hit;

		if ( !trace.Hit )
		{
			HidePreview();
			return;
		}

		UpdatePreview( trace.EndPosition, trace.Normal );

		if ( Input.Pressed( "attack1" ) )
		{
			if ( !FireToolAction( ToolInput.Primary ) )
				return;

			SpawnText(
				trace.EndPosition,
				trace.Normal,
				Text,
				TextColor,
				FontSize,
				Italic,
				FontWeight,
				Outline,
				OutlineColor,
				OutlineSize,
				Visible,
				RotationOffset
			);
			FirePostToolAction( ToolInput.Primary );
		}

		if ( Input.Pressed( "attack2" ) )
		{
			UpdateExistingText(
				trace.GameObject,
				Text,
				TextColor,
				FontSize,
				Italic,
				FontWeight,
				Outline,
				OutlineColor,
				OutlineSize,
				Visible
			);
		}
	}

	private Rotation GetTextRotation( Vector3 normal )
	{
		var surfaceNormal = normal.Normal;

		var up = Vector3.Up;

		if ( MathF.Abs( surfaceNormal.Dot( up ) ) > 0.92f )
		{
			var eye = Player.EyeTransform;
			up = eye.Forward.WithZ( 0f ).Normal;

			if ( up.Length < 0.01f )
				up = Vector3.Forward;
		}

		var right = up.Cross( -surfaceNormal );

		if ( right.Length < 0.01f )
			right = Vector3.Right;

		right = right.Normal;
		up = (-surfaceNormal).Cross( right ).Normal;

		// Keep the text flat on the surface, readable from the player side.
		return Rotation.LookAt( -surfaceNormal, up ) * Rotation.FromRoll( RotationOffset );
	}

	private void UpdatePreview( Vector3 position, Vector3 normal )
	{
		CreatePreview();

		if ( !PreviewObject.IsValid() )
			return;

		PreviewObject.WorldPosition = position + normal * TextSurfaceOffset;
		PreviewObject.WorldRotation = GetTextRotation( normal );
		PreviewObject.Enabled = true;

		if ( PreviewText.IsValid() )
		{
			PreviewText.ApplySettings(
				Text,
				new Color( TextColor.r, TextColor.g, TextColor.b, 0.65f ),
				FontSize,
				Italic,
				FontWeight,
				Outline,
				new Color( OutlineColor.r, OutlineColor.g, OutlineColor.b, 0.65f ),
				OutlineSize,
				true,
				false
			);
		}
	}

	private void CreatePreview()
	{
		if ( PreviewObject.IsValid() )
			return;

		PreviewObject = new GameObject( Scene, false, "Wire Text Preview" );
		PreviewObject.Flags |= GameObjectFlags.NotSaved;
		PreviewObject.Tags.Add( "preview" );

		PreviewText = PreviewObject.AddComponent<LightRPWireTextComponent>();
	}

	private void HidePreview()
	{
		if ( PreviewObject.IsValid() )
			PreviewObject.Enabled = false;
	}

	private void DestroyPreview()
	{
		if ( PreviewObject.IsValid() )
			PreviewObject.Destroy();

		PreviewObject = null;
		PreviewText = null;
	}

	[Rpc.Host]
	private void SpawnText(
		Vector3 position,
		Vector3 normal,
		string text,
		Color textColor,
		float fontSize,
		bool italic,
		int fontWeight,
		bool outline,
		Color outlineColor,
		float outlineSize,
		bool visible,
		float rotationOffset
	)
	{
		var oldRotationOffset = RotationOffset;
		RotationOffset = rotationOffset;

		var textObject = new GameObject( false, "LightRP Wire Text" );

		textObject.Tags.Add( "removable" );
		textObject.Tags.Add( "undo" );
		textObject.Tags.Add( "wire" );

		textObject.WorldPosition = position + normal * TextSurfaceOffset;
		textObject.WorldRotation = GetTextRotation( normal );

		var textComponent = textObject.AddComponent<LightRPWireTextComponent>();

		textComponent.ApplySettings(
			text,
			textColor,
			fontSize,
			italic,
			fontWeight,
			outline,
			outlineColor,
			outlineSize,
			visible,
			true
		);

		textObject.NetworkSpawn( true, null );

		textObject.WorldPosition = position + normal * TextSurfaceOffset;
		textObject.WorldRotation = GetTextRotation( normal );

		RotationOffset = oldRotationOffset;

		Track( textObject );

		var undo = Scene.GetSystem<UndoSystem>();

		if ( undo != null && Player.IsValid() )
		{
			var entry = undo.For( Player.SteamId ).Create();
			entry.Name = "Spawn Wire Text";
			entry.Icon = "🔤";
			entry.Add( textObject );
		}

		Log.Info( "[LightRP Wire] Spawned wire text." );
	}

	[Rpc.Host]
	private void UpdateExistingText(
		GameObject hitObject,
		string text,
		Color textColor,
		float fontSize,
		bool italic,
		int fontWeight,
		bool outline,
		Color outlineColor,
		float outlineSize,
		bool visible
	)
	{
		if ( !hitObject.IsValid() )
			return;

		var textComponent = hitObject.GetComponentInParent<LightRPWireTextComponent>();

		if ( !textComponent.IsValid() )
			textComponent = hitObject.GetComponentInChildren<LightRPWireTextComponent>( true );

		if ( !textComponent.IsValid() )
			return;

		textComponent.ApplySettings(
			text,
			textColor,
			fontSize,
			italic,
			fontWeight,
			outline,
			outlineColor,
			outlineSize,
			visible,
			true
		);

		Log.Info( "[LightRP Wire] Updated wire text." );
	}
}
