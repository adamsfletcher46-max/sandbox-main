using Sandbox;

namespace LightRP;

/// <summary>
/// Shared request state used by casino prompts and casino menu components.
/// Keeps the last requested game/serial so switching from one casino machine to another
/// can close the old UI and open the new one on the same E press.
/// </summary>
public static class LightRPCasinoOpenRequest
{
	static LightRPCasinoGame? PendingGame;
	static TimeSince TimeSinceRequest;

	public static int CurrentSerial { get; private set; }
	public static LightRPCasinoGame LastRequestedGame { get; private set; } = LightRPCasinoGame.Blackjack;

	public static void RequestOpen( LightRPCasinoGame gameType )
	{
		PendingGame = gameType;
		LastRequestedGame = gameType;
		CurrentSerial++;
		TimeSinceRequest = 0;
	}

	public static bool ConsumeOpenRequest( LightRPCasinoGame gameType )
	{
		if ( PendingGame != gameType )
			return false;

		if ( TimeSinceRequest > 0.5f )
		{
			PendingGame = null;
			return false;
		}

		PendingGame = null;
		return true;
	}
}
