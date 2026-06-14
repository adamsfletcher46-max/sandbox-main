using Sandbox;
using Sandbox.Npcs;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;

namespace LightRP;

public static class LightRPInventorySystem
{
	public static readonly List<LightRPMarketItem> MarketItems = new()
	{
		new()
		{
			ItemId = "money_printer_standard",
			Name = "Standard Money Printer",
			Description = "$10 every 30 seconds",
			Price = 300,
			OutputAmount = 10,
			BreakEvenMinutes = 15,
			TemplateObjectName = "MoneyPrinter_1",
			Icon = "🖨️",
			RarityClass = "standard"
		},

		new()
		{
			ItemId = "money_printer_gold",
			Name = "Gold Money Printer",
			Description = "$25 every 30 seconds",
			Price = 1000,
			OutputAmount = 25,
			BreakEvenMinutes = 20,
			TemplateObjectName = "MoneyPrinter_2",
			Icon = "🟨",
			RarityClass = "gold"
		},

		new()
		{
			ItemId = "money_printer_diamond",
			Name = "Diamond Money Printer",
			Description = "$75 every 30 seconds",
			Price = 4500,
			OutputAmount = 75,
			BreakEvenMinutes = 30,
			TemplateObjectName = "MoneyPrinter_3",
			Icon = "💎",
			RarityClass = "diamond"
		},

		new()
		{
			ItemId = "money_printer_void",
			Name = "Void Money Printer",
			Description = "$250 every 30 seconds",
			Price = 25000,
			OutputAmount = 250,
			BreakEvenMinutes = 50,
			TemplateObjectName = "MoneyPrinter_4",
			Icon = "🌌",
			RarityClass = "void"
		},

		new()
		{
			ItemId = "money_printer_inferno",
			Name = "Inferno Money Printer",
			Description = "$500 every 30 seconds",
			Price = 75000,
			OutputAmount = 500,
			BreakEvenMinutes = 75,
			TemplateObjectName = "MoneyPrinter_5",
			Icon = "🔥",
			RarityClass = "inferno"
		},

		new()
		{
			ItemId = "weed_seed",
			Name = "Weed Seed",
			Description = "Plant this in a plant pot to start growing weed.",
			Price = 250,
			OutputAmount = 0,
			BreakEvenMinutes = 0,
			TemplateObjectName = "LightRP_Weed_Seed",
			Icon = "🌱",
			RarityClass = "standard"
		},

		new()
		{
			ItemId = "plant_pot",
			Name = "Plant Pot",
			Description = "Placeable pot used to grow weed plants.",
			Price = 750,
			OutputAmount = 0,
			BreakEvenMinutes = 0,
			TemplateObjectName = "LightRP_Plant_Pot",
			Icon = "🪴",
			RarityClass = "standard"
		},

		new()
		{
			ItemId = "drying_rack",
			Name = "Drying Rack",
			Description = "Dries wet weed into dried weed.",
			Price = 2500,
			OutputAmount = 0,
			BreakEvenMinutes = 0,
			TemplateObjectName = "LightRP_Drying_Rack",
			Icon = "🧺",
			RarityClass = "gold"
		}
	};

	public static LightRPMarketItem FindItem( string itemId )
	{
		if ( itemId == "inferno_printer" || itemId == "printer_inferno" || itemId == "inferno_money_printer" )
			itemId = "money_printer_inferno";

		var item = MarketItems.FirstOrDefault( x => x.ItemId == itemId );

		if ( item != null )
			return item;

		if ( itemId == "weed_wet" )
		{
			return new LightRPMarketItem
			{
				ItemId = "weed_wet",
				Name = "Wet Weed",
				Description = "Freshly harvested weed. Dry it on a drying rack.",
				Price = 0,
				OutputAmount = 0,
				BreakEvenMinutes = 0,
				TemplateObjectName = "LightRP_Wet_Weed",
				Icon = "🌿",
				RarityClass = "standard"
			};
		}

		if ( itemId == "weed_dried" )
		{
			return new LightRPMarketItem
			{
				ItemId = "weed_dried",
				Name = "Dried Weed",
				Description = "Dried weed ready to sell or package later.",
				Price = 0,
				OutputAmount = 0,
				BreakEvenMinutes = 0,
				TemplateObjectName = "LightRP_Dried_Weed",
				Icon = "🍃",
				RarityClass = "gold"
			};
		}

		if ( itemId == "youtube_tv" )
		{
			return new LightRPMarketItem
			{
				ItemId = "youtube_tv",
				Name = "YouTube TV",
				Description = "Spawn a TV that can play YouTube videos using the TV Remote tool.",
				Price = 1500,
				OutputAmount = 0,
				BreakEvenMinutes = 0,
				TemplateObjectName = "LightRP_YouTube_TV",
				Icon = "📺",
				RarityClass = "standard"
			};
		}

		if ( itemId == "job_gun_dealer_pistol_crate" )
		{
			return new LightRPMarketItem
			{
				ItemId = "job_gun_dealer_pistol_crate",
				Name = "Pistol Crate",
				Description = "Spawns a weapon crate with 10 Colt 1911 pistols.",
				Price = 5000,
				OutputAmount = 0,
				BreakEvenMinutes = 0,
				TemplateObjectName = "LightRP_Pistol_Crate",
				Icon = "▣",
				RarityClass = "standard"
			};
		}

		if ( itemId == "job_gun_dealer_pistol_ammo_crate" )
		{
			return new LightRPMarketItem
			{
				ItemId = "job_gun_dealer_pistol_ammo_crate",
				Name = "Pistol Ammo Crate",
				Description = "Spawns an ammo crate with 10 pistol ammo pickups.",
				Price = 2500,
				OutputAmount = 0,
				BreakEvenMinutes = 0,
				TemplateObjectName = "LightRP_Pistol_Ammo_Crate",
				Icon = "▣",
				RarityClass = "standard"
			};
		}

		if ( itemId == "job_gun_dealer_m4a1_crate" )
		{
			return new LightRPMarketItem
			{
				ItemId = "job_gun_dealer_m4a1_crate",
				Name = "M4A1 Crate",
				Description = "Spawns a weapon crate with 10 M4A1 rifles.",
				Price = 18000,
				OutputAmount = 0,
				BreakEvenMinutes = 0,
				TemplateObjectName = "LightRP_m4a1_Crate",
				Icon = "▣",
				RarityClass = "standard"
			};
		}

		if ( itemId == "job_gun_dealer_mp5_crate" )
		{
			return new LightRPMarketItem
			{
				ItemId = "job_gun_dealer_mp5_crate",
				Name = "MP5 Crate",
				Description = "Spawns a weapon crate with 10 MP5s.",
				Price = 12500,
				OutputAmount = 0,
				BreakEvenMinutes = 0,
				TemplateObjectName = "LightRP_mp5_Crate",
				Icon = "▣",
				RarityClass = "standard"
			};
		}

		if ( itemId == "job_gun_dealer_shotgun_crate" )
		{
			return new LightRPMarketItem
			{
				ItemId = "job_gun_dealer_shotgun_crate",
				Name = "Shotgun Crate",
				Description = "Spawns a weapon crate with 10 shotguns.",
				Price = 15000,
				OutputAmount = 0,
				BreakEvenMinutes = 0,
				TemplateObjectName = "LightRP_shotgun_Crate",
				Icon = "▣",
				RarityClass = "standard"
			};
		}

		if ( itemId == "job_gun_dealer_sniper_crate" )
		{
			return new LightRPMarketItem
			{
				ItemId = "job_gun_dealer_sniper_crate",
				Name = "Sniper Crate",
				Description = "Spawns a weapon crate with 10 sniper rifles.",
				Price = 30000,
				OutputAmount = 0,
				BreakEvenMinutes = 0,
				TemplateObjectName = "LightRP_sniper_Crate",
				Icon = "▣",
				RarityClass = "standard"
			};
		}

		if ( itemId == "job_gun_dealer_rpg_crate" )
		{
			return new LightRPMarketItem
			{
				ItemId = "job_gun_dealer_rpg_crate",
				Name = "RPG Crate",
				Description = "Spawns a weapon crate with 10 RPGs.",
				Price = 50000,
				OutputAmount = 0,
				BreakEvenMinutes = 0,
				TemplateObjectName = "LightRP_rpg_Crate",
				Icon = "▣",
				RarityClass = "standard"
			};
		}

		if ( itemId == "job_gun_dealer_grenade_crate" )
		{
			return new LightRPMarketItem
			{
				ItemId = "job_gun_dealer_grenade_crate",
				Name = "Grenade Crate",
				Description = "Spawns a weapon crate with 10 hand grenades.",
				Price = 10000,
				OutputAmount = 0,
				BreakEvenMinutes = 0,
				TemplateObjectName = "LightRP_grenade_Crate",
				Icon = "▣",
				RarityClass = "standard"
			};
		}

		return null;
	}

	public static List<string> GetInventoryItemIds( LightRPData data )
	{
		if ( data == null || string.IsNullOrWhiteSpace( data.InventoryJson ) )
			return new();

		try
		{
			return JsonSerializer.Deserialize<List<string>>( data.InventoryJson ) ?? new();
		}
		catch
		{
			return new();
		}
	}

	public static void SetInventoryItemIds( LightRPData data, List<string> itemIds )
	{
		if ( data == null )
			return;

		data.InventoryJson = JsonSerializer.Serialize( itemIds ?? new() );
	}

	public static bool AddInventoryItem( LightRPData data, string itemId )
	{
		if ( data == null )
			return false;

		if ( FindItem( itemId ) == null )
			return false;

		var items = GetInventoryItemIds( data );
		items.Add( itemId );

		SetInventoryItemIds( data, items );

		return true;
	}

	public static bool RemoveInventoryItem( LightRPData data, string itemId )
	{
		if ( data == null )
			return false;

		var items = GetInventoryItemIds( data );

		if ( !items.Remove( itemId ) )
			return false;

		SetInventoryItemIds( data, items );

		return true;
	}


	public static void ReorderInventoryItems( LightRPData data, List<string> orderedItemTypes )
	{
		if ( data == null || orderedItemTypes == null || orderedItemTypes.Count == 0 )
			return;

		var current = GetInventoryItemIds( data );
		var reordered = new List<string>();

		foreach ( var itemType in orderedItemTypes )
		{
			reordered.AddRange( current.Where( x => x == itemType ) );
		}

		foreach ( var item in current )
		{
			if ( !reordered.Contains( item ) )
				reordered.Add( item );
		}

		SetInventoryItemIds( data, reordered );
	}
	public static bool SpawnItemFromInventory( LightRPData data, string itemId )
	{
		if ( data == null || !data.GameObject.IsValid() )
			return false;

		var item = FindItem( itemId );

		if ( item == null )
			return false;

		var player = Game.ActiveScene.GetAllComponents<Player>()
			.FirstOrDefault( x => x.SteamId.ToString() == data.SteamId );

		Vector3 eyePosition;
		Rotation eyeRotation;
		Vector3 inventorySpawnPosition;
		Rotation inventorySpawnRotation;

		if ( player != null )
		{
			// Use the exact same placement style as /dropmoney.
			// Eye position/rotation are still passed into the old spawn functions,
			// but after the object exists we force it to the money-drop placement.
			eyePosition = player.EyeTransform.Position;
			eyeRotation = player.EyeTransform.Rotation;

			GetInventoryItemPlacement( player, out inventorySpawnPosition, out inventorySpawnRotation );
		}
		else
		{
			eyePosition = data.GameObject.WorldPosition + Vector3.Up * 64f;
			eyeRotation = data.GameObject.WorldRotation;
			inventorySpawnPosition = data.GameObject.WorldPosition + Vector3.Up * 8f;
			inventorySpawnRotation = Rotation.Identity;
		}

		if ( item.ItemId == "plant_pot" )
		{
			var pot = LightRPPlantPot.SpawnPlantPot(
				eyePosition,
				eyeRotation,
				data.SteamId
			);

			if ( !pot.IsValid() )
			{
				Log.Warning( "[LightRP Inventory] Failed to spawn plant pot." );
				return false;
			}

			ApplyInventoryItemPlacement( pot, inventorySpawnPosition, inventorySpawnRotation );

			Log.Info( $"[LightRP Inventory] Spawned Plant Pot for {data.PlayerName}." );
			return true;
		}

		if ( item.ItemId == "drying_rack" )
		{
			var rack = LightRPDryingRack.SpawnDryingRack(
				eyePosition,
				eyeRotation,
				data.SteamId
			);

			if ( !rack.IsValid() )
			{
				Log.Warning( "[LightRP Inventory] Failed to spawn drying rack." );
				return false;
			}

			ApplyInventoryItemPlacement( rack, inventorySpawnPosition, inventorySpawnRotation );

			Log.Info( $"[LightRP Inventory] Spawned Drying Rack for {data.PlayerName}." );
			return true;
		}

		if ( item.ItemId == "youtube_tv" )
		{
			var tv = LightRPTvComponent.SpawnTv(
				eyePosition,
				eyeRotation,
				data.SteamId
			);

			if ( !tv.IsValid() )
			{
				Log.Warning( "[LightRP Inventory] Failed to spawn YouTube TV." );
				return false;
			}

			ApplyInventoryItemPlacement( tv, inventorySpawnPosition, inventorySpawnRotation );

			Log.Info( $"[LightRP Inventory] Spawned YouTube TV for {data.PlayerName}." );
			return true;
		}

		if ( item.ItemId == "weed_wet" || item.ItemId == "weed_dried" )
		{
			var harvest = LightRPWeedHarvest.SpawnWeedHarvest(
				eyePosition,
				eyeRotation,
				item.ItemId == "weed_dried"
			);

			if ( !harvest.IsValid() )
			{
				Log.Warning( $"[LightRP Inventory] Failed to spawn {item.Name}." );
				return false;
			}

			ApplyInventoryItemPlacement( harvest, inventorySpawnPosition, inventorySpawnRotation );

			Log.Info( $"[LightRP Inventory] Spawned {item.Name} for {data.PlayerName}." );
			return true;
		}

		var printer = LightRPMoneyPrinter.SpawnPrinter(
			item.TemplateObjectName,
			eyePosition,
			eyeRotation
		);

		if ( printer == null )
		{
			Log.Warning( $"[LightRP Inventory] Failed to spawn printer template: {item.TemplateObjectName}" );
			return false;
		}

		ApplyInventoryItemPlacement( printer, inventorySpawnPosition, inventorySpawnRotation );

		Log.Info( $"[LightRP Inventory] Spawned {item.Name} for {data.PlayerName}." );

		return true;
	}

	public static bool IsDirectSpawnMarketItem( string itemId )
	{
		return itemId == "job_gun_dealer_pistol_crate"
			|| itemId == "job_gun_dealer_m4a1_crate"
			|| itemId == "job_gun_dealer_mp5_crate"
			|| itemId == "job_gun_dealer_shotgun_crate"
			|| itemId == "job_gun_dealer_sniper_crate"
			|| itemId == "job_gun_dealer_rpg_crate"
			|| itemId == "job_gun_dealer_grenade_crate"
			|| itemId == "job_gun_dealer_pistol_ammo_crate";
	}

	public static bool SpawnDirectMarketItem( LightRPData data, string itemId )
	{
		if ( data == null || !data.GameObject.IsValid() )
			return false;

		var item = FindItem( itemId );

		if ( item == null )
			return false;

		if ( !IsDirectSpawnMarketItem( item.ItemId ) )
			return false;

		if ( !string.Equals( data.Job, "Gun Dealer", System.StringComparison.OrdinalIgnoreCase ) )
		{
			Log.Info( $"[LightRP Market] {data.PlayerName} tried to buy {item.Name} but current job is {data.Job}, not Gun Dealer." );
			return false;
		}

		var player = Game.ActiveScene.GetAllComponents<Player>()
			.FirstOrDefault( x => x.SteamId.ToString() == data.SteamId );

		Vector3 spawnPosition;
		Rotation spawnRotation;

		if ( player != null )
		{
			// Same placement code used by inventory-spawned items.
			GetInventoryItemPlacement( player, out spawnPosition, out spawnRotation );
		}
		else
		{
			spawnPosition = data.GameObject.WorldPosition + data.GameObject.WorldRotation.Forward * 95f + Vector3.Up * 8f;
			spawnRotation = data.GameObject.WorldRotation;
		}

		var crateType = item.ItemId switch
		{
			"job_gun_dealer_pistol_crate" => "pistol",
			"job_gun_dealer_m4a1_crate" => "m4a1",
			"job_gun_dealer_mp5_crate" => "mp5",
			"job_gun_dealer_shotgun_crate" => "shotgun",
			"job_gun_dealer_sniper_crate" => "sniper",
			"job_gun_dealer_rpg_crate" => "rpg",
			"job_gun_dealer_grenade_crate" => "grenade",
			"job_gun_dealer_pistol_ammo_crate" => "pistol_ammo",
			_ => ""
		};

		if ( string.IsNullOrWhiteSpace( crateType ) )
			return false;

		var crate = LightRPWeaponCrate.SpawnCrate(
			spawnPosition,
			spawnRotation,
			data.SteamId,
			data.PlayerName,
			crateType,
			item.Name,
			10
		);

		if ( crate == null || !crate.IsValid() || !crate.GameObject.IsValid() )
		{
			Log.Warning( $"[LightRP Market] Failed to spawn direct crate item: {item.ItemId}" );
			return false;
		}

		Log.Info( $"[LightRP Market] Spawned {item.Name} directly for {data.PlayerName}." );
		return true;
	}

	static void GetInventoryItemPlacement( Player player, out Vector3 position, out Rotation rotation )
	{
		var forward = player.EyeTransform.Rotation.Forward;
		var start = player.EyeTransform.Position;
		var end = start + forward * 185f;

		rotation = Rotation.FromYaw( player.Transform.Rotation.Yaw() );

		var forwardTrace = Game.ActiveScene.Trace.Ray( start, end )
			.IgnoreGameObjectHierarchy( player.GameObject )
			.Run();

		if ( forwardTrace.Hit )
		{
			if ( forwardTrace.Normal.z >= 0.45f )
			{
				position = forwardTrace.HitPosition + forwardTrace.Normal * 3f;
				return;
			}

			var wallBase = forwardTrace.HitPosition - forward * 16f;
			var downStart = wallBase + Vector3.Up * 80f;
			var downEnd = wallBase + Vector3.Down * 140f;

			var downTraceFromWall = Game.ActiveScene.Trace.Ray( downStart, downEnd )
				.IgnoreGameObjectHierarchy( player.GameObject )
				.Run();

			if ( downTraceFromWall.Hit && downTraceFromWall.Normal.z >= 0.45f )
			{
				position = downTraceFromWall.HitPosition + downTraceFromWall.Normal * 3f;
				return;
			}
		}

		var flatForward = forward.WithZ( 0f );

		if ( flatForward.Length < 0.01f )
			flatForward = player.Transform.Rotation.Forward.WithZ( 0f );

		if ( flatForward.Length < 0.01f )
			flatForward = Vector3.Forward;

		var basePoint = player.Transform.Position + flatForward.Normal * 95f;
		var fallbackDownStart = basePoint + Vector3.Up * 70f;
		var fallbackDownEnd = basePoint + Vector3.Down * 170f;

		var fallbackTrace = Game.ActiveScene.Trace.Ray( fallbackDownStart, fallbackDownEnd )
			.IgnoreGameObjectHierarchy( player.GameObject )
			.Run();

		if ( fallbackTrace.Hit )
		{
			position = fallbackTrace.HitPosition + fallbackTrace.Normal * 3f;
			return;
		}

		position = basePoint + Vector3.Up * 8f;
	}

	static void ApplyInventoryItemPlacement( Sandbox.Component component, Vector3 position, Rotation rotation )
	{
		if ( component == null || !component.GameObject.IsValid() )
			return;

		ApplyInventoryItemPlacement( component.GameObject, position, rotation );
	}

	static void ApplyInventoryItemPlacement( GameObject obj, Vector3 position, Rotation rotation )
	{
		if ( !obj.IsValid() )
			return;

		var target = obj.Network.RootGameObject;

		if ( !target.IsValid() )
			target = obj.Root;

		if ( !target.IsValid() )
			target = obj;

		target.WorldPosition = position;
		target.WorldRotation = rotation;

		obj.WorldPosition = position;
		obj.WorldRotation = rotation;

		foreach ( var body in target.Components.GetAll<Rigidbody>( FindMode.EverythingInSelfAndDescendants ) )
		{
			if ( body == null || !body.IsValid() )
				continue;

			body.Velocity = Vector3.Zero;
			body.AngularVelocity = Vector3.Zero;
		}
	}

}

public static class LightRPInventoryRpc
{
	[Rpc.Host]
	public static void RequestBuyItem( string steamId, string itemId )
	{
		if ( string.IsNullOrWhiteSpace( steamId ) )
			return;

		var data = FindData( steamId );

		if ( data == null )
			return;

		var item = LightRPInventorySystem.FindItem( itemId );

		if ( item == null )
			return;

		if ( data.Money < item.Price )
		{
			Log.Info( $"[LightRP Inventory] {data.PlayerName} tried to buy {item.Name} but could not afford it." );
			return;
		}

		if ( LightRPInventorySystem.IsDirectSpawnMarketItem( item.ItemId ) )
		{
			if ( !LightRPInventorySystem.SpawnDirectMarketItem( data, item.ItemId ) )
			{
				Log.Warning( $"[LightRP Market] Failed to directly spawn {item.ItemId} for {data.PlayerName}." );
				return;
			}

			data.Money -= item.Price;

			_ = WebAPI.SavePlayer( data );

			Log.Info( $"[LightRP Market] {data.PlayerName} bought and spawned {item.Name} for ${item.Price:N0}." );
			return;
		}

		if ( !LightRPInventorySystem.AddInventoryItem( data, item.ItemId ) )
		{
			Log.Warning( $"[LightRP Inventory] Failed to add {item.ItemId} to {data.PlayerName}'s inventory." );
			return;
		}

		data.Money -= item.Price;

		_ = WebAPI.SavePlayer( data );
		_ = WebAPI.SaveInventory( data );

		Log.Info( $"[LightRP Inventory] {data.PlayerName} bought {item.Name} for ${item.Price:N0}." );
	}

	[Rpc.Host]
	public static void RequestUseItem( string steamId, string itemId )
	{
		if ( string.IsNullOrWhiteSpace( steamId ) )
			return;

		var data = FindData( steamId );

		if ( data == null )
			return;

		if ( !LightRPInventorySystem.GetInventoryItemIds( data ).Contains( itemId ) )
			return;

		if ( !LightRPInventorySystem.SpawnItemFromInventory( data, itemId ) )
			return;

		if ( !LightRPInventorySystem.RemoveInventoryItem( data, itemId ) )
			return;

		_ = WebAPI.SaveInventory( data );
	}

	static LightRPData FindData( string steamId )
	{
		return Game.ActiveScene.GetAllComponents<LightRPData>()
			.FirstOrDefault( x => x.IsRealPlayer && x.SteamId == steamId );
	}

	[Rpc.Host]
	public static void RequestInventoryOrder( string steamId, string[] itemIds )
	{
		var data = FindData( steamId );
		if ( data == null || itemIds == null )
			return;

		LightRPInventorySystem.ReorderInventoryItems( data, itemIds.ToList() );

		_ = WebAPI.SaveInventory( data );
	}
}
