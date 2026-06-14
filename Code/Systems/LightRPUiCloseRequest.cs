using Sandbox;

namespace LightRP;

/// <summary>
/// Shared one-frame style request used when Tab should close whichever LightRP window is open
/// instead of opening the player/menu window.
/// </summary>
public static class LightRPUiCloseRequest
{
	public static int CurrentSerial { get; private set; }

	static TimeSince TimeSinceRequest;

	public static void RequestClose()
	{
		CurrentSerial++;
		TimeSinceRequest = 0;
	}

	public static bool IsRecent => TimeSinceRequest < 0.5f;
}
