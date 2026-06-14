using Sandbox;
using System;
using System.Collections.Generic;

public enum LightRPWireValueType
{
	Bool,
	Number,
	String
}

public sealed class LightRPWireInput
{
	public string Name { get; set; } = "";
	public LightRPWireValueType Type { get; set; }
	public Action<object?>? Callback { get; set; }

	public void SetValue( object? value )
	{
		Callback?.Invoke( value );
	}
}

public sealed class LightRPWireOutput
{
	public string Name { get; set; } = "";
	public LightRPWireValueType Type { get; set; }
	public object? Value { get; set; }
}

public abstract class LightRPWireNode : Component
{
	private readonly Dictionary<string, LightRPWireInput> _inputs = new();
	private readonly Dictionary<string, LightRPWireOutput> _outputs = new();

	public IReadOnlyDictionary<string, LightRPWireInput> Inputs => _inputs;
	public IReadOnlyDictionary<string, LightRPWireOutput> Outputs => _outputs;

	protected GameObject GetTargetObject()
	{
		if ( GameObject.Parent.IsValid() )
			return GameObject.Parent;

		return GameObject;
	}

	protected void RegisterInput( string name, LightRPWireValueType type, Action<object?> callback )
	{
		if ( _inputs.ContainsKey( name ) )
			return;

		_inputs[name] = new LightRPWireInput
		{
			Name = name,
			Type = type,
			Callback = callback
		};
	}

	protected void RegisterOutput( string name, LightRPWireValueType type, object? defaultValue )
	{
		if ( _outputs.ContainsKey( name ) )
			return;

		_outputs[name] = new LightRPWireOutput
		{
			Name = name,
			Type = type,
			Value = defaultValue
		};
	}

	public bool TrySetInput( string name, object? value )
	{
		if ( !_inputs.TryGetValue( name, out var input ) )
			return false;

		input.SetValue( value );
		return true;
	}

	public void SetOutput( string name, object? value )
	{
		if ( !_outputs.TryGetValue( name, out var output ) )
			return;

		output.Value = value;

		foreach ( var link in Scene.GetAllComponents<LightRPWireLink>() )
		{
			if ( !link.IsValid() )
				continue;

			link.ResolveNodes();

			if ( link.SourceNode != this )
				continue;

			if ( link.SourceOutputName != name )
				continue;

			link.SendValue( value );
		}
	}
}
