using Sandbox;

namespace LightRP;

public sealed class LightRPData : Component
{
	[Sync] public bool IsRealPlayer { get; set; } = false;

	[Sync] public string SteamId { get; set; } = "";
	[Sync] public string PlayerName { get; set; } = "Unknown";
	[Sync] public string AvatarUrl { get; set; } = "";

	[Sync] public int Money { get; set; } = 500;
	[Sync] public string Job { get; set; } = "Citizen";
	[Sync] public int Ping { get; set; } = 0;
	[Sync] public int BankMoney { get; set; } = 0;
	[Sync] public int AdminRank { get; set; } = 1;
	[Sync] public string ForumRankName { get; set; } = "Player";
	[Sync] public string ForumRankColor { get; set; } = "#ffffff";
	[Sync] public string InventoryJson { get; set; } = "[]";

	public int GetSalary()
	{
		return Job switch
		{
			"Police" => 100,
			"Police Officer" => 100,
			"Medic" => 80,
			"Mechanic" => 65,
			"Gangster" => 65,
			"Thief" => 60,
			"Mayor" => 120,
			"Citizen" => 50,
			"Gun Dealer" => 75,
			_ => 50
		};
	}
}
