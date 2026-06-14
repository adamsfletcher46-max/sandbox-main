using Sandbox;
using Sandbox.Npcs;

namespace LightRP;

/// <summary>
/// Networked runtime government treasury.
/// Host owns the real value. Clients receive it through RPC sync.
/// </summary>
public static class LightRPGovernmentTreasuryState
{
	public static int TreasuryMoney { get; private set; }
	public static int Version { get; private set; }

	public static void AddMoney( int amount )
	{
		if ( amount <= 0 )
			return;

		var result = (long)TreasuryMoney + amount;

		if ( result > 999999999 )
			TreasuryMoney = 999999999;
		else
			TreasuryMoney = (int)result;

		Version++;

		Broadcast();
	}

	public static bool TrySpendMoney( int amount )
	{
		if ( amount <= 0 )
			return true;

		if ( TreasuryMoney < amount )
			return false;

		TreasuryMoney -= amount;
		Version++;

		Broadcast();

		return true;
	}

	public static void SetMoney( int amount )
	{
		if ( amount < 0 )
			amount = 0;

		if ( amount > 999999999 )
			amount = 999999999;

		TreasuryMoney = amount;
		Version++;

		Broadcast();
	}

	public static void Reset()
	{
		TreasuryMoney = 0;
		Version++;

		Broadcast();
	}

	public static void ApplySync( int money, int version )
	{
		TreasuryMoney = money;
		Version = version;
	}

	public static void Broadcast()
	{
		if ( !Networking.IsHost )
			return;

		LightRPGovernmentTreasuryRpc.SyncTreasury(
			TreasuryMoney,
			Version
		);
	}
}

public static class LightRPGovernmentTreasuryRpc
{
	[Rpc.Host]
	public static void RequestTreasurySync()
	{
		LightRPGovernmentTreasuryState.Broadcast();
	}

	[Rpc.Broadcast]
	public static void SyncTreasury( int money, int version )
	{
		LightRPGovernmentTreasuryState.ApplySync(
			money,
			version
		);
	}
}
