using Sandbox;
using Sandbox.Npcs;
using System;
using System.Collections.Generic;
using System.Linq;

namespace LightRP;

public sealed partial class LightRPRoulette : Sandbox.Component
{
	public static LightRPRoulette Instance { get; private set; }
	static readonly int[] Numbers =
	{
		0,32,15,19,4,21,2,25,17,34,6,
		27,13,36,11,30,8,23,10,5,24,
		16,33,1,20,14,31,9,22,18,29,
		7,28,12,35,3,26
	};

	const float BettingSeconds = 30.0f;
	const float SpinSeconds = 6.5f;
	const float SpinStartDelay = 0.15f;
	const float ResultSeconds = 3.0f;

	static readonly Dictionary<string, Dictionary<string, int>> PlayerBets = new();

	float RoundTimer = BettingSeconds;
	float SpinTimer;
	float SpinDelayTimer;
	float ResultTimer;
	float BroadcastTimer;

	bool IsResultShowing;
	int CurrentSeed;
	int CurrentTargetIndex = 135;

	public static bool IsBusy { get; private set; }
	public static string StatusText { get; private set; } = "Place your chips. Roulette spins every 30 seconds.";
	public static List<int> WheelNumbers { get; private set; } = BuildWheel( 1, -1, 135 );
	public static int WinningNumber { get; private set; } = -1;
	public static float WheelOffset { get; private set; } = 4;
	public static bool WheelAnimate { get; private set; }
	public static float RoundTimeLeft { get; private set; } = BettingSeconds;
	public static int WheelSeed { get; private set; } = 1;
	public static List<int> LastNumbers { get; private set; } = new();
	protected override void OnStart()
	{
		Instance = this;

		if ( Networking.IsHost )
		{
			CurrentSeed = Random.Shared.Next( 100000, 999999 );
			WheelSeed = CurrentSeed;
			WheelNumbers = BuildWheel( CurrentSeed, -1, CurrentTargetIndex );
			BroadcastAll();
		}
	}

	protected override void OnUpdate()
	{
		if ( !Networking.IsHost )
			return;

		BroadcastTimer -= Time.Delta;

		if ( IsBusy )
		{
			UpdateSpin();

			if ( BroadcastTimer <= 0.0f )
			{
				BroadcastTimer = 0.20f;
				BroadcastAll();
			}

			return;
		}

		if ( IsResultShowing )
		{
			ResultTimer -= Time.Delta;

			if ( ResultTimer <= 0.0f )
			{
				IsResultShowing = false;
				StatusText = "Place your chips. Roulette spins every 30 seconds.";
				BroadcastAll();
			}

			return;
		}

		RoundTimer -= Time.Delta;

		if ( RoundTimer < 0.0f )
			RoundTimer = 0.0f;

		RoundTimeLeft = RoundTimer;

		if ( BroadcastTimer <= 0.0f )
		{
			BroadcastTimer = 0.20f;
			BroadcastAll();
		}

		if ( RoundTimer <= 0.0f )
			StartSpin();
	}

	void UpdateSpin()
	{
		if ( SpinDelayTimer > 0.0f )
		{
			SpinDelayTimer -= Time.Delta;

			if ( SpinDelayTimer <= 0.0f )
			{
				WheelAnimate = true;
				WheelOffset = CurrentTargetIndex;
				BroadcastAll();
			}
		}

		SpinTimer -= Time.Delta;

		if ( SpinTimer <= 0.0f )
			FinishSpin();
	}

	void StartSpin()
	{
		if ( IsBusy )
			return;

		var result = Numbers[Random.Shared.Next( Numbers.Length )];

		CurrentSeed = Random.Shared.Next( 100000, 999999 );
		CurrentTargetIndex = 135;

		WheelSeed = CurrentSeed;
		WheelNumbers = BuildWheel( CurrentSeed, result, CurrentTargetIndex );

		WinningNumber = -1;
		WheelOffset = 4;
		WheelAnimate = false;
		RoundTimeLeft = 0.0f;

		IsBusy = true;
		IsResultShowing = false;
		StatusText = "Roulette spinning...";

		SpinDelayTimer = SpinStartDelay;
		SpinTimer = SpinSeconds;

		BroadcastAll();
	}

	void FinishSpin()
	{
		var result = WheelNumbers[Math.Clamp( CurrentTargetIndex, 0, WheelNumbers.Count - 1 )];

		WinningNumber = result;
		LastNumbers.Insert( 0, result );

		while ( LastNumbers.Count > 10 )
			LastNumbers.RemoveAt( LastNumbers.Count - 1 );
		WheelAnimate = false;
		WheelOffset = CurrentTargetIndex;

		PayEveryone( result );

		PlayerBets.Clear();

		IsBusy = false;
		IsResultShowing = true;
		ResultTimer = ResultSeconds;

		RoundTimer = BettingSeconds;
		RoundTimeLeft = BettingSeconds;

		BroadcastAll();
	}

	public void PlaceBet( string steamId, string key, int amount )
	{
		if ( !Networking.IsHost )
		{
			LightRPRouletteRpc.RequestPlaceBet( $"{steamId}|{key}|{amount}" );
			return;
		}

		if ( IsBusy || IsResultShowing )
			return;

		if ( string.IsNullOrWhiteSpace( steamId ) || string.IsNullOrWhiteSpace( key ) )
			return;

		amount = ValidateChip( amount );

		if ( !PlayerBets.TryGetValue( steamId, out var bets ) )
		{
			bets = new Dictionary<string, int>();
			PlayerBets[steamId] = bets;
		}

		if ( bets.ContainsKey( key ) )
			bets.Remove( key );
		else
			bets[key] = amount;
	}

	public void ClearBets( string steamId )
	{
		if ( !Networking.IsHost )
		{
			LightRPRouletteRpc.RequestClearBets( steamId ?? "" );
			return;
		}

		if ( IsBusy || IsResultShowing )
			return;

		if ( string.IsNullOrWhiteSpace( steamId ) )
			return;

		if ( PlayerBets.TryGetValue( steamId, out var bets ) )
			bets.Clear();
	}

	void PayEveryone( int result )
	{
		var hadBets = false;
		var winners = 0;

		foreach ( var entry in PlayerBets.ToList() )
		{
			var steamId = entry.Key;
			var bets = entry.Value;

			if ( bets == null || bets.Count <= 0 )
				continue;

			var data = FindData( steamId );
			if ( data == null )
				continue;

			var totalBet = bets.Values.Sum();

			if ( totalBet <= 0 )
				continue;

			hadBets = true;

			if ( data.Money < totalBet )
				continue;

			data.Money -= totalBet;

			var winnings = CalculateWinnings( result, bets );

			if ( winnings > 0 )
			{
				data.Money += winnings;
				winners++;
			}

			_ = WebAPI.SavePlayer( data );

			var net = winnings - totalBet;
			var lost = Math.Max( 0, totalBet - winnings );

			_ = WebAPI.SaveGamblingResult( data, "roulette", totalBet, winnings, lost, net );
		}

		if ( !hadBets )
			StatusText = $"Winning number: {result}. No bets placed.";
		else if ( winners > 0 )
			StatusText = $"Winning number: {result}. {winners} player(s) won.";
		else
			StatusText = $"Winning number: {result}. No winners this round.";
	}

	int CalculateWinnings( int result, Dictionary<string, int> bets )
	{
		var total = 0;

		foreach ( var bet in bets )
		{
			if ( bet.Key == result.ToString() )
				total += bet.Value * 36;

			if ( bet.Key == "red" && IsRed( result ) )
				total += bet.Value * 2;

			if ( bet.Key == "black" && IsBlack( result ) )
				total += bet.Value * 2;

			if ( bet.Key == "even" && result != 0 && result % 2 == 0 )
				total += bet.Value * 2;

			if ( bet.Key == "odd" && result % 2 == 1 )
				total += bet.Value * 2;
		}

		return total;
	}

	void BroadcastAll()
	{
		LightRPRouletteRpc.ReceiveState( PackState(
			StatusText,
			IsBusy,
			WinningNumber,
			WheelOffset,
			WheelAnimate,
			RoundTimeLeft,
			WheelSeed,
			CurrentTargetIndex,
			LastNumbers
		) );
	}


	static int ValidateChip( int amount )
	{
		return amount switch
		{
			100 => 100,
			500 => 500,
			1000 => 1000,
			2500 => 2500,
			5000 => 5000,
			_ => 100
		};
	}


	static string PackState( string status, bool busy, int winner, float offset, bool animate, float timeLeft, int seed, int targetIndex, List<int> lastNumbers )
	{
		return string.Join( "~", new[]
		{
			EncodeStatePart( status ),
			busy ? "1" : "0",
			winner.ToString(),
			offset.ToString( System.Globalization.CultureInfo.InvariantCulture ),
			animate ? "1" : "0",
			timeLeft.ToString( System.Globalization.CultureInfo.InvariantCulture ),
			seed.ToString(),
			targetIndex.ToString(),
			string.Join( ",", lastNumbers ?? new() )
		} );
	}

	public static void ApplyPackedState( string packedState )
	{
		var parts = (packedState ?? "").Split( '~', StringSplitOptions.None );

		if ( parts.Length < 9 )
			return;

		LightRPRoulette.StatusText = DecodeStatePart( parts[0] );
		LightRPRoulette.IsBusy = parts[1] == "1";
		LightRPRoulette.WinningNumber = ToStateInt( parts[2] );
		LightRPRoulette.WheelOffset = ToStateFloat( parts[3] );
		LightRPRoulette.WheelAnimate = parts[4] == "1";
		LightRPRoulette.RoundTimeLeft = ToStateFloat( parts[5] );
		LightRPRoulette.WheelSeed = ToStateInt( parts[6] );

		var targetIndex = ToStateInt( parts[7] );

		LightRPRoulette.LastNumbers = UnpackLastNumbers( parts[8] );
		LightRPRoulette.WheelNumbers = BuildWheel( LightRPRoulette.WheelSeed, LightRPRoulette.WinningNumber, targetIndex );

		if ( LightRPRoulette.IsBusy && LightRPRoulette.WinningNumber < 0 )
			LightRPRoulette.WheelNumbers = BuildWheel( LightRPRoulette.WheelSeed, -1, targetIndex );
	}

	static string EncodeStatePart( string value )
	{
		if ( string.IsNullOrEmpty( value ) )
			return "";

		return Convert.ToBase64String( System.Text.Encoding.UTF8.GetBytes( value ) );
	}

	static string DecodeStatePart( string value )
	{
		if ( string.IsNullOrEmpty( value ) )
			return "";

		try
		{
			return System.Text.Encoding.UTF8.GetString( Convert.FromBase64String( value ) );
		}
		catch
		{
			return "";
		}
	}

	static int ToStateInt( string value )
	{
		return int.TryParse( value, out var result ) ? result : 0;
	}

	static float ToStateFloat( string value )
	{
		return float.TryParse( value, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var result ) ? result : 0f;
	}

	static List<int> UnpackLastNumbers( string value )
	{
		var numbers = new List<int>();

		if ( string.IsNullOrWhiteSpace( value ) )
			return numbers;

		foreach ( var part in value.Split( ',', StringSplitOptions.RemoveEmptyEntries ) )
		{
			if ( int.TryParse( part, out var number ) )
				numbers.Add( number );
		}

		return numbers;
	}

	public static List<int> BuildWheel( int seed, int winningNumber, int targetIndex )
	{
		var list = new List<int>();
		var random = new System.Random( seed );

		for ( int i = 0; i < 260; i++ )
			list.Add( Numbers[random.Next( Numbers.Length )] );

		if ( winningNumber >= 0 && targetIndex >= 0 && targetIndex < list.Count )
			list[targetIndex] = winningNumber;

		return list;
	}

	static bool IsRed( int number )
	{
		int[] red =
		{
			1,3,5,7,9,12,14,16,18,
			19,21,23,25,27,30,32,34,36
		};

		return red.Contains( number );
	}

	static bool IsBlack( int number )
	{
		return number != 0 && !IsRed( number );
	}

	LightRPData FindData( string steamId )
	{
		return Scene.GetAllComponents<LightRPData>()
			.FirstOrDefault( x => x.IsRealPlayer && x.SteamId == steamId );
	}
}


public static partial class LightRPRouletteRpc
{
	[Rpc.Host]
	public static void RequestPlaceBet( string packed )
	{
		var parts = (packed ?? "").Split( '|', StringSplitOptions.None );

		if ( parts.Length < 3 )
			return;

		var steamId = parts[0];
		var key = parts[1];

		if ( !int.TryParse( parts[2], out var amount ) )
			amount = 100;

		LightRPRoulette.Instance?.PlaceBet( steamId, key, amount );
	}

	[Rpc.Host]
	public static void RequestClearBets( string steamId )
	{
		LightRPRoulette.Instance?.ClearBets( steamId ?? "" );
	}

	[Rpc.Broadcast]
	public static void ReceiveState( string packedState )
	{
		LightRPRoulette.ApplyPackedState( packedState );
	}
}
