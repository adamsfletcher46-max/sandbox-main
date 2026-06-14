using Sandbox;
using Sandbox.Npcs;
using System.Linq;

namespace LightRP;

public sealed partial class LightRPMoneyPrinter : Sandbox.Component
{
	const string PrinterModelPath = "models/smodel/smodel_moneyprinter.vmdl";
	const string PrinterScreenMaterialPath = "models/citizen_props/wineglass02.vmat";

	public static LightRPMoneyPrinter SpawnPrinter(
	string templateName,
	Vector3 eyePosition,
	Rotation eyeRotation
)
	{
		if ( !Networking.IsHost )
			return null;

		var template = Game.ActiveScene.GetAllObjects( true )
			.FirstOrDefault( x => x.Name == templateName );

		if ( template == null )
		{
			Log.Error( "MoneyPrinter_1 template not found in scene." );
			return null;
		}

		var forward = eyeRotation.Forward;

		var start = eyePosition;
		var end = start + forward * 220f;

		var trace = Game.ActiveScene.Trace.Ray( start, end )
			.Run();

		Vector3 spawnPosition;
		Rotation spawnRotation;

		if ( trace.Hit )
		{
			spawnPosition = trace.HitPosition + trace.Normal * 2f;

			var flatForward = -trace.Normal;
			flatForward = new Vector3( flatForward.x, flatForward.y, 0f );

			if ( flatForward.Length < 0.01f )
				flatForward = forward.WithZ( 0f );

			spawnRotation = Rotation.LookAt( flatForward.Normal );
		}
		else
		{
			spawnPosition = eyePosition + forward * 120f;
			spawnRotation = Rotation.FromYaw( eyeRotation.Yaw() );
		}

		var clone = template.Clone( spawnPosition, spawnRotation );

		clone.NetworkSpawn();

		return clone.Components.Get<LightRPMoneyPrinter>();
	}

	[Sync] public int StoredMoney { get; set; }
	[Sync] public bool IsPrinting { get; set; } = true;

	[Property] public string GetName { get; set; } = "Money Printer";
	[Property] public int PrintAmount { get; set; } = 25;
	[Property] public float PrintInterval { get; set; } = 5f;
	[Property] public int MaxStorage { get; set; } = 10000;
	[Property] public float UseRange { get; set; } = 140f;

	[Property] public Vector3 PanelLocalPosition { get; set; } = new Vector3( -13f, 0f, 0f );
	[Property] public Angles PanelLocalRotation { get; set; } = new Angles( 0f, 180f, 270f );
	[Property] public float PanelScale { get; set; } = 0.32f;
	[Property] public Vector2 PanelSize { get; set; } = new Vector2( 1250f, 700f );

	GameObject PanelObject;
	WorldPanel Panel;
	TimeSince TimeSincePrinted;

	protected override void OnStart()
	{
		CreatePanel();
	}

	void CreatePanel()
	{
		if ( PanelObject.IsValid() )
			return;

		PanelObject = new GameObject( true, "Money Printer Panel" );
		PanelObject.SetParent( GameObject );

		Panel = PanelObject.Components.Create<WorldPanel>();

		Panel.PanelSize = PanelSize;
		Panel.RenderScale = 1f;
		Panel.LookAtCamera = false;
		Panel.InteractionRange = 0f;

		var printerPanel = PanelObject.Components.Create<LightRPMoneyPrinterPanel>();
		printerPanel.Printer = this;

		UpdatePanelTransform();
	}

	void UpdatePanelTransform()
	{
		if ( !PanelObject.IsValid() )
			return;

		PanelObject.Transform.LocalPosition = PanelLocalPosition;
		PanelObject.Transform.LocalRotation = Rotation.From( PanelLocalRotation );
		PanelObject.Transform.LocalScale = PanelScale;

		if ( Panel.IsValid() )
			Panel.PanelSize = PanelSize;
	}

	protected override void OnUpdate()
	{
		UpdatePanelTransform();

		if ( Networking.IsHost )
			HandlePrinting();

		if ( !IsLocalPlayerLookingAtThisPrinter() )
			return;

		if ( LightRPMenu.IsLightRPMenuOpen )
			return;

		if ( LightRPChatbox.IsChatOpen() )
			return;

		if ( Input.Pressed( "use" ) )
		{
			CollectMoney( Connection.Local?.SteamId.ToString() ?? "" );
			Input.Clear( "use" );
		}
	}

	void HandlePrinting()
	{
		if ( !IsPrinting )
			return;

		if ( StoredMoney >= MaxStorage )
			return;

		if ( TimeSincePrinted < PrintInterval )
			return;

		TimeSincePrinted = 0f;

		StoredMoney += PrintAmount;
		StoredMoney = StoredMoney.Clamp( 0, MaxStorage );
	}

	bool IsLocalPlayerLookingAtThisPrinter()
	{
		var player = Player.FindLocalPlayer();

		if ( player == null )
			return false;

		if ( player.Transform.Position.Distance( Transform.Position ) > UseRange )
			return false;

		return IsPlayerLookingAtThisPrinter( player, UseRange );
	}

	bool CanPlayerUsePrinterHost( string steamId )
	{
		if ( string.IsNullOrWhiteSpace( steamId ) )
			return false;

		var player = Scene.GetAllComponents<Player>()
			.FirstOrDefault( x => x.SteamId.ToString() == steamId );

		if ( player == null )
			return false;

		if ( player.Transform.Position.Distance( Transform.Position ) > UseRange )
			return false;

		return IsPlayerLookingAtThisPrinter( player, UseRange );
	}

	bool IsPlayerLookingAtThisPrinter( Player player, float range )
	{
		if ( player == null )
			return false;

		var eye = player.EyeTransform;

		var trace = Scene.Trace
			.Ray( eye.Position, eye.Position + eye.Rotation.Forward * range )
			.IgnoreGameObjectHierarchy( player.GameObject )
			.WithoutTags( "player", "trigger", "invisible" )
			.Run();

		if ( !trace.Hit || !trace.GameObject.IsValid() )
			return false;

		var hitObject = trace.GameObject;

		if ( hitObject == GameObject )
			return true;

		if ( hitObject.Network.RootGameObject.IsValid() && hitObject.Network.RootGameObject == GameObject )
			return true;

		if ( hitObject.Components.Get<LightRPMoneyPrinter>( FindMode.EverythingInSelfAndAncestors ) == this )
			return true;

		if ( hitObject.Components.Get<LightRPMoneyPrinter>( FindMode.EverythingInSelfAndDescendants ) == this )
			return true;

		return false;
	}

	[Rpc.Host]
	void CollectMoney( string collectorSteamId )
	{
		if ( !CanPlayerUsePrinterHost( collectorSteamId ) )
			return;

		if ( StoredMoney <= 0 )
			return;

		var steamId = collectorSteamId;

		if ( string.IsNullOrWhiteSpace( steamId ) )
			return;

		var data = Scene.GetAllComponents<LightRPData>()
			.FirstOrDefault( x => x.IsRealPlayer && x.SteamId == steamId );

		if ( data == null )
			return;

		var amount = StoredMoney;

		StoredMoney = 0;

		data.Money += amount;
		data.Money = data.Money.Clamp( 0, 999999999 );

		_ = WebAPI.SavePlayer( data );
		_ = WebAPI.SavePrinterCollected( data, GetPrinterStatsKey(), GetPrinterName(), amount );

		SendPrinterMessage( steamId, $"Collected ${amount:n0} from printer." );
	}

	[Rpc.Broadcast]
	void SendPrinterMessage( string steamId, string message )
	{
		if ( Connection.Local?.SteamId.ToString() != steamId )
			return;

		LightRPChatbox.AddCoinflipMessage( "Printer", message );
	}

	string GetPrinterStatsKey()
	{
		var name = GetPrinterName();

		if ( string.IsNullOrWhiteSpace( name ) )
			return "money_printer";

		return name.ToLowerInvariant()
			.Replace( " ", "_" )
			.Replace( "'", "" )
			.Replace( "\"", "" );
	}

	public string GetStoredMoneyText()
	{
		return $"${StoredMoney:n0}";
	}

	public string GetPrinterName()
	{
		return $"{GetName}";
	}

	public string GetStatusText()
	{
		return IsPrinting ? "Printing" : "Offline";
	}
}
