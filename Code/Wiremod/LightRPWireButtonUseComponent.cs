using Sandbox;

public sealed class LightRPWireButtonUseComponent : Component
{
	[Property] public float UseDistance { get; set; } = 120f;

	private LightRPWireButtonComponent Button =>
		GameObject.GetComponent<LightRPWireButtonComponent>();

	protected override void OnUpdate()
	{
		var localPlayer = Player.FindLocalPlayer();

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

		var root = hitObject.Network.RootGameObject ?? hitObject;
		var target = GameObject.Parent.IsValid() ? GameObject.Parent : GameObject;

		if ( root != target )
			return;

		PressButtonOnHost();
	}

	[Rpc.Host]
	private void PressButtonOnHost()
	{
		var button = Button;

		if ( !button.IsValid() )
			return;

		button.Press();
	}
}
