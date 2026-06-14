using Sandbox;
using System.Linq;
using System.Collections.Generic;

[Icon( "🔗" )]
[Title( "Wire Link" )]
[ClassName( "wire_link" )]
[Group( "LightRP Wire" )]
public sealed class WireLinkTool : ToolMode
{
	private SelectionPoint SourcePoint;
	private int Stage;

	public bool TooltipVisible { get; private set; }
	public string TooltipTitle { get; private set; } = "";
	public List<string> TooltipOutputs { get; private set; } = new();
	public List<string> TooltipInputs { get; private set; } = new();
	public int TooltipVersion { get; private set; }

	public override string Description => Stage == 0
		? "Click a wire output source."
		: "Click a wire input target.";

	public override string PrimaryAction => Stage == 0
		? "Select Output"
		: "Connect Input";

	public override string ReloadAction => "Remove Wire Links";

	protected override void OnDisabled()
	{
		base.OnDisabled();

		Stage = 0;
		SourcePoint = default;

		ClearTooltip();
	}

	public override void OnControl()
	{
		base.OnControl();

		var select = TraceSelect();

		IsValidState = select.IsValid();

		UpdateWireTooltip( select );

		if ( !IsValidState )
			return;

		if ( Input.Pressed( "reload" ) )
		{
			RemoveLinks( select );
			ShootEffects( select );

			Stage = 0;
			return;
		}

		if ( !Input.Pressed( "attack1" ) )
			return;

		if ( Stage == 0 )
		{
			if ( !HasOutputNode( select.GameObject ) )
			{
				IsValidState = false;
				return;
			}

			SourcePoint = select;
			Stage = 1;

			ShootEffects( select );
			return;
		}

		if ( Stage == 1 )
		{
			if ( !HasInputNode( select.GameObject ) )
			{
				IsValidState = false;
				return;
			}

			if ( !FireToolAction( ToolInput.Primary ) )
			{
				Stage = 0;
				return;
			}

			CreateLink( SourcePoint, select );
			ShootEffects( select );

			FirePostToolAction( ToolInput.Primary );

			Stage = 0;
		}
	}

	private void UpdateWireTooltip( SelectionPoint select )
	{
		if ( !select.IsValid() )
		{
			ClearTooltip();
			return;
		}

		var root = select.GameObject.Network.RootGameObject ?? select.GameObject;
		var nodes = root.GetComponentsInChildren<LightRPWireNode>( true ).ToList();

		if ( nodes.Count <= 0 )
		{
			ClearTooltip();
			return;
		}

		var outputs = new List<string>();
		var inputs = new List<string>();

		var button = root.GetComponentInChildren<LightRPWireButtonComponent>( true );
		if ( button.IsValid() )
		{
			outputs.Add( $"Mode: {(button.ToggleMode ? "Toggle" : "Press")}" );
			outputs.Add( $"Activated: {FormatValue( button.Activated )}" );
			outputs.Add( $"Pressed: {FormatValue( button.Pressed )}" );
		}

		var gate = root.GetComponentInChildren<LightRPWireGateComponent>( true );
		if ( gate.IsValid() )
		{
			outputs.Add( $"Gate: {gate.GateType}" );
			outputs.Add( $"A: {FormatValue( gate.InputA )}" );
			outputs.Add( $"B: {FormatValue( gate.InputB )}" );
			outputs.Add( $"Result: {FormatValue( gate.Result )}" );
		}

		var lamp = root.GetComponentInChildren<LightRPWireLampComponent>( true );
		if ( lamp.IsValid() )
		{
			outputs.Add( $"Lamp: {FormatValue( lamp.EnabledState )}" );
		}

		var constant = root.GetComponentInChildren<LightRPWireConstantComponent>( true );
		if ( constant.IsValid() )
		{
			outputs.Add( $"Constant: {FormatValue( constant.Value )}" );
		}

		var door = root.GetComponentInChildren<LightRPFadingDoorComponent>( true );
		if ( door.IsValid() )
		{
			outputs.Add( $"Door: {(door.IsOpen ? "OPEN" : "CLOSED")}" );
			outputs.Add( $"Delay: {(door.UseDelay ? $"{door.DelaySeconds:0.0}s" : "OFF")}" );
			outputs.Add( $"Reverse: {FormatValue( door.ReverseMode )}" );
		}

		foreach ( var node in nodes )
		{
			foreach ( var output in node.Outputs )
			{
				if ( button.IsValid() && (output.Key == "Activated" || output.Key == "Pressed") )
					continue;

				if ( gate.IsValid() && output.Key == "Result" )
					continue;

				if ( constant.IsValid() && output.Key == "Value" )
					continue;

				outputs.Add( $"{output.Key} = {FormatValue( output.Value.Value )}" );
			}

			foreach ( var input in node.Inputs )
			{
				inputs.Add( input.Key );
			}
		}

		TooltipVisible = true;
		TooltipTitle = root.Name;
		TooltipOutputs = outputs;
		TooltipInputs = inputs;
		TooltipVersion++;
	}

	private void ClearTooltip()
	{
		TooltipVisible = false;
		TooltipTitle = "";
		TooltipOutputs = new();
		TooltipInputs = new();
		TooltipVersion++;
	}

	private string FormatValue( object? value )
	{
		if ( value is null )
			return "null";

		if ( value is bool boolValue )
			return boolValue ? "ON" : "OFF";

		return value.ToString();
	}

	private bool HasOutputNode( GameObject go )
	{
		var root = go.Network.RootGameObject ?? go;

		return root
			.GetComponentsInChildren<LightRPWireNode>( true )
			.Any( x => x.Outputs.Count > 0 );
	}

	private bool HasInputNode( GameObject go )
	{
		var root = go.Network.RootGameObject ?? go;

		return root
			.GetComponentsInChildren<LightRPWireNode>( true )
			.Any( x => x.Inputs.Count > 0 );
	}

	[Rpc.Host]
	private void CreateLink( SelectionPoint sourcePoint, SelectionPoint targetPoint )
	{
		if ( !sourcePoint.GameObject.IsValid() || !targetPoint.GameObject.IsValid() )
			return;

		var sourceRoot = sourcePoint.GameObject.Network.RootGameObject ?? sourcePoint.GameObject;
		var targetRoot = targetPoint.GameObject.Network.RootGameObject ?? targetPoint.GameObject;

		var sourceNode = GetBestSourceNode( sourceRoot, targetRoot );
		var targetNode = GetBestTargetNode( targetRoot );

		if ( !sourceNode.IsValid() || !targetNode.IsValid() )
			return;

		var sourceOutput = GetBestSourceOutput( sourceNode, targetNode );
		var targetInput = GetBestTargetInput( targetNode, sourceOutput.Value.Type );

		if ( sourceOutput.Value.Type != targetInput.Value.Type )
			return;

		var linkObject = new GameObject( sourceNode.GameObject, false, "LightRP Wire Link" );
		var link = linkObject.AddComponent<LightRPWireLink>();

		link.SourceObject = sourceNode.GameObject;
		link.TargetObject = targetNode.GameObject;

		link.SourceOutputName = sourceOutput.Key;
		link.TargetInputName = targetInput.Key;

		linkObject.NetworkSpawn();

		link.SendValue( sourceOutput.Value.Value );

		Track( linkObject );

		Log.Info(
			$"Created wire link: {sourceRoot.Name}.{sourceOutput.Key} -> {targetRoot.Name}.{targetInput.Key}"
		);
	}

	private LightRPWireNode GetBestSourceNode( GameObject sourceRoot, GameObject targetRoot )
	{
		var nodes = sourceRoot
			.GetComponentsInChildren<LightRPWireNode>( true )
			.Where( x => x.Outputs.Count > 0 )
			.ToList();

		if ( nodes.Count <= 0 )
			return null;

		if ( sourceRoot.GetComponentInChildren<LightRPWireButtonComponent>( true ).IsValid() )
		{
			var button = nodes
				.OfType<LightRPWireButtonComponent>()
				.FirstOrDefault();

			if ( button.IsValid() )
				return button;
		}

		return nodes.FirstOrDefault();
	}

	private KeyValuePair<string, LightRPWireOutput> GetBestSourceOutput( LightRPWireNode sourceNode, LightRPWireNode targetNode )
	{
		if ( sourceNode is LightRPWireButtonComponent )
		{
			var setOpenInput = targetNode.Inputs.FirstOrDefault( x => x.Key == "SetOpen" );

			if ( setOpenInput.Value != null && sourceNode.Outputs.ContainsKey( "Activated" ) )
				return sourceNode.Outputs.First( x => x.Key == "Activated" );

			if ( sourceNode.Outputs.ContainsKey( "Activated" ) )
				return sourceNode.Outputs.First( x => x.Key == "Activated" );
		}

		return sourceNode.Outputs.First();
	}

	private LightRPWireNode GetBestTargetNode( GameObject targetRoot )
	{
		var nodes = targetRoot
			.GetComponentsInChildren<LightRPWireNode>( true )
			.Where( x => x.Inputs.Count > 0 )
			.ToList();

		return nodes.FirstOrDefault();
	}

	private KeyValuePair<string, LightRPWireInput> GetBestTargetInput( LightRPWireNode targetNode, LightRPWireValueType sourceType )
	{
		if ( targetNode is LightRPFadingDoorComponent door )
		{
			var inputName = door.UseDelay ? "Activate" : "SetOpen";

			if ( targetNode.Inputs.ContainsKey( inputName ) )
				return targetNode.Inputs.First( x => x.Key == inputName );
		}

		foreach ( var input in targetNode.Inputs )
		{
			if ( input.Value.Type != sourceType )
				continue;

			var alreadyUsed = Scene.GetAllComponents<LightRPWireLink>()
				.Any( link =>
				{
					if ( !link.IsValid() )
						return false;

					link.ResolveNodes();

					return link.TargetNode == targetNode &&
						   link.TargetInputName == input.Key;
				} );

			if ( !alreadyUsed )
				return input;
		}

		return targetNode.Inputs.First();
	}

	[Rpc.Host]
	private void RemoveLinks( SelectionPoint point )
	{
		if ( !point.GameObject.IsValid() )
			return;

		var target = point.GameObject.Network.RootGameObject ?? point.GameObject;

		foreach ( var link in Scene.GetAllComponents<LightRPWireLink>().ToArray() )
		{
			if ( !link.IsValid() )
				continue;

			link.ResolveNodes();

			var sourceRoot = link.SourceObject.IsValid()
				? (link.SourceObject.Parent.IsValid() ? link.SourceObject.Parent : link.SourceObject)
				: null;

			var targetRoot = link.TargetObject.IsValid()
				? (link.TargetObject.Parent.IsValid() ? link.TargetObject.Parent : link.TargetObject)
				: null;

			if ( sourceRoot == target || targetRoot == target )
			{
				link.GameObject.Destroy();
			}
		}
	}
}
