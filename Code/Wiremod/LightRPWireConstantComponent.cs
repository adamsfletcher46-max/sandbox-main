using Sandbox;

public sealed class LightRPWireConstantComponent : LightRPWireNode
{
	[Sync, Property]
	public bool Value { get; set; }

	protected override void OnStart()
	{
		RegisterOutput( "Value", LightRPWireValueType.Bool, Value );

		UpdateOutput();
		UpdateVisual();
	}

	protected override void OnUpdate()
	{
		UpdateVisual();
	}

	public void Toggle()
	{
		Value = !Value;

		UpdateOutput();
		UpdateVisual();

		Log.Info( $"[LightRP Wire] Constant toggled: {Value}" );
	}

	private void UpdateOutput()
	{
		SetOutput( "Value", Value );
	}

	private void UpdateVisual()
	{
		var target = GetTargetObject();

		foreach ( var renderer in target.GetComponentsInChildren<ModelRenderer>( true ) )
		{
			renderer.Tint = Value
				? Color.Cyan
				: new Color( 0.15f, 0.15f, 0.15f );
		}
	}
}
