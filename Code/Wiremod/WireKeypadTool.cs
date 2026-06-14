using LightRP;
using Sandbox;
using Sandbox.Npcs;

[Icon( "⌨️" )]
[Title( "Wire Keypad" )]
[ClassName( "wire_keypad" )]
[Group( "LightRP Wire" )]
public sealed class WireKeypadTool : ToolMode
{
	[Property] public string KeypadTitle { get; set; } = "LightRP";
	[Property] public string Password { get; set; } = "1234";

	[Property]
	public bool ToggleMode { get; set; }

	[Property, Range( 0.5f, 30f, 0.5f )]
	public float SuccessDuration { get; set; } = 3f;

	public override string Description => "Spawn or update a LightRP wire keypad.";
	public override string PrimaryAction => "Spawn Keypad";
	public override string SecondaryAction => "Update Keypad Settings";

	private GameObject PreviewObject;
	private ModelRenderer PreviewRenderer;

	private const string KeypadModel = "models/props/keypad/keypad_a.vmdl";
	private const float KeypadScale = 0.5f;

	protected override void OnDisabled()
	{
		base.OnDisabled();
		DestroyPreview();
	}

	public override void OnControl()
	{
		base.OnControl();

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
			SpawnKeypad( trace.EndPosition, trace.Normal );
		}

		if ( Input.Pressed( "attack2" ) )
		{
			UpdateExistingKeypad( trace.GameObject );
		}
	}

	private void UpdatePreview( Vector3 position, Vector3 normal )
	{
		CreatePreview();

		if ( !PreviewObject.IsValid() )
			return;

		PreviewObject.Enabled = true;
		PreviewObject.WorldPosition = position + normal * 2f;
		PreviewObject.WorldRotation =
			Rotation.LookAt( -normal ) *
			Rotation.FromYaw( -90f );
		PreviewObject.WorldScale = Vector3.One * KeypadScale;

		if ( PreviewRenderer.IsValid() )
			PreviewRenderer.Tint = new Color( 0.2f, 1f, 0.2f, 0.45f );
	}

	private void CreatePreview()
	{
		if ( PreviewObject.IsValid() )
			return;

		PreviewObject = new GameObject( Scene, false, "Wire Keypad Preview" );
		PreviewObject.Flags |= GameObjectFlags.NotSaved;

		PreviewRenderer = PreviewObject.AddComponent<ModelRenderer>();
		PreviewRenderer.Model = Model.Load( KeypadModel );
		PreviewRenderer.Tint = new Color( 0.2f, 1f, 0.2f, 0.45f );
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
		PreviewRenderer = null;
	}

	[Rpc.Host]
	private void SpawnKeypad( Vector3 position, Vector3 normal )
	{
		var model = Model.Load( KeypadModel );

		if ( model is null || model.IsError )
		{
			Log.Warning( "[LightRP Wire] Keypad model failed to load." );
			return;
		}

		var keypad = new GameObject( false, "prop" );

		keypad.Tags.Add( "removable" );
		keypad.Tags.Add( "undo" );
		keypad.Tags.Add( "prop" );
		keypad.Tags.Add( "solid" );

		keypad.WorldPosition = position + normal * 2f;
		keypad.WorldRotation =
			Rotation.LookAt( -normal ) *
			Rotation.FromYaw( -90f );
		keypad.WorldScale = Vector3.One * KeypadScale;

		var prop = keypad.AddComponent<Prop>();
		prop.Model = model;

		foreach ( var body in keypad.Components.GetAll<Rigidbody>() )
		{
			body.MotionEnabled = false;
		}

		if ( (model.Physics?.Parts?.Count ?? 0) == 0 )
		{
			var collider = keypad.AddComponent<BoxCollider>();
			collider.Scale = model.Bounds.Size;
			collider.Center = model.Bounds.Center;

			var body = keypad.AddComponent<Rigidbody>();
			body.MotionEnabled = true;
			body.Gravity = true;
			body.MotionEnabled = false;
		}

		var keypadComponent = keypad.AddComponent<LightRPWireKeypadComponent>();

		keypadComponent.ApplySettings(
			KeypadTitle,
			Password,
			SuccessDuration,
			ToggleMode
		);

		keypad.NetworkSpawn( true, null );

		keypad.WorldPosition = position + normal * 2f;
		keypad.WorldRotation =
			Rotation.LookAt( -normal ) *
			Rotation.FromYaw( -90f );
		keypad.WorldScale = Vector3.One * KeypadScale;

		foreach ( var body in keypad.Components.GetAll<Rigidbody>() )
		{
			body.MotionEnabled = false;
			body.Gravity = false;
			body.Velocity = Vector3.Zero;
			body.AngularVelocity = Vector3.Zero;
		}

		var undo = Scene.GetSystem<UndoSystem>();

		if ( undo != null && Player.IsValid() )
		{
			var entry = undo.For( Player.SteamId ).Create();
			entry.Name = "Spawn Wire Keypad";
			entry.Icon = "⌨️";
			entry.Add( keypad );
		}

		Track( keypad );

		Log.Info( "[LightRP Wire] Spawned keypad as prop." );
	}

	[Rpc.Host]
	private void UpdateExistingKeypad( GameObject hitObject )
	{
		if ( !hitObject.IsValid() )
			return;

		var keypad = hitObject.GetComponentInParent<LightRPWireKeypadComponent>();

		if ( !keypad.IsValid() )
			keypad = hitObject.GetComponentInChildren<LightRPWireKeypadComponent>( true );

		if ( !keypad.IsValid() )
			return;

		keypad.ApplySettings(
			KeypadTitle,
			Password,
			SuccessDuration,
			ToggleMode
		);

		Log.Info( "[LightRP Wire] Updated keypad settings." );
	}
}
