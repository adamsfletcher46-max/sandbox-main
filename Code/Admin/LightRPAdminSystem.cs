// LightRPAdminSystem.cs

namespace LightRP;

using Sandbox;
using Sandbox.Npcs;
using System;
using System.Linq;
using System.Threading.Tasks;

public static class LightRPAdminSystem
{
	public const int MinimumStaffRank = 3;

	public static async Task<bool> RefreshRank( LightRPData data )
	{
		if ( data == null || string.IsNullOrWhiteSpace( data.SteamId ) )
			return false;

		data.AdminRank = await LightRPAdminApi.LoadRank( data.SteamId );

		return data.AdminRank >= MinimumStaffRank;
	}

	public static bool CanUseStaffTools( LightRPData admin )
	{
		return admin != null
			&& admin.IsRealPlayer
			&& admin.AdminRank >= MinimumStaffRank;
	}

	public static LightRPData FindPlayerData( string steamId )
	{
		if ( string.IsNullOrWhiteSpace( steamId ) )
			return null;

		return Game.ActiveScene
			.GetAllComponents<LightRPData>()
			.FirstOrDefault( x =>
				x.IsRealPlayer &&
				x.SteamId == steamId );
	}

	public static async Task CheckPlayerBanOnJoin( LightRPData player )
	{
		if ( player == null || string.IsNullOrWhiteSpace( player.SteamId ) )
			return;

		var result = await LightRPAdminApi.CheckBan( player.SteamId );

		if ( result == null || !result.success || !result.banned )
			return;

		var message = result.permanent
			? $"You are permanently banned. Reason: {result.reason}"
			: $"You are banned until {result.banned_until}. Reason: {result.reason}";

		Log.Warning(
			$"[LightRP Admin] Blocked banned player {player.PlayerName}: {message}" );

		// Add your disconnect/kick call here depending on your S&Box build.
	}

	[Rpc.Host]
	public static async void GiveMoney(
		string adminSteamId,
		string targetSteamId,
		int amount )
	{
		var admin = FindPlayerData( adminSteamId );
		var target = FindPlayerData( targetSteamId );

		if ( !CanUseStaffTools( admin ) || target == null || amount <= 0 )
			return;

		amount = amount.Clamp( 1, 1000000 );

		var ok = await LightRPAdminApi.AdjustMoney(
			admin.SteamId,
			admin.PlayerName,
			target.SteamId,
			target.PlayerName,
			amount,
			"Admin gave money"
		);

		if ( !ok )
			return;

		target.Money = (target.Money + amount).Clamp( 0, 999999999 );

		await WebAPI.SavePlayer( target );

		Log.Info(
			$"[LightRP Admin] {admin.PlayerName} gave {amount} to {target.PlayerName}" );
	}

	[Rpc.Host]
	public static async void TakeMoney(
		string adminSteamId,
		string targetSteamId,
		int amount )
	{
		var admin = FindPlayerData( adminSteamId );
		var target = FindPlayerData( targetSteamId );

		if ( !CanUseStaffTools( admin ) || target == null || amount <= 0 )
			return;

		amount = amount.Clamp( 1, 1000000 );

		var ok = await LightRPAdminApi.AdjustMoney(
			admin.SteamId,
			admin.PlayerName,
			target.SteamId,
			target.PlayerName,
			-amount,
			"Admin took money"
		);

		if ( !ok )
			return;

		target.Money = Math.Max( 0, target.Money - amount );

		await WebAPI.SavePlayer( target );

		Log.Info(
			$"[LightRP Admin] {admin.PlayerName} took {amount} from {target.PlayerName}" );
	}

	[Rpc.Host]
	public static async void Warn(
		string adminSteamId,
		string targetSteamId,
		string reason )
	{
		var admin = FindPlayerData( adminSteamId );
		var target = FindPlayerData( targetSteamId );

		if ( !CanUseStaffTools( admin ) || target == null )
			return;

		if ( string.IsNullOrWhiteSpace( reason ) )
			reason = "No reason given";

		var ok = await LightRPAdminApi.CreateWarning(
			admin.SteamId,
			admin.PlayerName,
			target.SteamId,
			target.PlayerName,
			reason
		);

		if ( !ok )
			return;

		Log.Info(
			$"[LightRP Admin] {admin.PlayerName} warned {target.PlayerName}: {reason}" );
	}

	[Rpc.Host]
	public static async void Kick(
		string adminSteamId,
		string targetSteamId,
		string reason )
	{
		var admin = FindPlayerData( adminSteamId );
		var target = FindPlayerData( targetSteamId );

		if ( !CanUseStaffTools( admin ) || target == null )
			return;

		if ( target.AdminRank >= admin.AdminRank )
			return;

		if ( string.IsNullOrWhiteSpace( reason ) )
			reason = "No reason given";

		await LightRPAdminApi.LogAction(
			"kick",
			admin.SteamId,
			admin.PlayerName,
			target.SteamId,
			target.PlayerName,
			0,
			reason
		);

		Log.Info(
			$"[LightRP Admin] Kick logged for {target.PlayerName}: {reason}" );

		// Add your disconnect/kick call here depending on your S&Box build.
	}

	[Rpc.Host]
	public static async void Ban(
		string adminSteamId,
		string targetSteamId,
		int minutes,
		string reason )
	{
		var admin = FindPlayerData( adminSteamId );
		var target = FindPlayerData( targetSteamId );

		if ( !CanUseStaffTools( admin ) || target == null )
			return;

		if ( target.AdminRank >= admin.AdminRank )
			return;

		minutes = minutes.Clamp( 0, 525600 );

		if ( string.IsNullOrWhiteSpace( reason ) )
			reason = "No reason given";

		var ok = await LightRPAdminApi.ApplyBan(
			admin.SteamId,
			admin.PlayerName,
			target.SteamId,
			target.PlayerName,
			minutes,
			reason
		);

		if ( !ok )
			return;

		Log.Info(
			$"[LightRP Admin] {admin.PlayerName} banned {target.PlayerName}" );

		// Add your disconnect/kick call here depending on your S&Box build.
	}

	[Rpc.Host]
	public static async void TeleportToPlayer(
		string adminSteamId,
		string targetSteamId )
	{
		var admin = FindPlayerData( adminSteamId );
		var target = FindPlayerData( targetSteamId );

		if ( !CanUseStaffTools( admin ) || target == null )
			return;

		admin.GameObject.WorldPosition =
			target.GameObject.WorldPosition + Vector3.Up * 10f;

		await LightRPAdminApi.LogAction(
			"goto",
			admin.SteamId,
			admin.PlayerName,
			target.SteamId,
			target.PlayerName,
			0,
			"Teleported to player"
		);
	}

	[Rpc.Host]
	public static async void BringPlayer(
		string adminSteamId,
		string targetSteamId )
	{
		var admin = FindPlayerData( adminSteamId );
		var target = FindPlayerData( targetSteamId );

		if ( !CanUseStaffTools( admin ) || target == null )
			return;

		target.GameObject.WorldPosition =
			admin.GameObject.WorldPosition +
			admin.GameObject.WorldRotation.Forward * 80f +
			Vector3.Up * 10f;

		await LightRPAdminApi.LogAction(
			"bring",
			admin.SteamId,
			admin.PlayerName,
			target.SteamId,
			target.PlayerName,
			0,
			"Brought player"
		);
	}

	public static async void ReportPlayer(
		string reporterSteamId,
		string reporterName,
		string targetSteamId,
		string targetName,
		string reason )
	{
		if ( string.IsNullOrWhiteSpace( reporterSteamId ) )
			return;

		if ( string.IsNullOrWhiteSpace( targetSteamId ) )
			return;

		if ( string.IsNullOrWhiteSpace( reason ) )
			reason = "No reason given";

		var ok = await LightRPAdminApi.CreateReport(
			reporterSteamId,
			reporterName,
			targetSteamId,
			targetName,
			reason
		);

		if ( !ok )
			return;

		Log.Info(
			$"[LightRP Report] {reporterName} reported {targetName}: {reason}" );
	}
}
