using Sandbox;

public sealed class LightRPWireKeypadUseComponent : Sandbox.Component
{
	[Property] public float UseDistance { get; set; } = 120f;

	protected override void OnUpdate()
	{
		var localPlayer = global::Player.FindLocalPlayer();

		if ( !localPlayer.IsValid() )
			return;

		if ( !Input.Pressed( "use" ) )
			return;

		var eye = localPlayer.EyeTransform;

		var trace = Scene.Trace
			.Ray( eye.Position, eye.Position + eye.Forward * UseDistance )
			.WithoutTags( "player" )
			.Run();

		if ( !trace.Hit )
			return;

		var hitObject = trace.GameObject;

		if ( !hitObject.IsValid() )
			return;

		var keypad = hitObject.GetComponentInParent<global::LightRPWireKeypadComponent>();

		if ( !keypad.IsValid() )
			keypad = hitObject.GetComponentInChildren<global::LightRPWireKeypadComponent>( true );

		if ( !keypad.IsValid() )
			return;

		LightRPWireKeypadState.ActiveKeypad = keypad;
		LightRPWireKeypadState.EnteredCode = "";
		LightRPWireKeypadState.Visible = true;
		LightRPWireKeypadState.Version++;
	}
}
