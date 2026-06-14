namespace LightRP;

using Sandbox;
using Sandbox.Npcs;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

public static class LightRPChat
{
	private const float LocalChatRange = 500f;
	private const int CoinflipExpireSeconds = 20;
	private const int CoinflipCooldownSeconds = 120;

	static bool CoinflipActive;
	static int CoinflipId;
	static string CoinflipHostSteamId = "";
	static string CoinflipHostName = "";
	static int CoinflipAmount;

	static readonly Dictionary<string, DateTime> CoinflipCooldowns = new();

	[Rpc.Broadcast]
	public static void ReceiveChatMessage( string senderSteamId, string senderName, string text, bool isOOC, Vector3 senderPosition )
	{
		if ( isOOC )
		{
			LightRPChatbox.AddMessage( senderName, text, true, senderSteamId );
			return;
		}

		var localSteamId = Connection.Local.SteamId.ToString();

		var localData = Game.ActiveScene.GetAllComponents<LightRPData>()
			.FirstOrDefault( x => x.IsRealPlayer && x.SteamId == localSteamId );

		if ( localData == null )
			return;

		var distance = localData.GameObject.WorldPosition.Distance( senderPosition );

		if ( distance <= LocalChatRange )
		{
			LightRPChatbox.AddMessage( senderName, text, false, senderSteamId );
		}
	}

	[Rpc.Broadcast]
	public static void ReceiveStaffChatMessage( string senderSteamId, string senderName, string text )
	{
		var localSteamId = Connection.Local?.SteamId.ToString() ?? "";

		var localData = Game.ActiveScene.GetAllComponents<LightRPData>()
			.FirstOrDefault( x => x.IsRealPlayer && x.SteamId == localSteamId );

		if ( localData == null || localData.AdminRank < 3 )
			return;

		LightRPChatbox.AddStaffMessage( senderName, text, senderSteamId );
	}

	[Rpc.Host]
	public static void TrySpawnPrinter( string steamId, int printerId, Vector3 eyePosition, Rotation eyeRotation )
	{
		var data = FindData( steamId );

		if ( data == null )
			return;

		if ( data.AdminRank < 3 )
		{
			ReceivePrivateCoinflipMessage( steamId, "You are not allowed to use this command." );
			return;
		}

		printerId = printerId.Clamp( 1, 5 );

		var printer = LightRPMoneyPrinter.SpawnPrinter(
			$"MoneyPrinter_{printerId}",
			eyePosition,
			eyeRotation
		);

		if ( printer == null )
		{
			ReceivePrivateCoinflipMessage( steamId, $"Could not spawn MoneyPrinter_{printerId}." );
			return;
		}

		ReceivePrivateCoinflipMessage( steamId, $"Spawned MoneyPrinter_{printerId}." );
	}

	[Rpc.Broadcast]
	public static void ReceiveCoinflipMessage( string text )
	{
		LightRPChatbox.AddCoinflipMessage( "Coinflip", text );
	}

	[Rpc.Broadcast]
	public static void ReceivePrivateCoinflipMessage( string targetSteamId, string text )
	{
		if ( Connection.Local?.SteamId.ToString() != targetSteamId )
			return;

		LightRPChatbox.AddCoinflipMessage( "Coinflip", text );
	}

	[Rpc.Host]
	public static async void TryStartCoinflip( string steamId, string playerName, int amount )
	{
		if ( amount <= 0 )
		{
			ReceivePrivateCoinflipMessage( steamId, "Usage: /coinflip 5000" );
			return;
		}

		if ( CoinflipActive )
		{
			ReceivePrivateCoinflipMessage( steamId, $"{CoinflipHostName} is already hosting a coinflip." );
			return;
		}

		if ( CoinflipCooldowns.TryGetValue( steamId, out var cooldownEnd ) )
		{
			var remaining = (int)Math.Ceiling( (cooldownEnd - DateTime.UtcNow).TotalSeconds );

			if ( remaining > 0 )
			{
				ReceivePrivateCoinflipMessage( steamId, $"You must wait {remaining}s before hosting another coinflip." );
				return;
			}
		}

		var data = FindData( steamId );

		if ( data == null )
		{
			ReceivePrivateCoinflipMessage( steamId, "Your player data could not be found." );
			return;
		}

		if ( data.Money < amount )
		{
			ReceivePrivateCoinflipMessage( steamId, $"You need ${amount:n0} to host that coinflip." );
			return;
		}

		CoinflipId++;
		var thisCoinflipId = CoinflipId;

		CoinflipActive = true;
		CoinflipHostSteamId = steamId;
		CoinflipHostName = playerName;
		CoinflipAmount = amount;

		CoinflipCooldowns[steamId] = DateTime.UtcNow.AddSeconds( CoinflipCooldownSeconds );

		ReceiveCoinflipMessage( $"{playerName} is hosting a coinflip for ${amount:n0}. Type /coinflip accept to join." );

		await Task.Delay( CoinflipExpireSeconds * 1000 );

		if ( !CoinflipActive )
			return;

		if ( CoinflipId != thisCoinflipId )
			return;

		ReceiveCoinflipMessage( $"{CoinflipHostName}'s coinflip for ${CoinflipAmount} has expired." );

		ClearCoinflip();
	}

	[Rpc.Host]
	public static void AcceptCoinflip( string steamId, string playerName )
	{
		if ( !CoinflipActive )
		{
			ReceivePrivateCoinflipMessage( steamId, "There is no active coinflip to accept." );
			return;
		}

		if ( steamId == CoinflipHostSteamId )
		{
			ReceivePrivateCoinflipMessage( steamId, "You cannot accept your own coinflip." );
			return;
		}

		var host = FindData( CoinflipHostSteamId );
		var challenger = FindData( steamId );

		if ( host == null )
		{
			ReceiveCoinflipMessage( "The coinflip was cancelled because the host could not be found." );
			ClearCoinflip();
			return;
		}

		if ( challenger == null )
		{
			ReceivePrivateCoinflipMessage( steamId, "Your player data could not be found." );
			return;
		}

		if ( host.Money < CoinflipAmount )
		{
			ReceiveCoinflipMessage( $"{CoinflipHostName}'s coinflip was cancelled because they no longer have ${CoinflipAmount}." );
			ClearCoinflip();
			return;
		}

		if ( challenger.Money < CoinflipAmount )
		{
			ReceivePrivateCoinflipMessage( steamId, $"You need ${CoinflipAmount} to accept this coinflip." );
			return;
		}

		var amount = CoinflipAmount;
		var hostName = CoinflipHostName;
		var hostSteamId = CoinflipHostSteamId;
		var challengerName = playerName;

		ClearCoinflip();

		host.Money -= amount;
		challenger.Money -= amount;

		var hostWon = Random.Shared.Next( 0, 2 ) == 0;
		var side = hostWon ? "heads" : "tails";

		if ( hostWon )
		{
			var payout = amount * 2;

			host.Money += payout;
			ReceiveCoinflipMessage( $"{hostName} won the coinflip against {challengerName}! It landed on {side}. They won {payout:n0}." );

			_ = WebAPI.SaveGamblingResult( host, "coinflip", amount, payout, 0, payout - amount );
			_ = WebAPI.SaveGamblingResult( challenger, "coinflip", amount, 0, amount, -amount );
		}
		else
		{
			var payout = amount * 2;

			challenger.Money += payout;
			ReceiveCoinflipMessage( $"{challengerName} won the coinflip against {hostName}! It landed on {side}. They won {payout:n0}." );

			_ = WebAPI.SaveGamblingResult( challenger, "coinflip", amount, payout, 0, payout - amount );
			_ = WebAPI.SaveGamblingResult( host, "coinflip", amount, 0, amount, -amount );
		}

		_ = WebAPI.SavePlayer( host );
		_ = WebAPI.SavePlayer( challenger );
	}

	[Rpc.Host]
	public static void TrySendAnnouncement(
	string adminSteamId,
	string adminName,
	string announcementMessage
)
	{
		var data = FindData( adminSteamId );

		if ( data == null )
			return;

		if ( data.AdminRank < 3 )
		{
			ReceivePrivateCoinflipMessage(
				adminSteamId,
				"You are not allowed to use this command."
			);

			return;
		}

		LightRPAnnouncement.SendAnnouncementToEveryone(
			adminName,
			announcementMessage
		);
	}

	[Rpc.Host]
	public static void TryDropMoney( string steamId, string playerName, int amount )
	{
		if ( amount <= 0 )
		{
			ReceivePrivateCoinflipMessage( steamId, "Usage: /dropmoney 5000" );
			return;
		}

		amount = amount.Clamp( 1, 1000000 );

		var data = FindData( steamId );

		if ( data == null )
		{
			ReceivePrivateCoinflipMessage( steamId, "Your player data could not be found." );
			return;
		}

		if ( data.Money < amount )
		{
			ReceivePrivateCoinflipMessage( steamId, $"You need ${amount:n0} to drop that much money." );
			return;
		}

		var player = Game.ActiveScene.GetAllComponents<Player>()
			.FirstOrDefault( x => x.SteamId.ToString() == steamId );

		var dropPosition = data.GameObject.IsValid()
			? data.GameObject.Transform.Position + Vector3.Up * 8f
			: Vector3.Zero;

		var dropRotation = Rotation.Identity;

		if ( player != null )
		{
			GetMoneyDropPlacement( player, out dropPosition, out dropRotation );
		}

		data.Money -= amount;
		_ = WebAPI.SavePlayer( data );

		var drop = LightRPMoneyDrop.Spawn( amount, dropPosition, dropRotation, steamId, playerName );

		if ( drop == null )
		{
			data.Money += amount;
			_ = WebAPI.SavePlayer( data );
			ReceivePrivateCoinflipMessage( steamId, "Could not drop money." );
			return;
		}

		ReceivePrivateCoinflipMessage( steamId, $"You dropped ${amount:n0}." );
	}

	static void GetMoneyDropPlacement( Player player, out Vector3 position, out Rotation rotation )
	{
		var forward = player.EyeTransform.Rotation.Forward;
		var start = player.EyeTransform.Position;
		var end = start + forward * 185f;

		rotation = Rotation.FromYaw( player.Transform.Rotation.Yaw() );

		var forwardTrace = Game.ActiveScene.Trace.Ray( start, end )
			.IgnoreGameObjectHierarchy( player.GameObject )
			.Run();

		if ( forwardTrace.Hit )
		{
			// If we hit a mostly-flat surface, place directly on top of it.
			if ( forwardTrace.Normal.z >= 0.45f )
			{
				position = forwardTrace.HitPosition + forwardTrace.Normal * 3f;
				return;
			}

			// If the player is looking at a wall/counter side, step slightly back from the wall
			// and ray down so money lands on the counter/floor instead of inside the wall.
			var wallBase = forwardTrace.HitPosition - forward * 16f;
			var downStart = wallBase + Vector3.Up * 80f;
			var downEnd = wallBase + Vector3.Down * 140f;

			var downTraceFromWall = Game.ActiveScene.Trace.Ray( downStart, downEnd )
				.IgnoreGameObjectHierarchy( player.GameObject )
				.Run();

			if ( downTraceFromWall.Hit && downTraceFromWall.Normal.z >= 0.45f )
			{
				position = downTraceFromWall.HitPosition + downTraceFromWall.Normal * 3f;
				return;
			}
		}

		// Default: place in front of the player and snap down to the floor/counter if possible.
		var basePoint = player.Transform.Position + forward.WithZ( 0f ).Normal * 95f;
		var fallbackDownStart = basePoint + Vector3.Up * 70f;
		var fallbackDownEnd = basePoint + Vector3.Down * 170f;

		var fallbackTrace = Game.ActiveScene.Trace.Ray( fallbackDownStart, fallbackDownEnd )
			.IgnoreGameObjectHierarchy( player.GameObject )
			.Run();

		if ( fallbackTrace.Hit )
		{
			position = fallbackTrace.HitPosition + fallbackTrace.Normal * 3f;
			return;
		}

		position = basePoint + Vector3.Up * 8f;
	}

	static void ClearCoinflip()
	{
		CoinflipActive = false;
		CoinflipHostSteamId = "";
		CoinflipHostName = "";
		CoinflipAmount = 0;
	}

	static LightRPData FindData( string steamId )
	{
		return Game.ActiveScene.GetAllComponents<LightRPData>()
			.FirstOrDefault( x => x.IsRealPlayer && x.SteamId == steamId );
	}
}
