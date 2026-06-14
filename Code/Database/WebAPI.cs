using Sandbox;
using System;
using System.Collections.Generic;
using System.Text.Json;
using System.Threading.Tasks;
using LightRP;

public static class WebAPI
{
	private const string BASE = "https://lightrp.co.uk/";

	public static async Task LoadPlayer( LightRPData data, string steamId )
	{
		if ( data == null || string.IsNullOrWhiteSpace( steamId ) )
			return;

		var url = $"{BASE}load_player.php?steam_id={steamId}";

		Log.Info( $"[LightRP] Loading player from: {url}" );

		try
		{
			var json = await Http.RequestStringAsync( url );

			Log.Info( $"[LightRP] Load response: {json}" );

			var response = JsonSerializer.Deserialize<PlayerResponse>( json );

			if ( response == null || response.player == null )
			{
				Log.Warning( "[LightRP] Load failed: response null" );
				return;
			}

			data.SteamId = response.player.steam_id;
			data.PlayerName = response.player.player_name;
			data.AvatarUrl = response.player.avatar_url;
			data.Job = response.player.job;
			data.Money = response.player.money;
			data.BankMoney = response.player.bank_money;
			data.AdminRank = response.player.admin_rank;
			data.ForumRankName = response.player.forum_rank_name;
			data.ForumRankColor = response.player.forum_rank_color;

			await LoadInventory( data );
			await EnsureEconomyRows( data );

			Log.Info( $"[LightRP] Loaded {data.PlayerName} ({data.Job}, wallet ${data.Money}, bank ${data.BankMoney}, inventory {data.InventoryJson})" );
		}
		catch ( Exception e )
		{
			Log.Error( $"[LightRP] LoadPlayer ERROR: {e}" );
		}
	}

	public static async Task SavePlayer( LightRPData data )
	{
		if ( data == null || string.IsNullOrWhiteSpace( data.SteamId ) )
			return;

		var payload = new Dictionary<string, string>
		{
			{ "steam_id", data.SteamId },
			{ "player_name", data.PlayerName },
			{ "job", data.Job },
			{ "money", data.Money.ToString() },
			{ "bank_money", data.BankMoney.ToString() }
		};

		Log.Info( $"[LightRP] Saving: {data.PlayerName} / {data.Job} / wallet ${data.Money} / bank ${data.BankMoney}" );

		try
		{
			var content = Http.CreateJsonContent( payload );

			var response = await Http.RequestStringAsync(
				BASE + "save_player.php",
				"POST",
				content
			);

			Log.Info( $"[LightRP] Save response: {response}" );
		}
		catch ( Exception e )
		{
			Log.Error( $"[LightRP] SavePlayer ERROR: {e}" );
		}
	}

	public static async Task LoadInventory( LightRPData data )
	{
		if ( data == null || string.IsNullOrWhiteSpace( data.SteamId ) )
			return;

		var url = $"{BASE}load_inventory.php?steam_id={data.SteamId}";

		Log.Info( $"[LightRP] Loading inventory from: {url}" );

		try
		{
			var json = await Http.RequestStringAsync( url );

			Log.Info( $"[LightRP] Inventory load response: {json}" );

			if ( string.IsNullOrWhiteSpace( json ) )
			{
				data.InventoryJson = "[]";
				return;
			}

			json = json.Trim();

			if ( !json.StartsWith( "[" ) )
			{
				Log.Warning( $"[LightRP] Inventory response was not a JSON array: {json}" );
				data.InventoryJson = "[]";
				return;
			}

			data.InventoryJson = json;
		}
		catch ( Exception e )
		{
			Log.Error( $"[LightRP] LoadInventory ERROR: {e}" );
			data.InventoryJson = "[]";
		}
	}

	public static async Task SaveInventory( LightRPData data )
	{
		if ( data == null || string.IsNullOrWhiteSpace( data.SteamId ) )
			return;

		var payload = new Dictionary<string, string>
		{
			{ "steam_id", data.SteamId },
			{ "inventory_json", string.IsNullOrWhiteSpace( data.InventoryJson ) ? "[]" : data.InventoryJson }
		};

		Log.Info( $"[LightRP] Saving inventory for {data.PlayerName}: {data.InventoryJson}" );

		try
		{
			var content = Http.CreateJsonContent( payload );

			var response = await Http.RequestStringAsync(
				BASE + "save_inventory.php",
				"POST",
				content
			);

			Log.Info( $"[LightRP] Save inventory response: {response}" );
		}
		catch ( Exception e )
		{
			Log.Error( $"[LightRP] SaveInventory ERROR: {e}" );
		}
	}

	public static async Task EnsureEconomyRows( LightRPData data )
	{
		if ( data == null || string.IsNullOrWhiteSpace( data.SteamId ) )
			return;

		var payload = new Dictionary<string, string>
		{
			{ "action", "ensure" },
			{ "steam_id", data.SteamId },
			{ "player_name", data.PlayerName ?? "" }
		};

		await PostEconomyStats( payload, "EnsureEconomyRows" );
	}

	public static async Task SavePrinterCollected( LightRPData data, string printerKey, string printerName, int amount )
	{
		if ( data == null || string.IsNullOrWhiteSpace( data.SteamId ) || amount <= 0 )
			return;

		var payload = new Dictionary<string, string>
		{
			{ "action", "printer_collect" },
			{ "steam_id", data.SteamId },
			{ "player_name", data.PlayerName ?? "" },
			{ "printer_key", string.IsNullOrWhiteSpace( printerKey ) ? "all" : printerKey },
			{ "printer_name", string.IsNullOrWhiteSpace( printerName ) ? "Money Printer" : printerName },
			{ "amount", amount.ToString() },
			{ "balance_after", data.Money.ToString() }
		};

		await PostEconomyStats( payload, "SavePrinterCollected" );
	}

	public static async Task SaveGamblingResult( LightRPData data, string game, int betAmount, int wonAmount, int lostAmount, int netAmount )
	{
		if ( data == null || string.IsNullOrWhiteSpace( data.SteamId ) )
			return;

		game = (game ?? "").Trim().ToLowerInvariant();

		if ( string.IsNullOrWhiteSpace( game ) )
			return;

		betAmount = Math.Max( 0, betAmount );
		wonAmount = Math.Max( 0, wonAmount );
		lostAmount = Math.Max( 0, lostAmount );

		if ( betAmount <= 0 && wonAmount <= 0 && lostAmount <= 0 && netAmount == 0 )
			return;

		var payload = new Dictionary<string, string>
		{
			{ "action", "gambling_result" },
			{ "steam_id", data.SteamId },
			{ "player_name", data.PlayerName ?? "" },
			{ "game", game },
			{ "bet_amount", betAmount.ToString() },
			{ "won_amount", wonAmount.ToString() },
			{ "lost_amount", lostAmount.ToString() },
			{ "net_amount", netAmount.ToString() },
			{ "balance_after", data.Money.ToString() }
		};

		await PostEconomyStats( payload, "SaveGamblingResult" );
	}

	private static async Task PostEconomyStats( Dictionary<string, string> payload, string debugName )
	{
		try
		{
			var content = Http.CreateJsonContent( payload );

			var response = await Http.RequestStringAsync(
				BASE + "save_economy_stats.php",
				"POST",
				content
			);

			Log.Info( $"[LightRP] {debugName} response: {response}" );
		}
		catch ( Exception e )
		{
			Log.Error( $"[LightRP] {debugName} ERROR: {e}" );
		}
	}


	private class PlayerResponse
	{
		public bool success { get; set; }
		public bool exists { get; set; }
		public PlayerData player { get; set; }
	}

	private class PlayerData
	{
		public string steam_id { get; set; }
		public string player_name { get; set; }
		public string avatar_url { get; set; }
		public string job { get; set; }
		public int money { get; set; }
		public int bank_money { get; set; }
		public int admin_rank { get; set; }
		public string forum_rank_name { get; set; }
		public string forum_rank_color { get; set; }
	}
}
