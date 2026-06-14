using Sandbox;
using System;
using System.Linq;

public sealed class LightRPWireKeypadComponent : LightRPWireNode
{
	public Sandbox.WorldPanel Screen;

	[Sync, Property] public string Title { get; set; } = "LightRP";
	[Sync, Property] public string Password { get; set; } = "1234";

	[Property]
	public float SuccessDuration { get; set; } = 3f;

	[Sync, Property]
	public bool ToggleMode { get; set; }

	[Sync] public bool Success { get; set; }
	[Sync] public bool Failed { get; set; }

	[Sync] public string EnteredCode { get; set; } = "";

	public int HoverIndex { get; private set; } = -1;

	private TimeUntil ResetTimer;
	private bool WaitingReset;

	protected override void OnStart()
	{
		RegisterOutput( "Success", LightRPWireValueType.Bool, false );
		RegisterOutput( "Failed", LightRPWireValueType.Bool, false );

		CreateScreen();

		UpdateOutputs();
		UpdateVisual();
	}

	protected override void OnUpdate()
	{
		CreateScreen();

		if ( !ToggleMode && !IsProxy && WaitingReset && ResetTimer )
		{
			WaitingReset = false;

			Success = false;
			Failed = false;

			UpdateOutputs();
		}

		UpdateVisual();
	}

	private void CreateScreen()
	{
		if ( Screen.IsValid() )
			return;

		var existing = GameObject.Children.FirstOrDefault( x => x.Name == "Keypad Screen" );

		if ( existing.IsValid() )
		{
			Screen = existing.Components.Get<WorldPanel>();

			if ( Screen.IsValid() )
				return;
		}

		var screenObject = new GameObject( true, "Keypad Screen" );
		screenObject.SetParent( GameObject );

		screenObject.Transform.LocalPosition = new Vector3( 0f, -1.1f, 0f );
		screenObject.Transform.LocalRotation = Rotation.From( 0f, -90f, 0f );
		screenObject.Transform.LocalScale = 0.9f;

		Screen = screenObject.Components.Create<WorldPanel>();
		Screen.PanelSize = new Vector2( 500f, 700f );
		Screen.RenderScale = 1f;
		Screen.InteractionRange = 500f;
		Screen.LookAtCamera = false;

		screenObject.Components.Create<LightRP.LightRPWireKeypadScreen>();
	}

	public void ApplySettings(
		string title,
		string password,
		float duration,
		bool toggleMode
	)
	{
		Title = string.IsNullOrWhiteSpace( title ) ? "LightRP" : title;
		Password = string.IsNullOrWhiteSpace( password ) ? "1234" : password;
		SuccessDuration = duration;
		ToggleMode = toggleMode;
	}

	public void UpdateAim( Player player )
	{
		if ( player == null )
			return;

		if ( !GetLocalModelHit( player, out var local ) )
		{
			HoverIndex = -1;
			return;
		}

		HoverIndex = GetButtonIndex( local );
	}

	public void Click( Player player )
	{
		if ( player == null )
			return;

		if ( !GetLocalModelHit( player, out var local ) )
			return;

		var button = GetButtonIndex( local );

		if ( button < 0 )
			return;

		SubmitButton( button );
	}

	bool GetLocalModelHit( Player player, out Vector3 local )
	{
		local = default;

		var start = player.EyeTransform.Position;
		var end = start + player.EyeTransform.Rotation.Forward * 250f;

		var tr = Scene.Trace.Ray( start, end )
			.IgnoreGameObjectHierarchy( player.GameObject )
			.Run();

		if ( !tr.Hit || !tr.GameObject.IsValid() )
			return false;

		var hitRoot = tr.GameObject.Network.RootGameObject ?? tr.GameObject;
		var myRoot = GameObject.Network.RootGameObject ?? GameObject;

		if ( hitRoot != myRoot && tr.GameObject != GameObject )
			return false;

		local = GameObject.WorldTransform.PointToLocal( tr.EndPosition );

		return true;
	}

	int GetButtonIndex( Vector3 local )
	{
		var x = local.x;
		var z = local.z;

		// 1 2 3
		if ( z > 4f && z < 10f )
		{
			if ( x < -3f ) return 0;
			if ( x < 3f ) return 1;
			return 2;
		}

		// 4 5 6
		if ( z > -2f && z < 4f )
		{
			if ( x < -3f ) return 3;
			if ( x < 3f ) return 4;
			return 5;
		}

		// 7 8 9
		if ( z > -8f && z < -2f )
		{
			if ( x < -3f ) return 6;
			if ( x < 3f ) return 7;
			return 8;
		}

		// C 0 OK
		if ( z > -14f && z < -8f )
		{
			if ( x < -3f ) return 9;
			if ( x < 3f ) return 10;
			return 11;
		}

		return -1;
	}

	void SubmitButton( int button )
	{
		if ( button <= 8 )
		{
			var number = (button + 1).ToString();

			if ( EnteredCode.Length < 8 )
				EnteredCode += number;

			return;
		}

		if ( button == 9 )
		{
			EnteredCode = "";
			return;
		}

		if ( button == 10 )
		{
			if ( EnteredCode.Length < 8 )
				EnteredCode += "0";

			return;
		}

		if ( button == 11 )
		{
			SubmitPassword( EnteredCode );
			EnteredCode = "";
		}
	}

	public void SubmitPassword( string input )
	{
		if ( input == Password )
		{
			if ( ToggleMode )
			{
				Success = !Success;
			}
			else
			{
				Success = true;

				WaitingReset = true;
				ResetTimer = SuccessDuration;
			}

			Failed = false;
		}
		else
		{
			Failed = true;

			if ( !ToggleMode )
			{
				WaitingReset = true;
				ResetTimer = SuccessDuration;
			}
		}

		UpdateOutputs();
		UpdateVisual();
	}

	private void UpdateOutputs()
	{
		SetOutput( "Success", Success );
		SetOutput( "Failed", Failed );
	}

	private void UpdateVisual()
	{
		foreach ( var renderer in GameObject.GetComponentsInChildren<ModelRenderer>( true ) )
		{
			if ( Success )
				renderer.Tint = Color.Green;
			else if ( Failed )
				renderer.Tint = Color.Red;
			else
				renderer.Tint = Color.White;
		}
	}
}
