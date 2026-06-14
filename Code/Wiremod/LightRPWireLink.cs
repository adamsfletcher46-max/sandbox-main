using Sandbox;
using System.Collections.Generic;
using System.Linq;

public sealed class LightRPWireLink : Component
{
	[Sync, Property] public GameObject SourceObject { get; set; }
	[Sync, Property] public GameObject TargetObject { get; set; }

	[Sync, Property] public string SourceOutputName { get; set; } = "";
	[Sync, Property] public string TargetInputName { get; set; } = "";

	[Property] public float WireThickness { get; set; } = 0.40f;
	[Property] public Color WireColor { get; set; } = Color.Black;

	public LightRPWireNode SourceNode { get; private set; }
	public LightRPWireNode TargetNode { get; private set; }

	private LineRenderer WireRenderer;

	protected override void OnStart()
	{
		CreateVisual();
	}

	protected override void OnUpdate()
	{
		ResolveNodes();
		UpdateVisual();
	}

	public void ResolveNodes()
	{
		SourceNode = null;
		TargetNode = null;

		if ( SourceObject.IsValid() )
		{
			SourceNode = SourceObject
				.GetComponentsInChildren<LightRPWireNode>( true )
				.FirstOrDefault( x => x.Outputs.ContainsKey( SourceOutputName ) );
		}

		if ( TargetObject.IsValid() )
		{
			TargetNode = TargetObject
				.GetComponentsInChildren<LightRPWireNode>( true )
				.FirstOrDefault( x => x.Inputs.ContainsKey( TargetInputName ) );
		}
	}

	private void CreateVisual()
	{
		if ( WireRenderer.IsValid() )
			return;

		WireRenderer = GameObject.GetOrAddComponent<LineRenderer>();

		WireRenderer.Width = WireThickness;
		WireRenderer.Color = WireColor;
		WireRenderer.Lighting = true;
		WireRenderer.CastShadows = true;
		WireRenderer.Face = SceneLineObject.FaceMode.Cylinder;

		WireRenderer.Texturing = WireRenderer.Texturing with
		{
			Material = Material.Load( "materials/default/rope01.vmat" ),
			WorldSpace = true,
			UnitsPerTexture = 32
		};
	}

	private void UpdateVisual()
	{
		CreateVisual();

		if ( !WireRenderer.IsValid() )
			return;

		if ( !SourceObject.IsValid() || !TargetObject.IsValid() )
		{
			WireRenderer.Enabled = false;
			return;
		}

		WireRenderer.Enabled = true;
		WireRenderer.Width = WireThickness;
		WireRenderer.Color = WireColor;

		WireRenderer.Points = new List<GameObject>
		{
			SourceObject,
			TargetObject
		};
	}

	public void SendValue( object? value )
	{
		ResolveNodes();

		if ( !TargetNode.IsValid() )
			return;

		if ( string.IsNullOrWhiteSpace( TargetInputName ) )
			return;

		TargetNode.TrySetInput( TargetInputName, value );
	}
}
