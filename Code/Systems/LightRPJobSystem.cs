using Sandbox;
using Sandbox.Npcs;
using System;
using System.Collections.Generic;
using System.Linq;

namespace LightRP;

/// <summary>
/// Host-side job changing, scene-spawn respawning, job kit setup and salary payroll.
/// Players are paid into their bank every minute.
/// Mayor tax is removed from salary and stored in the government treasury.
/// </summary>
public sealed class LightRPJobSystem : Sandbox.Component
{
	public static LightRPJobSystem Instance { get; private set; }

	const float PayrollInterval = 60f;

	float NextPayrollTime;

	static readonly IReadOnlyDictionary<string, JobDefinition> Jobs = new Dictionary<string, JobDefinition>( StringComparer.OrdinalIgnoreCase )
	{
		["Citizen"] = new( "Citizen", 50 ),
		["Thief"] = new( "Thief", 60 ),
		["Gangster"] = new( "Gangster", 65 ),
		["Police Officer"] = new( "Police Officer", 100, true ),
		["Medic"] = new( "Medic", 80 ),
		["Gun Dealer"] = new( "Gun Dealer", 75, false, 2 ),
		["Mayor"] = new( "Mayor", 120 )
	};

	protected override void OnStart()
	{
		Instance = this;
		NextPayrollTime = RealTime.Now + PayrollInterval;
	}

	protected override void OnUpdate()
	{
		if ( Instance == null )
			Instance = this;

		if ( !Networking.IsHost )
			return;

		LightRPPoliceSystem.UpdateJails();

		if ( RealTime.Now >= NextPayrollTime )
		{
			NextPayrollTime = RealTime.Now + PayrollInterval;
			RunPayroll();
		}
	}

	public static LightRPJobSystem Get()
	{
		if ( Instance != null && Instance.IsValid() )
			return Instance;

		var existing = Game.ActiveScene
			.GetAllComponents<LightRPJobSystem>()
			.FirstOrDefault();

		if ( existing != null && existing.IsValid() )
		{
			Instance = existing;
			return existing;
		}

		return null;
	}

	public static LightRPJobSystem GetOrCreate()
	{
		var existing = Get();

		if ( existing != null && existing.IsValid() )
			return existing;

		if ( !Networking.IsHost )
			return null;

		var obj = new GameObject( true, "LightRP Job System" );
		var system = obj.Components.Create<LightRPJobSystem>();

		obj.NetworkSpawn();

		Instance = system;

		return system;
	}

	public void SetJobInternal( string steamId, string jobName )
	{
		if ( string.IsNullOrWhiteSpace( steamId ) )
			return;

		jobName = NormalizeJobName( jobName );

		if ( !TryGetJob( jobName, out var job ) )
		{
			Log.Warning( $"[LightRP Jobs] Blocked invalid job request: {jobName}" );
			return;
		}

		var data = FindData( steamId );

		if ( data == null )
		{
			Log.Warning( $"[LightRP Jobs] Could not change job. No LightRPData found for {steamId}." );
			return;
		}

		var oldJob = NormalizeJobName( data.Job );
		var isSameJob = string.Equals( oldJob, job.Name, StringComparison.OrdinalIgnoreCase );

		if ( !isSameJob && job.MaxPlayers > 0 && GetPlayersInJob( job.Name ) >= job.MaxPlayers )
		{
			Log.Info( $"[LightRP Jobs] {data.PlayerName} could not become {job.Name}. Job is full ({job.MaxPlayers} slots)." );
			return;
		}

		data.Job = job.Name;

		RespawnAtSceneSpawn( data );
		ApplyJobKit( data, job );

		if ( !isSameJob )
			_ = WebAPI.SavePlayer( data );

		Log.Info( $"[LightRP Jobs] {data.PlayerName} changed job to {job.Name}." );
	}

	public void RespawnAtSceneSpawn( LightRPData data )
	{
		if ( data == null )
			return;

		var spawn = LightRPSceneSpawnFinder.GetRandomPlayerSpawn();
		var player = FindPlayer( data.SteamId );

		if ( player != null && player.GameObject.IsValid() )
		{
			player.GameObject.WorldPosition = spawn.Position;
			player.GameObject.WorldRotation = spawn.Rotation;
			ClearVelocity( player.GameObject );
		}

		if ( data.GameObject.IsValid() )
		{
			data.GameObject.WorldPosition = spawn.Position;
			data.GameObject.WorldRotation = spawn.Rotation;
			ClearVelocity( data.GameObject );
		}

		LightRPPoliceSystem.ReleaseIfChangingJob( data.SteamId );
	}

	void ApplyJobKit( LightRPData data, JobDefinition job )
	{
		var player = FindPlayer( data.SteamId );

		if ( player == null || !player.GameObject.IsValid() )
			return;

		if ( job.IsPolice )
		{
			LightRPPoliceAppearance.ApplyPoliceAppearance( player.GameObject );
			LightRPPoliceEquipment.GivePoliceKit( player.GameObject, data.SteamId );

			Log.Info( $"[LightRP Jobs] Gave police kit to {data.PlayerName}." );
			return;
		}

		LightRPPoliceAppearance.ClearPoliceAppearance( player.GameObject );
		LightRPPoliceEquipment.RemovePoliceKit( player.GameObject );
	}

	void RunPayroll()
	{
		var players = Game.ActiveScene
			.GetAllComponents<LightRPData>()
			.Where( x => x.IsRealPlayer )
			.ToArray();

		if ( players.Length <= 0 )
			return;

		var taxPercent = GetCurrentTaxRate();
		var totalTreasuryTax = 0;

		foreach ( var data in players )
		{
			if ( data == null )
				continue;

			var salary = GetSalaryForJob( data.Job );

			if ( salary <= 0 )
				continue;

			var taxAmount = CalculateTax( salary, taxPercent );
			var bankPay = Math.Max( 0, salary - taxAmount );

			data.BankMoney = SafeAddMoney( data.BankMoney, bankPay );

			totalTreasuryTax += taxAmount;

			_ = WebAPI.SavePlayer( data );

			Log.Info(
				$"[LightRP Jobs] Paid {data.PlayerName} {Money( bankPay )} bank salary for {NormalizeJobName( data.Job )}. Tax: {Money( taxAmount )}."
			);
		}

		if ( totalTreasuryTax > 0 )
		{
			LightRPGovernmentTreasuryState.AddMoney( totalTreasuryTax );

			Log.Info(
				$"[LightRP Jobs] Added {Money( totalTreasuryTax )} tax to the government treasury. Treasury total: {Money( LightRPGovernmentTreasuryState.TreasuryMoney )}."
			);
		}
	}

	static LightRPData FindData( string steamId )
	{
		return Game.ActiveScene
			.GetAllComponents<LightRPData>()
			.FirstOrDefault( x => x.IsRealPlayer && x.SteamId == steamId );
	}

	static Player FindPlayer( string steamId )
	{
		return Game.ActiveScene
			.GetAllComponents<Player>()
			.FirstOrDefault( x => x.SteamId.ToString() == steamId );
	}

	static void ClearVelocity( GameObject obj )
	{
		if ( obj == null || !obj.IsValid() )
			return;

		var rb = obj.Components.Get<Rigidbody>( FindMode.EverythingInSelfAndDescendants );

		if ( rb != null )
		{
			rb.Velocity = Vector3.Zero;
			rb.AngularVelocity = Vector3.Zero;
		}
	}

	static bool TryGetJob( string jobName, out JobDefinition job )
	{
		jobName = NormalizeJobName( jobName );
		return Jobs.TryGetValue( jobName, out job );
	}

	static int GetSalaryForJob( string jobName )
	{
		jobName = NormalizeJobName( jobName );

		return TryGetJob( jobName, out var job ) ? job.Salary : 50;
	}

	public static bool IsGunDealerJob( string jobName )
	{
		return string.Equals( NormalizeJobName( jobName ), "Gun Dealer", StringComparison.OrdinalIgnoreCase );
	}

	public static bool CanUseJobMarket( LightRPData data )
	{
		if ( data == null )
			return false;

		return IsGunDealerJob( data.Job );
	}

	public static bool CanUseJobMarket( string jobName )
	{
		return IsGunDealerJob( jobName );
	}

	public static int GetPlayersInJob( string jobName )
	{
		jobName = NormalizeJobName( jobName );

		return Game.ActiveScene
			.GetAllComponents<LightRPData>()
			.Count( x => x.IsRealPlayer && string.Equals( NormalizeJobName( x.Job ), jobName, StringComparison.OrdinalIgnoreCase ) );
	}

	public static int GetMaxPlayersForJob( string jobName )
	{
		jobName = NormalizeJobName( jobName );

		return TryGetJob( jobName, out var job ) ? job.MaxPlayers : 0;
	}

	static int GetCurrentTaxRate()
	{
		var taxRate = LightRPGovernmentState.TaxRate;

		if ( taxRate < 0 )
			return 0;

		if ( taxRate > 50 )
			return 50;

		return taxRate;
	}

	static int CalculateTax( int salary, int taxPercent )
	{
		if ( salary <= 0 || taxPercent <= 0 )
			return 0;

		return (int)MathF.Floor( salary * (taxPercent / 100f) );
	}

	static int SafeAddMoney( int current, int amount )
	{
		if ( amount <= 0 )
			return current;

		var result = (long)current + amount;

		if ( result > 999999999 )
			return 999999999;

		return (int)result;
	}

	static string NormalizeJobName( string jobName )
	{
		if ( string.IsNullOrWhiteSpace( jobName ) )
			return "Citizen";

		jobName = jobName.Trim();

		return jobName switch
		{
			"Police" => "Police Officer",
			"GunDealer" => "Gun Dealer",
			"Gun dealer" => "Gun Dealer",
			"gundealer" => "Gun Dealer",
			_ => jobName
		};
	}

	static string Money( int amount )
	{
		return "$" + amount.ToString( "N0" );
	}

	sealed record JobDefinition( string Name, int Salary, bool IsPolice = false, int MaxPlayers = 0 );
}

public static class LightRPJobRpc
{
	[Rpc.Host]
	public static void RequestSetJob( string steamId, string jobName )
	{
		var system = LightRPJobSystem.GetOrCreate();

		if ( system == null )
			return;

		system.SetJobInternal( steamId, jobName );
	}
}
