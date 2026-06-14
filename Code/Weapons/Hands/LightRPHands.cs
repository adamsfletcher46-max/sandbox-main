using Sandbox;
using Sandbox.Wiremod;
using System;
using System.Collections.Generic;
using System.Linq;

namespace LightRP;

/// <summary>
/// LightRP hands tool.
///
/// This keeps your existing LightRP interaction priority:
/// doors / manholes / ATMs / keypads are handled first, then generic hand pickup runs after.
/// That means normal systems still work and the hands only grab loose physics objects.
/// </summary>
public sealed class LightRPHands : ScreenWeapon
{
	[Property, Group( "LightRP" )] public bool PermanentInventoryTool { get; set; } = true;

	[Property, Group( "LightRP Hands Pickup" )] public bool EnablePhysicsPickup { get; set; } = true;
	[Property, Group( "LightRP Hands Pickup" )] public float PickupRange { get; set; } = 175f;
	[Property, Group( "LightRP Hands Pickup" )] public float HoldDistance { get; set; } = 82f;
	[Property, Group( "LightRP Hands Pickup" )] public float HoldStrength { get; set; } = 18f;
	[Property, Group( "LightRP Hands Pickup" )] public float MaxHeldVelocity { get; set; } = 620f;
	[Property, Group( "LightRP Hands Pickup" )] public float ThrowVelocity { get; set; } = 520f;
	[Property, Group( "LightRP Hands Pickup" )] public float MaxCarryDistanceFromPlayer { get; set; } = 275f;

	[Property, Group( "LightRP Hands DXRP Controls" )] public bool EnableMouseRotate { get; set; } = true;
	[Property, Group( "LightRP Hands DXRP Controls" )] public bool EnableWheelDistance { get; set; } = true;
	[Property, Group( "LightRP Hands DXRP Controls" )] public float MinHoldDistance { get; set; } = 45f;
	[Property, Group( "LightRP Hands DXRP Controls" )] public float MaxHoldDistance { get; set; } = 145f;
	[Property, Group( "LightRP Hands DXRP Controls" )] public float WheelDistanceStep { get; set; } = 8f;
	[Property, Group( "LightRP Hands DXRP Controls" )] public float RotateSensitivity { get; set; } = 0.30f;
	[Property, Group( "LightRP Hands DXRP Controls" )] public float PrecisionRotateMultiplier { get; set; } = 0.25f;
	[Property, Group( "LightRP Hands DXRP Controls" )] public bool HoldUseToRotate { get; set; } = true;
	[Property, Group( "LightRP Hands DXRP Controls" )] public bool ReloadResetsRotation { get; set; } = true;
	[Property, Group( "LightRP Hands DXRP Controls" )] public bool KeepHeldRotationStable { get; set; } = true;

	// Put DXRP/your copied hands VM here if you want a dedicated hands viewmodel prefab later.
	// This code does not depend on it because your current ScreenWeapon/prefab setup already handles the equipped tool.
	[Property, Group( "LightRP Hands Visuals" )] public string HandsViewModelPrefabPath { get; set; } = "weapons/hands/vm_hands.prefab";

	float NextPermanentToolCheck;
	GameObject HeldObject;
	Rigidbody HeldBody;
	ModelPhysics HeldModelPhysics;
	bool HeldHadGravity;
	bool HeldHadMotion;
	bool HeldHadCollisionEvents;
	bool HeldHadCollisionUpdateEvents;
	float NextPickupTraceTime;
	GameObject CachedCarryTarget;
	float CachedCarryTargetUntil;
	float NextHeldHostUpdateTime;

	Rotation HeldTargetRotation = Rotation.Identity;
	float StartingHoldDistance;

	public static bool IsLocalHandsActive { get; private set; }

	public static bool DoorMenuVisible { get; private set; }
	public static string DoorMenuTitle { get; private set; } = "";
	public static string DoorMenuSubtitle { get; private set; } = "";
	public static string[] DoorMenuActions { get; private set; } = Array.Empty<string>();
	public static string DoorMenuHint { get; private set; } = "";

	public static bool IsHoldingObject { get; private set; }
	public static string HoldingObjectName { get; private set; } = "";
	public static bool IsRotatingHeldObject { get; private set; }
	public static string HoverHint { get; private set; } = "";

	static string CurrentDoorId = "";
	static LightRPOwnableDoor CurrentDoor;
	static float LastDoorSeenTime;

	static bool UseWasDown;
	static bool UseHoldStarted;
	static bool UseHoldOpenedMenu;
	static float UseHoldStartTime;

	const float HoldToOpenSeconds = 0.45f;
	const float LoseDoorGraceSeconds = 0.25f;

	protected override void OnStart()
	{
		base.OnStart();
		MakePermanentHandsTool();
	}

	protected override void OnUpdate()
	{
		base.OnUpdate();

		if ( RealTime.Now >= NextPermanentToolCheck )
		{
			NextPermanentToolCheck = RealTime.Now + 0.25f;
			MakePermanentHandsTool();
		}
	}

	public override void OnControl( Player player )
	{
		MakePermanentHandsTool();

		// IMPORTANT:
		// Do this BEFORE base.OnControl().
		// ScreenWeapon/base weapon control can hide/lock the mouse on clients.
		// When the Q/spawn menu or any mouse UI is open, Hands must fully back out
		// so the UI keeps the cursor and receives mouse clicks.
		if ( IsAnyMouseUiOpen() )
		{
			IsLocalHandsActive = true;
			HoverHint = "";
			Mouse.Visibility = MouseVisibility.Visible;
			Input.AnalogLook = Angles.Zero;
			ResetUseHoldState();
			HideDoorMenuOnly();
			return;
		}

		// If we are carrying something, mouse wheel belongs to the hands distance control,
		// not inventory weapon cycling. Clear the inventory wheel actions before and after
		// BaseCarryable/weapon processing so the scroll input cannot leak through.
		if ( HeldObject.IsValid() )
			ClearInventoryWheelInputs();

		base.OnControl( player );

		IsLocalHandsActive = true;
		HoverHint = "";

		if ( player == null )
		{
			DropHeldObject( false );
			return;
		}

		// If we already have something, holding takes priority until released/thrown.
		// This is where the DXRP/GMod-style hand controls live.
		if ( HeldObject.IsValid() )
		{
			UpdateHeldObject( player );

			if ( Input.Released( "attack1" ) )
				DropHeldObject( false );

			if ( Input.Pressed( "attack2" ) )
				DropHeldObject( true, player );

			Input.Clear( "attack1" );
			Input.Clear( "attack2" );
			ClearInventoryWheelInputs();

			// While holding E to rotate an object, mouse movement should rotate the held prop only.
			// S&Box camera/player controllers read Input.AnalogLook, so zero it after we read
			// Input.MouseDelta for object rotation. This keeps the camera still while rotating.
			if ( Input.Down( "use" ) )
			{
				Input.AnalogLook = Angles.Zero;
				Input.Clear( "use" );
			}

			return;
		}

		var door = FindDoor( player );

		if ( door != null )
		{
			if ( door.IsManholeDoor() )
			{
				LastDoorSeenTime = RealTime.Now;
				HideDoorMenuOnly();
				ResetUseHoldState();

				if ( Input.Pressed( "use" ) )
				{
					var system = LightRPDoorOwnershipSystem.Get();

					if ( system != null )
						system.RequestUseDoor( player.SteamId.ToString(), door.GetResolvedDoorId(), -1f );
				}

				return;
			}

			LastDoorSeenTime = RealTime.Now;

			if ( CurrentDoorId != door.GetResolvedDoorId() )
			{
				CurrentDoorId = door.GetResolvedDoorId();
				CurrentDoor = door;
				ResetUseHoldState();
				HideDoorMenuOnly();
			}

			UpdateDoorMenuText( player, door );
			HandleDoorInput( player, door );
			return;
		}

		if ( RealTime.Now - LastDoorSeenTime > LoseDoorGraceSeconds )
		{
			HideDoorMenu();
			ResetUseHoldState();
		}

		var atm = FindATM( player );

		if ( atm != null )
		{
			atm.UpdateAim( player );

			if ( Input.Pressed( "attack1" ) || Input.Pressed( "use" ) )
				atm.Click( player );

			return;
		}

		var keypad = FindKeypad( player );

		if ( keypad != null )
		{
			keypad.UpdateAim( player );

			if ( Input.Pressed( "attack1" ) || Input.Pressed( "use" ) )
				keypad.Click( player );

			return;
		}

		HandlePickupInput( player );
	}

	protected override void OnDisabled()
	{
		base.OnDisabled();

		DropHeldObject( false );

		IsLocalHandsActive = false;
		HoverHint = "";
		HideDoorMenu();
		ResetUseHoldState();
	}

	protected override void OnDestroy()
	{
		DropHeldObject( false );
		base.OnDestroy();
	}

	void HandlePickupInput( Player player )
	{
		if ( !EnablePhysicsPickup )
			return;

		var target = FindCarryTarget( player );

		if ( target.IsValid() )
		{
			HoverHint = "Hold Mouse1: pick up  •  E + mouse: rotate  •  Wheel: distance";
		}

		if ( !Input.Pressed( "attack1" ) )
			return;

		if ( !target.IsValid() )
			return;

		PickupObject( target );
		Input.Clear( "attack1" );
	}

	void PickupObject( GameObject target )
	{
		if ( !target.IsValid() )
			return;

		var body = target.Components.Get<Rigidbody>( FindMode.EverythingInSelfAndAncestors )
			?? target.Components.Get<Rigidbody>( FindMode.EverythingInSelfAndDescendants );

		var modelPhysics = target.Components.Get<ModelPhysics>( FindMode.EverythingInSelfAndAncestors )
			?? target.Components.Get<ModelPhysics>( FindMode.EverythingInSelfAndDescendants );

		if ( body == null && modelPhysics == null )
			return;

		HeldObject = body != null ? body.GameObject : modelPhysics.GameObject;
		HeldBody = body;
		HeldModelPhysics = modelPhysics;

		if ( HeldBody != null )
		{
			HeldHadGravity = HeldBody.Gravity;
			HeldHadMotion = HeldBody.MotionEnabled;
			HeldHadCollisionEvents = HeldBody.CollisionEventsEnabled;
			HeldHadCollisionUpdateEvents = HeldBody.CollisionUpdateEventsEnabled;

			HeldBody.MotionEnabled = true;
			HeldBody.Gravity = false;
			HeldBody.CollisionEventsEnabled = false;
			HeldBody.CollisionUpdateEventsEnabled = false;
			HeldBody.AngularVelocity = Vector3.Zero;
		}

		if ( HeldModelPhysics != null )
			HeldModelPhysics.MotionEnabled = true;

		BeginHoldObjectHost( HeldObject );

		ClearCarryTargetCache();
		IsHoldingObject = true;
		HoldingObjectName = NiceObjectName( HeldObject );
		HeldTargetRotation = HeldObject.WorldRotation;
		StartingHoldDistance = HoldDistance.Clamp( MinHoldDistance, MaxHoldDistance );
	}

	void UpdateHeldObject( Player player )
	{
		if ( player == null || !HeldObject.IsValid() )
		{
			DropHeldObject( false );
			return;
		}

		HandleHeldDistanceInput();
		HandleHeldRotationInput( player );

		var eye = player.EyeTransform;
		var wanted = eye.Position + eye.Rotation.Forward * HoldDistance;
		var distanceFromPlayer = HeldObject.Transform.Position.Distance( player.Transform.Position );

		if ( distanceFromPlayer > MaxCarryDistanceFromPlayer )
		{
			DropHeldObject( false );
			return;
		}

		if ( HeldBody != null )
		{
			var delta = wanted - HeldBody.Transform.Position;
			var velocity = delta * HoldStrength;

			if ( velocity.Length > MaxHeldVelocity )
				velocity = velocity.Normal * MaxHeldVelocity;

			HeldBody.MotionEnabled = true;
			HeldBody.Gravity = false;
			HeldBody.Velocity = velocity;
			HeldBody.AngularVelocity *= 0.70f;
		}
		else
		{
			HeldObject.WorldPosition = HeldObject.WorldPosition.LerpTo( wanted, Time.Delta * HoldStrength );
		}

		if ( KeepHeldRotationStable || IsRotatingHeldObject )
			HeldObject.WorldRotation = HeldTargetRotation;

		if ( RealTime.Now >= NextHeldHostUpdateTime )
		{
			NextHeldHostUpdateTime = RealTime.Now + 0.02f;

			UpdateHeldObjectHost(
				HeldObject,
				wanted,
				HeldTargetRotation,
				KeepHeldRotationStable || IsRotatingHeldObject,
				HoldStrength,
				MaxHeldVelocity
			);
		}

		IsHoldingObject = true;
		HoldingObjectName = NiceObjectName( HeldObject );
		HoverHint = IsRotatingHeldObject
			? "E + mouse: rotate  •  Shift: precision  •  R: reset"
			: "Release Mouse1: drop  •  Mouse2: throw  •  E + mouse: rotate  •  Wheel: distance";
	}

	void HandleHeldDistanceInput()
	{
		if ( !EnableWheelDistance )
		{
			ClearInventoryWheelInputs();
			return;
		}

		// S&Box exposes wheel as Input.MouseWheel.y in the current input API.
		// We also clear the common inventory wheel actions so scrolling while carrying
		// only changes carry distance and never cycles toolbar slots.
		var delta = Input.MouseWheel.y;

		// Consume wheel input before toolbar / inventory systems see it.
		if ( MathF.Abs( delta ) > 0.001f )
		{
			Input.Clear( "invnext" );
			Input.Clear( "invprev" );
			Input.Clear( "slotnext" );
			Input.Clear( "slotprev" );
			Input.Clear( "nextweapon" );
			Input.Clear( "prevweapon" );
			Input.MouseWheel = Vector2.Zero;
		}

		ClearInventoryWheelInputs();

		if ( MathF.Abs( delta ) <= 0.001f )
			return;

		HoldDistance = (HoldDistance + delta * WheelDistanceStep).Clamp( MinHoldDistance, MaxHoldDistance );
	}

	static void ClearInventoryWheelInputs()
	{
		// Different S&Box templates name these slightly differently, so clear the lot.
		// Unknown action names are harmless; known ones stop the inventory from consuming scroll.
		Input.Clear( "invnext" );
		Input.Clear( "invprev" );
		Input.Clear( "slotnext" );
		Input.Clear( "slotprev" );
		Input.Clear( "nextweapon" );
		Input.Clear( "prevweapon" );
	}

	void HandleHeldRotationInput( Player player )
	{
		IsRotatingHeldObject = false;

		if ( player == null || !EnableMouseRotate || !HoldUseToRotate )
			return;

		if ( ReloadResetsRotation && Input.Pressed( "reload" ) )
		{
			HeldTargetRotation = player.EyeTransform.Rotation;
			Input.Clear( "reload" );
			return;
		}

		if ( !Input.Down( "use" ) )
			return;

		IsRotatingHeldObject = true;

		var mouse = Input.MouseDelta;
		var precision = Input.Down( "run" ) ? PrecisionRotateMultiplier : 1f;
		var amount = RotateSensitivity * precision;

		if ( mouse.Length <= 0.001f )
			return;

		var eyeRot = player.EyeTransform.Rotation;
		var yaw = Rotation.FromAxis( eyeRot.Up, -mouse.x * amount );
		var pitch = Rotation.FromAxis( eyeRot.Right, mouse.y * amount );

		HeldTargetRotation = yaw * pitch * HeldTargetRotation;
	}

	void DropHeldObject( bool throwObject, Player player = null )
	{
		if ( HeldObject.IsValid() )
		{
			var throwVelocity = Vector3.Zero;

			if ( throwObject && player != null )
				throwVelocity = player.EyeTransform.Rotation.Forward * ThrowVelocity;

			DropHeldObjectHost( HeldObject, throwObject, throwVelocity );
		}

		if ( HeldBody != null )
		{
			HeldBody.Gravity = HeldHadGravity;
			HeldBody.MotionEnabled = HeldHadMotion || throwObject;
			HeldBody.CollisionEventsEnabled = HeldHadCollisionEvents;
			HeldBody.CollisionUpdateEventsEnabled = HeldHadCollisionUpdateEvents;

			if ( throwObject && player != null )
				HeldBody.Velocity = player.EyeTransform.Rotation.Forward * ThrowVelocity;
		}

		if ( HeldModelPhysics != null )
			HeldModelPhysics.MotionEnabled = true;

		HeldObject = null;
		ClearCarryTargetCache();
		HeldBody = null;
		HeldModelPhysics = null;
		IsHoldingObject = false;
		HoldingObjectName = "";
		IsRotatingHeldObject = false;
		HeldTargetRotation = Rotation.Identity;
	}


	[Rpc.Host]
	void BeginHoldObjectHost( GameObject target )
	{
		if ( !target.IsValid() )
			return;

		var body = target.Components.Get<Rigidbody>( FindMode.EverythingInSelfAndAncestors )
			?? target.Components.Get<Rigidbody>( FindMode.EverythingInSelfAndDescendants );

		var modelPhysics = target.Components.Get<ModelPhysics>( FindMode.EverythingInSelfAndAncestors )
			?? target.Components.Get<ModelPhysics>( FindMode.EverythingInSelfAndDescendants );

		if ( body != null && body.IsValid() )
		{
			body.MotionEnabled = true;
			body.Gravity = false;
			body.CollisionEventsEnabled = false;
			body.CollisionUpdateEventsEnabled = false;
			body.Velocity = Vector3.Zero;
			body.AngularVelocity = Vector3.Zero;
		}

		if ( modelPhysics != null && modelPhysics.IsValid() )
			modelPhysics.MotionEnabled = true;
	}

	[Rpc.Host]
	void UpdateHeldObjectHost(
		GameObject target,
		Vector3 wantedPosition,
		Rotation wantedRotation,
		bool applyRotation,
		float holdStrength,
		float maxVelocity
	)
	{
		if ( !target.IsValid() )
			return;

		holdStrength = holdStrength.Clamp( 1f, 80f );
		maxVelocity = maxVelocity.Clamp( 50f, 3000f );

		var body = target.Components.Get<Rigidbody>( FindMode.EverythingInSelfAndAncestors )
			?? target.Components.Get<Rigidbody>( FindMode.EverythingInSelfAndDescendants );

		if ( body != null && body.IsValid() )
		{
			var delta = wantedPosition - body.Transform.Position;
			var velocity = delta * holdStrength;

			if ( velocity.Length > maxVelocity )
				velocity = velocity.Normal * maxVelocity;

			body.MotionEnabled = true;
			body.Gravity = false;
			body.CollisionEventsEnabled = false;
			body.CollisionUpdateEventsEnabled = false;
			body.Velocity = velocity;
			body.AngularVelocity *= 0.70f;

			if ( applyRotation )
				body.GameObject.WorldRotation = wantedRotation;

			return;
		}

		target.WorldPosition = target.WorldPosition.LerpTo( wantedPosition, Time.Delta * holdStrength );

		if ( applyRotation )
			target.WorldRotation = wantedRotation;
	}

	[Rpc.Host]
	void DropHeldObjectHost( GameObject target, bool throwObject, Vector3 throwVelocity )
	{
		if ( !target.IsValid() )
			return;

		var body = target.Components.Get<Rigidbody>( FindMode.EverythingInSelfAndAncestors )
			?? target.Components.Get<Rigidbody>( FindMode.EverythingInSelfAndDescendants );

		var modelPhysics = target.Components.Get<ModelPhysics>( FindMode.EverythingInSelfAndAncestors )
			?? target.Components.Get<ModelPhysics>( FindMode.EverythingInSelfAndDescendants );

		if ( body != null && body.IsValid() )
		{
			body.Gravity = true;
			body.MotionEnabled = true;
			body.CollisionEventsEnabled = true;
			body.CollisionUpdateEventsEnabled = true;

			if ( throwObject )
				body.Velocity = throwVelocity;
		}

		if ( modelPhysics != null && modelPhysics.IsValid() )
			modelPhysics.MotionEnabled = true;
	}

	GameObject FindCarryTarget( Player player )
	{
		if ( player == null || !player.IsValid() )
			return null;

		// Don't return null every frame between traces. The old 0.03s throttle made
		// the pickup HUD flash and made clicks miss unless they landed on a trace frame.
		if ( RealTime.Now < NextPickupTraceTime )
		{
			if ( CachedCarryTarget.IsValid() && RealTime.Now < CachedCarryTargetUntil )
				return CachedCarryTarget;

			return null;
		}

		NextPickupTraceTime = RealTime.Now + 0.03f;

		var start = player.EyeTransform.Position;
		var end = start + player.EyeTransform.Rotation.Forward * PickupRange;

		var tr = Scene.Trace.Ray( start, end )
			.IgnoreGameObjectHierarchy( player.GameObject )
			.WithoutTags( "invisible", "trigger", "playercontroller" )
			.UseHitboxes()
			.Run();

		if ( !tr.Hit || !tr.GameObject.IsValid() )
		{
			ClearCarryTargetCache();
			return null;
		}

		var go = tr.GameObject;

		// Money drops are allowed even if the trace hits the cash model child or prompt child.
		var moneyDrop = go.Components.Get<LightRPMoneyDrop>( FindMode.EverythingInSelfAndAncestors )
			?? go.Components.Get<LightRPMoneyDrop>( FindMode.EverythingInSelfAndDescendants );

		if ( moneyDrop != null && moneyDrop.IsValid() && !moneyDrop.PickedUp )
		{
			var moneyTarget = FindPhysicsRoot( moneyDrop.GameObject ) ?? moneyDrop.GameObject;
			SetCarryTargetCache( moneyTarget );
			return moneyTarget;
		}

		if ( IsBlockedInteractionTarget( go ) )
		{
			ClearCarryTargetCache();
			return null;
		}

		var root = FindPhysicsRoot( go );

		if ( root == null || !root.IsValid() )
		{
			ClearCarryTargetCache();
			return null;
		}

		if ( IsBlockedInteractionTarget( root ) )
		{
			ClearCarryTargetCache();
			return null;
		}

		SetCarryTargetCache( root );
		return root;
	}

	GameObject FindPhysicsRoot( GameObject go )
	{
		if ( go == null || !go.IsValid() )
			return null;

		var body = go.Components.Get<Rigidbody>( FindMode.EverythingInSelfAndAncestors )
			?? go.Components.Get<Rigidbody>( FindMode.EverythingInSelfAndDescendants );

		if ( body != null && body.IsValid() )
			return body.GameObject;

		var modelPhysics = go.Components.Get<ModelPhysics>( FindMode.EverythingInSelfAndAncestors )
			?? go.Components.Get<ModelPhysics>( FindMode.EverythingInSelfAndDescendants );

		if ( modelPhysics != null && modelPhysics.IsValid() )
			return modelPhysics.GameObject;

		return null;
	}

	void SetCarryTargetCache( GameObject target )
	{
		CachedCarryTarget = target;
		CachedCarryTargetUntil = RealTime.Now + 0.12f;
	}

	void ClearCarryTargetCache()
	{
		CachedCarryTarget = null;
		CachedCarryTargetUntil = 0f;
	}

	static bool IsBlockedInteractionTarget( GameObject go )
	{
		if ( go == null || !go.IsValid() )
			return true;

		if ( go.Components.Get<Player>( FindMode.EverythingInSelfAndAncestors ) != null )
			return true;

		if ( go.Components.Get<LightRPOwnableDoor>( FindMode.EverythingInSelfAndAncestors ) != null )
			return true;

		if ( go.Components.Get<LightRPATM>( FindMode.EverythingInSelfAndAncestors ) != null )
			return true;

		if ( go.Components.Get<global::LightRPWireKeypadComponent>( FindMode.EverythingInSelfAndAncestors ) != null )
			return true;

		var rootName = (go.Root?.Name ?? go.Name ?? "").ToLowerInvariant();

		if ( rootName.Contains( "door" ) || rootName.Contains( "atm" ) || rootName.Contains( "keypad" ) )
			return true;

		return false;
	}

	static string NiceObjectName( GameObject go )
	{
		if ( go == null || !go.IsValid() )
			return "object";

		var name = go.Name;

		if ( string.IsNullOrWhiteSpace( name ) )
			name = go.Root?.Name ?? "object";

		return name.Replace( "_", " " ).Replace( ".prefab", "", StringComparison.OrdinalIgnoreCase );
	}

	void HandleDoorInput( Player player, LightRPOwnableDoor door )
	{
		var useDown = Input.Down( "use" );

		if ( useDown && !UseWasDown )
		{
			UseHoldStarted = true;
			UseHoldOpenedMenu = false;
			UseHoldStartTime = RealTime.Now;
		}

		if ( useDown && UseHoldStarted && !UseHoldOpenedMenu )
		{
			if ( RealTime.Now - UseHoldStartTime >= HoldToOpenSeconds )
			{
				var isGovernment = door.IsGovernmentDoor();

				// Civilians never get the hold-E menu on government doors.
				if ( !isGovernment || door.LocalPlayerCanLockGovernmentDoor() )
				{
					UseHoldOpenedMenu = true;
					DoorMenuVisible = true;
					Mouse.Visibility = MouseVisibility.Visible;
					Input.Clear( "use" );
				}
			}
		}

		if ( DoorMenuVisible )
		{
			Mouse.Visibility = MouseVisibility.Visible;
			Input.Clear( "use" );
			Input.Clear( "attack1" );
			Input.Clear( "attack2" );
		}

		if ( !useDown && UseWasDown )
		{
			if ( UseHoldOpenedMenu )
			{
				HideDoorMenuOnly();
				ResetUseHoldState();
				Input.Clear( "use" );
				return;
			}

			ConfirmDefaultDoorAction( player, door );
			ResetUseHoldState();
			Input.Clear( "use" );
			return;
		}

		UseWasDown = useDown;
	}

	void UpdateDoorMenuText( Player player, LightRPOwnableDoor door )
	{
		var doorId = door.GetResolvedDoorId();
		var system = LightRPDoorOwnershipSystem.Get();
		var steamId = player.SteamId.ToString();

		var isGovernment = door.IsGovernmentDoor();
		var owned = system != null && system.IsOwned( doorId );
		var ownerSteamId = system?.GetOwnerSteamId( doorId ) ?? "";
		var ownerName = system?.GetOwnerName( doorId ) ?? "";
		var isOwner = owned && ownerSteamId == steamId;
		var unlocked = system != null && system.IsDoorUnlocked( doorId );

		DoorMenuTitle = isGovernment ? "Government Door" : owned ? $"Owned by {ownerName}" : "Door For Sale";

		if ( !door.IsLocalInUseRange() )
			DoorMenuSubtitle = "Move closer to use this door";
		else if ( isGovernment )
			DoorMenuSubtitle = unlocked ? "Government access" : "Government locked";
		else if ( !owned )
			DoorMenuSubtitle = $"Tap E to buy for {Money( door.Price )}";
		else
			DoorMenuSubtitle = unlocked ? "Status: Unlocked" : "Status: Locked";

		var actions = new List<string>();

		if ( isGovernment )
		{
			// Government doors only ever show lock/unlock, and only for Police/Mayor.
			if ( door.LocalPlayerCanLockGovernmentDoor() )
				actions.Add( unlocked ? "Lock Door" : "Unlock Door" );
		}
		else if ( !owned )
		{
			actions.Add( $"Buy {Money( door.Price )}" );
		}
		else if ( isOwner )
		{
			actions.Add( unlocked ? "Lock Door" : "Unlock Door" );
			actions.Add( "Sell Door" );
		}

		if ( actions.Count == 0 )
			actions.Add( isGovernment ? "Government Door" : "Door Locked" );

		DoorMenuActions = actions.ToArray();
		DoorMenuHint = "Tap E: use door  •  Hold E: options";
	}

	static void ConfirmDefaultDoorAction( Player player, LightRPOwnableDoor door )
	{
		if ( player == null || door == null )
			return;

		if ( !door.IsLocalInUseRange() )
			return;

		var system = LightRPDoorOwnershipSystem.Get();

		if ( system == null )
			return;

		var steamId = player.SteamId.ToString();
		var doorId = door.GetResolvedDoorId();

		// Government doors are never buyable. Anyone can open them while unlocked.
		if ( door.IsGovernmentDoor() )
		{
			if ( door.LocalPlayerCanUseDoor() )
				system.RequestUseDoor( steamId, doorId, door.CalculateLocalOpenDirection() );

			return;
		}

		if ( !system.IsOwned( doorId ) )
		{
			system.RequestBuyDoor( steamId, doorId );
			return;
		}

		if ( door.LocalPlayerCanUseDoor() )
			system.RequestUseDoor( steamId, doorId, door.CalculateLocalOpenDirection() );
	}

	public static void ConfirmDoorAction( int index )
	{
		var player = Player.FindLocalPlayer();
		var door = CurrentDoor;

		if ( player == null || door == null )
		{
			HideDoorMenu();
			return;
		}

		if ( index < 0 || index >= DoorMenuActions.Length )
			return;

		if ( !door.IsLocalInUseRange() )
			return;

		var action = DoorMenuActions[index];
		var system = LightRPDoorOwnershipSystem.Get();

		if ( system == null )
			return;

		var steamId = player.SteamId.ToString();
		var doorId = door.GetResolvedDoorId();

		if ( action.StartsWith( "Buy", StringComparison.OrdinalIgnoreCase ) )
		{
			system.RequestBuyDoor( steamId, doorId );
			return;
		}

		if ( action == "Lock Door" )
		{
			system.RequestSetDoorUnlocked( steamId, doorId, false );
			return;
		}

		if ( action == "Unlock Door" )
		{
			system.RequestSetDoorUnlocked( steamId, doorId, true );
			return;
		}

		if ( action == "Sell Door" )
		{
			system.RequestSellDoor( steamId, doorId );
			return;
		}
	}

	public static void CloseDoorMenu()
	{
		HideDoorMenu();
	}

	static void ResetUseHoldState()
	{
		UseWasDown = false;
		UseHoldStarted = false;
		UseHoldOpenedMenu = false;
		UseHoldStartTime = 0f;
	}

	static void HideDoorMenuOnly()
	{
		DoorMenuVisible = false;
		DoorMenuActions = Array.Empty<string>();

		if ( !IsAnyMouseUiOpen() )
			Mouse.Visibility = MouseVisibility.Hidden;
	}

	static void HideDoorMenu()
	{
		HideDoorMenuOnly();
		CurrentDoor = null;
		CurrentDoorId = "";
	}

	static bool IsAnyMouseUiOpen()
	{
		return Input.Down( "spawnmenu" )
			|| Input.Down( "inspectmenu" )
			|| LightRPMenu.IsLightRPMenuOpen
			|| LightRPBlackjackMenu.IsBlackjackOpen
			|| LightRPBaccaratMenu.IsBaccaratOpen
			|| LightRPRouletteMenu.IsRouletteOpen
			|| LightRPSlotsMenu.IsSlotsOpen
			|| LightRPChatbox.IsChatOpen();
	}

	void MakePermanentHandsTool()
	{
		if ( !PermanentInventoryTool )
			return;

		// The hands item should never behave like a world pickup.
		// Disable every collider/physics component on it and its children, so other players cannot bump-pick it.
		foreach ( var collider in Components.GetAll<Collider>( FindMode.EverythingInSelfAndDescendants ) )
		{
			if ( collider == null )
				continue;

			collider.Enabled = false;
			collider.IsTrigger = false;
		}

		foreach ( var body in Components.GetAll<Rigidbody>( FindMode.EverythingInSelfAndDescendants ) )
		{
			if ( body == null || body == HeldBody )
				continue;

			body.MotionEnabled = false;
			body.Gravity = false;
			body.Velocity = Vector3.Zero;
			body.AngularVelocity = Vector3.Zero;
			body.CollisionEventsEnabled = false;
			body.CollisionUpdateEventsEnabled = false;
			body.Enabled = false;
		}

		foreach ( var modelPhysics in Components.GetAll<ModelPhysics>( FindMode.EverythingInSelfAndDescendants ) )
		{
			if ( modelPhysics == null || modelPhysics == HeldModelPhysics )
				continue;

			modelPhysics.MotionEnabled = false;
			modelPhysics.Enabled = false;
		}

		// If any generic pickup/interactable component exists on the weapon prefab,
		// disable it without needing to know the exact class name.
		foreach ( var component in Components.GetAll( FindMode.EverythingInSelfAndDescendants ) )
		{
			if ( component == null || component == this )
				continue;

			var typeName = component.GetType().Name.ToLowerInvariant();

			if ( typeName.Contains( "pickup" ) || typeName.Contains( "interactable" ) || typeName.Contains( "droppable" ) || typeName.Contains( "drop" ) )
				component.Enabled = false;
		}
	}

	LightRPOwnableDoor FindDoor( Player player )
	{
		if ( player == null )
			return null;

		var start = player.EyeTransform.Position;
		var end = start + player.EyeTransform.Rotation.Forward * 300f;

		var tr = Scene.Trace.Ray( start, end )
			.IgnoreGameObjectHierarchy( player.GameObject )
			.Run();

		LightRPOwnableDoor door = null;

		if ( tr.Hit && tr.GameObject != null )
		{
			door = tr.GameObject.Components.Get<LightRPOwnableDoor>();

			if ( door == null )
				door = tr.GameObject.Components.GetInParent<LightRPOwnableDoor>();
		}

		if ( door != null && door.IsLocalInRange() )
			return door;

		return Game.ActiveScene.GetAllComponents<LightRPOwnableDoor>()
			.Where( x => x != null && x.Enabled && x.IsLocalLookingAtThisDoor() )
			.OrderBy( x => x.Transform.Position.Distance( player.Transform.Position ) )
			.FirstOrDefault();
	}

	LightRPATM FindATM( Player player )
	{
		if ( player == null )
			return null;

		var start = player.EyeTransform.Position;
		var end = start + player.EyeTransform.Rotation.Forward * 350f;

		var tr = Scene.Trace.Ray( start, end )
			.IgnoreGameObjectHierarchy( player.GameObject )
			.Run();

		if ( !tr.Hit || tr.GameObject == null )
			return null;

		var atm = tr.GameObject.Components.Get<LightRPATM>();

		if ( atm == null )
			atm = tr.GameObject.Components.GetInParent<LightRPATM>();

		return atm;
	}


	global::LightRPWireKeypadComponent FindKeypad( Player player )
	{
		if ( player == null )
			return null;

		var start = player.EyeTransform.Position;
		var end = start + player.EyeTransform.Rotation.Forward * 350f;

		var tr = Scene.Trace.Ray( start, end )
			.IgnoreGameObjectHierarchy( player.GameObject )
			.Run();

		if ( !tr.Hit || tr.GameObject == null )
			return null;

		var keypad = tr.GameObject.Components.Get<global::LightRPWireKeypadComponent>();

		if ( keypad == null )
			keypad = tr.GameObject.Components.GetInParent<global::LightRPWireKeypadComponent>();

		if ( keypad == null )
			keypad = tr.GameObject.Components.GetInChildren<global::LightRPWireKeypadComponent>( true );

		return keypad;
	}

	static string Money( int amount )
	{
		return "$" + amount.ToString( "N0" );
	}
}
