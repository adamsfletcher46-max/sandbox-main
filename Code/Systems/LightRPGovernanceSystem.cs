using Sandbox;
using Sandbox.Npcs;
using System;
using System.Collections.Generic;
using System.Linq;

namespace LightRP;

public static class LightRPGovernmentState
{
	public static bool VoteActive;
	public static string CandidateSteamId = "";
	public static string CandidateName = "None";
	public static int VotesYes;
	public static int VotesNo;
	public static float VoteEndTime;

	public static string MayorSteamId = "";
	public static string MayorName = "None";

	public static int TaxRate = 5;
	public static string Laws = "No active laws.";

	public static string LastStatus = "";
	public static int Version;

	public static int SecondsRemaining
	{
		get
		{
			if ( !VoteActive )
				return 0;

			return (int)MathF.Ceiling( MathF.Max( 0f, VoteEndTime - RealTime.Now ) );
		}
	}
}

public sealed class LightRPGovernmentSystem : Sandbox.Component
{
	public static LightRPGovernmentSystem Instance { get; private set; }

	const float ElectionDuration = 30f;
	const float RejectedCooldown = 120f;

	readonly HashSet<string> Voters = new();
	readonly Dictionary<string, float> NextApplicationAllowed = new();

	protected override void OnStart()
	{
		Instance = this;

		LightRPGovernmentState.VoteActive = false;
		LightRPGovernmentState.CandidateSteamId = "";
		LightRPGovernmentState.CandidateName = "None";
		LightRPGovernmentState.VotesYes = 0;
		LightRPGovernmentState.VotesNo = 0;
		LightRPGovernmentState.VoteEndTime = 0f;

		LightRPGovernmentState.MayorSteamId = "";
		LightRPGovernmentState.MayorName = "None";

		LightRPGovernmentState.TaxRate = 5;
		LightRPGovernmentState.Laws = "No active laws.";
		LightRPGovernmentState.LastStatus = "";
		LightRPGovernmentState.Version++;

		BroadcastState();
	}

	float NextSilentSync;

	protected override void OnUpdate()
	{
		if ( Instance == null )
			Instance = this;

		if ( !Networking.IsHost )
			return;

		if ( LightRPGovernmentState.VoteActive && RealTime.Now >= LightRPGovernmentState.VoteEndTime )
		{
			FinishElection();
		}

		if ( RealTime.Now >= NextSilentSync )
		{
			NextSilentSync = RealTime.Now + 5f;
			BroadcastState();
		}
	}

	public static LightRPGovernmentSystem Get()
	{
		if ( Instance != null && Instance.IsValid() )
			return Instance;

		var existing = Game.ActiveScene
			.GetAllComponents<LightRPGovernmentSystem>()
			.FirstOrDefault();

		if ( existing != null && existing.IsValid() )
		{
			Instance = existing;
			return existing;
		}

		return null;
	}

	public static LightRPGovernmentSystem GetOrCreate()
	{
		var existing = Get();

		if ( existing != null && existing.IsValid() )
			return existing;

		if ( !Networking.IsHost )
			return null;

		var obj = new GameObject( true, "LightRP Government System" );
		var system = obj.Components.Create<LightRPGovernmentSystem>();

		obj.NetworkSpawn();

		Instance = system;

		return system;
	}

	public void TryStartElection( string steamId, string playerName )
	{
		if ( string.IsNullOrWhiteSpace( steamId ) )
			return;

		if ( LightRPGovernmentState.VoteActive )
		{
			LightRPGovernmentState.LastStatus = "An election is already active.";
			BroadcastState();
			return;
		}

		if ( MayorJobTaken() )
		{
			LightRPGovernmentState.LastStatus = "The mayor job is not available.";
			BroadcastState();
			return;
		}

		if ( NextApplicationAllowed.TryGetValue( steamId, out var nextTime ) && RealTime.Now < nextTime )
		{
			var seconds = MathF.Ceiling( nextTime - RealTime.Now );
			LightRPGovernmentState.LastStatus = $"You can apply again in {seconds:0} seconds.";
			BroadcastState();
			return;
		}

		LightRPGovernmentState.VoteActive = true;
		LightRPGovernmentState.CandidateSteamId = steamId;
		LightRPGovernmentState.CandidateName = string.IsNullOrWhiteSpace( playerName ) ? "Unknown" : playerName;
		LightRPGovernmentState.VotesYes = 0;
		LightRPGovernmentState.VotesNo = 0;
		LightRPGovernmentState.VoteEndTime = RealTime.Now + ElectionDuration;
		LightRPGovernmentState.LastStatus = $"{LightRPGovernmentState.CandidateName} is running for mayor.";

		Voters.Clear();

		LightRPAnnouncement.SendAnnouncementToEveryone(
			"Government",
			$"{LightRPGovernmentState.CandidateName} has started a mayor election. Vote in the Governance tab."
		);

		BroadcastState();
	}

	public void TryVote( string steamId, bool voteYes )
	{
		if ( string.IsNullOrWhiteSpace( steamId ) )
			return;

		if ( !LightRPGovernmentState.VoteActive )
		{
			LightRPGovernmentState.LastStatus = "There is no active mayor election.";
			BroadcastState();
			return;
		}
		if ( Voters.Contains( steamId ) )
		{
			LightRPGovernmentState.LastStatus = "You have already voted in this election.";
			BroadcastState();
			return;
		}

		Voters.Add( steamId );

		if ( voteYes )
			LightRPGovernmentState.VotesYes++;
		else
			LightRPGovernmentState.VotesNo++;

		LightRPGovernmentState.LastStatus = "Vote counted.";

		BroadcastState();
	}

	public void TryUpdateMayorSettings( string steamId, int taxRate, string laws )
	{
		if ( string.IsNullOrWhiteSpace( steamId ) )
			return;

		if ( !PlayerIsMayor( steamId ) )
		{
			LightRPGovernmentState.LastStatus = "Only the elected mayor can update city controls.";
			BroadcastState();
			return;
		}

		var cleanTaxRate = taxRate.Clamp( 0, 50 );
		var cleanLaws = CleanLaws( laws );

		if ( LightRPGovernmentState.TaxRate == cleanTaxRate &&
			LightRPGovernmentState.Laws == cleanLaws )
		{
			LightRPGovernmentState.LastStatus = "No mayor settings were changed.";
			BroadcastState();
			return;
		}

		LightRPGovernmentState.TaxRate = cleanTaxRate;
		LightRPGovernmentState.Laws = cleanLaws;
		LightRPGovernmentState.LastStatus = "Mayor settings updated.";

		LightRPAnnouncement.SendAnnouncementToEveryone(
			"Government",
			"The mayor has updated the city laws and tax rate."
		);

		BroadcastState();
	}

	bool PlayerIsMayor( string steamId )
	{
		if ( LightRPGovernmentState.MayorSteamId == steamId )
			return true;

		return Game.ActiveScene
			.GetAllComponents<LightRPData>()
			.Any( x => x.IsRealPlayer && x.SteamId == steamId && x.Job == "Mayor" );
	}

	string CleanLaws( string laws )
	{
		if ( string.IsNullOrWhiteSpace( laws ) )
			return "No active laws.";

		var lines = laws
			.Replace( "\r", "" )
			.Split( '\n', StringSplitOptions.RemoveEmptyEntries )
			.Select( x => x.Trim() )
			.Where( x => !string.IsNullOrWhiteSpace( x ) )
			.Take( 5 )
			.ToArray();

		if ( lines.Length <= 0 )
			return "No active laws.";

		return string.Join( "\n", lines );
	}

	public void BroadcastState()
	{
		LightRPGovernmentRpc.SyncState(
			LightRPGovernmentState.VoteActive,
			LightRPGovernmentState.CandidateSteamId ?? "",
			LightRPGovernmentState.CandidateName ?? "None",
			LightRPGovernmentState.VotesYes,
			LightRPGovernmentState.VotesNo,
			LightRPGovernmentState.VoteEndTime,
			LightRPGovernmentState.MayorSteamId ?? "",
			LightRPGovernmentState.MayorName ?? "None",
			LightRPGovernmentState.TaxRate,
			LightRPGovernmentState.Laws ?? "No active laws.",
			LightRPGovernmentState.LastStatus ?? ""
		);
	}

	void FinishElection()
	{
		if ( !LightRPGovernmentState.VoteActive )
			return;

		var candidateSteamId = LightRPGovernmentState.CandidateSteamId;
		var candidateName = LightRPGovernmentState.CandidateName;
		var passed = LightRPGovernmentState.VotesYes > LightRPGovernmentState.VotesNo;

		if ( passed )
		{
			var data = Game.ActiveScene
				.GetAllComponents<LightRPData>()
				.FirstOrDefault( x => x.IsRealPlayer && x.SteamId == candidateSteamId );

			if ( data != null )
			{
				data.Job = "Mayor";
				_ = WebAPI.SavePlayer( data );

				LightRPGovernmentState.MayorSteamId = data.SteamId;
				LightRPGovernmentState.MayorName = data.PlayerName;

				LightRPAnnouncement.SendAnnouncementToEveryone(
					"Government",
					$"{data.PlayerName} has been elected as mayor."
				);

				LightRPGovernmentState.LastStatus = $"{data.PlayerName} has been elected mayor.";
			}
			else
			{
				NextApplicationAllowed[candidateSteamId] = RealTime.Now + RejectedCooldown;

				LightRPAnnouncement.SendAnnouncementToEveryone(
					"Government",
					$"{candidateName}'s mayor election failed because they left the city."
				);

				LightRPGovernmentState.LastStatus = "Election failed. Candidate left the city.";
			}
		}
		else
		{
			NextApplicationAllowed[candidateSteamId] = RealTime.Now + RejectedCooldown;

			LightRPAnnouncement.SendAnnouncementToEveryone(
				"Government",
				$"{candidateName}'s mayor election was rejected."
			);

			LightRPGovernmentState.LastStatus = $"{candidateName}'s election was rejected.";
		}

		LightRPGovernmentState.VoteActive = false;
		LightRPGovernmentState.CandidateSteamId = "";
		LightRPGovernmentState.CandidateName = "None";
		LightRPGovernmentState.VotesYes = 0;
		LightRPGovernmentState.VotesNo = 0;
		LightRPGovernmentState.VoteEndTime = 0f;

		Voters.Clear();

		BroadcastState();
	}

	bool MayorJobTaken()
	{
		return Game.ActiveScene
			.GetAllComponents<LightRPData>()
			.Any( x => x.IsRealPlayer && x.Job == "Mayor" );
	}
}

public static class LightRPGovernmentRpc
{
	[Rpc.Host]
	public static void RequestState()
	{
		var system = LightRPGovernmentSystem.GetOrCreate();

		if ( system != null )
			system.BroadcastState();
	}

	[Rpc.Host]
	public static void RequestStartMayorElection( string steamId, string playerName )
	{
		var system = LightRPGovernmentSystem.GetOrCreate();

		if ( system != null )
			system.TryStartElection( steamId, playerName );
	}

	[Rpc.Host]
	public static void RequestMayorVote( string steamId, bool voteYes )
	{
		var system = LightRPGovernmentSystem.GetOrCreate();

		if ( system != null )
			system.TryVote( steamId, voteYes );
	}

	[Rpc.Host]
	public static void RequestMayorSettingsUpdate( string steamId, int taxRate, string laws )
	{
		var system = LightRPGovernmentSystem.GetOrCreate();

		if ( system != null )
			system.TryUpdateMayorSettings( steamId, taxRate, laws );
	}

	[Rpc.Broadcast]
	public static void SyncState(
		bool voteActive,
		string candidateSteamId,
		string candidateName,
		int votesYes,
		int votesNo,
		float voteEndTime,
		string mayorSteamId,
		string mayorName,
		int taxRate,
		string laws,
		string lastStatus
	)
	{
		LightRPGovernmentState.VoteActive = voteActive;
		LightRPGovernmentState.CandidateSteamId = candidateSteamId;
		LightRPGovernmentState.CandidateName = string.IsNullOrWhiteSpace( candidateName ) ? "None" : candidateName;
		LightRPGovernmentState.VotesYes = votesYes;
		LightRPGovernmentState.VotesNo = votesNo;
		LightRPGovernmentState.VoteEndTime = voteEndTime;
		LightRPGovernmentState.MayorSteamId = mayorSteamId;
		LightRPGovernmentState.MayorName = string.IsNullOrWhiteSpace( mayorName ) ? "None" : mayorName;
		LightRPGovernmentState.TaxRate = taxRate;
		LightRPGovernmentState.Laws = string.IsNullOrWhiteSpace( laws ) ? "No active laws." : laws;
		LightRPGovernmentState.LastStatus = lastStatus ?? "";
		LightRPGovernmentState.Version++;
	}
}
