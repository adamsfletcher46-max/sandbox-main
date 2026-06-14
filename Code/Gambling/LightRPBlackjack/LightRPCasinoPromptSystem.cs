using Sandbox;
using Sandbox.Npcs;
using System.Collections.Generic;
using System.Linq;

namespace LightRP;

/// <summary>
/// Server-safe casino prompt system.
/// DEBUG VERSION: logs host scanning, player checks, RPC sends and client receives.
/// </summary>
public sealed class LightRPCasinoPromptSystem : Sandbox.Component
{
	public static LightRPCasinoPromptSystem Instance { get; private set; }

	public static bool HasPromptState { get; private set; }
	public static bool IsPromptVisible { get; private set; }
	public static LightRPCasinoGame CurrentGame { get; private set; } = LightRPCasinoGame.Blackjack;
	public static string CurrentPromptText { get; private set; } = "";

	float NextUpdate;
	float NextHostSummaryLog;
	float NextClientStateLog;

	readonly Dictionary<string, string> LastSentStateBySteamId = new();

	protected override void OnStart()
	{
		Instance = this;
		//Log.Info( $"[CASINO DEBUG][SYSTEM] OnStart | host={Networking.IsHost} | gameObject={GameObject.Name} | networkActive={GameObject.Network.Active}" );
	}

	protected override void OnUpdate()
	{
		if ( Instance == null )
			Instance = this;

		if ( !Networking.IsHost )
		{
			if ( RealTime.Now >= NextClientStateLog )
			{
				NextClientStateLog = RealTime.Now + 3f;
				//Log.Info( $"[CASINO DEBUG][SYSTEM][CLIENT] State | has={HasPromptState} | visible={IsPromptVisible} | game={CurrentGame} | text='{CurrentPromptText}'" );
			}

			return;
		}

		if ( RealTime.Now < NextUpdate )
			return;

		NextUpdate = RealTime.Now + 0.15f;
		UpdatePromptsForPlayers();
	}

	public static LightRPCasinoPromptSystem Get()
	{
		if ( Instance != null && Instance.IsValid() )
			return Instance;

		var existing = Game.ActiveScene.GetAllComponents<LightRPCasinoPromptSystem>().FirstOrDefault();

		if ( existing != null && existing.IsValid() )
		{
			Instance = existing;
			return existing;
		}

		return null;
	}

	public static LightRPCasinoPromptSystem GetOrCreate()
	{
		var existing = Get();

		if ( existing != null && existing.IsValid() )
			return existing;

		if ( !Networking.IsHost )
		{
			Log.Warning( "[CASINO DEBUG][SYSTEM] GetOrCreate called on client. Returning null." );
			return null;
		}

		//Log.Info( "[CASINO DEBUG][SYSTEM] Creating LightRP Casino Prompt System on host." );

		var obj = new GameObject( true, "LightRP Casino Prompt System" );
		var system = obj.Components.Create<LightRPCasinoPromptSystem>();
		obj.NetworkSpawn();

		Instance = system;
		return system;
	}

	void UpdatePromptsForPlayers()
	{
		var tables = Scene.GetAllComponents<LightRPCasinoTable>()
			.Where( x => x != null && x.Enabled )
			.ToList();

		var players = Scene.GetAllComponents<Player>()
			.Where( x => x != null )
			.ToList();

		if ( RealTime.Now >= NextHostSummaryLog )
		{
			NextHostSummaryLog = RealTime.Now + 3f;

			//Log.Info( $"[CASINO DEBUG][SYSTEM][HOST] Scan summary | tables={tables.Count} | players={players.Count}" );

			foreach ( var table in tables )
			{
				//Log.Info( $"[CASINO DEBUG][SYSTEM][HOST] Table | name={table.GameObject.Name} | game={table.GameType} | pos={table.Transform.Position} | range={table.UseRange} | prompt='{table.PromptText}'" );
			}

			foreach ( var player in players )
			{
				//Log.Info( $"[CASINO DEBUG][SYSTEM][HOST] Player | steam={player.SteamId} | pos={player.Transform.Position}" );
			}
		}

		if ( tables.Count == 0 )
		{
			if ( RealTime.Now >= NextHostSummaryLog - 2.9f )
				Log.Warning( "[CASINO DEBUG][SYSTEM][HOST] NO casino tables found on host scene. Component may not be on server scene objects." );

			return;
		}

		foreach ( var player in players )
		{
			var steamId = player.SteamId.ToString();

			if ( string.IsNullOrWhiteSpace( steamId ) )
			{
				Log.Warning( "[CASINO DEBUG][SYSTEM][HOST] Player had blank SteamId. Skipping." );
				continue;
			}

			var closest = tables
				.Where( x => x.IsPlayerInRange( player ) )
				.OrderBy( x => x.Transform.Position.Distance( player.Transform.Position ) )
				.FirstOrDefault();

			if ( closest == null )
			{
				SendStateIfChanged( steamId, false, LightRPCasinoGame.Blackjack, "", player.Transform.Position, tables );
				continue;
			}

			SendStateIfChanged( steamId, true, closest.GameType, closest.PromptText, player.Transform.Position, tables );
		}
	}

	void SendStateIfChanged( string steamId, bool visible, LightRPCasinoGame gameType, string promptText, Vector3 playerPos, List<LightRPCasinoTable> tables )
	{
		var state = $"{visible}|{gameType}|{promptText}";

		LastSentStateBySteamId.TryGetValue( steamId, out var previous );

		if ( previous != state )
		{
			var nearest = tables
				.OrderBy( x => x.Transform.Position.Distance( playerPos ) )
				.FirstOrDefault();

			var nearestInfo = nearest == null
				? "nearest=NULL"
				: $"nearest={nearest.GameObject.Name} game={nearest.GameType} dist={nearest.Transform.Position.Distance( playerPos ):0.0} range={nearest.UseRange}";

			//Log.Info( $"[CASINO DEBUG][SYSTEM][HOST] SendPromptState changed | target={steamId} | visible={visible} | game={gameType} | text='{promptText}' | {nearestInfo}" );
			LastSentStateBySteamId[steamId] = state;
		}

		SendPromptState( steamId, visible, gameType, promptText );
	}

	[Rpc.Broadcast]
	void SendPromptState( string targetSteamId, bool visible, LightRPCasinoGame gameType, string promptText )
	{
		var localSteamId = Connection.Local?.SteamId.ToString();

		if ( localSteamId != targetSteamId )
			return;

		var changed =
			HasPromptState != true
			|| IsPromptVisible != visible
			|| CurrentGame != gameType
			|| CurrentPromptText != (promptText ?? "");

		HasPromptState = true;
		IsPromptVisible = visible;
		CurrentGame = gameType;
		CurrentPromptText = promptText ?? "";

		if ( changed )
		{
			//Log.Info( $"[CASINO DEBUG][SYSTEM][CLIENT] Received prompt state | local={localSteamId} | visible={visible} | game={gameType} | text='{CurrentPromptText}'" );
		}
	}

	public static bool IsNearGame( LightRPCasinoGame gameType )
	{
		if ( !HasPromptState )
			return true;

		return IsPromptVisible && CurrentGame == gameType;
	}
}
