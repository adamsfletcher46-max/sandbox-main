using Sandbox;

namespace LightRP;

public sealed class LightRPScreenScaleFix : Component
{
	[Property]
	public ScreenPanel ScreenPanel { get; set; }

	protected override void OnStart()
	{
		ApplyFix();
	}

	protected override void OnUpdate()
	{
		ApplyFix();
	}

	void ApplyFix()
	{
		if ( ScreenPanel == null )
			return;

		ScreenPanel.AutoScreenScale = true;
		ScreenPanel.Scale = 1f;
		ScreenPanel.Opacity = 1f;
	}
}
