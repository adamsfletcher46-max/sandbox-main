using Sandbox;
using LightRP;
public sealed class LightRPInput : Component
{
	[Property] public LightRPData Data { get; set; }

	protected override void OnUpdate()
	{
		if ( Data == null )
			return;

		// Old test inputs removed.
		// E/use is now free for hammer rotation.
		// R/reload is now free for future tool use.
	}
}
