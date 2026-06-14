using Sandbox;

public sealed class LightRPWireLampComponent : LightRPWireNode
{
	[Sync, Property] public bool EnabledState { get; set; }

	protected override void OnStart()
	{
		RegisterInput( "Enabled", LightRPWireValueType.Bool, OnEnabledInput );
		ApplyVisualState();
	}

	protected override void OnUpdate()
	{
		ApplyVisualState();
	}

	private void OnEnabledInput( object? value )
	{
		if ( value is not bool enabled )
			return;

		EnabledState = enabled;
		ApplyVisualState();

		Log.Info( $"Wire Lamp: {GetTargetObject().Name} = {EnabledState}" );
	}

	private void ApplyVisualState()
	{
		var target = GetTargetObject();

		foreach ( var renderer in target.GetComponentsInChildren<ModelRenderer>( true ) )
		{
			renderer.Tint = EnabledState ? Color.Cyan : Color.White;
		}
	}
}
