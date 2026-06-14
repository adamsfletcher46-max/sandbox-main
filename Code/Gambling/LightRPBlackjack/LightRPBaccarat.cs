using Sandbox;
using Sandbox.Npcs;
using System;
using System.Collections.Generic;
using System.Linq;

namespace LightRP;

public sealed partial class LightRPBaccarat : Sandbox.Component
{
	public static LightRPBaccarat Instance { get; private set; }

	static readonly int[] BetOptions = { 100, 500, 1000, 2500, 5000 };

	static readonly string[] Suits = { "S", "H", "D", "C" };
	static readonly string[] Ranks = { "A", "2", "3", "4", "5", "6", "7", "8", "9", "T", "J", "Q", "K" };

	const float BettingSeconds = 20.0f;
	const float DealDelay = 0.75f;
	const float ResultSeconds = 4.5f;

	static readonly Dictionary<string, BetState> PlayerBets = new();

	public static string StatusText { get; private set; } = "Place your bets. Baccarat starts every 20 seconds.";
	public static List<string> PlayerCards { get; private set; } = new();
	public static List<string> BankerCards { get; private set; } = new();

	public static bool IsBusy { get; private set; }
	public static int PlayerValue { get; private set; }
	public static int BankerValue { get; private set; }

	public static float RoundTimeLeft { get; private set; } = BettingSeconds;
	public static int RoundId { get; private set; }

	public static List<string> LastWinners { get; private set; } = new();

	List<string> Deck = new();

	float Timer = BettingSeconds;
	float DealTimer;
	float ResultTimer;
	float BroadcastTimer;

	int DealStep;
	string PlayerThirdCard;

	enum BaccaratPhase
	{
		Betting,
		Dealing,
		Result
	}

	BaccaratPhase Phase = BaccaratPhase.Betting;

	class BetState
	{
		public string Side = "Player";
		public int Amount;
	}

	protected override void OnStart()
	{
		Instance = this;

		if ( Networking.IsHost )
		{
			OpenBettingRound();
		}
	}

	protected override void OnUpdate()
	{
		if ( !Networking.IsHost )
			return;

		BroadcastTimer -= Time.Delta;

		if ( BroadcastTimer <= 0.0f )
		{
			BroadcastTimer = 0.25f;
			BroadcastState();
		}

		if ( Phase == BaccaratPhase.Betting )
		{
			UpdateBetting();
			return;
		}

		if ( Phase == BaccaratPhase.Dealing )
		{
			UpdateDealing();
			return;
		}

		if ( Phase == BaccaratPhase.Result )
		{
			UpdateResult();
			return;
		}
	}

	void UpdateBetting()
	{
		Timer -= Time.Delta;

		if ( Timer < 0.0f )
			Timer = 0.0f;

		RoundTimeLeft = Timer;

		if ( Timer <= 0.0f )
			StartDealing();
	}

	void UpdateDealing()
	{
		DealTimer -= Time.Delta;

		if ( DealTimer > 0.0f )
			return;

		DealTimer = DealDelay;

		if ( DealStep == 0 )
		{
			StatusText = "Dealing player card...";
			PlayerCards.Add( Draw() );
			UpdateValues();
			DealStep++;
			BroadcastState();
			return;
		}

		if ( DealStep == 1 )
		{
			StatusText = "Dealing banker card...";
			BankerCards.Add( Draw() );
			UpdateValues();
			DealStep++;
			BroadcastState();
			return;
		}

		if ( DealStep == 2 )
		{
			StatusText = "Dealing player card...";
			PlayerCards.Add( Draw() );
			UpdateValues();
			DealStep++;
			BroadcastState();
			return;
		}

		if ( DealStep == 3 )
		{
			StatusText = "Dealing banker card...";
			BankerCards.Add( Draw() );
			UpdateValues();
			DealStep++;
			BroadcastState();
			return;
		}

		if ( DealStep == 4 )
		{
			PlayerThirdCard = null;

			if ( PlayerValue == 8 || PlayerValue == 9 || BankerValue == 8 || BankerValue == 9 )
			{
				FinishRound();
				return;
			}

			if ( PlayerValue <= 5 )
			{
				StatusText = "Player draws...";
				var card = Draw();
				PlayerCards.Add( card );
				PlayerThirdCard = card;
				UpdateValues();
				DealStep++;
				BroadcastState();
				return;
			}

			DealStep++;
			BroadcastState();
			return;
		}

		if ( DealStep == 5 )
		{
			if ( ShouldBankerDraw( BankerValue, PlayerThirdCard ) )
			{
				StatusText = "Banker draws...";
				BankerCards.Add( Draw() );
				UpdateValues();
				DealStep++;
				BroadcastState();
				return;
			}

			FinishRound();
			return;
		}

		FinishRound();
	}

	void UpdateResult()
	{
		ResultTimer -= Time.Delta;

		if ( ResultTimer <= 0.0f )
			OpenBettingRound();
	}

	void OpenBettingRound()
	{
		PlayerCards = new();
		BankerCards = new();

		PlayerValue = 0;
		BankerValue = 0;

		IsBusy = false;
		Phase = BaccaratPhase.Betting;

		Timer = BettingSeconds;
		RoundTimeLeft = BettingSeconds;

		PlayerBets.Clear();

		RoundId++;

		StatusText = "Place your bets. Baccarat starts every 20 seconds.";

		BroadcastState();
	}

	void StartDealing()
	{
		IsBusy = true;
		Phase = BaccaratPhase.Dealing;

		PlayerCards = new();
		BankerCards = new();

		PlayerValue = 0;
		BankerValue = 0;

		Deck = CreateDeck();

		DealStep = 0;
		DealTimer = 0.15f;
		PlayerThirdCard = null;

		RoundTimeLeft = 0.0f;
		StatusText = "Dealing cards...";

		BroadcastState();
	}

	void FinishRound()
	{
		UpdateValues();

		string winner;

		if ( PlayerValue > BankerValue )
			winner = "Player";
		else if ( BankerValue > PlayerValue )
			winner = "Banker";
		else
			winner = "Tie";

		LastWinners.Insert( 0, winner );

		while ( LastWinners.Count > 10 )
			LastWinners.RemoveAt( LastWinners.Count - 1 );

		PayWinners( winner );

		StatusText = $"Player {PlayerValue} / Banker {BankerValue}. {winner} wins.";

		IsBusy = false;
		Phase = BaccaratPhase.Result;
		ResultTimer = ResultSeconds;
		RoundTimeLeft = 0.0f;

		BroadcastState();
	}

	public void PlaceBet( string steamId, string side, int amount )
	{
		if ( !Networking.IsHost )
		{
			LightRPBaccaratRpc.RequestPlaceBet( $"{steamId}|{side}|{amount}" );
			return;
		}

		if ( Phase != BaccaratPhase.Betting || IsBusy )
			return;

		if ( string.IsNullOrWhiteSpace( steamId ) )
			return;

		side = ValidateSide( side );
		amount = ValidateBet( amount );

		if ( PlayerBets.ContainsKey( steamId ) )
			return;

		var data = FindData( steamId );
		if ( data == null )
			return;

		if ( data.Money < amount )
			return;

		data.Money -= amount;

		PlayerBets[steamId] = new BetState
		{
			Side = side,
			Amount = amount
		};

		_ = WebAPI.SavePlayer( data );
	}

	void PayWinners( string winner )
	{
		foreach ( var entry in PlayerBets.ToList() )
		{
			var steamId = entry.Key;
			var bet = entry.Value;

			if ( bet == null )
				continue;

			var data = FindData( steamId );
			if ( data == null )
				continue;

			var payout = 0;

			if ( bet.Side == winner )
			{
				if ( winner == "Player" )
					payout = bet.Amount * 2;

				if ( winner == "Banker" )
					payout = bet.Amount + ((bet.Amount * 95) / 100);

				if ( winner == "Tie" )
					payout = bet.Amount * 9;

				data.Money += payout;
			}
			else if ( winner == "Tie" && bet.Side != "Tie" )
			{
				payout = bet.Amount;
				data.Money += payout;
			}

			_ = WebAPI.SavePlayer( data );

			var net = payout - bet.Amount;
			var lost = Math.Max( 0, bet.Amount - payout );

			_ = WebAPI.SaveGamblingResult( data, "baccarat", bet.Amount, payout, lost, net );
		}
	}

	void UpdateValues()
	{
		PlayerValue = GetHandValue( PlayerCards );
		BankerValue = GetHandValue( BankerCards );
	}

	void BroadcastState()
	{
		SendState(
			StatusText,
			PlayerCards,
			BankerCards,
			PlayerValue,
			BankerValue,
			IsBusy,
			RoundTimeLeft,
			LastWinners,
			RoundId
		);
	}

	void SendState( string status, List<string> player, List<string> banker, int playerValue, int bankerValue, bool busy, float timer, List<string> winners, int roundId )
	{
		LightRPBaccaratRpc.ReceiveState( PackState(
			status,
			player,
			banker,
			playerValue,
			bankerValue,
			busy,
			timer,
			winners,
			roundId
		) );
	}

	static string PackState( string status, List<string> player, List<string> banker, int playerValue, int bankerValue, bool busy, float timer, List<string> winners, int roundId )
	{
		return string.Join( "~", new[]
		{
			EncodeStatePart( status ),
			EncodeStatePart( string.Join( ",", player ?? new() ) ),
			EncodeStatePart( string.Join( ",", banker ?? new() ) ),
			playerValue.ToString(),
			bankerValue.ToString(),
			busy ? "1" : "0",
			timer.ToString( System.Globalization.CultureInfo.InvariantCulture ),
			EncodeStatePart( string.Join( ",", winners ?? new() ) ),
			roundId.ToString()
		} );
	}

	public static void ApplyPackedState( string packedState )
	{
		var parts = (packedState ?? "").Split( '~', StringSplitOptions.None );

		if ( parts.Length < 9 )
			return;

		StatusText = DecodeStatePart( parts[0] );
		PlayerCards = UnpackList( DecodeStatePart( parts[1] ) );
		BankerCards = UnpackList( DecodeStatePart( parts[2] ) );
		PlayerValue = ToStateInt( parts[3] );
		BankerValue = ToStateInt( parts[4] );
		IsBusy = parts[5] == "1";
		RoundTimeLeft = ToStateFloat( parts[6] );
		LastWinners = UnpackList( DecodeStatePart( parts[7] ) );
		LightRPBaccarat.RoundId = ToStateInt( parts[8] );
	}

	static List<string> UnpackList( string packed )
	{
		if ( string.IsNullOrWhiteSpace( packed ) )
			return new();

		return packed.Split( ',', StringSplitOptions.RemoveEmptyEntries ).ToList();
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


	LightRPData FindData( string steamId )
	{
		return Scene.GetAllComponents<LightRPData>()
			.FirstOrDefault( x => x.IsRealPlayer && x.SteamId == steamId );
	}

	static int ValidateBet( int bet )
	{
		if ( BetOptions.Contains( bet ) )
			return bet;

		return 100;
	}

	static string ValidateSide( string side )
	{
		if ( side == "Player" || side == "Banker" || side == "Tie" )
			return side;

		return "Player";
	}

	static bool ShouldBankerDraw( int bankerTotal, string playerThirdCard )
	{
		if ( string.IsNullOrWhiteSpace( playerThirdCard ) )
			return bankerTotal <= 5;

		var third = GetCardValue( playerThirdCard );

		if ( bankerTotal <= 2 ) return true;
		if ( bankerTotal == 3 ) return third != 8;
		if ( bankerTotal == 4 ) return third >= 2 && third <= 7;
		if ( bankerTotal == 5 ) return third >= 4 && third <= 7;
		if ( bankerTotal == 6 ) return third == 6 || third == 7;

		return false;
	}

	static List<string> CreateDeck()
	{
		var deck = new List<string>();

		foreach ( var suit in Suits )
			foreach ( var rank in Ranks )
				deck.Add( (rank + suit).ToUpperInvariant() );

		return deck.OrderBy( _ => Random.Shared.Next() ).ToList();
	}

	string Draw()
	{
		if ( Deck.Count <= 0 )
			Deck = CreateDeck();

		var card = Deck[0];
		Deck.RemoveAt( 0 );

		return card.ToUpperInvariant();
	}

	static int GetHandValue( List<string> cards )
	{
		var total = 0;

		foreach ( var card in cards )
			total += GetCardValue( card );

		return total % 10;
	}

	static int GetCardValue( string card )
	{
		if ( string.IsNullOrWhiteSpace( card ) )
			return 0;

		var rank = card.Trim().ToUpperInvariant()[0].ToString();

		if ( rank == "A" )
			return 1;

		if ( rank is "T" or "J" or "Q" or "K" )
			return 0;

		if ( int.TryParse( rank, out var value ) )
			return value;

		return 0;
	}
}


public static partial class LightRPBaccaratRpc
{
	[Rpc.Host]
	public static void RequestPlaceBet( string packed )
	{
		var parts = (packed ?? "").Split( '|', StringSplitOptions.None );

		if ( parts.Length < 3 )
			return;

		if ( !int.TryParse( parts[2], out var amount ) )
			amount = 100;

		LightRPBaccarat.Instance?.PlaceBet( parts[0], parts[1], amount );
	}

	[Rpc.Broadcast]
	public static void ReceiveState( string packedState )
	{
		LightRPBaccarat.ApplyPackedState( packedState );
	}
}
