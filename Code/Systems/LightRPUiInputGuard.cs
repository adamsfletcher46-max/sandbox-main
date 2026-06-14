using Sandbox;
using System.Linq;

namespace LightRP;

/// <summary>
/// Keeps mouse/crosshair state sane across menu, casino, chat and door hold-E menu.
/// Add this file once. It runs globally and does not need to be added to the scene manually.
/// </summary>
public sealed class LightRPUiInputGuard : Sandbox.Component
{
	public static LightRPUiInputGuard Instance { get; private set; }

	protected override void OnStart()
	{
		Instance = this;
	}

	protected override void OnUpdate()
	{
		if ( Instance == null )
			Instance = this;

		var wantsMouse =
			LightRPMenu.IsLightRPMenuOpen
			|| LightRPBlackjackMenu.IsBlackjackOpen
			|| LightRPBaccaratMenu.IsBaccaratOpen
			|| LightRPRouletteMenu.IsRouletteOpen
			|| LightRPSlotsMenu.IsSlotsOpen
			|| LightRPChatbox.IsChatOpen()
			|| LightRPHands.DoorMenuVisible;

		if ( wantsMouse )
		{
			Mouse.Visibility = MouseVisibility.Visible;
			Input.AnalogLook = Angles.Zero;
		}
	}

	public static LightRPUiInputGuard GetOrCreate()
	{
		var existing = Instance;

		if ( existing != null && existing.IsValid() )
			return existing;

		existing = Game.ActiveScene.GetAllComponents<LightRPUiInputGuard>().FirstOrDefault();

		if ( existing != null && existing.IsValid() )
		{
			Instance = existing;
			return existing;
		}

		var obj = new GameObject( true, "LightRP UI Input Guard" );
		var guard = obj.Components.Create<LightRPUiInputGuard>();
		Instance = guard;

		return guard;
	}
}
