using Sandbox;
using Sandbox.Npcs;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace LightRP;

public sealed partial class LightRPBlackjack : Sandbox.Component
{
	public static LightRPBlackjack Instance { get; private set; }

	static bool MovementLocked;
	static Vector3 LockedPlayerPosition;
	static string LockedPlayerSteamId = "";

	protected override void OnStart()
	{
		Instance = this;
	}

	protected override void OnUpdate()
	{
		HandleLocalBlackjackInputBlock();
	}

	void HandleLocalBlackjackInputBlock()
	{
		if ( !LightRPBlackjackMenu.IsBlackjackOpen )
		{
			MovementLocked = false;
			LockedPlayerSteamId = "";
			return;
		}

		var steamId = Connection.Local?.SteamId.ToString() ?? "";

		// Read the movement keys before clearing them.
		// S&Box maps D to the "right" movement action and S to "backward",
		// so use those movement actions for Blackjack hotkeys while the menu is open.
		bool wantsDouble = Input.Pressed( "right" ) || Input.Pressed( "D" );
		bool wantsSplit = Input.Pressed( "backward" ) || Input.Pressed( "S" );

		if ( !string.IsNullOrWhiteSpace( steamId ) && !IsBusy )
		{
			if ( wantsDouble && GameActive )
				Double( steamId );

			if ( wantsSplit && GameActive )
				Split( steamId );
		}

		// Stop the local player controller from seeing these as normal movement.
		Input.AnalogMove = Vector3.Zero;
		Input.AnalogLook = Angles.Zero;

		Input.Clear( "forward" );
		Input.Clear( "backward" );
		Input.Clear( "left" );
		Input.Clear( "right" );
		Input.Clear( "jump" );
		Input.Clear( "run" );
		Input.Clear( "duck" );

		Input.Clear( "W" );
		Input.Clear( "A" );
		Input.Clear( "S" );
		Input.Clear( "D" );
		Input.Clear( "Space" );
		Input.Clear( "Shift" );
		Input.Clear( "Ctrl" );

		LockLocalPlayerMovement( steamId );
	}

	void LockLocalPlayerMovement( string steamId )
	{
		if ( string.IsNullOrWhiteSpace( steamId ) )
			return;

		var player = Scene.GetAllComponents<Player>()
			.FirstOrDefault( x => x.SteamId.ToString() == steamId );

		if ( player == null || !player.GameObject.IsValid() )
			return;

		if ( !MovementLocked || LockedPlayerSteamId != steamId )
		{
			MovementLocked = true;
			LockedPlayerSteamId = steamId;
			LockedPlayerPosition = player.GameObject.WorldPosition;
		}

		player.GameObject.WorldPosition = LockedPlayerPosition;

		var body = player.GameObject.Components.Get<Rigidbody>( FindMode.EverythingInSelfAndDescendants );

		if ( body.IsValid() )
		{
			body.Velocity = Vector3.Zero;
			body.AngularVelocity = Vector3.Zero;
		}
	}

	static readonly int[] BetOptions = { 100, 500, 1000, 2500, 5000 };

	static readonly string[] Suits = { "S", "H", "D", "C" };
	static readonly string[] Ranks = { "A", "2", "3", "4", "5", "6", "7", "8", "9", "T", "J", "Q", "K" };

	static readonly Dictionary<string, GameState> Games = new();

	public static string StatusText { get; private set; } = "Choose a bet, then press Deal.";
	public static List<string> PlayerCards { get; private set; } = new();
	public static List<string> PlayerCards2 { get; private set; } = new();
	public static List<string> DealerCards { get; private set; } = new();

	public static bool DealerHidden { get; private set; }
	public static bool GameActive { get; private set; }
	public static bool IsBusy { get; private set; }
	public static bool HasSplit { get; private set; }
	public static int ActiveHandIndex { get; private set; }
	public static int CurrentBet { get; private set; } = 100;

	class GameState
	{
		public List<string> Deck = new();
		public List<List<string>> PlayerHands = new();
		public List<int> HandBets = new();
		public List<string> Dealer = new();

		public bool Active;
		public bool Busy;
		public int ActiveHand;
	}

	public static void ResetLocalState()
	{
		StatusText = "Choose a bet, then press Deal.";
		PlayerCards = new();
		PlayerCards2 = new();
		DealerCards = new();
		DealerHidden = false;
		GameActive = false;
		IsBusy = false;
		HasSplit = false;
		ActiveHandIndex = 0;
		CurrentBet = 100;
	}

	public async void StartGame( string steamId, int bet )
	{
		if ( !Networking.IsHost )
		{
			LightRPBlackjackRpc.RequestStartGame( $"{steamId}|{bet}" );
			return;
		}

		bet = ValidateBet( bet );

		if ( Games.TryGetValue( steamId, out var oldState ) && oldState.Busy )
			return;

		var data = FindData( steamId );
		if ( data == null )
			return;

		if ( data.Money < bet )
		{
			SendState( steamId, $"You need ${bet} to play.", new(), new(), new(), false, false, false, false, 0, bet );
			return;
		}

		data.Money -= bet;

		var state = new GameState
		{
			Deck = CreateDeck(),
			Active = true,
			Busy = true,
			ActiveHand = 0
		};

		state.PlayerHands.Add( new List<string>() );
		state.HandBets.Add( bet );

		Games[steamId] = state;

		SendState( steamId, "Dealing cards...", state.PlayerHands[0], new(), state.Dealer, true, true, true, false, 0, bet );

		await DealCard( steamId, state, state.PlayerHands[0], true );
		await DealCard( steamId, state, state.Dealer, true );
		await DealCard( steamId, state, state.PlayerHands[0], true );
		await DealCard( steamId, state, state.Dealer, true );

		var playerValue = GetValue( state.PlayerHands[0] );

		if ( playerValue == 21 )
		{
			state.Active = false;
			state.Busy = true;

			SendState( steamId, "Blackjack! Revealing dealer...", state.PlayerHands[0], new(), state.Dealer, false, false, true, false, 0, bet );
			await Task.Delay( 700 );

			var payout = (bet * 5) / 2;
			data.Money += payout;

			state.Busy = false;

			SendState( steamId, $"Blackjack! You won ${payout - bet}.", state.PlayerHands[0], new(), state.Dealer, false, false, false, false, 0, bet );
			_ = WebAPI.SavePlayer( data );
			_ = WebAPI.SaveGamblingResult( data, "blackjack", bet, payout, 0, payout - bet );
			return;
		}

		state.Busy = false;

		SendState( steamId, "Hit, Stand, Double, or Split if available.", state.PlayerHands[0], new(), state.Dealer, true, true, false, false, 0, bet );
		_ = WebAPI.SavePlayer( data );
	}

	public async void Hit( string steamId )
	{
		if ( !Networking.IsHost )
		{
			LightRPBlackjackRpc.RequestHit( steamId ?? "" );
			return;
		}

		if ( !Games.TryGetValue( steamId, out var state ) )
			return;

		if ( !state.Active || state.Busy )
			return;

		var hand = state.PlayerHands[state.ActiveHand];

		if ( GetValue( hand ) >= 21 )
		{
			await AdvanceHandOrDealer( steamId, state );
			return;
		}

		state.Busy = true;
		SendCurrentState( steamId, state, "Drawing card...", true );

		await DealCard( steamId, state, hand, true );

		var value = GetValue( hand );

		if ( value >= 21 )
		{
			state.Busy = false;
			await AdvanceHandOrDealer( steamId, state );
			return;
		}

		state.Busy = false;
		SendCurrentState( steamId, state, $"Hand {state.ActiveHand + 1}: {value}. Choose your move.", false );
	}

	public async void Stand( string steamId )
	{
		if ( !Networking.IsHost )
		{
			LightRPBlackjackRpc.RequestStand( steamId ?? "" );
			return;
		}

		if ( !Games.TryGetValue( steamId, out var state ) )
			return;

		if ( !state.Active || state.Busy )
			return;

		await AdvanceHandOrDealer( steamId, state );
	}

	public async void Double( string steamId )
	{
		if ( !Networking.IsHost )
		{
			LightRPBlackjackRpc.RequestDouble( steamId ?? "" );
			return;
		}

		if ( !Games.TryGetValue( steamId, out var state ) )
			return;

		if ( !state.Active || state.Busy )
			return;

		var data = FindData( steamId );
		if ( data == null )
			return;

		var hand = state.PlayerHands[state.ActiveHand];

		if ( hand.Count != 2 )
			return;

		var extraBet = state.HandBets[state.ActiveHand];

		if ( data.Money < extraBet )
		{
			SendCurrentState( steamId, state, $"You need another ${extraBet} to double.", false );
			return;
		}

		data.Money -= extraBet;
		state.HandBets[state.ActiveHand] += extraBet;

		state.Busy = true;
		SendCurrentState( steamId, state, "Doubling down...", true );

		await DealCard( steamId, state, hand, true );

		state.Busy = false;

		_ = WebAPI.SavePlayer( data );
		await AdvanceHandOrDealer( steamId, state );
	}

	public async void Split( string steamId )
	{
		if ( !Networking.IsHost )
		{
			LightRPBlackjackRpc.RequestSplit( steamId ?? "" );
			return;
		}

		if ( !Games.TryGetValue( steamId, out var state ) )
			return;

		if ( !state.Active || state.Busy )
			return;

		if ( state.PlayerHands.Count != 1 )
			return;

		var hand = state.PlayerHands[0];

		if ( hand.Count != 2 )
			return;

		if ( GetRankValue( hand[0] ) != GetRankValue( hand[1] ) )
			return;

		var data = FindData( steamId );
		if ( data == null )
			return;

		var bet = state.HandBets[0];

		if ( data.Money < bet )
		{
			SendCurrentState( steamId, state, $"You need another ${bet} to split.", false );
			return;
		}

		data.Money -= bet;

		var secondCard = hand[1];
		hand.RemoveAt( 1 );

		var secondHand = new List<string> { secondCard };

		state.PlayerHands.Add( secondHand );
		state.HandBets.Add( bet );
		state.ActiveHand = 0;
		state.Busy = true;

		SendCurrentState( steamId, state, "Splitting hand...", true );

		await DealCard( steamId, state, state.PlayerHands[0], true );
		await DealCard( steamId, state, state.PlayerHands[1], true );

		state.Busy = false;

		SendCurrentState( steamId, state, "Split complete. Play hand 1.", false );
		_ = WebAPI.SavePlayer( data );
	}

	async Task AdvanceHandOrDealer( string steamId, GameState state )
	{
		if ( state.Busy )
			return;

		if ( state.ActiveHand + 1 < state.PlayerHands.Count )
		{
			state.ActiveHand++;
			SendCurrentState( steamId, state, $"Now playing hand {state.ActiveHand + 1}.", false );
			return;
		}

		await FinishGame( steamId, state );
	}

	async Task FinishGame( string steamId, GameState state )
	{
		var data = FindData( steamId );
		if ( data == null )
			return;

		state.Busy = true;
		state.Active = false;

		SendCurrentState( steamId, state, "Dealer is playing...", true, false );
		await Task.Delay( 700 );

		var anyLiveHand = state.PlayerHands.Any( x => GetValue( x ) <= 21 );

		if ( anyLiveHand )
		{
			while ( GetValue( state.Dealer ) < 17 )
			{
				await DealCard( steamId, state, state.Dealer, false );
			}
		}

		var dealerValue = GetValue( state.Dealer );
		var results = new List<string>();
		var totalBet = 0;
		var totalPayout = 0;

		for ( int i = 0; i < state.PlayerHands.Count; i++ )
		{
			var playerValue = GetValue( state.PlayerHands[i] );
			var bet = state.HandBets[i];
			totalBet += bet;

			if ( playerValue > 21 )
			{
				results.Add( $"Hand {i + 1} bust" );
				continue;
			}

			if ( dealerValue > 21 || playerValue > dealerValue )
			{
				var payout = bet * 2;
				data.Money += payout;
				totalPayout += payout;
				results.Add( $"Hand {i + 1} won ${bet}" );
			}
			else if ( playerValue == dealerValue )
			{
				data.Money += bet;
				totalPayout += bet;
				results.Add( $"Hand {i + 1} pushed" );
			}
			else
			{
				results.Add( $"Hand {i + 1} lost" );
			}
		}

		await Task.Delay( 500 );

		state.Busy = false;

		SendCurrentState( steamId, state, string.Join( ". ", results ) + $". Dealer had {dealerValue}.", false, false );
		_ = WebAPI.SavePlayer( data );

		var net = totalPayout - totalBet;
		var lost = Math.Max( 0, totalBet - totalPayout );

		_ = WebAPI.SaveGamblingResult( data, "blackjack", totalBet, totalPayout, lost, net );
	}

	async Task DealCard( string steamId, GameState state, List<string> hand, bool hideDealer )
	{
		await Task.Delay( 450 );

		hand.Add( Draw( state ) );

		SendCurrentState( steamId, state, "Dealing cards...", true, hideDealer );
	}

	void SendCurrentState( string steamId, GameState state, string status, bool busy, bool hideDealer = true )
	{
		var hand1 = state.PlayerHands.Count > 0 ? state.PlayerHands[0] : new List<string>();
		var hand2 = state.PlayerHands.Count > 1 ? state.PlayerHands[1] : new List<string>();

		var bet = 100;
		if ( state.HandBets.Count > 0 )
		{
			var index = Math.Clamp( state.ActiveHand, 0, state.HandBets.Count - 1 );
			bet = state.HandBets[index];
		}

		SendState(
			steamId,
			status,
			hand1,
			hand2,
			state.Dealer,
			hideDealer,
			state.Active,
			busy,
			state.PlayerHands.Count > 1,
			state.ActiveHand,
			bet
		);
	}

	void SendState( string steamId, string status, List<string> player, List<string> player2, List<string> dealer, bool hideDealer, bool active, bool busy, bool hasSplit, int activeHand, int bet )
	{
		LightRPBlackjackRpc.ReceiveState( PackState(
			steamId,
			status,
			player,
			player2,
			dealer,
			hideDealer,
			active,
			busy,
			hasSplit,
			activeHand,
			bet
		) );
	}

	static string PackState( string steamId, string status, List<string> player, List<string> player2, List<string> dealer, bool hideDealer, bool active, bool busy, bool hasSplit, int activeHand, int bet )
	{
		return string.Join( "~", new[]
		{
			EncodeStatePart( steamId ),
			EncodeStatePart( status ),
			EncodeStatePart( PackCards( player ) ),
			EncodeStatePart( PackCards( player2 ) ),
			EncodeStatePart( PackCards( dealer ) ),
			hideDealer ? "1" : "0",
			active ? "1" : "0",
			busy ? "1" : "0",
			hasSplit ? "1" : "0",
			activeHand.ToString(),
			bet.ToString()
		} );
	}

	public static void ApplyPackedState( string packedState )
	{
		var parts = (packedState ?? "").Split( '~', StringSplitOptions.None );

		if ( parts.Length < 11 )
			return;

		var steamId = DecodeStatePart( parts[0] );

		if ( Connection.Local?.SteamId.ToString() != steamId )
			return;

		StatusText = DecodeStatePart( parts[1] );
		PlayerCards = UnpackCards( DecodeStatePart( parts[2] ) );
		PlayerCards2 = UnpackCards( DecodeStatePart( parts[3] ) );
		DealerCards = UnpackCards( DecodeStatePart( parts[4] ) );
		DealerHidden = parts[5] == "1";
		GameActive = parts[6] == "1";
		IsBusy = parts[7] == "1";
		HasSplit = parts[8] == "1";
		ActiveHandIndex = ToStateInt( parts[9] );
		CurrentBet = ToStateInt( parts[10] );
	}

	static string PackCards( List<string> cards )
	{
		return string.Join( ",", cards ?? new() );
	}

	static List<string> UnpackCards( string packed )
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

	static List<string> CreateDeck()
	{
		var deck = new List<string>();

		foreach ( var suit in Suits )
			foreach ( var rank in Ranks )
				deck.Add( (rank + suit).ToUpperInvariant() );

		return deck.OrderBy( _ => Random.Shared.Next() ).ToList();
	}

	static string Draw( GameState state )
	{
		if ( state.Deck.Count <= 0 )
			state.Deck = CreateDeck();

		var card = state.Deck[0];
		state.Deck.RemoveAt( 0 );
		return card.ToUpperInvariant();
	}

	static int GetRankValue( string card )
	{
		if ( string.IsNullOrWhiteSpace( card ) )
			return 0;

		var rank = card.Trim().ToUpperInvariant()[0].ToString();

		if ( rank == "A" ) return 11;
		if ( rank is "T" or "J" or "Q" or "K" ) return 10;

		if ( int.TryParse( rank, out var value ) )
			return value;

		return 0;
	}

	static int GetValue( List<string> cards )
	{
		var total = 0;
		var aces = 0;

		foreach ( var card in cards )
		{
			if ( string.IsNullOrWhiteSpace( card ) )
				continue;

			var rank = card.Trim().ToUpperInvariant()[0].ToString();

			if ( rank == "A" )
			{
				total += 11;
				aces++;
			}
			else if ( rank is "T" or "J" or "Q" or "K" )
			{
				total += 10;
			}
			else if ( int.TryParse( rank, out var value ) )
			{
				total += value;
			}
		}

		while ( total > 21 && aces > 0 )
		{
			total -= 10;
			aces--;
		}

		return total;
	}
}


public static partial class LightRPBlackjackRpc
{
	[Rpc.Host]
	public static void RequestStartGame( string packed )
	{
		var parts = (packed ?? "").Split( '|', StringSplitOptions.None );

		if ( parts.Length < 2 )
			return;

		if ( !int.TryParse( parts[1], out var bet ) )
			bet = 100;

		LightRPBlackjack.Instance?.StartGame( parts[0], bet );
	}

	[Rpc.Host]
	public static void RequestHit( string steamId )
	{
		LightRPBlackjack.Instance?.Hit( steamId ?? "" );
	}
	[Rpc.Host]
	public static void RequestStand( string steamId )
	{
		LightRPBlackjack.Instance?.Stand( steamId ?? "" );
	}
	[Rpc.Host]
	public static void RequestDouble( string steamId )
	{
		LightRPBlackjack.Instance?.Double( steamId ?? "" );
	}
	[Rpc.Host]
	public static void RequestSplit( string steamId )
	{
		LightRPBlackjack.Instance?.Split( steamId ?? "" );
	}

	[Rpc.Broadcast]
	public static void ReceiveState( string packedState )
	{
		LightRPBlackjack.ApplyPackedState( packedState );
	}
}
