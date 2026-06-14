using Sandbox;

public sealed class LightRPFadingDoorComponent : LightRPWireNode
{
	[Sync, Property] public bool UseDelay { get; set; } = true;

	[Sync, Property, Range( 0.1f, 30f, 0.1f )]
	public float DelaySeconds { get; set; } = 3f;

	[Sync, Property] public bool ReverseMode { get; set; }

	[Sync] public bool IsOpen { get; private set; }

	private bool HasTimer;
	private TimeUntil Timer;

	protected override void OnStart()
	{
		RegisterInput( "Activate", LightRPWireValueType.Bool, OnActivateInput );
		RegisterInput( "SetOpen", LightRPWireValueType.Bool, OnSetOpenInput );

		ApplyIdleState();
	}

	protected override void OnUpdate()
	{
		if ( !IsProxy )
		{
			if ( HasTimer && Timer )
			{
				HasTimer = false;
				ApplyIdleState();
			}
		}

		ApplyVisualState();
	}

	public void ApplySettings( bool useDelay, float delaySeconds, bool reverseMode )
	{
		UseDelay = useDelay;
		DelaySeconds = delaySeconds;
		ReverseMode = reverseMode;

		HasTimer = false;
		ApplyIdleState();

		Log.Info( $"[LightRP Wire] Fading door updated: UseDelay={UseDelay}, Delay={DelaySeconds}, Reverse={ReverseMode}" );
	}

	private void OnActivateInput( object? value )
	{
		if ( value is not bool active )
			return;

		if ( !active )
			return;

		if ( UseDelay )
		{
			ActivateTimed();
			return;
		}

		ApplyControlledState( true );
	}

	private void OnSetOpenInput( object? value )
	{
		if ( value is not bool open )
			return;

		HasTimer = false;
		ApplyControlledState( open );
	}

	private void ActivateTimed()
	{
		HasTimer = true;
		Timer = DelaySeconds;

		ApplyActiveState();

		Log.Info( $"[LightRP Wire] Fading door activated for {DelaySeconds:0.0}s" );
	}

	private void ApplyControlledState( bool open )
	{
		if ( ReverseMode )
			open = !open;

		IsOpen = open;

		ApplyVisualState();

		Log.Info( $"[LightRP Wire] Fading door controlled state: {(open ? "OPEN" : "CLOSED")}" );
	}

	private void ApplyIdleState()
	{
		IsOpen = ReverseMode;
		ApplyVisualState();
	}

	private void ApplyActiveState()
	{
		IsOpen = !ReverseMode;
		ApplyVisualState();
	}

	private void ApplyVisualState()
	{
		if ( IsOpen )
			SetDoorOpen();
		else
			SetDoorClosed();
	}

	private void SetDoorOpen()
	{
		SetDoorVisible( false );
		SetDoorSolid( false );
	}

	private void SetDoorClosed()
	{
		SetDoorVisible( true );
		SetDoorSolid( true );
	}

	private void SetDoorVisible( bool visible )
	{
		var target = GetTargetObject();

		foreach ( var renderer in target.GetComponentsInChildren<ModelRenderer>( true ) )
		{
			renderer.Enabled = visible;
		}
	}

	private void SetDoorSolid( bool solid )
	{
		var target = GetTargetObject();

		foreach ( var collider in target.GetComponentsInChildren<Collider>( true ) )
		{
			collider.Enabled = solid;
		}
	}
}
