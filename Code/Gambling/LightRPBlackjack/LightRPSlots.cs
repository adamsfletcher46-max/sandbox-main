using Sandbox;
using Sandbox.Npcs;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace LightRP;

public sealed class LightRPSlots : Sandbox.Component
{
	public static LightRPSlots Instance { get; private set; }

	protected override void OnStart()
	{
		Instance = this;
	}

	static readonly int[] BetOptions = { 100, 500, 1000, 2500, 5000 };

	static readonly string[] NormalSymbols =
	{
		"🍒",
		"🍋",
		"🍊",
		"🍇",
		"🔔",
		"💎",
		"👑"
	};

	static readonly Dictionary<string, int> FiveKindPays = new()
	{
		{ "🍒", 8 },
		{ "🍋", 10 },
		{ "🍊", 12 },
		{ "🍇", 16 },
		{ "🔔", 25 },
		{ "💎", 45 },
		{ "👑", 90 }
	};

	static readonly Dictionary<string, int> FourKindPays = new()
	{
		{ "🍒", 3 },
		{ "🍋", 4 },
		{ "🍊", 5 },
		{ "🍇", 7 },
		{ "🔔", 10 },
		{ "💎", 18 },
		{ "👑", 35 }
	};

	static readonly Dictionary<string, int> ThreeKindPays = new()
	{
		{ "🍒", 1 },
		{ "🍋", 2 },
		{ "🍊", 2 },
		{ "🍇", 3 },
		{ "🔔", 5 },
		{ "💎", 8 },
		{ "👑", 15 }
	};

	static readonly string Wild = "⭐";
	static readonly string Scatter = "🎰";

	const int BonusModeNone = 0;
	const int BonusModeExpandingWilds = 1;
	const int BonusModeStickyWilds = 2;
	const int BonusModeX5Wins = 3;

	static readonly Dictionary<string, SlotState> Games = new();

	public static string StatusText { get; private set; } = "Choose a bet and spin.";
	public static string[][] Grid { get; private set; } = CreateEmptyGrid();
	public static bool IsBusy { get; private set; }
	public static bool InFreeSpins { get; private set; }
	public static int FreeSpinsLeft { get; private set; }
	public static int FreeSpinTotalWin { get; private set; }
	public static int LastWin { get; private set; }
	public static int CurrentBet { get; private set; } = 100;
	public static int Multiplier { get; private set; } = 1;
	public static int ScatterCount { get; private set; }
	public static bool FeatureTriggered { get; private set; }
	public static bool BonusPickOpen { get; private set; }
	public static int BonusPickedIndex { get; private set; } = -1;
	public static string BonusRewardText { get; private set; } = "";
	public static int BonusMode { get; private set; }
	public static string BonusModeName { get; private set; } = "";
	public static int[] BonusButtonModes { get; private set; } = CreateDefaultBonusButtonModes();
	public static bool[][] StickyWildGrid { get; private set; } = CreateBoolGrid();
	public static int[][] StickyWildPowerGrid { get; private set; } = CreateIntGrid();
	public static bool[] ExpandingWildReels { get; private set; } = new bool[5];
	public static List<string> WinLines { get; private set; } = new();

	class SlotState
	{
		public int Bet = 100;
		public bool Busy;
		public float BusyStartedTime;
		public bool InFreeSpins;
		public int FreeSpinsLeft;
		public int FreeSpinTotalWin;
		public int Multiplier = 1;
		public bool BonusPickOpen;
		public int BonusPickedIndex = -1;
		public string BonusRewardText = "";
		public int BonusMode;
		public int[] BonusButtonModes = CreateDefaultBonusButtonModes();
		public bool[,] StickyWilds = new bool[5, 3];
		public int[,] StickyWildTimers = new int[5, 3];
		public bool[] ExpandingWildReels = new bool[5];
		public string[][] LastGrid = CreateEmptyGrid();
	}

	public static void ResetLocalState()
	{
		StatusText = "Choose a bet and spin.";
		Grid = CreateEmptyGrid();
		IsBusy = false;
		InFreeSpins = false;
		FreeSpinsLeft = 0;
		FreeSpinTotalWin = 0;
		LastWin = 0;
		CurrentBet = 100;
		Multiplier = 1;
		ScatterCount = 0;
		FeatureTriggered = false;
		BonusPickOpen = false;
		BonusPickedIndex = -1;
		BonusRewardText = "";
		BonusMode = BonusModeNone;
		BonusModeName = "";
		BonusButtonModes = CreateDefaultBonusButtonModes();
		StickyWildGrid = CreateBoolGrid();
		StickyWildPowerGrid = CreateIntGrid();
		ExpandingWildReels = new bool[5];
		WinLines = new();
	}

	public void Spin( string steamId, int bet )
	{
		if ( Networking.IsHost )
			HandleSpin( steamId, bet );
		else
			LightRPSlotsRpc.RequestSpin( steamId, bet );
	}

	public void PickBonus( string steamId, int index )
	{
		if ( Networking.IsHost )
			HandleBonusPick( steamId, index );
		else
			LightRPSlotsRpc.RequestBonusPick( steamId, index );
	}

	public async void HandleSpin( string steamId, int bet )
	{
		bet = ValidateBet( bet );

		if ( !Games.TryGetValue( steamId, out var state ) )
		{
			state = new SlotState();
			Games[steamId] = state;
		}

		if ( state.Busy && state.BusyStartedTime > 0f && RealTime.Now - state.BusyStartedTime > 2.5f )
		{
			state.Busy = false;
			state.BusyStartedTime = 0f;
		}

		if ( state.Busy )
		{
			SendState(
				steamId,
				state.InFreeSpins && state.FreeSpinsLeft > 0 ? "Free spin ready." : "Choose a bet and spin.",
				state.LastGrid,
				false,
				state.InFreeSpins,
				state.FreeSpinsLeft,
				state.FreeSpinTotalWin,
				0,
				state.Bet,
				state.Multiplier,
				0,
				false,
				new(),
				state
			);

			state.Busy = false;
			state.BusyStartedTime = 0f;

			return;
		}

		if ( state.BonusPickOpen )
		{
			SendState(
				steamId,
				"Bonus game is waiting for your pick.",
				state.LastGrid,
				false,
				state.InFreeSpins,
				state.FreeSpinsLeft,
				state.FreeSpinTotalWin,
				0,
				state.Bet,
				state.Multiplier,
				0,
				false,
				new(),
				state
			);

			return;
		}

		var data = FindData( steamId );

		if ( data == null )
			return;

		var isFreeSpin = state.InFreeSpins && state.FreeSpinsLeft > 0;

		if ( !isFreeSpin )
		{
			if ( data.Money < bet )
			{
				SendState( steamId, $"You need ${bet:N0} to spin.", CreateEmptyGrid(), false, false, 0, 0, 0, bet, 1, 0, false, new(), state );
				return;
			}

			data.Money -= bet;
			state.Bet = bet;
			state.Multiplier = 1;
			state.FreeSpinTotalWin = 0;
			state.BonusMode = BonusModeNone;
			ClearBonusEffects( state );
		}
		else
		{
			state.FreeSpinsLeft--;
			bet = state.Bet;
		}

		state.Busy = true;
		state.BusyStartedTime = RealTime.Now;
		Array.Fill( state.ExpandingWildReels, false );

		SendState(
			steamId,
			isFreeSpin ? $"Free spin... {state.FreeSpinsLeft + 1} remaining." : "Spinning...",
			CreateSpinPreview(),
			true,
			state.InFreeSpins,
			state.FreeSpinsLeft,
			state.FreeSpinTotalWin,
			0,
			bet,
			state.Multiplier,
			0,
			false,
			new(),
			state
		);

		await Task.Delay( 900 );

		var grid = RollGrid();

		if ( isFreeSpin && state.BonusMode == BonusModeStickyWilds )
			ApplyStickyWilds( state, grid );

		var scatterCount = CountScatters( grid );

		if ( isFreeSpin && state.BonusMode == BonusModeExpandingWilds )
			ProcessExpandingWilds( state, grid );

		var effectiveMultiplier = state.BonusMode == BonusModeX5Wins && isFreeSpin
			? Math.Max( state.Multiplier, 5 )
			: state.Multiplier;

		var result = EvaluateGrid( grid, bet, effectiveMultiplier );
		var featureTriggered = false;

		if ( scatterCount >= 3 )
		{
			featureTriggered = true;
			result.TotalWin += bet * scatterCount;

			if ( isFreeSpin )
			{
				var awardedSpins = scatterCount switch
				{
					3 => 5,
					4 => 8,
					_ => 12
				};

				state.FreeSpinsLeft += awardedSpins;
				state.Multiplier = Math.Clamp( state.Multiplier + 1, 2, 10 );
				result.Lines.Add( $"{scatterCount} scatters added {awardedSpins} free spins and increased multiplier." );
			}
			else
			{
				state.BonusPickOpen = true;
				state.BonusPickedIndex = -1;
				state.BonusRewardText = "";
				state.BonusMode = BonusModeNone;
				state.BonusButtonModes = CreateShuffledBonusButtonModes();
				result.Lines.Add( $"{scatterCount} scatters opened the bonus game." );
			}
		}

		if ( isFreeSpin && state.BonusMode == BonusModeStickyWilds )
			ProcessStickyWilds( state, grid );

		if ( state.InFreeSpins )
		{
			state.FreeSpinTotalWin += result.TotalWin;

			if ( state.FreeSpinsLeft <= 0 )
			{
				state.InFreeSpins = false;
				state.Multiplier = 1;
				state.BonusMode = BonusModeNone;
				ClearBonusEffects( state );
				result.Lines.Add( $"Feature complete. Total feature win ${state.FreeSpinTotalWin:N0}." );
			}
		}

		if ( result.TotalWin > 0 )
		{
			data.Money += result.TotalWin;
			_ = WebAPI.SavePlayer( data );
		}
		else if ( !isFreeSpin )
		{
			_ = WebAPI.SavePlayer( data );
		}

		var statBet = isFreeSpin ? 0 : bet;
		var statNet = result.TotalWin - statBet;
		var statLost = Math.Max( 0, statBet - result.TotalWin );

		_ = WebAPI.SaveGamblingResult( data, "slots", statBet, result.TotalWin, statLost, statNet );

		state.Busy = false;
		state.BusyStartedTime = 0f;

		var status = result.TotalWin > 0
			? $"Won ${result.TotalWin:N0}!"
			: "No win. Try again.";

		if ( state.BonusPickOpen )
			status = $"Bonus game triggered! Won ${result.TotalWin:N0}. Choose your feature.";

		if ( featureTriggered && !state.BonusPickOpen && result.TotalWin > 0 )
			status = $"Feature retrigger! Won ${result.TotalWin:N0}.";

		if ( state.InFreeSpins && state.FreeSpinsLeft > 0 )
			status += $" Free spins left: {state.FreeSpinsLeft}.";

		SendState(
			steamId,
			status,
			grid,
			false,
			state.InFreeSpins,
			state.FreeSpinsLeft,
			state.FreeSpinTotalWin,
			result.TotalWin,
			bet,
			state.Multiplier,
			scatterCount,
			featureTriggered,
			result.Lines,
			state
		);
	}

	public async void HandleBonusPick( string steamId, int index )
	{
		if ( !Games.TryGetValue( steamId, out var state ) )
			return;

		if ( state.Busy || !state.BonusPickOpen )
			return;

		index = Math.Clamp( index, 0, 2 );

		var data = FindData( steamId );

		if ( data == null )
			return;

		state.Busy = true;
		state.BonusPickedIndex = index;

		var awardedSpins = 10;
		var selectedMode = GetBonusModeForPick( state, index );

		state.BonusMode = selectedMode;
		state.BonusRewardText = GetBonusModeName( selectedMode );

		SendState(
			steamId,
			$"Bonus selected: {state.BonusRewardText}",
			state.LastGrid,
			true,
			state.InFreeSpins,
			state.FreeSpinsLeft,
			state.FreeSpinTotalWin,
			0,
			state.Bet,
			state.Multiplier,
			ScatterCount,
			true,
			WinLines,
			state
		);

		await Task.Delay( 1100 );

		state.InFreeSpins = true;
		state.FreeSpinsLeft += awardedSpins;
		state.Multiplier = selectedMode == BonusModeX5Wins ? Math.Max( state.Multiplier, 5 ) : Math.Max( state.Multiplier, 2 );
		state.FreeSpinTotalWin = 0;
		state.BonusPickOpen = false;
		state.Busy = false;
		state.BusyStartedTime = 0f;

		ClearBonusEffects( state );

		var status = $"{state.BonusRewardText} awarded {awardedSpins} free spins.";

		SendState(
			steamId,
			status,
			state.LastGrid,
			false,
			state.InFreeSpins,
			state.FreeSpinsLeft,
			state.FreeSpinTotalWin,
			0,
			state.Bet,
			state.Multiplier,
			0,
			true,
			new() { status },
			state
		);
	}

	public static void ApplyPackedState( string steamId, string packedState )
	{
		var localSteamId = Connection.Local?.SteamId.ToString();

		if ( string.IsNullOrWhiteSpace( localSteamId ) || localSteamId != steamId )
			return;

		var parts = packedState.Split( '~', StringSplitOptions.None );

		if ( parts.Length < 12 )
			return;

		StatusText = Decode( parts[0] );
		Grid = UnpackGrid( Decode( parts[1] ) );
		IsBusy = parts[2] == "1";
		InFreeSpins = parts[3] == "1";
		FreeSpinsLeft = ToInt( parts[4] );
		FreeSpinTotalWin = ToInt( parts[5] );
		LastWin = ToInt( parts[6] );
		CurrentBet = ToInt( parts[7] );
		Multiplier = Math.Max( 1, ToInt( parts[8] ) );
		ScatterCount = ToInt( parts[9] );
		FeatureTriggered = parts[10] == "1";
		WinLines = UnpackLines( Decode( parts[11] ) );

		if ( parts.Length >= 18 )
		{
			BonusPickOpen = parts[12] == "1";
			BonusPickedIndex = ToInt( parts[13] );
			BonusRewardText = Decode( parts[14] );
			BonusMode = ToInt( parts[15] );
			BonusModeName = GetBonusModeName( BonusMode );
			StickyWildGrid = UnpackBoolGrid( Decode( parts[16] ) );
			StickyWildPowerGrid = UnpackIntGrid( Decode( parts[17] ) );
		}
		else
		{
			BonusPickOpen = false;
			BonusPickedIndex = -1;
			BonusRewardText = "";
			BonusMode = BonusModeNone;
			BonusModeName = "";
			StickyWildGrid = CreateBoolGrid();
			StickyWildPowerGrid = CreateIntGrid();
		}

		if ( parts.Length >= 19 )
			ExpandingWildReels = UnpackBoolArray( Decode( parts[18] ) );
		else
			ExpandingWildReels = new bool[5];

		if ( parts.Length >= 20 )
			BonusButtonModes = UnpackIntArray( Decode( parts[19] ), CreateDefaultBonusButtonModes() );
		else
			BonusButtonModes = CreateDefaultBonusButtonModes();
	}

	void SendState( string steamId, string status, string[][] grid, bool busy, bool inFreeSpins, int freeSpinsLeft, int freeSpinTotalWin, int lastWin, int currentBet, int multiplier, int scatterCount, bool featureTriggered, List<string> winLines, SlotState state )
	{
		state.LastGrid = grid;

		var packedState = string.Join( "~", new[]
		{
			Encode( status ),
			Encode( PackGrid( grid ) ),
			busy ? "1" : "0",
			inFreeSpins ? "1" : "0",
			freeSpinsLeft.ToString(),
			freeSpinTotalWin.ToString(),
			lastWin.ToString(),
			currentBet.ToString(),
			multiplier.ToString(),
			scatterCount.ToString(),
			featureTriggered ? "1" : "0",
			Encode( PackLines( winLines ) ),
			state.BonusPickOpen ? "1" : "0",
			state.BonusPickedIndex.ToString(),
			Encode( state.BonusRewardText ),
			state.BonusMode.ToString(),
			Encode( PackBoolGrid( state.StickyWilds ) ),
			Encode( PackIntGrid( state.StickyWildTimers ) ),
			Encode( PackBoolArray( state.ExpandingWildReels ) ),
			Encode( PackIntArray( state.BonusButtonModes ) )
		} );

		LightRPSlotsRpc.ReceivePackedState( steamId, packedState );
	}

	public static int GetBonusModeForButton( int index )
	{
		index = Math.Clamp( index, 0, 2 );

		if ( BonusButtonModes == null || BonusButtonModes.Length < 3 )
			BonusButtonModes = CreateDefaultBonusButtonModes();

		return BonusButtonModes[index];
	}

	static int GetBonusModeForPick( SlotState state, int index )
	{
		index = Math.Clamp( index, 0, 2 );

		if ( state.BonusButtonModes == null || state.BonusButtonModes.Length < 3 )
			state.BonusButtonModes = CreateDefaultBonusButtonModes();

		return state.BonusButtonModes[index];
	}

	static int[] CreateDefaultBonusButtonModes()
	{
		return new[]
		{
			BonusModeExpandingWilds,
			BonusModeStickyWilds,
			BonusModeX5Wins
		};
	}

	static int[] CreateShuffledBonusButtonModes()
	{
		var modes = CreateDefaultBonusButtonModes();

		for ( var i = modes.Length - 1; i > 0; i-- )
		{
			var swapIndex = Game.Random.Int( 0, i );
			(modes[i], modes[swapIndex]) = (modes[swapIndex], modes[i]);
		}

		return modes;
	}

	public static string GetBonusModeIcon( int mode )
	{
		return mode switch
		{
			BonusModeExpandingWilds => "⭐",
			BonusModeStickyWilds => "🔒",
			BonusModeX5Wins => "x5",
			_ => "?"
		};
	}

	public static string GetBonusModeTitle( int mode )
	{
		return GetBonusModeName( mode );
	}

	public static string GetBonusModeDescription( int mode )
	{
		return mode switch
		{
			BonusModeExpandingWilds => "Wilds expand to fill the reel during free spins.",
			BonusModeStickyWilds => "Wilds lock in place for multiple free spins.",
			BonusModeX5Wins => "All free spin wins use a minimum x5 multiplier.",
			_ => ""
		};
	}

	public static string GetBonusModeName( int mode )
	{
		return mode switch
		{
			BonusModeExpandingWilds => "EXPANDING WILDS",
			BonusModeStickyWilds => "STICKY WILDS",
			BonusModeX5Wins => "x5 WINS",
			_ => ""
		};
	}

	static string Encode( string value )
	{
		if ( string.IsNullOrEmpty( value ) )
			return "";

		return Convert.ToBase64String( System.Text.Encoding.UTF8.GetBytes( value ) );
	}

	static string Decode( string value )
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

	static int ToInt( string value )
	{
		if ( int.TryParse( value, out var result ) )
			return result;

		return 0;
	}

	Result EvaluateGrid( string[][] grid, int bet, int multiplier )
	{
		var result = new Result();

		for ( var row = 0; row < 3; row++ )
		{
			var line = new[]
			{
				grid[0][row],
				grid[1][row],
				grid[2][row],
				grid[3][row],
				grid[4][row]
			};

			var win = EvaluateLine( line, bet, multiplier, $"Line {row + 1}" );

			if ( win.Amount > 0 )
			{
				result.TotalWin += win.Amount;
				result.Lines.Add( win.Text );
			}
		}

		var diagA = new[] { grid[0][0], grid[1][1], grid[2][2], grid[3][1], grid[4][0] };
		var diagB = new[] { grid[0][2], grid[1][1], grid[2][0], grid[3][1], grid[4][2] };

		var diagWinA = EvaluateLine( diagA, bet, multiplier, "V Line" );
		var diagWinB = EvaluateLine( diagB, bet, multiplier, "Λ Line" );

		if ( diagWinA.Amount > 0 )
		{
			result.TotalWin += diagWinA.Amount;
			result.Lines.Add( diagWinA.Text );
		}

		if ( diagWinB.Amount > 0 )
		{
			result.TotalWin += diagWinB.Amount;
			result.Lines.Add( diagWinB.Text );
		}

		return result;
	}

	LineWin EvaluateLine( string[] line, int bet, int multiplier, string label )
	{
		var bestSymbol = "";
		var bestCount = 0;

		foreach ( var symbol in NormalSymbols )
		{
			var count = 0;

			for ( var i = 0; i < line.Length; i++ )
			{
				if ( line[i] == symbol || line[i] == Wild )
					count++;
				else
					break;
			}

			if ( count > bestCount )
			{
				bestCount = count;
				bestSymbol = symbol;
			}
		}

		if ( bestCount < 3 || string.IsNullOrWhiteSpace( bestSymbol ) )
			return new LineWin();

		var payMultiplier = bestCount switch
		{
			5 => FiveKindPays[bestSymbol],
			4 => FourKindPays[bestSymbol],
			_ => ThreeKindPays[bestSymbol]
		};

		var amount = ((bet * payMultiplier) / 5) * multiplier;
		return new LineWin
		{
			Amount = amount,
			Text = $"{label}: {bestCount}x {bestSymbol} paid ${amount:N0}"
		};
	}

	string[][] RollGrid()
	{
		var grid = new string[5][];

		for ( var reel = 0; reel < 5; reel++ )
		{
			grid[reel] = new string[3];
			var scatterUsedOnThisReel = false;

			for ( var row = 0; row < 3; row++ )
			{
				var symbol = RollSymbol( reel, !scatterUsedOnThisReel );

				if ( symbol == Scatter )
					scatterUsedOnThisReel = true;

				grid[reel][row] = symbol;
			}
		}

		return grid;
	}

	void ApplyStickyWilds( SlotState state, string[][] grid )
	{
		for ( var reel = 0; reel < 5; reel++ )
		{
			for ( var row = 0; row < 3; row++ )
			{
				if ( !state.StickyWilds[reel, row] )
					continue;

				grid[reel][row] = Wild;
				state.StickyWildTimers[reel, row]--;

				if ( state.StickyWildTimers[reel, row] <= 0 )
				{
					state.StickyWilds[reel, row] = false;
					state.StickyWildTimers[reel, row] = 0;
				}
			}
		}
	}

	void ProcessStickyWilds( SlotState state, string[][] grid )
	{
		for ( var reel = 0; reel < 5; reel++ )
		{
			for ( var row = 0; row < 3; row++ )
			{
				if ( grid[reel][row] != Wild )
					continue;

				state.StickyWilds[reel, row] = true;
				state.StickyWildTimers[reel, row] = Math.Max( state.StickyWildTimers[reel, row], 3 );
			}
		}
	}

	void ProcessExpandingWilds( SlotState state, string[][] grid )
	{
		for ( var reel = 0; reel < 5; reel++ )
		{
			state.ExpandingWildReels[reel] = false;

			var hasWild = false;

			for ( var row = 0; row < 3; row++ )
			{
				if ( grid[reel][row] == Wild )
				{
					hasWild = true;
					break;
				}
			}

			if ( !hasWild )
				continue;

			state.ExpandingWildReels[reel] = true;

			for ( var row = 0; row < 3; row++ )
				grid[reel][row] = Wild;
		}
	}

	void ClearBonusEffects( SlotState state )
	{
		for ( var reel = 0; reel < 5; reel++ )
		{
			state.ExpandingWildReels[reel] = false;

			for ( var row = 0; row < 3; row++ )
			{
				state.StickyWilds[reel, row] = false;
				state.StickyWildTimers[reel, row] = 0;
			}
		}
	}

	string RollSymbol( int reel, bool canUseScatterOnThisReel )
	{
		var roll = Game.Random.Int( 1, 1000 );

		if ( roll <= 55 )
			return Wild;

		if ( roll <= 125 && canUseScatterOnThisReel && CanScatterAppearOnReel( reel ) )
			return Scatter;

		if ( roll <= 295 )
			return "🍒";

		if ( roll <= 455 )
			return "🍋";

		if ( roll <= 600 )
			return "🍊";

		if ( roll <= 735 )
			return "🍇";

		if ( roll <= 850 )
			return "🔔";

		if ( roll <= 940 )
			return "💎";

		return "👑";
	}

	static bool CanScatterAppearOnReel( int reel )
	{
		return reel == 0 || reel == 2 || reel == 4;
	}

	string[][] CreateSpinPreview()
	{
		var grid = new string[5][];

		for ( var reel = 0; reel < 5; reel++ )
		{
			grid[reel] = new string[3];

			for ( var row = 0; row < 3; row++ )
				grid[reel][row] = NormalSymbols[Game.Random.Int( 0, NormalSymbols.Length - 1 )];
		}

		return grid;
	}

	static string[][] CreateEmptyGrid()
	{
		return new[]
		{
			new[] { "🍒", "🍋", "🍊" },
			new[] { "🍋", "🔔", "🍇" },
			new[] { "⭐", "💎", "🍒" },
			new[] { "🍊", "🎰", "🔔" },
			new[] { "🍇", "👑", "🍋" }
		};
	}

	static bool[][] CreateBoolGrid()
	{
		var grid = new bool[5][];

		for ( var reel = 0; reel < 5; reel++ )
			grid[reel] = new bool[3];

		return grid;
	}

	static int[][] CreateIntGrid()
	{
		var grid = new int[5][];

		for ( var reel = 0; reel < 5; reel++ )
			grid[reel] = new int[3];

		return grid;
	}

	int CountScatters( string[][] grid )
	{
		var count = 0;

		for ( var reel = 0; reel < grid.Length; reel++ )
		{
			for ( var row = 0; row < grid[reel].Length; row++ )
			{
				if ( grid[reel][row] == Scatter )
					count++;
			}
		}

		return count;
	}

	static string PackGrid( string[][] grid )
	{
		return string.Join( ";", grid.Select( reel => string.Join( ",", reel ) ) );
	}

	static string[][] UnpackGrid( string packed )
	{
		if ( string.IsNullOrWhiteSpace( packed ) )
			return CreateEmptyGrid();

		var reels = packed.Split( ';', StringSplitOptions.RemoveEmptyEntries );

		if ( reels.Length != 5 )
			return CreateEmptyGrid();

		var grid = new string[5][];

		for ( var i = 0; i < 5; i++ )
		{
			var symbols = reels[i].Split( ',', StringSplitOptions.None );

			if ( symbols.Length != 3 )
				return CreateEmptyGrid();

			grid[i] = symbols;
		}

		return grid;
	}

	static string PackBoolGrid( bool[,] grid )
	{
		var values = new List<string>();

		for ( var reel = 0; reel < 5; reel++ )
		{
			for ( var row = 0; row < 3; row++ )
				values.Add( grid[reel, row] ? "1" : "0" );
		}

		return string.Join( ",", values );
	}

	static bool[][] UnpackBoolGrid( string packed )
	{
		var grid = CreateBoolGrid();
		var values = packed.Split( ',', StringSplitOptions.None );

		if ( values.Length < 15 )
			return grid;

		var index = 0;

		for ( var reel = 0; reel < 5; reel++ )
		{
			for ( var row = 0; row < 3; row++ )
			{
				grid[reel][row] = values[index] == "1";
				index++;
			}
		}

		return grid;
	}

	static string PackIntGrid( int[,] grid )
	{
		var values = new List<string>();

		for ( var reel = 0; reel < 5; reel++ )
		{
			for ( var row = 0; row < 3; row++ )
				values.Add( grid[reel, row].ToString() );
		}

		return string.Join( ",", values );
	}

	static int[][] UnpackIntGrid( string packed )
	{
		var grid = CreateIntGrid();
		var values = packed.Split( ',', StringSplitOptions.None );

		if ( values.Length < 15 )
			return grid;

		var index = 0;

		for ( var reel = 0; reel < 5; reel++ )
		{
			for ( var row = 0; row < 3; row++ )
			{
				grid[reel][row] = ToInt( values[index] );
				index++;
			}
		}

		return grid;
	}

	static string PackBoolArray( bool[] values )
	{
		return string.Join( ",", values.Select( x => x ? "1" : "0" ) );
	}

	static string PackIntArray( int[] values )
	{
		return string.Join( ",", values.Select( x => x.ToString() ) );
	}

	static int[] UnpackIntArray( string packed, int[] fallback )
	{
		var result = new int[fallback.Length];
		Array.Copy( fallback, result, fallback.Length );

		var values = packed.Split( ',', StringSplitOptions.None );

		for ( var i = 0; i < Math.Min( result.Length, values.Length ); i++ )
		{
			var value = ToInt( values[i] );

			if ( value >= BonusModeExpandingWilds && value <= BonusModeX5Wins )
				result[i] = value;
		}

		return result;
	}

	static bool[] UnpackBoolArray( string packed )
	{
		var result = new bool[5];
		var values = packed.Split( ',', StringSplitOptions.None );

		for ( var i = 0; i < Math.Min( result.Length, values.Length ); i++ )
			result[i] = values[i] == "1";

		return result;
	}

	static string PackLines( List<string> lines )
	{
		return string.Join( "|", lines.Select( x => x.Replace( "|", "" ) ) );
	}

	static List<string> UnpackLines( string packed )
	{
		if ( string.IsNullOrWhiteSpace( packed ) )
			return new();

		return packed.Split( '|', StringSplitOptions.RemoveEmptyEntries ).ToList();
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

	class Result
	{
		public int TotalWin;
		public List<string> Lines = new();
	}

	class LineWin
	{
		public int Amount;
		public string Text = "";
	}
}

public static class LightRPSlotsRpc
{
	[Rpc.Host]
	public static void RequestSpin( string steamId, int bet )
	{
		var manager = LightRPSlots.Instance;

		if ( manager == null || !manager.IsValid() )
			return;

		manager.HandleSpin( steamId, bet );
	}

	[Rpc.Host]
	public static void RequestBonusPick( string steamId, int index )
	{
		var manager = LightRPSlots.Instance;

		if ( manager == null || !manager.IsValid() )
			return;

		manager.HandleBonusPick( steamId, index );
	}

	[Rpc.Broadcast]
	public static void ReceivePackedState( string steamId, string packedState )
	{
		LightRPSlots.ApplyPackedState( steamId, packedState );
	}
}
