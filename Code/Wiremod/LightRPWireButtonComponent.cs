using Sandbox;

public sealed class LightRPWireButtonComponent : LightRPWireNode
{
	[Sync, Property] public bool ToggleMode { get; set; } = false;

	[Sync] public bool Pressed { get; set; }
	[Sync] public bool Activated { get; set; }

	private bool HasPulseReset;
	private TimeUntil PulseResetTimer;

	protected override void OnStart()
	{
		RegisterOutput( "Activated", LightRPWireValueType.Bool, Activated );
		RegisterOutput( "Pressed", LightRPWireValueType.Bool, Pressed );

		UpdateOutputs();
		UpdateVisual();
	}

	protected override void OnUpdate()
	{
		if ( !IsProxy )
		{
			if ( HasPulseReset && PulseResetTimer )
			{
				HasPulseReset = false;
				Pressed = false;

				if ( !ToggleMode )
					Activated = false;

				UpdateOutputs();
			}
		}

		UpdateVisual();
	}

	public void Press()
	{
		if ( ToggleMode )
		{
			Activated = !Activated;
			Pressed = Activated;
		}
		else
		{
			Pressed = true;
			Activated = true;

			HasPulseReset = true;
			PulseResetTimer = 0.15f;
		}

		UpdateOutputs();
		UpdateVisual();
	}

	public void ToggleButtonMode()
	{
		ToggleMode = !ToggleMode;

		Pressed = false;
		Activated = false;
		HasPulseReset = false;

		UpdateOutputs();
		UpdateVisual();

		Log.Info( $"[LightRP Wire] Button mode: {(ToggleMode ? "Toggle" : "Press")}" );
	}

	private void UpdateOutputs()
	{
		SetOutput( "Activated", Activated );
		SetOutput( "Pressed", Pressed );
	}

	private void UpdateVisual()
	{
		var target = GetTargetObject();

		foreach ( var renderer in target.GetComponentsInChildren<ModelRenderer>( true ) )
		{
			renderer.Tint = Activated ? Color.Green : Color.Red;
		}
	}
}
