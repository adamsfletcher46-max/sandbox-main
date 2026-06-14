using Sandbox;

namespace LightRP;

public sealed class LightRPEscapeBlocker : Component
{
	protected override void OnUpdate()
	{
		if ( Input.Pressed( "pause" ) || Input.EscapePressed )
		{
			Input.Clear( "pause" );
			Input.EscapePressed = false;
		}
	}
}
