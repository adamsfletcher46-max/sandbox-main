// LightRPAdminApi.cs

namespace LightRP;

using Sandbox;
using System;
using System.Collections.Generic;
using System.Text.Json;
using System.Threading.Tasks;

public static class LightRPAdminApi
{
	private const string BaseUrl = "https://lightrp.co.uk/";

	public static async Task<int> LoadRank( string steamId )
	{
		try
		{
			if ( string.IsNullOrWhiteSpace( steamId ) )
				return 1;

			var json = await Http.RequestStringAsync( $"{BaseUrl}admin_get_rank.php?steam_id={steamId}" );
			var response = JsonSerializer.Deserialize<RankResponse>( json );

			if ( response == null || !response.success )
				return 1;

			return response.rank.Clamp( 1, 7 );
		}
		catch ( Exception e )
		{
			Log.Error( $"[LightRP Admin] Rank lookup failed: {e.Message}" );
			return 1;
		}
	}

	public static async Task<bool> AdjustMoney(
		string adminSteamId,
		string adminName,
		string targetSteamId,
		string targetName,
		int amount,
		string reason )
	{
		return await Post( "admin_give_money.php", new Dictionary<string, string>
		{
			{ "admin_steam_id", adminSteamId ?? "" },
			{ "admin_name", adminName ?? "Unknown Admin" },
			{ "target_steam_id", targetSteamId ?? "" },
			{ "target_name", targetName ?? "Unknown Player" },
			{ "amount", amount.ToString() },
			{ "reason", string.IsNullOrWhiteSpace( reason ) ? "Money adjustment" : reason }
		} );
	}

	public static async Task<bool> CreateWarning(
		string adminSteamId,
		string adminName,
		string targetSteamId,
		string targetName,
		string reason )
	{
		return await Post( "admin_warn.php", new Dictionary<string, string>
		{
			{ "admin_steam_id", adminSteamId ?? "" },
			{ "admin_name", adminName ?? "Unknown Admin" },
			{ "target_steam_id", targetSteamId ?? "" },
			{ "target_name", targetName ?? "Unknown Player" },
			{ "reason", string.IsNullOrWhiteSpace( reason ) ? "No reason given" : reason }
		} );
	}

	public static async Task<bool> CreateReport(
		string reporterSteamId,
		string reporterName,
		string targetSteamId,
		string targetName,
		string reason )
	{
		return await Post( "admin_report.php", new Dictionary<string, string>
		{
			{ "reporter_steam_id", reporterSteamId ?? "" },
			{ "reporter_name", reporterName ?? "Unknown Reporter" },
			{ "target_steam_id", targetSteamId ?? "" },
			{ "target_name", targetName ?? "Unknown Player" },
			{ "reason", string.IsNullOrWhiteSpace( reason ) ? "No reason given" : reason }
		} );
	}

	public static async Task<bool> ApplyBan(
		string adminSteamId,
		string adminName,
		string targetSteamId,
		string targetName,
		int minutes,
		string reason )
	{
		return await Post( "admin_ban.php", new Dictionary<string, string>
		{
			{ "admin_steam_id", adminSteamId ?? "" },
			{ "admin_name", adminName ?? "Unknown Admin" },
			{ "target_steam_id", targetSteamId ?? "" },
			{ "target_name", targetName ?? "Unknown Player" },
			{ "minutes", minutes.Clamp( 0, 525600 ).ToString() },
			{ "reason", string.IsNullOrWhiteSpace( reason ) ? "No reason given" : reason }
		} );
	}

	public static async Task<BanCheckResult> CheckBan( string steamId )
	{
		try
		{
			if ( string.IsNullOrWhiteSpace( steamId ) )
				return new BanCheckResult();

			var json = await Http.RequestStringAsync(
				$"{BaseUrl}admin_check_ban.php?steam_id={steamId}" );

			var response = JsonSerializer.Deserialize<BanCheckResult>( json );

			return response ?? new BanCheckResult();
		}
		catch ( Exception e )
		{
			Log.Error( $"[LightRP Admin] Ban check failed: {e.Message}" );
			return new BanCheckResult();
		}
	}

	public static async Task<bool> LogAction(
		string actionType,
		string adminSteamId,
		string adminName,
		string targetSteamId,
		string targetName,
		int amount,
		string reason )
	{
		return await Post( "admin_log_action.php", new Dictionary<string, string>
		{
			{ "action_type", actionType ?? "unknown" },
			{ "admin_steam_id", adminSteamId ?? "" },
			{ "admin_name", adminName ?? "Unknown Admin" },
			{ "target_steam_id", targetSteamId ?? "" },
			{ "target_name", targetName ?? "Unknown Player" },
			{ "amount", amount.ToString() },
			{ "reason", reason ?? "" }
		} );
	}

	private static async Task<bool> Post(
		string endpoint,
		Dictionary<string, string> values )
	{
		try
		{
			var json = await Http.RequestStringAsync(
				BaseUrl + endpoint,
				"POST",
				Http.CreateJsonContent( values ) );

			var response = JsonSerializer.Deserialize<BasicResponse>( json );

			if ( response == null )
				return false;

			return response.success;
		}
		catch ( Exception e )
		{
			Log.Error( $"[LightRP Admin] {endpoint} request failed: {e.Message}" );
			return false;
		}
	}

	private class RankResponse
	{
		public bool success { get; set; }
		public int rank { get; set; }
	}

	private class BasicResponse
	{
		public bool success { get; set; }
		public string error { get; set; }
	}
}

public class BanCheckResult
{
	public bool success { get; set; }
	public bool banned { get; set; }
	public int ban_id { get; set; }
	public string admin_name { get; set; }
	public string reason { get; set; }
	public int minutes { get; set; }
	public bool permanent { get; set; }
	public string banned_until { get; set; }
	public string created_at { get; set; }
}
