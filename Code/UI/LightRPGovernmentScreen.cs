using Sandbox;
using System.Linq;

namespace LightRP;

public sealed class LightRPGovernmentScreen : Sandbox.Component
{
	public WorldPanel Screen;

	[Property] public Vector3 ScreenLocalPosition { get; set; } = new Vector3( 0f, 4f, 0f );
	[Property] public Rotation ScreenLocalRotation { get; set; } = Rotation.From( 0f, 90f, 0f );
	[Property] public float ScreenLocalScale { get; set; } = 1f;

	[Property] public Vector2 PanelSize { get; set; } = new Vector2( 10000f, 1400f );
	[Property] public float RenderScale { get; set; } = 1f;
	[Property] public float InteractionRange { get; set; } = 700f;

	protected override void OnStart()
	{
		CreateScreen();
	}

	protected override void OnUpdate()
	{
		CreateScreen();
	}

	private void CreateScreen()
	{
		var existing = GameObject.Children
			.FirstOrDefault( x => x.Name == "Government Screen UI" );

		GameObject screenObject;

		if ( existing.IsValid() )
		{
			screenObject = existing;
		}
		else
		{
			screenObject = new GameObject( true, "Government Screen UI" );
			screenObject.Parent = GameObject;
		}

		screenObject.Transform.LocalPosition = ScreenLocalPosition;
		screenObject.Transform.LocalRotation = ScreenLocalRotation;
		screenObject.Transform.LocalScale = ScreenLocalScale;

		Screen = screenObject.Components.Get<WorldPanel>();

		if ( !Screen.IsValid() )
			Screen = screenObject.Components.Create<WorldPanel>();

		Screen.PanelSize = PanelSize;
		Screen.RenderScale = RenderScale;
		Screen.InteractionRange = InteractionRange;
		Screen.LookAtCamera = false;

		if ( !screenObject.Components.Get<LightRPGovernmentScreenPanel>().IsValid() )
			screenObject.Components.Create<LightRPGovernmentScreenPanel>();
	}
}
