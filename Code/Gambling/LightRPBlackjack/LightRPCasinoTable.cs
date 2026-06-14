using Sandbox;
using System.Linq;

namespace LightRP;

public enum LightRPCasinoGame
{
	Blackjack,
	Baccarat,
	Roulette,
	Slots
}

/// <summary>
/// Add this component to each casino table/model.
/// The host uses these components to tell each client when to show the screen prompt.
/// DEBUG VERSION: logs table startup/register/range checks.
/// </summary>
public sealed class LightRPCasinoTable : Component
{
	[Property] public LightRPCasinoGame GameType { get; set; } = LightRPCasinoGame.Blackjack;
	[Property] public string CustomPrompt { get; set; } = "";

	// Screen popup visibility / E-use distance.
	[Property] public float UseRange { get; set; } = 220f;

	float NextEnsureSystem;
	float NextDebugLog;

	public string PromptText
	{
		get
		{
			if ( !string.IsNullOrWhiteSpace( CustomPrompt ) )
				return CustomPrompt;

			return GameType switch
			{
				LightRPCasinoGame.Blackjack => "Press E to play Blackjack",
				LightRPCasinoGame.Baccarat => "Press E to play Baccarat",
				LightRPCasinoGame.Roulette => "Press E to play Roulette",
				LightRPCasinoGame.Slots => "Press E to play Slots",
				_ => "Press E to play"
			};
		}
	}

	public string GetPromptText()
	{
		return PromptText;
	}

	protected override void OnStart()
	{
		Log.Info( $"[CASINO DEBUG][TABLE] OnStart | name={GameObject.Name} | game={GameType} | host={Networking.IsHost} | pos={Transform.Position} | range={UseRange}" );

		if ( Networking.IsHost )
		{
			var system = LightRPCasinoPromptSystem.GetOrCreate();
			Log.Info( $"[CASINO DEBUG][TABLE] Requested PromptSystem from table {GameObject.Name}. systemValid={system.IsValid()}" );
		}
	}

	protected override void OnUpdate()
	{
		if ( RealTime.Now >= NextDebugLog )
		{
			NextDebugLog = RealTime.Now + 5f;

			var local = Player.FindLocalPlayer();
			var localInfo = local == null
				? "localPlayer=NULL"
				: $"localPlayer={local.SteamId} dist={local.Transform.Position.Distance( Transform.Position ):0.0} inRange={IsLocalPlayerInRange()}";

			//Log.Info( $"[CASINO DEBUG][TABLE] Tick | name={GameObject.Name} | game={GameType} | host={Networking.IsHost} | enabled={Enabled} | goEnabled={GameObject.Enabled} | pos={Transform.Position} | range={UseRange} | {localInfo}" );
		}

		if ( !Networking.IsHost )
			return;

		if ( RealTime.Now < NextEnsureSystem )
			return;

		NextEnsureSystem = RealTime.Now + 2f;
		var system = LightRPCasinoPromptSystem.GetOrCreate();

	}

	public bool IsLocalPlayerInRange()
	{
		var player = Player.FindLocalPlayer();

		if ( player == null )
			return false;

		return player.Transform.Position.Distance( Transform.Position ) <= UseRange;
	}

	public bool IsPlayerInRange( Player player )
	{
		if ( player == null )
			return false;

		return player.Transform.Position.Distance( Transform.Position ) <= UseRange;
	}

	public static LightRPCasinoTable GetClosestUsable()
	{
		var player = Player.FindLocalPlayer();

		if ( player == null )
		{
			Log.Warning( "[CASINO DEBUG][TABLE] GetClosestUsable: Player.FindLocalPlayer() returned NULL" );
			return null;
		}

		var allTables = Game.ActiveScene.GetAllComponents<LightRPCasinoTable>().Where( x => x != null && x.Enabled ).ToList();

		var closest = allTables
			.Where( x => x.IsLocalPlayerInRange() )
			.OrderBy( x => x.Transform.Position.Distance( player.Transform.Position ) )
			.FirstOrDefault();

		Log.Info( $"[CASINO DEBUG][TABLE] GetClosestUsable | localSteam={player.SteamId} | tablesFound={allTables.Count} | closest={(closest == null ? "NULL" : closest.GameObject.Name)}" );

		return closest;
	}
}
