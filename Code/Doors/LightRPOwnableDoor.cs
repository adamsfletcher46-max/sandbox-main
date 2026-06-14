using Sandbox;
using Sandbox.Wiremod;
using System;
using System.Linq;

namespace LightRP;

/// <summary>
/// Put this on the same GameObject as the Sandbox.Mapping.Door component.
/// Custom network animation is used because the normal mapping door visual only replicated to the host in testing.
/// Creates one prompt on each side of the door, but only the side the player is facing will display.
/// </summary>
public sealed class LightRPOwnableDoor : Sandbox.Component
{
	[Property] public string DoorId { get; set; } = "";
	[Property] public int Price { get; set; } = 500;

	[Property] public float UseRange { get; set; } = 170f;
	[Property] public float PromptRange { get; set; } = 260f;

	[Property, Group( "Input" )] public string BuyInputAction { get; set; } = "use";

	[Property, Group( "Prompt" )] public bool ForceWorkingPromptValues { get; set; } = false;

	// Y = sideways across the door.
	// Z = height.
	// X is ignored by the prompt depth system below so old serialized X values cannot fight it.
	[Property, Group( "Prompt" )] public Vector3 PromptLocalPosition { get; set; } = new Vector3( 0f, 23f, 50f );
	[Property, Group( "Prompt" )] public Angles PromptLocalRotation { get; set; } = new Angles( 0f, 0f, 0f );
	[Property, Group( "Prompt" )] public float PromptScale { get; set; } = 0.4f;
	[Property, Group( "Prompt" )] public Vector2 PromptSize { get; set; } = new Vector2( 1800f, 560f );

	// These are kept visible, but the actual depth is forced in UpdatePromptSideTransform()
	// because S&Box was keeping old serialized property values.
	[Property, Group( "Prompt" )] public float PromptDepthFront { get; set; } = 1.2f;
	[Property, Group( "Prompt" )] public float PromptDepthBack { get; set; } = 1.2f;

	[Property, Group( "Door Animation" )] public bool UseCustomNetworkAnimation { get; set; } = true;
	[Property, Group( "Door Animation" )] public float CustomTargetAngle { get; set; } = 90f;
	[Property, Group( "Door Animation" )] public float CustomSpeed { get; set; } = 220f;
	[Property, Group( "Door Animation" )] public bool OpenAwayFromPlayer { get; set; } = true;
	[Property, Group( "Door Animation" )] public bool InvertOpenDirection { get; set; } = false;

	Sandbox.Mapping.Door Door;
	Sandbox.WorldPanel FrontPromptPanel;
	Sandbox.WorldPanel BackPromptPanel;

	GameObject FrontPromptObject;
	GameObject BackPromptObject;

	Vector3 ClosedLocalPosition;
	Rotation ClosedLocalRotation;
	bool CapturedClosedTransform;

	float VisualOpenAmount;
	float TargetOpenAmount;
	float VisualOpenDirection = 1f;


	public bool IsManholeDoor()
	{
		var name = (GameObject?.Name ?? "").Trim().ToLowerInvariant();
		return name == "manhole" || name.StartsWith( "manhole" );
	}

	public bool IsVisuallyOpen => TargetOpenAmount > 0.5f;

	protected override void OnStart()
	{
		Door = GameObject.Components.Get<Sandbox.Mapping.Door>();

		CaptureClosedTransform();

		LightRPDoorOwnershipSystem.AssignSceneDoorIds( Game.ActiveScene );

		if ( ForceWorkingPromptValues )
			ApplyWorkingPromptValues();

		if ( !IsManholeDoor() )
			CreatePrompt();

		if ( Networking.IsHost )
		{
			LightRPBuildAccessSystem.GetOrCreate();
			LightRPDoorOwnershipSystem.GetOrCreate();
			UpdateDoorLockState();
		}
	}

	protected override void OnDestroy()
	{
		DeletePrompt();
	}

	protected override void OnDisabled()
	{
		DeletePrompt();
	}

	protected override void OnUpdate()
	{
		if ( ForceWorkingPromptValues )
			ApplyWorkingPromptValues();

		EnsurePromptObjectsStillExist();
		if ( !IsManholeDoor() )
			UpdatePromptTransform();

		UpdateCustomDoorAnimation();

		if ( Networking.IsHost )
			UpdateDoorLockState();

		if ( LightRPHands.IsLocalHandsActive )
			return;

		if ( !IsLocalLookingAtThisDoor() )
			return;

		if ( !IsLocalInUseRange() )
			return;

		if ( LightRPMenu.IsLightRPMenuOpen || LightRPChatbox.IsChatOpen() )
			return;

		if ( LightRPBlackjackMenu.IsBlackjackOpen || LightRPBaccaratMenu.IsBaccaratOpen || LightRPRouletteMenu.IsRouletteOpen )
			return;

		if ( Input.Pressed( "use" ) )
		{
			HandleTapUse();
			Input.Clear( "use" );
		}
	}

	void CaptureClosedTransform()
	{
		if ( CapturedClosedTransform )
			return;

		ClosedLocalPosition = Transform.LocalPosition;
		ClosedLocalRotation = Transform.LocalRotation;
		CapturedClosedTransform = true;
	}

	void ApplyWorkingPromptValues()
	{
		PromptLocalPosition = new Vector3( 0f, 23f, 50f );
		PromptLocalRotation = new Angles( 0f, 0f, 0f );
		PromptScale = 0.4f;
		PromptSize = new Vector2( 1800f, 560f );
		PromptDepthFront = 1.2f;
		PromptDepthBack = 1.2f;
	}

	void UpdateDoorLockState()
	{
		if ( Door == null )
			Door = GameObject.Components.Get<Sandbox.Mapping.Door>();

		if ( Door == null )
			return;

		Door.IsLocked = true;
		Door.IsUsable = false;
	}

	void HandleTapUse()
	{
		var local = Player.FindLocalPlayer();

		if ( local == null )
			return;

		var system = LightRPDoorOwnershipSystem.Get();

		if ( system == null )
			return;

		var steamId = local.SteamId.ToString();
		var doorId = GetResolvedDoorId();

		// Manholes are always usable and never owned.
		if ( IsManholeDoor() )
		{
			LightRPDoorOwnershipRpc.RequestUseDoor( steamId, doorId, -1f );
			return;
		}

		// Government doors are never buyable.
		if ( IsGovernmentDoor() )
		{
			if ( LocalPlayerCanUseDoor() )
				LightRPDoorOwnershipRpc.RequestUseDoor( steamId, doorId, CalculateLocalOpenDirection() );

			return;
		}

		if ( !system.IsOwned( doorId ) )
		{
			LightRPDoorOwnershipRpc.RequestBuyDoor( steamId, doorId );
			return;
		}

		if ( LocalPlayerCanUseDoor() )
			LightRPDoorOwnershipRpc.RequestUseDoor( steamId, doorId, CalculateLocalOpenDirection() );
	}

	public string GetResolvedDoorId()
	{
		if ( TryGetGovernmentDoorPairId( out var governmentPairId ) )
			return governmentPairId;
		if ( TryGetDoubleDoorPairId( out var pairId ) )
			return pairId;

		if ( string.IsNullOrWhiteSpace( DoorId ) )
			LightRPDoorOwnershipSystem.AssignSceneDoorIds( Game.ActiveScene );

		if ( !string.IsNullOrWhiteSpace( DoorId ) )
			return DoorId.Trim();

		var p = GetPromptBasePosition();
		var r = Transform.Rotation.Angles();

		return $"door_{GameObject.Name}_{p.x:0.00}_{p.y:0.00}_{p.z:0.00}_{r.pitch:0.00}_{r.yaw:0.00}_{r.roll:0.00}";
	}


	public bool IsDoubleDoor()
	{
		return TryGetDoubleDoorNumber( out _ ) || TryGetGovernmentDoorNumber( out _ );
	}

	public bool IsDoubleDoorPromptOwner()
	{
		if ( TryGetGovernmentDoorNumber( out var governmentNumber ) )
			return governmentNumber % 2 == 1;

		if ( !TryGetDoubleDoorNumber( out var number ) )
			return true;

		return number % 2 == 1;
	}

	public float GetDoubleDoorVisualDirectionMultiplier()
	{
		if ( TryGetGovernmentDoorNumber( out var governmentNumber ) )
			return governmentNumber % 2 == 1 ? 1f : -1f;

		if ( !TryGetDoubleDoorNumber( out var number ) )
			return 1f;

		return number % 2 == 1 ? 1f : -1f;
	}

	bool TryGetDoubleDoorPairId( out string pairId )
	{
		pairId = "";

		if ( !TryGetDoubleDoorNumber( out var number ) )
			return false;

		var pair = ((number - 1) / 2) + 1;
		pairId = $"double_door_{pair:000}";
		return true;
	}

	bool TryGetDoubleDoorNumber( out int number )
	{
		number = 0;

		var name = (GameObject.Name ?? "").Trim().ToLowerInvariant();

		if ( !name.StartsWith( "d" ) )
			return false;

		var digits = "";

		for ( int i = 1; i < name.Length; i++ )
		{
			if ( !char.IsDigit( name[i] ) )
				break;

			digits += name[i];
		}

		if ( string.IsNullOrWhiteSpace( digits ) )
			return false;

		return int.TryParse( digits, out number ) && number > 0;
	}

	LightRPOwnableDoor[] GetDoubleDoorGroupMembers()
	{
		var id = GetResolvedDoorId();

		return Game.ActiveScene.GetAllComponents<LightRPOwnableDoor>()
			.Where( x => x != null && x.Enabled && x.GetResolvedDoorId() == id )
			.OrderBy( x => x.GameObject.Name )
			.ToArray();
	}

	Vector3 GetPromptBasePosition()
	{
		if ( !IsDoubleDoor() )
			return GetPromptBasePosition();

		var members = GetDoubleDoorGroupMembers();

		if ( members.Length <= 0 )
			return Transform.Position;

		var total = Vector3.Zero;

		foreach ( var member in members )
			total += member.Transform.Position;

		return total / members.Length;
	}

	Rotation GetPromptBaseRotation()
	{
		if ( !IsDoubleDoor() )
			return Transform.Rotation;

		var members = GetDoubleDoorGroupMembers();

		if ( members.Length <= 0 )
			return Transform.Rotation;

		var owner = members.FirstOrDefault( x => x.IsDoubleDoorPromptOwner() );

		return owner != null ? owner.Transform.Rotation : Transform.Rotation;
	}


	public bool IsGovernmentDoor()
	{
		return TryGetGovernmentDoorNumber( out _ ) || IsGovernmentSingleDoorName();
	}

	public bool IsGovernmentDoubleDoor()
	{
		return TryGetGovernmentDoorNumber( out _ );
	}

	public bool IsGovernmentDoorPromptOwner()
	{
		if ( !TryGetGovernmentDoorNumber( out var number ) )
			return true;

		return number % 2 == 1;
	}

	public string GetGovernmentDoorTag()
	{
		return IsGovernmentDoor() ? "Government Door" : "";
	}

	bool TryGetGovernmentDoorPairId( out string pairId )
	{
		pairId = "";

		if ( !TryGetGovernmentDoorNumber( out var number ) )
			return false;

		var pairNumber = ((number - 1) / 2) + 1;
		pairId = $"government_door_{pairNumber:000}";
		return true;
	}

	bool TryGetGovernmentDoorNumber( out int number )
	{
		number = 0;

		var name = (GameObject.Name ?? "").Trim().ToLowerInvariant();

		if ( string.IsNullOrWhiteSpace( name ) )
			return false;

		// Expected names: g1, g2, g3, g4, etc.
		if ( !name.StartsWith( "g" ) )
			return false;

		var digits = "";

		for ( var i = 1; i < name.Length; i++ )
		{
			if ( !char.IsDigit( name[i] ) )
				break;

			digits += name[i];
		}

		if ( string.IsNullOrWhiteSpace( digits ) )
			return false;

		return int.TryParse( digits, out number ) && number > 0;
	}

	bool IsGovernmentSingleDoorName()
	{
		var name = (GameObject.Name ?? "").Trim().ToLowerInvariant();

		return name == "g" || name.StartsWith( "g_" ) || name.StartsWith( "g-" ) || name.Contains( "government" );
	}

	public bool LocalPlayerCanLockGovernmentDoor()
	{
		if ( !IsGovernmentDoor() )
			return true;

		var player = Player.FindLocalPlayer();

		if ( player == null )
			return false;

		var data = Game.ActiveScene.GetAllComponents<LightRPData>()
			.FirstOrDefault( x => x != null && x.IsRealPlayer && x.SteamId == player.SteamId.ToString() );

		return IsGovernmentJob( data?.Job );
	}

	public static bool IsGovernmentJob( string job )
	{
		if ( string.IsNullOrWhiteSpace( job ) )
			return false;

		job = job.Trim().ToLowerInvariant();

		return job == "mayor"
			|| job == "police"
			|| job == "police officer"
			|| job == "cop"
			|| job.Contains( "police" );
	}

	void DeletePrompt()
	{
		if ( FrontPromptObject.IsValid() )
			FrontPromptObject.Destroy();

		if ( BackPromptObject.IsValid() )
			BackPromptObject.Destroy();

		FrontPromptObject = null;
		BackPromptObject = null;
		FrontPromptPanel = null;
		BackPromptPanel = null;
	}

	void EnsurePromptObjectsStillExist()
	{
		if ( IsManholeDoor() )
		{
			DeletePrompt();
			return;
		}

		if ( FrontPromptObject.IsValid() && BackPromptObject.IsValid() && FrontPromptPanel.IsValid() && BackPromptPanel.IsValid() )
			return;

		DeletePrompt();
		CreatePrompt();
	}

	void CreatePrompt()
	{
		if ( IsManholeDoor() )
		{
			DeletePrompt();
			return;
		}

		if ( !IsDoubleDoorPromptOwner() )
			return;

		if ( FrontPromptPanel.IsValid() && BackPromptPanel.IsValid() )
			return;

		var doorId = GetResolvedDoorId();

		foreach ( var oldPrompt in Game.ActiveScene.GetAllComponents<LightRPDoorPrompt>().ToList() )
		{
			if ( oldPrompt == null || oldPrompt.GameObject == null )
				continue;

			var oldName = oldPrompt.GameObject.Name ?? "";

			if ( oldPrompt.DoorId == doorId || oldName.Contains( doorId ) )
				oldPrompt.GameObject.Destroy();
		}

		FrontPromptObject = CreatePromptSide( "Front", doorId, 1f );
		BackPromptObject = CreatePromptSide( "Back", doorId, -1f );

		UpdatePromptTransform();
	}

	GameObject CreatePromptSide( string sideName, string doorId, float side )
	{
		var promptObject = new GameObject( true, $"LightRP Door Prompt {sideName} - {doorId}" );

		var panel = promptObject.Components.Create<Sandbox.WorldPanel>();
		panel.RenderScale = 0.9f;
		panel.PanelSize = PromptSize;
		panel.InteractionRange = 0f;
		panel.LookAtCamera = false;

		var prompt = promptObject.Components.Create<LightRPDoorPrompt>();
		prompt.DoorId = doorId;
		prompt.Side = side;

		if ( side > 0f )
			FrontPromptPanel = panel;
		else
			BackPromptPanel = panel;

		return promptObject;
	}

	void UpdatePromptTransform()
	{
		UpdatePromptSideTransform( FrontPromptObject, FrontPromptPanel, 1f );
		UpdatePromptSideTransform( BackPromptObject, BackPromptPanel, -1f );
	}

	void UpdatePromptSideTransform( GameObject promptObject, Sandbox.WorldPanel promptPanel, float side )
	{
		if ( !promptObject.IsValid() )
			return;

		// Hardcoded on purpose because the S&Box scene/prefab serialized values were not updating reliably.
		// side > 0f is the side that was moving when you said "that was the front".
		// So this pushes THAT side further out and leaves the other side close.
		const float SidePositiveDepth = 3.6f;
		const float SideNegativeDepth = 2f;

		var depth = side > 0f ? SidePositiveDepth : SideNegativeDepth;

		promptObject.Transform.Position =
			Transform.Position
			+ GetPromptBaseRotation().Forward * (depth * side)
			+ GetPromptBaseRotation().Right * PromptLocalPosition.y
			+ GetPromptBaseRotation().Up * PromptLocalPosition.z;

		var sideRotation = side > 0f
			? Rotation.Identity
			: Rotation.FromYaw( 180f );

		promptObject.Transform.Rotation =
			GetPromptBaseRotation() * sideRotation * Rotation.From( PromptLocalRotation );

		promptObject.Transform.Scale = PromptScale;

		if ( promptPanel.IsValid() )
		{
			promptPanel.PanelSize = PromptSize;
			promptPanel.LookAtCamera = false;
		}
	}

	public bool IsLocalInRange()
	{
		var player = Player.FindLocalPlayer();

		if ( player == null )
			return false;

		return player.Transform.Position.Distance( Transform.Position ) <= PromptRange;
	}

	public bool IsLocalInUseRange()
	{
		var player = Player.FindLocalPlayer();

		if ( player == null )
			return false;

		return player.Transform.Position.Distance( Transform.Position ) <= UseRange;
	}

	public bool IsLocalLookingAtThisDoor()
	{
		return IsLocalLookingAtThisDoorSide( 0f );
	}

	public bool IsLocalLookingAtThisDoorSide( float side )
	{
		var player = Player.FindLocalPlayer();

		if ( player == null )
			return false;

		if ( player.Transform.Position.Distance( Transform.Position ) > PromptRange )
			return false;

		if ( side != 0f && !IsLocalOnDoorSide( side ) )
			return false;

		var eyePosition = player.EyeTransform.Position;
		var lookDirection = player.EyeTransform.Rotation.Forward;

		var doorDirection = (Transform.Position + Vector3.Up * 40f - eyePosition).Normal;
		var dot = Vector3.Dot( lookDirection, doorDirection );

		if ( dot < 0.22f )
			return false;

		var closest = Game.ActiveScene
			.GetAllComponents<LightRPOwnableDoor>()
			.Where( x => x != null && x.Enabled )
			.Select( x =>
			{
				var dir = (x.Transform.Position + Vector3.Up * 40f - eyePosition).Normal;

				return new
				{
					Door = x,
					Dot = Vector3.Dot( lookDirection, dir ),
					Distance = x.Transform.Position.Distance( player.Transform.Position )
				};
			} )
			.Where( x => x.Dot >= 0.22f && x.Distance <= x.Door.PromptRange )
			.OrderByDescending( x => x.Dot )
			.ThenBy( x => x.Distance )
			.FirstOrDefault();

		return closest?.Door == this;
	}

	public bool IsLocalOnDoorSide( float side )
	{
		var player = Player.FindLocalPlayer();

		if ( player == null )
			return false;

		var toPlayer = player.Transform.Position - Transform.Position;
		var forwardSide = Vector3.Dot( toPlayer, Transform.Rotation.Forward );

		if ( side >= 0f )
			return forwardSide >= 0f;

		return forwardSide < 0f;
	}

	public string GetPromptTitle()
	{
		var system = LightRPDoorOwnershipSystem.Get();
		var doorId = GetResolvedDoorId();

		if ( IsGovernmentDoor() )
			return "Government Door";

		if ( system == null || !system.IsOwned( doorId ) )
			return "For Sale";

		return $"Owned by {system.GetOwnerName( doorId )}";
	}

	public string GetPromptSubtitle()
	{
		var player = Player.FindLocalPlayer();

		if ( player == null )
			return "";

		var system = LightRPDoorOwnershipSystem.Get();
		var doorId = GetResolvedDoorId();

		if ( IsGovernmentDoor() )
		{
			return "Government access - press E to open";
		}

		if ( system == null || !system.IsOwned( doorId ) )
			return $"Press E to buy door - ${Price:n0}";

		var steamId = player.SteamId.ToString();
		var ownerSteamId = system.GetOwnerSteamId( doorId );
		var unlocked = system.IsDoorUnlocked( doorId );

		if ( !unlocked )
		{
			if ( steamId == ownerSteamId )
				return "Locked - hold E to unlock";

			return "Locked";
		}

		return "Unlocked - press E to open";
	}

	public bool LocalPlayerCanUseDoor()
	{
		var player = Player.FindLocalPlayer();

		if ( player == null )
			return false;

		var system = LightRPDoorOwnershipSystem.Get();

		if ( system == null )
			return false;

		return system.PlayerCanUseDoor( GetResolvedDoorId(), player.SteamId.ToString() );
	}

	public bool HostCanUseDoor( string steamId )
	{
		var system = LightRPDoorOwnershipSystem.Get();

		if ( system == null )
			return false;

		return system.PlayerCanUseDoor( GetResolvedDoorId(), steamId );
	}

	public float CalculateLocalOpenDirection()
	{
		var direction = 1f;

		if ( OpenAwayFromPlayer )
		{
			var player = Player.FindLocalPlayer();

			if ( player != null )
			{
				var toPlayer = player.Transform.Position - Transform.Position;
				var side = Vector3.Dot( toPlayer, Transform.Rotation.Forward );

				direction = side >= 0f ? -1f : 1f;
			}
		}

		if ( InvertOpenDirection )
			direction *= -1f;

		return direction;
	}

	public void SetNetworkVisualState( bool open, float direction )
	{
		TargetOpenAmount = open ? 1f : 0f;

		if ( direction != 0f )
			VisualOpenDirection = direction >= 0f ? 1f : -1f;
	}

	void UpdateCustomDoorAnimation()
	{
		if ( !UseCustomNetworkAnimation )
			return;

		if ( !CapturedClosedTransform )
			CaptureClosedTransform();

		var target = TargetOpenAmount;
		var speed = MathF.Max( CustomSpeed, 1f );

		// Manholes slide and rotate slightly when opening.
		// Keep part of the lid visible so players can still close it.
		if ( IsManholeDoor() )
		{
			const float ManholeSlideDistance = 42f;
			const float ManholeSlideSpeed = 0.85f;
			const float ManholeRotateAngle = 90f;

			VisualOpenAmount = MoveTowards( VisualOpenAmount, target, Time.Delta * ManholeSlideSpeed );

			var slideOffset = new Vector3( 0f, -ManholeSlideDistance * VisualOpenAmount, 0f );
			var rotationOffset = Rotation.FromYaw( -ManholeRotateAngle * VisualOpenAmount );

			Transform.LocalPosition = ClosedLocalPosition + slideOffset;
			Transform.LocalRotation = ClosedLocalRotation * rotationOffset;
			return;
		}

		var angle = MathF.Abs( GetDoorTargetAngle() );

		if ( angle <= 0f )
			angle = 90f;

		var maxDelta = Time.Delta * (speed / angle);
		VisualOpenAmount = MoveTowards( VisualOpenAmount, target, maxDelta );

		var finalAngle = angle * VisualOpenDirection * VisualOpenAmount;

		Transform.LocalPosition = ClosedLocalPosition;
		Transform.LocalRotation = ClosedLocalRotation * Rotation.FromYaw( finalAngle );
	}

	float GetDoorTargetAngle()
	{
		if ( CustomTargetAngle != 0f )
			return CustomTargetAngle;

		if ( Door != null && Door.TargetAngle != 0f )
			return Door.TargetAngle;

		return 90f;
	}

	static float MoveTowards( float current, float target, float maxDelta )
	{
		if ( MathF.Abs( target - current ) <= maxDelta )
			return target;

		return current + MathF.Sign( target - current ) * maxDelta;
	}
}
