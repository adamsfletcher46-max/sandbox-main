using Sandbox;

[Icon( "🔘" )]
[Title( "Wire Button" )]
[ClassName( "wire_button" )]
[Group( "LightRP Wire" )]
public sealed class WireButtonTool : ToolMode
{
	public override string Description =>
		"Click a prop to add/use a LightRP wire button. Right click to switch press/toggle mode.";

	public override string PrimaryAction => "Add / Press Button";
	public override string SecondaryAction => "Toggle Button Mode";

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

			PressButton( select );
			ShootEffects( select );

			FirePostToolAction( ToolInput.Primary );
		}

		if ( Input.Pressed( "attack2" ) )
		{
			ToggleButtonMode( select );
			ShootEffects( select );
		}
	}

	[Rpc.Host]
	private void PressButton( SelectionPoint point )
	{
		if ( !point.GameObject.IsValid() )
			return;

		var target = point.GameObject.Network.RootGameObject ?? point.GameObject;

		var button = target.GetComponentInChildren<LightRPWireButtonComponent>( true );

		if ( !button.IsValid() )
		{
			var wireObject = new GameObject( target, false, "LightRP Wire Button" );
			button = wireObject.AddComponent<LightRPWireButtonComponent>();
			wireObject.AddComponent<LightRPWireButtonUseComponent>();
			wireObject.NetworkSpawn();

			Log.Info( $"[LightRP Wire] Added button to {target.Name}" );
		}

		button.Press();

		Track( button.GameObject );
	}

	[Rpc.Host]
	private void ToggleButtonMode( SelectionPoint point )
	{
		if ( !point.GameObject.IsValid() )
			return;

		var target = point.GameObject.Network.RootGameObject ?? point.GameObject;

		var button = target.GetComponentInChildren<LightRPWireButtonComponent>( true );

		if ( !button.IsValid() )
			return;

		button.ToggleButtonMode();

		Track( button.GameObject );
	}
}
