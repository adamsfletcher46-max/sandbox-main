using Sandbox;
using System.Linq;

public sealed class PlayerSensorComponent : LightRPWireNode
{
	[Property]
	public float Range { get; set; } = 150f;

	[Property]
	public bool DetectOwnersOnly { get; set; }

	[Sync]
	public bool Detected { get; set; }

	private PointLight SensorLight;

	protected override void OnStart()
	{
		RegisterOutput(
			"Detected",
			LightRPWireValueType.Bool,
			false
		);

		CreateLight();
		UpdateOutput();
		UpdateVisual();
	}

	protected override void OnUpdate()
	{
		var previous = Detected;

		Detected = false;

		var players = Scene.GetAllComponents<Player>();

		foreach ( var player in players )
		{
			if ( !player.IsValid() )
				continue;

			if ( player.Transform.Position.Distance( Transform.Position ) > Range )
				continue;

			if ( DetectOwnersOnly )
				continue;

			Detected = true;
			break;
		}

		if ( previous != Detected )
		{
			UpdateOutput();

			Log.Info(
				$"[LightRP Wire] Player sensor: {Detected}"
			);
		}

		UpdateVisual();
	}

	private void CreateLight()
	{
		if ( SensorLight.IsValid() )
			return;

		SensorLight = GameObject.Components.Get<PointLight>();

		if ( !SensorLight.IsValid() )
			SensorLight = GameObject.AddComponent<PointLight>();

		SensorLight.LightColor = Color.Red;
		SensorLight.Radius = 75f;
		SensorLight.Attenuation = 1f;
		SensorLight.Enabled = false;
	}

	private void UpdateOutput()
	{
		SetOutput( "Detected", Detected );
	}

	private void UpdateVisual()
	{
		foreach ( var renderer in GameObject
			.GetComponentsInChildren<ModelRenderer>( true ) )
		{
			renderer.Tint = Detected
				? Color.Red
				: Color.White;
		}

		CreateLight();

		if ( SensorLight.IsValid() )
			SensorLight.Enabled = Detected;
	}
}
