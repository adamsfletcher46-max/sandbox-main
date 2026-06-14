using Sandbox;

[Icon( "🔋" )]
[Title( "Wire Constant" )]
[ClassName( "wire_constant" )]
[Group( "LightRP Wire" )]
public sealed class WireConstantTool : ToolMode
{
	public override string Description =>
		"Adds a constant TRUE/FALSE wire output.";

	public override string PrimaryAction => "Add Constant";
	public override string SecondaryAction => "Toggle Constant";

	public override void OnControl()
	{
		base.OnControl();

		var select = TraceSelect();

		IsValidState = select.IsValid();

		if ( !IsValidState )
			return;

		if ( Input.Pressed( "attack1" ) )
		{
			if ( !FireToolAction( ToolInput.Primary ) )
				return;

			AddConstant( select );

			ShootEffects( select );

			FirePostToolAction( ToolInput.Primary );
		}

		if ( Input.Pressed( "attack2" ) )
		{
			ToggleConstant( select );

			ShootEffects( select );
		}
	}

	[Rpc.Host]
	private void AddConstant( SelectionPoint point )
	{
		if ( !point.GameObject.IsValid() )
			return;

		var target = point.GameObject.Network.RootGameObject ?? point.GameObject;

		var constant = target.GetComponentInChildren<LightRPWireConstantComponent>( true );

		if ( !constant.IsValid() )
		{
			var wireObject = new GameObject( target, false, "LightRP Wire Constant" );
			constant = wireObject.AddComponent<LightRPWireConstantComponent>();
			wireObject.NetworkSpawn();

			Log.Info( $"[LightRP Wire] Added constant to {target.Name}" );
		}

		Track( constant.GameObject );
	}

	[Rpc.Host]
	private void ToggleConstant( SelectionPoint point )
	{
		if ( !point.GameObject.IsValid() )
			return;

		var target = point.GameObject.Network.RootGameObject ?? point.GameObject;

		var constant = target.GetComponentInChildren<LightRPWireConstantComponent>( true );

		if ( !constant.IsValid() )
			return;

		constant.Toggle();
	}
}
