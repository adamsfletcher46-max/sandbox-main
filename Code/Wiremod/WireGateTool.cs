using Sandbox;

[Icon( "⚙️" )]
[Title( "Wire Gate" )]
[ClassName( "wire_gate" )]
[Group( "LightRP Wire" )]
public sealed class WireGateTool : ToolMode
{
	[Property]
	public LightRPWireGateType GateType { get; set; } = LightRPWireGateType.And;

	public override string Description => GetDescription();

	public override string PrimaryAction => "Spawn Gate";
	public override string SecondaryAction => "Update Gate Type";

	private GameObject PreviewObject;
	private ModelRenderer PreviewRenderer;

	private const string GateModel = "models/sbox_props/junction_box/junction_box_a.vmdl";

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
			SpawnGate( trace.EndPosition, trace.Normal );
		}

		if ( Input.Pressed( "attack2" ) )
		{
			UpdateExistingGate( trace.GameObject );
		}
	}

	private string GetDescription()
	{
		return GateType switch
		{
			LightRPWireGateType.And => "AND gate: Result is ON only when A and B are both ON.",
			LightRPWireGateType.Or => "OR gate: Result is ON when A or B is ON.",
			LightRPWireGateType.Xor => "XOR gate: Result is ON when only one input is ON.",
			LightRPWireGateType.Not => "NOT gate: Result is the opposite of A. B is ignored.",
			_ => "Spawn a LightRP wire logic gate."
		};
	}

	private void UpdatePreview( Vector3 position, Vector3 normal )
	{
		CreatePreview();

		if ( !PreviewObject.IsValid() )
			return;

		PreviewObject.Enabled = true;

		PreviewObject.WorldPosition = position + normal * 4f;
		PreviewObject.WorldRotation =
	Rotation.LookAt( -normal ) *
	Rotation.FromPitch( 90f );

		if ( PreviewRenderer.IsValid() )
			PreviewRenderer.Tint = new Color( 0.2f, 1f, 0.2f, 0.45f );
	}

	private void CreatePreview()
	{
		if ( PreviewObject.IsValid() )
			return;

		PreviewObject = new GameObject( Scene, false, "Wire Gate Preview" );
		PreviewObject.Flags |= GameObjectFlags.NotSaved;

		PreviewRenderer = PreviewObject.AddComponent<ModelRenderer>();
		PreviewRenderer.Model = Model.Load( GateModel );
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
	private void SpawnGate( Vector3 position, Vector3 normal )
	{
		var model = Model.Load( GateModel );

		if ( model is null || model.IsError )
		{
			Log.Warning( "[LightRP Wire] Gate model failed to load." );
			return;
		}

		var gateObject = new GameObject( false, "prop" );

		gateObject.Tags.Add( "removable" );
		gateObject.Tags.Add( "undo" );
		gateObject.Tags.Add( "prop" );
		gateObject.Tags.Add( "solid" );

		gateObject.WorldPosition = position + normal * 4f;
		gateObject.WorldRotation =
	Rotation.LookAt( -normal ) *
	Rotation.FromPitch( 90f );

		var prop = gateObject.AddComponent<Prop>();
		prop.Model = model;

		foreach ( var body in gateObject.Components.GetAll<Rigidbody>() )
		{
			body.MotionEnabled = false;
		}

		if ( (model.Physics?.Parts?.Count ?? 0) == 0 )
		{
			var collider = gateObject.AddComponent<BoxCollider>();
			collider.Scale = model.Bounds.Size;
			collider.Center = model.Bounds.Center;

			var body = gateObject.AddComponent<Rigidbody>();
			body.MotionEnabled = true;
			body.Gravity = true;
			body.MotionEnabled = false;
		}

		var gate = gateObject.AddComponent<LightRPWireGateComponent>();
		gate.SetGateType( GateType );

		gateObject.NetworkSpawn( true, null );

		gateObject.WorldPosition = position + normal * 4f;
		gateObject.WorldRotation =
	Rotation.LookAt( -normal ) *
	Rotation.FromPitch( 90f );

		foreach ( var body in gateObject.Components.GetAll<Rigidbody>() )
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
			entry.Name = "Spawn Wire Gate";
			entry.Icon = "⚙️";
			entry.Add( gateObject );
		}

		Track( gateObject );

		Log.Info( $"[LightRP Wire] Spawned {GateType} gate." );
	}

	[Rpc.Host]
	private void UpdateExistingGate( GameObject hitObject )
	{
		if ( !hitObject.IsValid() )
			return;

		var gate = hitObject.GetComponentInParent<LightRPWireGateComponent>();

		if ( !gate.IsValid() )
			gate = hitObject.GetComponentInChildren<LightRPWireGateComponent>( true );

		if ( !gate.IsValid() )
			return;

		gate.SetGateType( GateType );

		Log.Info( $"[LightRP Wire] Updated gate to {GateType}." );
	}
}
