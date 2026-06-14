using Sandbox;
using Sandbox.Npcs;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;

namespace LightRP;

/// <summary>
/// Add this component once to your main scene on a server-side object.
/// It polls the website admin panel for pending live actions and applies them to online players.
/// </summary>
public sealed class LightRPAdminLiveSync : Component
{
	[Property] public string BaseUrl { get; set; } = "https://lightrp.co.uk/admin/api/";
	[Property] public string ServerKey { get; set; } = "CHANGE_THIS_SERVER_SYNC_KEY";
	[Property] public float PollInterval { get; set; } = 3f;
	[Property] public bool EnableDebugLogs { get; set; } = true;

	TimeSince TimeSincePoll;
	bool IsPolling;

	protected override void OnStart()
	{
		TimeSincePoll = PollInterval;

		if ( Networking.IsHost )
			Log.Info( "[LightRP Admin Live] Sync component started on host." );
	}

	protected override void OnUpdate()
	{
		if ( !Networking.IsHost )
			return;

		if ( IsPolling )
			return;

		if ( TimeSincePoll < PollInterval )
			return;

		TimeSincePoll = 0;
		_ = PollAsync();
	}

	async Task PollAsync()
	{
		IsPolling = true;

		try
		{
			if ( string.IsNullOrWhiteSpace( ServerKey ) || ServerKey == "CHANGE_THIS_SERVER_SYNC_KEY" )
			{
				Log.Warning( "[LightRP Admin Live] ServerKey has not been configured." );
				return;
			}

			var url = BuildUrl( "server_actions_pull.php" ) + "?server_key=" + Uri.EscapeDataString( ServerKey );
			var json = await Http.RequestStringAsync( url );

			var response = JsonSerializer.Deserialize<LiveActionResponse>( json, new JsonSerializerOptions
			{
				PropertyNameCaseInsensitive = true
			} );

			if ( response == null || !response.success )
			{
				if ( EnableDebugLogs )
					Log.Warning( "[LightRP Admin Live] Pull failed: " + json );

				return;
			}

			if ( response.actions == null || response.actions.Count == 0 )
				return;

			foreach ( var action in response.actions )
			{
				var result = ApplyAction( action );
				await MarkCompleteAsync( action.id, result );
			}
		}
		catch ( Exception e )
		{
			Log.Warning( "[LightRP Admin Live] Poll error: " + e.Message );
		}
		finally
		{
			IsPolling = false;
		}
	}

	string ApplyAction( LiveAction action )
	{
		if ( action == null )
			return "null_action";

		if ( EnableDebugLogs )
			Log.Info( $"[LightRP Admin Live] Applying #{action.id} {action.action_type} target={action.target_steam_id}" );

		return action.action_type switch
		{
			"sync_player" => ApplySyncPlayer( action ),
			"notify_player" => ApplyNotifyPlayer( action ),
			"kick_player" => ApplyKickPlayer( action ),
			"announce" => ApplyAnnouncement( action ),
			_ => "unknown_action_" + action.action_type
		};
	}

	string ApplySyncPlayer( LiveAction action )
	{
		var steamId = action.target_steam_id;

		if ( string.IsNullOrWhiteSpace( steamId ) )
			steamId = PayloadString( action, "steam_id" );

		var data = FindPlayerData( steamId );

		if ( data == null )
			return "player_not_online";

		var playerName = PayloadString( action, "player_name" );
		var job = PayloadString( action, "job" );

		if ( !string.IsNullOrWhiteSpace( playerName ) )
			data.PlayerName = playerName;

		if ( !string.IsNullOrWhiteSpace( job ) )
			data.Job = job;

		data.Money = PayloadInt( action, "money", data.Money ).Clamp( 0, 999999999 );
		data.BankMoney = PayloadInt( action, "bank_money", data.BankMoney ).Clamp( 0, 999999999 );
		data.AdminRank = PayloadInt( action, "admin_rank", data.AdminRank ).Clamp( 1, 7 );

		return $"synced_{data.PlayerName}";
	}

	string ApplyNotifyPlayer( LiveAction action )
	{
		var title = PayloadString( action, "title" );
		var message = PayloadString( action, "message" );

		if ( string.IsNullOrWhiteSpace( title ) )
			title = "Admin";

		if ( string.IsNullOrWhiteSpace( message ) )
			message = "You have received an admin notice.";

		SendPrivateAdminNotice( action.target_steam_id, title, message );
		return "notice_sent";
	}

	string ApplyKickPlayer( LiveAction action )
	{
		var reason = PayloadString( action, "reason" );

		if ( string.IsNullOrWhiteSpace( reason ) )
			reason = "No reason given";

		// S&Box disconnect APIs vary between builds. This at least notifies the player live.
		// If your build exposes Connection.Kick/Close, add it here after finding the matching Connection.
		SendPrivateAdminNotice( action.target_steam_id, "Kicked", reason );
		Log.Warning( $"[LightRP Admin Live] Kick requested for {action.target_steam_id}: {reason}" );

		return "kick_notice_sent_disconnect_todo";
	}

	string ApplyAnnouncement( LiveAction action )
	{
		var adminName = PayloadString( action, "admin_name" );
		var message = PayloadString( action, "message" );

		if ( string.IsNullOrWhiteSpace( adminName ) )
			adminName = "Admin";

		if ( string.IsNullOrWhiteSpace( message ) )
			return "empty_announcement";

		BroadcastAnnouncement( adminName, message );
		return "announcement_sent";
	}

	async Task MarkCompleteAsync( int id, string result )
	{
		try
		{
			var url = BuildUrl( "server_actions_complete.php" )
				+ "?server_key=" + Uri.EscapeDataString( ServerKey )
				+ "&id=" + id
				+ "&result=" + Uri.EscapeDataString( result ?? "processed" );

			await Http.RequestStringAsync( url );
		}
		catch ( Exception e )
		{
			Log.Warning( $"[LightRP Admin Live] Could not mark action #{id} complete: {e.Message}" );
		}
	}

	string BuildUrl( string file )
	{
		var baseUrl = string.IsNullOrWhiteSpace( BaseUrl )
			? "https://lightrp.co.uk/admin/api/"
			: BaseUrl.Trim();

		if ( !baseUrl.EndsWith( "/" ) )
			baseUrl += "/";

		return baseUrl + file;
	}

	LightRPData FindPlayerData( string steamId )
	{
		if ( string.IsNullOrWhiteSpace( steamId ) )
			return null;

		return Scene.GetAllComponents<LightRPData>()
			.FirstOrDefault( x => x.IsRealPlayer && x.SteamId == steamId );
	}

	string PayloadString( LiveAction action, string key )
	{
		if ( action == null )
			return "";

		if ( action.payload.ValueKind != JsonValueKind.Object )
			return "";

		if ( !action.payload.TryGetProperty( key, out var value ) )
			return "";

		return value.ValueKind switch
		{
			JsonValueKind.String => value.GetString() ?? "",
			JsonValueKind.Number => value.ToString(),
			JsonValueKind.True => "true",
			JsonValueKind.False => "false",
			_ => ""
		};
	}

	int PayloadInt( LiveAction action, string key, int fallback )
	{
		if ( action == null )
			return fallback;

		if ( action.payload.ValueKind != JsonValueKind.Object )
			return fallback;

		if ( !action.payload.TryGetProperty( key, out var value ) )
			return fallback;

		if ( value.ValueKind == JsonValueKind.Number && value.TryGetInt32( out var number ) )
			return number;

		if ( value.ValueKind == JsonValueKind.String && int.TryParse( value.GetString(), out var parsed ) )
			return parsed;

		return fallback;
	}

	[Rpc.Broadcast]
	void SendPrivateAdminNotice( string targetSteamId, string title, string message )
	{
		if ( Connection.Local?.SteamId.ToString() != targetSteamId )
			return;

		LightRPChatbox.AddCoinflipMessage( title, message );
	}

	[Rpc.Broadcast]
	void BroadcastAnnouncement( string adminName, string message )
	{
		LightRPAnnouncement.SendAnnouncementToEveryone( adminName, message );
	}

	class LiveActionResponse
	{
		public bool success { get; set; }
		public List<LiveAction> actions { get; set; } = new();
	}

	class LiveAction
	{
		public int id { get; set; }
		public string action_type { get; set; } = "";
		public string target_steam_id { get; set; } = "";
		public string target_name { get; set; } = "";
		public JsonElement payload { get; set; }
		public string created_at { get; set; } = "";
	}
}
