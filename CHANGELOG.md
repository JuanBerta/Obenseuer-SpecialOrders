# Changelog

## 1.0.11
- Orders placed through the OS/Net O-Market (if you use that mod) are now listed under "On the way" too, marked (O-Market), with arrival notices. They do not count toward the 3-orders-per-shop limit.

## 1.0.10
- The window no longer switches the game's menu input off and on. That could leave every menu unresponsive until you changed area.

## 1.0.9
- Traders whose bottles and jerrycans come filled (Fredrik: Mercury, Sulphuric Acid, Heavy Water, Agar...) now offer each container full of each liquid it can hold, for example "Mercury (Glass Bottle)", priced like the game prices a filled container. New setting General > OrderLiquids (on by default).

## 1.0.8
- A trader that also sells furniture (OS Mining Services, for example) now lists both: its items and the furniture and workstations of the furniture shop next to it. Before, only one of the two showed. New setting CompanionShopRange (default 12 m, 0 = off). The order is still placed and billed under the shop you are talking to.

## 1.0.7
- Orders on the way: only 3 show at a time and the rest scroll inside their own box, so they no longer push the catalogue off the screen.
- No order takes longer than one in-game day now (new setting MaxDeliveryDays, default 1), even with older delivery settings. Orders already on the way are shortened to the same limit.

## 1.0.6
- Fixed: WelhÃ¶ stayed at the counter after a special order. The option now leaves the conversation like goodbye does, then opens the catalogue.
- Corner Shops support: its vendors take special orders for their stock list items.
- No special order option for shops with nothing to order.

## 1.0.5
- Type the amount of an item to order, or use - and + (Shift for steps of 10) and MAX. Up to 100 per order by default (setting MaxItemsPerOrder, up to 9999).

## 1.0.4
- Fixed: the special order option was missing in many traders' conversations (Sirkku's Flower Stall, Selma's Stall and others). A trader's stall is now found by its owner and name, from where you stand, within 15 m (setting ShopSearchRange).

## 1.0.3
- Shop search from the player's position, retried on each menu; detailed log line for each conversation.

## 1.0.2
- Fixed: the special order option was missing from some traders' conversations (for example ones starting with "What are you selling?"), and after the first conversation it could stop appearing at all.
- Finds the trader's stall more reliably (the stall that person owns, or the nearest one within 8 m).

## 1.0.1
- Market stalls (like Petro's Log and Block) and furniture shop counters can now take orders. They have no conversation of their own, so using them now starts a short one: trade (the game's screen, as before), "I'd like to place a special order.", or goodbye. Setting: CounterConversation.
- Optional "Special order" button on trade screens and furniture shop menus (off by default). Setting: ShopScreenButton.

## 1.0.0
- First release.
