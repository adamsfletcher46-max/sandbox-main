using Sandbox;

public enum LightRPWireGateType
{
	And,
	Or,
	Xor,
	Not
}

public sealed class LightRPWireGateComponent : LightRPWireNode
{
	[Sync, Property] public LightRPWireGateType GateType { get; set; } = LightRPWireGateType.And;

	[Sync] public bool InputA { get; private set; }
	[Sync] public bool InputB { get; private set; }
	[Sync] public bool Result { get; private set; }

	protected override void OnStart()
	{
		RegisterInput( "A", LightRPWireValueType.Bool, OnInputA );
		RegisterInput( "B", LightRPWireValueType.Bool, OnInputB );

		RegisterOutput( "Result", LightRPWireValueType.Bool, Result );

		Evaluate();
		UpdateVisual();
	}

	protected override void OnUpdate()
	{
		UpdateVisual();
	}

	public void SetGateType( LightRPWireGateType gateType )
	{
		GateType = gateType;

		Evaluate();
		UpdateVisual();

		Log.Info( $"[LightRP Wire] Gate set to {GateType}" );
	}

	public string GetStatusText()
	{
		return $"{GateType} | A: {FormatBool( InputA )} | B: {FormatBool( InputB )} | Result: {FormatBool( Result )}";
	}

	public string GetGateDescription()
	{
		return GateType switch
		{
			LightRPWireGateType.And => "AND: Result is ON only when A and B are both ON.",
			LightRPWireGateType.Or => "OR: Result is ON when A or B is ON.",
			LightRPWireGateType.Xor => "XOR: Result is ON when only one input is ON.",
			LightRPWireGateType.Not => "NOT: Result is the opposite of A. B is ignored.",
			_ => ""
		};
	}

	private void OnInputA( object? value )
	{
		if ( value is not bool boolValue )
			return;

		InputA = boolValue;

		Evaluate();
	}

	private void OnInputB( object? value )
	{
		if ( value is not bool boolValue )
			return;

		InputB = boolValue;

		Evaluate();
	}

	private void Evaluate()
	{
		Result = GateType switch
		{
			LightRPWireGateType.And => InputA && InputB,
			LightRPWireGateType.Or => InputA || InputB,
			LightRPWireGateType.Xor => InputA != InputB,
			LightRPWireGateType.Not => !InputA,
			_ => false
		};

		SetOutput( "Result", Result );
		UpdateVisual();
	}

	private void UpdateVisual()
	{
		foreach ( var renderer in GameObject.GetComponentsInChildren<ModelRenderer>( true ) )
		{
			renderer.Tint = Result
				? Color.Green
				: new Color( 0.35f, 0.35f, 0.35f );
		}
	}

	private string FormatBool( bool value )
	{
		return value ? "ON" : "OFF";
	}
}
