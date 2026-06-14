using Sandbox;
using Sandbox.Npcs;
using System;
using System.Linq;

namespace LightRP;

public sealed class LightRPATM : Component
{
	public Sandbox.WorldPanel Screen;

	[Sync] public int SelectedAmount { get; set; } = 100;

	public int HoverIndex { get; private set; } = -1;

	protected override void OnStart()
	{
		var screenObj = new GameObject( true, "ATM Screen" );
		screenObj.SetParent( GameObject );

		// FINAL WORKING ATM VALUES
		screenObj.Transform.LocalPosition = new Vector3( -3.8f, 0f, 52f );
		screenObj.Transform.LocalRotation = Rotation.From( -10f, 0f, 0f );
		screenObj.Transform.LocalScale = 0.2f;

		Screen = screenObj.Components.Create<Sandbox.WorldPanel>();
		Screen.RenderScale = 0.6f;
		Screen.PanelSize = new Vector2( 2050f, 2000f );
		Screen.InteractionRange = 1000f;
		Screen.LookAtCamera = false;

		screenObj.Components.Create<LightRPATMScreen>();
	}

	public void UpdateAim( Player player )
	{
		if ( player == null || Screen == null )
			return;

		if ( !GetLocalHit( player, out var local ) )
		{
			HoverIndex = -1;
			return;
		}

		HoverIndex = GetButtonIndex( local );
	}

	public void Click( Player player )
	{
		if ( player == null )
			return;

		if ( !GetLocalHit( player, out var local ) )
			return;

		var button = GetButtonIndex( local );
		if ( button < 0 )
			return;

		Log.Info( $"[ATM CALIBRATE] x={local.y:0.00}, z={local.z:0.00}" );

		SubmitButton( player.SteamId.ToString(), button );
	}

	int GetButtonIndex( Vector3 local )
	{
		var x = local.y;
		var z = local.z;

		// + row
		if ( z > 6.8f && z < 12.8f )
		{
			if ( x < -4.5f ) return 0;   // +10
			if ( x < 5.5f ) return 1;    // +100
			return 2;                    // +1000
		}

		// - row
		if ( z > -0.4f && z < 5.6f )
		{
			if ( x < -4.5f ) return 3;   // -10
			if ( x < 5.5f ) return 4;    // -100
			return 5;                    // -1000
		}

		// Deposit / Withdraw row
		if ( z > -13.2f && z < -4.8f )
		{
			if ( x < 0.5f ) return 6;    // Deposit
			return 7;                    // Withdraw
		}

		return -1;
	}

	bool GetLocalHit( Player player, out Vector3 local )
	{
		local = default;

		var start = player.EyeTransform.Position;
		var direction = player.EyeTransform.Rotation.Forward;

		var screenTransform = Screen.GameObject.WorldTransform;
		var planePosition = screenTransform.Position;
		var planeNormal = screenTransform.Rotation.Forward;

		var denom = Vector3.Dot( direction, planeNormal );

		if ( MathF.Abs( denom ) < 0.001f )
			return false;

		var distance = Vector3.Dot( planePosition - start, planeNormal ) / denom;

		if ( distance < 0f || distance > 350f )
			return false;

		var hitPosition = start + direction * distance;
		local = screenTransform.PointToLocal( hitPosition );

		return true;
	}

	[Rpc.Host]
	void SubmitButton( string steamId, int button )
	{
		if ( string.IsNullOrWhiteSpace( steamId ) )
			return;

		if ( button == 0 ) SelectedAmount += 10;
		if ( button == 1 ) SelectedAmount += 100;
		if ( button == 2 ) SelectedAmount += 1000;

		if ( button == 3 ) SelectedAmount -= 10;
		if ( button == 4 ) SelectedAmount -= 100;
		if ( button == 5 ) SelectedAmount -= 1000;

		SelectedAmount = Math.Clamp( SelectedAmount, 10, 10000 );

		// Dedicated server fix:
		// Force the amount to update on every client/world panel immediately.
		BroadcastSelectedAmount( SelectedAmount );

		if ( button != 6 && button != 7 )
			return;

		var data = Scene.GetAllComponents<LightRPData>()
			.FirstOrDefault( x => x.IsRealPlayer && x.SteamId == steamId );

		if ( data == null )
			return;

		if ( button == 6 )
		{
			if ( data.Money < SelectedAmount )
				return;

			data.Money -= SelectedAmount;
			data.BankMoney += SelectedAmount;
		}

		if ( button == 7 )
		{
			if ( data.BankMoney < SelectedAmount )
				return;

			data.BankMoney -= SelectedAmount;
			data.Money += SelectedAmount;
		}

		_ = WebAPI.SavePlayer( data );
	}

	[Rpc.Broadcast]
	void BroadcastSelectedAmount( int amount )
	{
		SelectedAmount = Math.Clamp( amount, 10, 10000 );
	}
}
