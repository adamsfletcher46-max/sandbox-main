using Sandbox;
using Sandbox.Npcs;

namespace LightRP;

public static class LightRPAnnouncement
{
	public static string CurrentTitle { get; private set; } = "";
	public static string CurrentMessage { get; private set; } = "";
	public static bool Visible { get; private set; }

	static TimeUntil HideTimer;

	[Rpc.Host]
	public static void TrySendAnnouncement( string adminSteamId, string adminName, string announcementMessage )
	{
		var data = Game.ActiveScene.GetAllComponents<LightRPData>()
			.FirstOrDefault( x => x.IsRealPlayer && x.SteamId == adminSteamId );

		if ( data == null )
			return;

		if ( data.AdminRank < 3 )
			return;

		SendAnnouncementToEveryone( adminName, announcementMessage );
	}

	[Rpc.Broadcast]
	public static void SendAnnouncementToEveryone( string adminName, string announcementMessage )
	{
		CurrentTitle = $"Announcement - {adminName}";
		CurrentMessage = announcementMessage;
		Visible = true;
		HideTimer = 10f;
	}

	public static void Update()
	{
		if ( Visible && HideTimer )
			Visible = false;
	}
}
