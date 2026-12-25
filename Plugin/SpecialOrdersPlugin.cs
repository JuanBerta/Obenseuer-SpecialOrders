using OS.Items;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Unity.Mono;
using BepInEx.Unity.Mono.Configuration;
using HarmonyLib;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace SpecialOrdersMod
{
	/// <summary>
	/// Special Orders: order furniture from furniture shops, and items from traders, that aren't in stock right now.
	/// Only what that shop can stock (its own lists). Rarer things cost more and take longer. Delivery uses the
	/// game's own mail (mailbox or parcel locker), with the game's saved timers. Pay up front or by invoice.
	/// </summary>
	[BepInPlugin("JuanBerta.Obenseuer.SpecialOrders", "Special Orders", "1.0.11")]
	public class SpecialOrdersPlugin : BaseUnityPlugin
	{
		internal static SpecialOrdersPlugin Instance;

		internal enum OrderKinds { Furniture, Items, Both }
		internal enum PayModes { UpFront, Invoice, Both }
		internal enum DeliverTo { Mailbox, ParcelLocker }

		internal static ConfigEntry<KeyboardShortcut> OrdersKey;
		internal static ConfigEntry<OrderKinds> Kinds;
		internal static ConfigEntry<PayModes> Payment;
		internal static ConfigEntry<DeliverTo> FurnitureTo;
		internal static ConfigEntry<DeliverTo> ItemsTo;
		internal static ConfigEntry<float> CompanionRange;
		internal static ConfigEntry<float> FurnitureMinFee, FurnitureMaxFee, ItemCommonFee, ItemRareFee, InvoiceExtraFee;
		internal static ConfigEntry<float> MinDays, MaxDays, RareExtraDays, MaxDeliveryDays;
		internal static ConfigEntry<int> InvoiceDays, MaxOpenOrdersPerShop, MaxItemAmount;
		internal static ConfigEntry<bool> HagglingDiscount, OrderLiquids;
		internal static ConfigEntry<string> OptionText;
		internal static ConfigEntry<bool> ArrivalNotice, MailboxHint, ShopButton, StallTalk;
		internal static ConfigEntry<float> ShopRange;

		internal const string MailPrefix = "Special order";

		private void Awake()
		{
			Instance = this;
			ConfigDescription D(string t, int o, AcceptableValueBase r = null) { return new ConfigDescription(t, r, new ConfigurationManagerAttributes { Order = o }); }
			OrdersKey = Config.Bind("General", "DeliveriesKey", new KeyboardShortcut(KeyCode.F8), D("Shows your orders on the way, anywhere (you can't order with it: ordering is a conversation option with the shopkeeper). Clear it to turn it off.", 100));
			ShopRange = Config.Bind("General", "ShopSearchRange", 15f, D("How close (in meters) you must be to a trader's stall or a furniture shop for the special order option to appear in a conversation.", 96, new AcceptableValueRange<float>(2f, 20f)));
			CompanionRange = Config.Bind("General", "CompanionShopRange", 12f, D("A trader that also sells furniture (or a furniture shop that also sells items) is two shops in the game, a few meters apart. The catalogue also lists the other kind of shop if it is within this many meters of the first one. 0 = off.", 95, new AcceptableValueRange<float>(0f, 50f)));
			StallTalk = Config.Bind("General", "CounterConversation", true, D("Using a market stall or a furniture shop counter first asks what you want: trade, place a special order, or goodbye (those shops have no conversation of their own).", 97));
			ShopButton = Config.Bind("General", "ShopScreenButton", false, D("Also show a \"Special order\" button on trade screens and furniture shop menus.", 96));
			ArrivalNotice = Config.Bind("General", "ArrivalNotification", true, D("Show a notification when a special order arrives.", 98));
			MailboxHint = Config.Bind("General", "MailboxHint", true, D("Looking at a mailbox or parcel locker shows when your next special order arrives.", 97));
			OptionText = Config.Bind("General", "ConversationOption", "I'd like to place a special order.", D("The conversation option shopkeepers get.", 95));
			Kinds = Config.Bind("General", "WhatCanBeOrdered", OrderKinds.Both, D("Furniture (from furniture shops), Items (from traders) or Both.", 90));
			Payment = Config.Bind("Payment", "PaymentMode", PayModes.Both, D("UpFront: pay when you order. Invoice: the game sends you an invoice to pay later. Both: you choose for each order.", 100));
			InvoiceExtraFee = Config.Bind("Payment", "InvoiceExtraFee", 0.1f, D("Paying by invoice costs this much more (0.1 = +10%).", 90, new AcceptableValueRange<float>(0f, 2f)));
			InvoiceDays = Config.Bind("Payment", "InvoiceDays", 7, D("In-game days you have to pay an order's invoice (the game's invoice rules apply after that).", 85, new AcceptableValueRange<int>(1, 30)));
			HagglingDiscount = Config.Bind("Payment", "HagglingDiscount", true, D("With the Haggling mod, your Haggling discount also applies to orders.", 80));
			FurnitureMinFee = Config.Bind("Fees", "FurnitureMinFee", 0.25f, D("Ordering fee for furniture the shop almost always has (0.25 = +25%).", 100, new AcceptableValueRange<float>(0f, 5f)));
			FurnitureMaxFee = Config.Bind("Fees", "FurnitureMaxFee", 1.0f, D("Ordering fee for the rarest furniture (1.0 = +100%, double the price). Fees in between follow how rarely the shop stocks it.", 95, new AcceptableValueRange<float>(0f, 10f)));
			ItemCommonFee = Config.Bind("Fees", "ItemCommonFee", 0.5f, D("Ordering fee for a trader's common items (0.5 = +50%). Items cost more to order than furniture.", 90, new AcceptableValueRange<float>(0f, 10f)));
			ItemRareFee = Config.Bind("Fees", "ItemRareFee", 1.5f, D("Ordering fee for a trader's rare items (1.5 = +150%).", 85, new AcceptableValueRange<float>(0f, 10f)));
			MaxItemAmount = Config.Bind("Fees", "MaxItemsPerOrder", 100, D("Most items of one kind in one order. Type the amount in the box, use - and + (Shift for steps of 10), or MAX.", 80, new AcceptableValueRange<int>(1, 9999)));
			OrderLiquids = Config.Bind("General", "OrderLiquids", true, D("Traders whose bottles and jerrycans come filled (Fredrik: Mercury, Sulphuric Acid, Heavy Water...) also offer each container full of each liquid they stock.", 89));
			MinDays = Config.Bind("Delivery", "MinDays", 1f, D("Fewest in-game days for a delivery.", 100, new AcceptableValueRange<float>(0f, 14f)));
			MaxDays = Config.Bind("Delivery", "MaxDays", 2f, D("Most in-game days for a common thing.", 95, new AcceptableValueRange<float>(0f, 14f)));
			MaxDeliveryDays = Config.Bind("Delivery", "MaxDeliveryDays", 1f, D("No order takes longer than this many in-game days, whatever the other delivery settings say (1 = at most one day).", 100, new AcceptableValueRange<float>(0.05f, 14f)));
			RareExtraDays = Config.Bind("Delivery", "RareExtraDays", 2f, D("Extra days for the rarest things (scaled by rarity).", 90, new AcceptableValueRange<float>(0f, 14f)));
			FurnitureTo = Config.Bind("Delivery", "DeliverFurnitureTo", DeliverTo.Mailbox, D("Where ordered furniture arrives: your mailbox or the parcel locker.", 85));
			ItemsTo = Config.Bind("Delivery", "DeliverItemsTo", DeliverTo.Mailbox, D("Where ordered items arrive: your mailbox or the parcel locker.", 80));
			MaxOpenOrdersPerShop = Config.Bind("Delivery", "MaxOpenOrdersPerShop", 3, D("Most orders on the way from one shop at a time.", 75, new AcceptableValueRange<int>(1, 50)));

			var h = new Harmony("JuanBerta.Obenseuer.SpecialOrders");
			h.PatchAll(typeof(BlockBool));
			h.PatchAll(typeof(BlockAxis));
			h.PatchAll(typeof(Talk));
			h.PatchAll(typeof(MailHooks));
			h.PatchAll(typeof(Counter));
			MailController.MailReceived += name => Arrived(name, false);
			MailController.PackageReceived += name => Arrived(name, true);
			Logger.LogInfo("Special Orders loaded.");
		}

		internal static void Log(string s) { if (Instance != null) Instance.Logger.LogInfo(s); }
		internal static void Warn(string s) { if (Instance != null) Instance.Logger.LogWarning(s); }
		internal static void Notify(string title, string text) { if (Notifications.instance != null) Notifications.instance.CreateNotification(title, text); }

		internal static bool InGame { get { return PlayerStats.instance != null && SceneManager.GetActiveScene().name != "Main Menu"; } }

		// ---- The shop you're at ----

		internal sealed class Offer
		{
			public string Name;
			public Furniture Furniture;
			public Item Item;
			public object[] Meta;       // item meta to deliver (a container filled with a liquid); null = the item's default
			public float StockChance;   // how often the shop has it in stock (0..1)
			public bool Rare;
			public float Fee;           // ordering fee share
			public int Oc;              // price of one, with the fee
			public float Rm;
			public float Days;
			public int Amount = 1;
		}

		internal static string ShopName;
		internal static string ShopKey;
		internal static List<Offer> Offers = new List<Offer>();


		// The shop the catalogue was opened for (from the shopkeeper's conversation), or null for "orders on the way".
		internal static object WindowShop;
		internal static object CurrentShop() { return WindowShop; }

		// A shop screen the game has open right now (trade screen or furniture shop menu), for the button.
		internal static object OpenShopScreen()
		{
			try
			{
				if (TradePanel.instance != null && TradePanel.instance.activeTrade != null) return AllowsItems ? TradePanel.instance.activeTrade : null;
				if (ShopController.instance != null && ShopController.instance.menuIsOpen && ShopController.instance.currentShop is FurnitureShop)
					return AllowsFurniture ? ShopController.instance.currentShop : null;
			}
			catch (Exception) { }
			return null;
		}

		internal static void OpenFor(object shop)
		{
			WindowShop = shop;
			RefreshOffers(shop);
			Window.ResetView();
			Window.SetOpen(true);
		}

		// Whether the shop's catalogue has anything (the window isn't open while you talk, so the list can be reused).
		internal static bool HasOffers(object shop)
		{
			if (Window.Open) return true;
			RefreshOffers(shop);
			bool any = Offers.Count > 0;
			Offers.Clear(); ShopName = null; ShopKey = null;
			return any;
		}

		internal static bool AllowsFurniture { get { return Kinds.Value != OrderKinds.Items; } }
		internal static bool AllowsItems { get { return Kinds.Value != OrderKinds.Furniture; } }

		internal static void RefreshOffers(object shop)
		{
			Offers.Clear();
			ShopName = null; ShopKey = null;
			if (shop == null) return;
			try
			{
				if (shop is FurnitureShop fs) { if (AllowsFurniture) FurnitureOffers(fs); }
				else if (shop is Trade tr) { if (AllowsItems) ItemOffers(tr); }
				AddCompanionOffers(shop);
			}
			catch (Exception e) { Warn("Catalogue: " + e.Message); }
			Offers.Sort((a, b) => string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase));
		}

		// A trader that also sells furniture (OS Mining Services, say) is a Trade and a FurnitureShop a few meters apart.
		// List the nearest shop of the other kind too; the order is still placed under the first shop's name.
		private static void AddCompanionOffers(object shop)
		{
			if (CompanionRange == null || CompanionRange.Value <= 0f) return;
			Component c = shop as Component;
			if (c == null) return;
			string name = ShopName, key = ShopKey;
			try
			{
				if (shop is Trade && AllowsFurniture)
				{
					FurnitureShop best = null; float bd = CompanionRange.Value;
					foreach (FurnitureShop f in UnityEngine.Object.FindObjectsByType<FurnitureShop>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
					{
						if (f.gameObject.scene != c.gameObject.scene) continue;
						float d = Vector3.Distance(f.transform.position, c.transform.position);
						if (d <= bd) { bd = d; best = f; }
					}
					if (best != null) { Log("Companion furniture shop '" + best.title + "' for '" + name + "' (" + bd.ToString("0.0") + " m)."); FurnitureOffers(best); }
				}
				else if (shop is FurnitureShop && AllowsItems)
				{
					Trade best = null; float bd = CompanionRange.Value;
					foreach (Trade t in UnityEngine.Object.FindObjectsByType<Trade>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
					{
						if (t.gameObject.scene != c.gameObject.scene) continue;
						float d = Vector3.Distance(t.transform.position, c.transform.position);
						if (d <= bd) { bd = d; best = t; }
					}
					if (best != null) { Log("Companion trader '" + best.title + "' for '" + name + "' (" + bd.ToString("0.0") + " m)."); ItemOffers(best); }
				}
			}
			catch (Exception e) { Warn("Companion shop: " + e.Message); }
			finally { if (name != null) { ShopName = name; ShopKey = key; } }
		}

		private static float Discount()
		{
			if (!HagglingDiscount.Value) return 0f;
			try
			{
				Type t = AccessTools.TypeByName("HagglingMod.HagglingPlugin");
				PropertyInfo p = t != null ? AccessTools.Property(t, "Discount") : null;
				return p != null ? Mathf.Clamp((float)p.GetValue(null, null), 0f, 0.5f) : 0f;
			}
			catch (Exception) { return 0f; }
		}

		private static void FurnitureOffers(FurnitureShop shop)
		{
			ShopName = !string.IsNullOrEmpty(shop.title) ? shop.title : shop.name;
			ShopKey = shop.gameObject.scene.name + "/" + ShopName;
			var lists = Traverse.Create(shop).Field("itemsLists").GetValue<List<FurnitureShopItemsList>>();
			if (lists == null) return;
			// Chance a piece is in stock after a restock: each list picks a few of its pieces at random.
			var notIn = new Dictionary<string, float>();
			var byId = new Dictionary<string, Furniture>();
			foreach (FurnitureShopItemsList l in lists)
			{
				if (l == null || l.furnitures == null) continue;
				int n = 0;
				foreach (Furniture f in l.furnitures) if (f != null) n++;
				if (n == 0) continue;
				float picks = Mathf.Max(0f, (l.minItemAmount + Mathf.Max(l.minItemAmount, l.maxItemAmount - 1)) / 2f);   // Random.Range(min, max) on ints
				float p = Mathf.Clamp01(picks / n);
				foreach (Furniture f in l.furnitures)
				{
					if (f == null) continue;
					string id = f.Id ?? f.title;
					float cur; if (!notIn.TryGetValue(id, out cur)) cur = 1f;
					notIn[id] = cur * (1f - p);
					byId[id] = f;
				}
			}
			float disc = Discount();
			foreach (var kv in byId)
			{
				Furniture f = kv.Value;
				float chance = 1f - notIn[kv.Key];
				float fee = Mathf.Lerp(FurnitureMinFee.Value, FurnitureMaxFee.Value, 1f - chance);
				float mult = (1f + fee) * (1f - disc);
				Offers.Add(new Offer
				{
					Name = f.title, Furniture = f, StockChance = chance, Rare = chance < 0.35f, Fee = fee,
					Oc = Mathf.CeilToInt(shop.GetOcBuyPriceOf(f) * mult), Rm = Mathf.Round(shop.GetRmBuyPriceOf(f) * mult * 100f) / 100f,
					Days = Mathf.Min(MaxDeliveryDays.Value, Mathf.Lerp(MinDays.Value, Mathf.Max(MinDays.Value, MaxDays.Value), 0.5f) + RareExtraDays.Value * (1f - chance))
				});
			}
		}

		private static void ItemOffers(Trade trade)
		{
			Storage st = Traverse.Create(trade).Field("storage").GetValue<Storage>();
			ShopName = !string.IsNullOrEmpty(trade.title) ? trade.title : (st != null && !string.IsNullOrEmpty(st.title) ? st.title : trade.name);
			ShopKey = trade.gameObject.scene.name + "/" + ShopName;
			List<Item> corner = CornerShopItems(trade);
			StorageSpawnCategory cat = null;
			if (corner == null)
			{
				if (st == null || string.IsNullOrEmpty(st.itemSpawnCategory) || StorageSpawnCategoryDatabase.instance == null) return;
				cat = StorageSpawnCategoryDatabase.instance.FetchStorageSpawnCategory(st.itemSpawnCategory);
				if (cat == null) return;
			}
			float disc = Discount();
			bool rm = trade.purchasePriceMode == Trade.PriceMode.OnlyRM;
			var seen = new HashSet<int>();
			var containers = new List<KeyValuePair<Item, bool>>();
			Action<Item, object[], string, bool> offer = (it, meta, name, rare) =>
			{
				float fee = rare ? ItemRareFee.Value : ItemCommonFee.Value;
				float baseOc = Trade.GetItemPrice(it, -1, meta, Money.Currency.OC, trade.basePurchasePrice);
				float price = baseOc * (1f + fee) * (1f - disc);
				var o = new Offer
				{
					Name = name, Item = it, Meta = meta, Rare = rare, Fee = fee, StockChance = rare ? 0.2f : 0.8f,
					Days = Mathf.Min(MaxDeliveryDays.Value, Mathf.Lerp(MinDays.Value, Mathf.Max(MinDays.Value, MaxDays.Value), 0.5f) + (rare ? RareExtraDays.Value : 0f))
				};
				if (rm) o.Rm = Mathf.Max(0.01f, Mathf.Round(Money.instance.OcToRmConvert(price) * 100f) / 100f);
				else o.Oc = Mathf.Max(1, Mathf.CeilToInt(price));
				Offers.Add(o);
			};
			Action<List<int>, bool> add = (ids, rare) =>
			{
				if (ids == null) return;
				foreach (int id in ids)
				{
					if (!seen.Add(id)) continue;
					Item it = ItemDatabase.instance != null ? ItemDatabase.instance.FetchItemByID(id) : null;
					if (it == null || id <= 1) continue;   // not money
					offer(it, null, it.Title, rare);
					if (ItemMetaUtilities.GetMetaOfType<ItemLiquidData>(it.Meta) != null) containers.Add(new KeyValuePair<Item, bool>(it, rare));
				}
			};
			if (corner != null) { add(corner.Select(i => i.ID).ToList(), false); return; }
			add(cat.ItemCommon, false);
			add(cat.ItemRare, true);
			LiquidOffers(cat, containers, offer);
		}

		// A shop's bottles and jerrycans come filled with one of its liquids (Fredrik: Mercury, Sulphuric Acid, Heavy Water...).
		// Offer each container full of each liquid it can hold, priced like the game prices a filled container.
		private static void LiquidOffers(StorageSpawnCategory cat, List<KeyValuePair<Item, bool>> containers, Action<Item, object[], string, bool> offer)
		{
			if (!OrderLiquids.Value || containers.Count == 0 || cat.MetaValues == null) return;
			ItemLiquidData.SpawnInfo lq = cat.MetaValues.liquid;
			if (lq == null || lq.liquidItems == null || lq.liquidItems.Length == 0) return;
			foreach (var c in containers)
			{
				var done = new HashSet<int>();
				for (int i = 0; i < lq.liquidItems.Length; i++)
				{
					try
					{
						ItemReference r = lq.liquidItems[i];
						if (r == null || r.Item == null || !done.Add(r.ID)) continue;
						if (lq.allowedContainers != null && lq.allowedContainers.ContainsKey(i) && lq.allowedContainers[i] != null && lq.allowedContainers[i].ID != c.Key.ID) continue;
						object[] meta = c.Key.CloneMeta(true);
						ItemLiquidData ld = ItemMetaUtilities.GetMetaOfType<ItemLiquidData>(meta);
						if (ld == null) break;
						meta = c.Key.CloneMetaAndSetLiquid(r.Item, meta, ld.GetLiquidMaxAmount(), out float _);
						offer(c.Key, meta, r.Item.Title + " (" + c.Key.Title + ")", c.Value);
					}
					catch (Exception e) { Warn("Liquid offer: " + e.Message); }
				}
			}
		}

		// ---- Corner Shops (the hotel and motel keepers' shops from that mod) ----

		private static MethodInfo cornerShopFor, cornerStock, cornerIs;
		private static bool cornerLooked;

		private static bool CornerShops()
		{
			if (!cornerLooked)
			{
				cornerLooked = true;
				Type t = AccessTools.TypeByName("CornerShopsMod.CornerShopsPlugin");
				if (t != null)
				{
					cornerShopFor = AccessTools.Method(t, "ShopFor", new[] { typeof(string) });
					cornerStock = AccessTools.Method(t, "StockItems");
					cornerIs = AccessTools.Method(t, "IsCornerShop", new[] { typeof(Trade) });
				}
			}
			return cornerShopFor != null && cornerStock != null && cornerIs != null;
		}

		internal static Trade CornerShopFor(string npcName)
		{
			if (string.IsNullOrEmpty(npcName) || !CornerShops()) return null;
			try { return cornerShopFor.Invoke(null, new object[] { npcName }) as Trade; } catch (Exception) { return null; }
		}

		// The corner shop's stock list, or null when the trade isn't a corner shop.
		private static List<Item> CornerShopItems(Trade trade)
		{
			if (trade == null || !CornerShops()) return null;
			try
			{
				if (!(bool)cornerIs.Invoke(null, new object[] { trade })) return null;
				return cornerStock.Invoke(null, null) as List<Item> ?? new List<Item>();
			}
			catch (Exception) { return null; }
		}

		// ---- Orders on the way (read from the game's own mail queue) ----

		internal struct OnTheWay { public string What; public string Shop; public int Minutes; public bool Arrived; public bool Market; }

		// Orders placed through the OS/Net mod's O-Market are listed here too. OS/Net names its parcels "O-Market: <what> (from <shop>)".
		// They are only shown: the per-shop order limit and the delivery time cap still apply to special orders alone.
		private const string MarketPrefix = "O-Market: ";
		private static bool IsOrder(string mailName) { return mailName != null && (mailName.StartsWith(MailPrefix) || mailName.StartsWith(MarketPrefix)); }

		internal static List<OnTheWay> OrdersOnTheWay()
		{
			var list = new List<OnTheWay>();
			try
			{
				var mc = MailController.instance;
				if (mc == null) return list;
				foreach (var kv in mc.unprocessedMail)
				{
					var m = kv.Key;
					if (m == null || !IsOrder(m.mailName)) continue;
					list.Add(Parse(m.mailName, kv.Value != null ? kv.Value.remainingInSeconds / 60 : 0, false));
				}
				foreach (var m in mc.receivedMail)
					if (m != null && IsOrder(m.mailName)) list.Add(Parse(m.mailName, 0, true));
				foreach (var m in mc.receivedPackages)
					if (m != null && IsOrder(m.mailName)) list.Add(Parse(m.mailName, 0, true));
			}
			catch (Exception) { }
			list.Sort((a, b) => a.Arrived != b.Arrived ? (a.Arrived ? -1 : 1) : a.Minutes.CompareTo(b.Minutes));
			return list;
		}

		// Mail name: "Special order: <what> (from <shop>)" or "O-Market: <what> (from <shop>)"
		private static OnTheWay Parse(string name, int minutes, bool arrived)
		{
			bool market = name.StartsWith(MarketPrefix);
			int colon = name.IndexOf(": ", StringComparison.Ordinal);
			string body = colon >= 0 ? name.Substring(colon + 2) : name;
			string shop = "";
			int at = body.LastIndexOf(" (from ");
			if (at > 0 && body.EndsWith(")")) { shop = body.Substring(at + 7, body.Length - at - 8); body = body.Substring(0, at); }
			return new OnTheWay { What = body, Shop = shop, Minutes = minutes, Arrived = arrived, Market = market };
		}

		private static void Arrived(string mailName, bool locker)
		{
			try
			{
				if (!ArrivalNotice.Value || !IsOrder(mailName)) return;
				var o = Parse(mailName, 0, true);
				Notify(o.Market ? "O-Market order arrived" : "Special order arrived", o.What + (o.Shop.Length > 0 ? " from " + o.Shop : "") + " is waiting at your " + (locker ? "parcel locker" : "mailbox") + ".");
			}
			catch (Exception) { }
		}

		// "next arrives in 5h", "1 waiting", for the mailbox / parcel locker text.
		internal static string DeliverySummary(bool locker)
		{
			int waiting = 0, coming = 0, next = int.MaxValue;
			try
			{
				var mc = MailController.instance;
				foreach (var m in locker ? mc.receivedPackages : mc.receivedMail)
					if (m != null && IsOrder(m.mailName)) waiting++;
				foreach (var o in OrdersOnTheWay())
					if (!o.Arrived) { coming++; next = Mathf.Min(next, o.Minutes); }
			}
			catch (Exception) { }
			var parts = new List<string>();
			if (waiting > 0) parts.Add(waiting + " order" + (waiting > 1 ? "s" : "") + " here");
			if (coming > 0) parts.Add(coming + " on the way, next in " + When(next));
			return string.Join(", ", parts.ToArray());
		}

		internal static int OpenOrdersFrom(string shop)
		{
			int n = 0;
			foreach (var o in OrdersOnTheWay()) if (!o.Arrived && !o.Market && o.Shop == shop) n++;
			return n;
		}

		// ---- Placing an order ----

		internal static void PlaceOrder(Offer o, bool invoice)
		{
			if (o == null || ShopName == null) return;
			if (OpenOrdersFrom(ShopName) >= MaxOpenOrdersPerShop.Value)
			{
				Notify("Special orders", ShopName + " already has " + MaxOpenOrdersPerShop.Value + " orders on the way for you.");
				return;
			}
			int amount = o.Item != null ? Mathf.Clamp(o.Amount, 1, MaxItemAmount.Value) : 1;
			int oc = o.Oc * amount;
			float rm = o.Rm * amount;
			if (invoice)
			{
				oc = Mathf.CeilToInt(oc * (1f + InvoiceExtraFee.Value));
				rm = Mathf.Round(rm * (1f + InvoiceExtraFee.Value) * 100f) / 100f;
			}
			else
			{
				if ((oc > 0 && !Money.instance.CheckMoney(oc, Money.Currency.OC)) || (rm > 0f && !Money.instance.CheckMoney(rm, Money.Currency.RM)))
				{
					Notify("Special orders", "You can't afford that: " + Price(oc, rm) + ".");
					return;
				}
				if (oc > 0) Money.instance.RemoveMoney(oc, Money.Currency.OC);
				if (rm > 0f) Money.instance.RemoveMoney(rm, Money.Currency.RM);
			}

			float days = Mathf.Clamp(o.Days + UnityEngine.Random.Range(-0.25f, 0.25f), 0.05f, MaxDeliveryDays.Value);
			var delay = new TimeAndDay { hours = Mathf.Floor(days * 24f), minutes = Mathf.Round((days * 24f - Mathf.Floor(days * 24f)) * 60f) };
			string what = o.Item != null && amount > 1 ? o.Name + " x" + amount : o.Name;
			string mailName = MailPrefix + ": " + what + " (from " + ShopName + ")";
			try
			{
				if (o.Furniture != null)
				{
					var mail = new MailController.FurnitureMail { mailName = mailName, furniture = o.Furniture };
					MailController.instance.SendMail(mail, FurnitureTo.Value == DeliverTo.ParcelLocker ? MailController.Target.PlayerParcelLocker : MailController.Target.Player, delay);
				}
				else
				{
					var mail = new MailController.ItemMail { mailName = mailName, item = new ItemReference(o.Item), amount = amount, meta = o.Meta != null ? Item.CloneMeta(o.Meta, true) : o.Item.CloneMeta() };
					MailController.instance.SendMail(mail, ItemsTo.Value == DeliverTo.ParcelLocker ? MailController.Target.PlayerParcelLocker : MailController.Target.Player, delay);
				}
			}
			catch (Exception e)
			{
				Warn("Order failed: " + e.Message);
				if (!invoice) { if (oc > 0) Money.instance.AddMoney(oc, Money.Currency.OC); if (rm > 0f) Money.instance.AddMoney(rm, Money.Currency.RM); }
				Notify("Special orders", "The order didn't go through. You weren't charged.");
				return;
			}
			if (invoice)
			{
				try { InvoiceController.instance.CreateInvoice(ShopName, new Money.money(oc, rm), InvoiceDays.Value); }
				catch (Exception e) { Warn("Invoice: " + e.Message); }
			}
			bool locker = (o.Furniture != null ? FurnitureTo.Value : ItemsTo.Value) == DeliverTo.ParcelLocker;
			Notify("Special order placed", what + " from " + ShopName + ": " + Price(oc, rm) + (invoice ? " (invoice to pay within " + InvoiceDays.Value + " days)" : "") +
			       ". Arrives at your " + (locker ? "parcel locker" : "mailbox") + " in about " + When(Mathf.RoundToInt(days * 1440f)) + ".");
		}

		internal static string Price(int oc, float rm)
		{
			var parts = new List<string>();
			if (oc > 0) parts.Add(oc.ToString(CultureInfo.InvariantCulture) + " OC");
			if (rm > 0f) parts.Add(rm.ToString("0.00", CultureInfo.InvariantCulture) + " RM");
			return parts.Count == 0 ? "free" : string.Join(" + ", parts.ToArray());
		}

		internal static string When(int minutes)
		{
			if (minutes <= 0) return "now";
			int d = minutes / 1440, h = (minutes % 1440) / 60;
			return d > 0 ? d + "d " + h + "h" : Mathf.Max(1, h) + "h";
		}

		internal static string RarityWord(Offer o)
		{
			if (o.Item != null) return o.Rare ? "Rare" : "Common";
			if (o.StockChance >= 0.75f) return "Common";
			if (o.StockChance >= 0.45f) return "Uncommon";
			if (o.StockChance >= 0.2f) return "Rare";
			return "Very rare";
		}

		// ---- Update: open/close the window ----

		private void Update()
		{
			try { Talk.Tick(); } catch (Exception) { }
			try
			{
				if (!InGame) { if (Window.Open) Window.SetOpen(false); return; }
				if (Time.unscaledTime > nextCap) { nextCap = Time.unscaledTime + 5f; CapOpenOrders(); }
				if (OrdersKey.Value.MainKey != KeyCode.None && OrdersKey.Value.IsDown())
				{
					if (Window.Open) Window.SetOpen(false);
					else { WindowShop = null; RefreshOffers(null); Window.SetOpen(true); }
				}
				else if (Window.Open && Input.GetKeyDown(KeyCode.Escape)) Window.CloseLater = true;
			}
			catch (Exception e) { Warn("Special Orders: " + e.Message); }
		}

		private static float nextCap;

		/// <summary>Orders placed earlier (or under old settings) that still have more than MaxDeliveryDays to go are brought down to it.</summary>
		private static void CapOpenOrders()
		{
			try
			{
				var mc = MailController.instance;
				if (mc == null) return;
				int cap = Mathf.Max(60, Mathf.RoundToInt(MaxDeliveryDays.Value * 86400f));
				int n = 0;
				foreach (var kv in mc.unprocessedMail)
				{
					var m = kv.Key; var t = kv.Value;
					if (m == null || t == null || m.mailName == null || !m.mailName.StartsWith(MailPrefix)) continue;
					if (t.remainingInSeconds > cap) { t.remainingInSeconds = cap; n++; }
				}
				if (n > 0) Log("Special Orders: shortened " + n + " order(s) already on the way to at most " + MaxDeliveryDays.Value + " day(s).");
			}
			catch (Exception) { }
		}

		private void LateUpdate() { Window.LateTick(); }

		private void OnGUI()
		{
			try { Window.Draw(); } catch (Exception e) { Warn("Special Orders UI: " + e.Message); }
		}
	}

	internal static class FurnitureShopExt
	{
		// Same as the shop's own GetOcBuyPrice / GetRmBuyPrice, for a piece that isn't in stock.
		internal static float GetOcBuyPriceOf(this FurnitureShop shop, Furniture f) { return f.PriceOC * (shop.buyPercent / 100f); }
		internal static float GetRmBuyPriceOf(this FurnitureShop shop, Furniture f) { return f.PriceRM * (shop.buyPercent / 100f); }
	}

	internal sealed class ConfigurationManagerAttributes
	{
		public int? Order;
		public bool? IsAdvanced;
	}
}
