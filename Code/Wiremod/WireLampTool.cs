using Sandbox;

[Icon( "💡" )]
[Title( "Wire Lamp" )]
[ClassName( "wire_lamp" )]
[Group( "LightRP Wire" )]
public sealed class WireLampTool : ToolMode
{
	public override string Description => "Click a prop to turn it into a LightRP wire lamp.";
	public override string PrimaryAction => "Add Lamp";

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

			AddLamp( select );
			ShootEffects( select );

			FirePostToolAction( ToolInput.Primary );
		}
	}

	[Rpc.Host]
	private void AddLamp( SelectionPoint point )
	{
		if ( !point.GameObject.IsValid() )
			return;

		var target = point.GameObject.Network.RootGameObject ?? point.GameObject;

		var lamp = target.GetComponentInChildren<LightRPWireLampComponent>( true );

		if ( !lamp.IsValid() )
		{
			var wireObject = new GameObject( target, false, "LightRP Wire Lamp" );
			lamp = wireObject.AddComponent<LightRPWireLampComponent>();
			wireObject.NetworkSpawn();

			Log.Info( $"[LightRP Wire] Added lamp to {target.Name}" );
		}

		Track( lamp.GameObject );
	}
}
