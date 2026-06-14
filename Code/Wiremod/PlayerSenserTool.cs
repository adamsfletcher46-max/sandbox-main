using Sandbox;
using Sandbox.Npcs;

[Icon( "📡" )]
[Title( "Player Sensor" )]
[ClassName( "player_sensor" )]
[Group( "LightRP Wire" )]
public sealed class PlayerSensorTool : ToolMode
{
	[Property]
	public float Range { get; set; } = 150f;

	[Property]
	public bool DetectOwnersOnly { get; set; }

	public override string Description =>
		"Spawn a LightRP player sensor.";

	public override string PrimaryAction =>
		"Spawn Player Sensor";

	private GameObject PreviewObject;
	private ModelRenderer PreviewRenderer;

	private const string SensorModel = "models/props/lights/alarm_light_a.vmdl";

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

		if ( !Input.Pressed( "attack1" ) )
			return;

		SpawnSensor( trace.EndPosition, trace.Normal );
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
			Rotation.FromYaw( 90f );

		if ( PreviewRenderer.IsValid() )
			PreviewRenderer.Tint = new Color( 1f, 1f, 0.2f, 0.45f );
	}

	private void CreatePreview()
	{
		if ( PreviewObject.IsValid() )
			return;

		PreviewObject = new GameObject( Scene, false, "Player Sensor Preview" );
		PreviewObject.Flags |= GameObjectFlags.NotSaved;

		PreviewRenderer = PreviewObject.AddComponent<ModelRenderer>();
		PreviewRenderer.Model = Model.Load( SensorModel );
		PreviewRenderer.Tint = new Color( 1f, 1f, 0.2f, 0.45f );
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
	private void SpawnSensor( Vector3 position, Vector3 normal )
	{
		var model = Model.Load( SensorModel );

		if ( model is null || model.IsError )
		{
			Log.Warning( "[LightRP Wire] Player sensor model failed to load." );
			return;
		}

		var sensorObject = new GameObject( false, "prop" );

		sensorObject.Tags.Add( "removable" );
		sensorObject.Tags.Add( "undo" );
		sensorObject.Tags.Add( "prop" );
		sensorObject.Tags.Add( "solid" );

		sensorObject.WorldPosition = position + normal * 4f;
		sensorObject.WorldRotation =
			Rotation.LookAt( -normal ) *
			Rotation.FromYaw( 90f );

		var prop = sensorObject.AddComponent<Prop>();
		prop.Model = model;
		foreach ( var body in sensorObject.Components.GetAll<Rigidbody>() )
		{
			body.MotionEnabled = false;
		}


		if ( (model.Physics?.Parts?.Count ?? 0) == 0 )
		{
			var collider = sensorObject.AddComponent<BoxCollider>();
			collider.Scale = model.Bounds.Size;
			collider.Center = model.Bounds.Center;

			var body = sensorObject.AddComponent<Rigidbody>();
			body.MotionEnabled = true;
			body.Gravity = true;
			body.MotionEnabled = false;
		}

		var sensor = sensorObject.AddComponent<PlayerSensorComponent>();
		sensor.Range = Range;
		sensor.DetectOwnersOnly = DetectOwnersOnly;

		sensorObject.NetworkSpawn( true, null );
		var undo = Scene.GetSystem<UndoSystem>();

		if ( undo != null && Player.IsValid() )
		{
			var entry = undo.For( Player.SteamId ).Create();
			entry.Name = "Spawn Player Sensor";
			entry.Icon = "📡";
			entry.Add( sensorObject );
		}
		Track( sensorObject );

		Log.Info( "[LightRP Wire] Spawned player sensor as prop." );
	}
}
