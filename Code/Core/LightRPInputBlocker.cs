using Sandbox;

namespace LightRP;

public sealed class LightRPInputBlocker : Component
{
	protected override void OnUpdate()
	{
		if ( Input.Pressed( "score" ) )
		{
			Input.Clear( "score" );
		}

		if ( Input.Pressed( "pause" ) )
		{
			Input.Clear( "pause" );
		}
	}
}
