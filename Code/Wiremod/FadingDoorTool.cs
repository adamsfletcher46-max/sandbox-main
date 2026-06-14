using Sandbox;

[Icon( "🚪" )]
[Title( "Fading Door" )]
[ClassName( "fading_door" )]
[Group( "LightRP Wire" )]
public sealed class FadingDoorTool : ToolMode
{
	[Property]
	public bool UseDelay { get; set; } = true;

	[Property, Range( 0.1f, 30f, 0.1f )]
	public float DelaySeconds { get; set; } = 3f;

	[Property]
	public bool ReverseMode { get; set; }

	public override string Description =>
		"Turns a prop into a wire fading door. Use Delay for timed doors, or disable it for toggle-controlled doors.";

	public override string PrimaryAction => "Add / Update Fading Door";
	public override string SecondaryAction => "Toggle Reverse Mode";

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

			AddOrUpdateDoor( select );
			ShootEffects( select );

			FirePostToolAction( ToolInput.Primary );
		}

		if ( Input.Pressed( "attack2" ) )
		{
			ToggleReverseMode();
			AddOrUpdateDoor( select );
			ShootEffects( select );
		}
	}

	private void ToggleReverseMode()
	{
		ReverseMode = !ReverseMode;

		Log.Info( $"[LightRP Wire] Fading Door tool reverse mode: {ReverseMode}" );
	}

	[Rpc.Host]
	private void AddOrUpdateDoor( SelectionPoint point )
	{
		if ( !point.GameObject.IsValid() )
			return;

		var target = point.GameObject.Network.RootGameObject ?? point.GameObject;

		var door = target.GetComponentInChildren<LightRPFadingDoorComponent>( true );

		if ( !door.IsValid() )
		{
			var wireObject = new GameObject( target, false, "LightRP Fading Door" );
			door = wireObject.AddComponent<LightRPFadingDoorComponent>();
			wireObject.NetworkSpawn();

			Log.Info( $"[LightRP Wire] Added fading door to {target.Name}" );
		}

		door.ApplySettings(
			UseDelay,
			DelaySeconds,
			ReverseMode
		);

		Track( door.GameObject );
	}
}
