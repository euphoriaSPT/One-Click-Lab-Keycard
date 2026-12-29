using System;
using System.Collections.Generic;
using BepInEx.Logging;
using EFT;
using EFT.InventoryLogic;
using EFT.UI.Ragfair;
using Native = Il2CppSystem.Collections.Generic;
using Tasks = Il2CppSystem.Threading.Tasks;
using Item = EFT.InventoryLogic.Item;

namespace LabsKeycard;

internal sealed class GameTrade(InventoryController controller, IEftSession session, ManualLogSource log) : ITrade
{
    private const int PageSize = 100;
    private readonly Native.List<Item> items = new();
    private readonly List<Stack> cash = new();
    private Item card;
    private Tasks.Task<Comfort.Common.Result<OffersList>> query;
    private Tasks.Task<Comfort.Common.IResult> transaction;
    private int page, lowest;
    private Offer best;
    private RagFair Market => session.RagFair;

    public Stock FindCard()
    {
        card = null;
        cash.Clear();
        var inventory = controller.Inventory;
        items.Clear();
        inventory.GetPlayerItemsNonAlloc(items, EPlayerItems.Equipment);
        for (int i = 0, count = items.Count; i < count; ++i)
            if (IsCard(items[i])) return Stock.Equipped;

        // GetPlayerItems includes the contents of wallets, cases and backpacks.
        items.Clear();
        inventory.GetPlayerItemsNonAlloc(items, EPlayerItems.Stash);
        bool locked = false;
        for (int i = 0, count = items.Count; i < count; ++i)
        {
            var item = items[i];
            switch (item.StringTemplateId)
            {
                case Order.Card:
                    if (!IsCard(item) || item.PinLockState == EItemPinLockState.Locked) { locked = true; break; }
                    // Prefer an ordinary card to one marked as found in raid.
                    if (card == null || (card.SpawnedInSession && !item.SpawnedInSession)) card = item;
                    break;
                case Order.Roubles:
                    if (item.PinLockState != EItemPinLockState.Locked)
                        cash.Add(new Stack(item.Id, item.StackObjectsCount));
                    break;
            }
        }
        return card != null ? Stock.InStash : locked ? Stock.Locked : Stock.Missing;
    }

    private static bool IsCard(Item item)
    {
        if (item?.StringTemplateId != Order.Card) return false;
        var key = item.TryCast<Key>()?.KeyComponent;
        return key == null || key.Template.MaximumNumberOfUsage <= 0 ||
               key.NumberOfUsages < key.Template.MaximumNumberOfUsage;
    }

    private static readonly EquipmentSlot[] Slots =
    {
        EquipmentSlot.Pockets, EquipmentSlot.TacticalVest, EquipmentSlot.Backpack, EquipmentSlot.SecuredContainer
    };

    private IEnumerable<GridItemAddress> Destinations(Item item)
    {
        var equipment = controller.Inventory.Equipment;
        foreach (var slot in Slots)
        {
            var container = equipment.GetSlot(slot)?.ContainedItem?.TryCast<CompoundItem>();
            if (container?.Grids == null) continue;
            foreach (var grid in container.Grids)
                if (grid.FindLocationForItem(item) is { } address) yield return address;
        }
    }

    private Issue MarketStatus()
    {
        var market = Market;
        if (market == null || !market.Available || market.TraderOffersOnlyForced ||
            market.IsCategoryOrItemLockedByLevelRecursive(Order.Card, out _)) return Issue.MarketLocked;
        if (controller.Locked || market.IsPurchaseInProgress) return Issue.Busy;
        return Issue.None;
    }

    public Issue Search()
    {
        var issue = MarketStatus();
        if (issue != Issue.None) return issue;
        best = null;
        lowest = 0;
        page = 0;
        RequestPage();
        return Issue.None;
    }

    // Query the backend directly so the player's saved flea filters and selection stay untouched.
    private void RequestPage() => query = session.GetOffers(page, PageSize, (int)ESortType.Price,
        direction: false, currency: 0, priceFrom: 0, priceTo: 0, quantityFrom: 1, quantityTo: 0,
        conditionFrom: 0, conditionTo: 100, oneHourExpiration: false, removeBartering: true,
        offerOwnerType: (int)EOfferOwnerType.AnyOwnerType, onlyFunctional: false,
        handbookId: Order.Card, linkedSearchId: "", neededSearchId: "",
        // SPT 5 reads BuildItems.Count even for a single item search.
        buildItems: new Native.Dictionary<string, int>(), buildCount: 0, updateOfferCount: true);

    private bool SellerAllowed(Offer offer)
    {
        var seller = offer.User;
        if (seller == null) return false;
        var profile = Market._profile;
        if ((offer.MemberType & EMemberCategory.Trader) != 0)
            return profile.TryGetTraderInfo(seller.Id.ToString(), out var trader) &&
                   trader.Available && !trader.Disabled && trader.LoyaltyLevel >= offer.LoyaltyLevel;
        return !seller.Id.EqualsToString(profile.Id) &&
               offer.StartTime.AddSeconds(RagFair.Settings.delaySinceOfferAdd).Ticks <= EFT.DateTimeExtensions.UtcNow.Ticks;
    }

    private int PriceOf(Offer offer)
    {
        if (offer == null || string.IsNullOrEmpty(offer.Id) || !IsCard(offer.Item) ||
            offer.Requirements is not { Length: 1 } requirements || requirements[0] == null) return 0;
        var payment = requirements[0];
        var listing = new Listing(offer.Item.StringTemplateId, payment.TemplateId, payment.IntCount,
            offer.UnlimitedCount && !offer.SellInOnePiece ? 1 : offer.CurrentItemCount, offer.SellInOnePiece,
            offer.CanBeBought && !offer.Locked && !offer.NotAvailable && offer.OnlyMoney, SellerAllowed(offer));
        return listing.Eligible ? listing.Price : 0;
    }

    public bool ReadPrice(out int price)
    {
        price = 0;
        if (!query.IsCompleted) return false;
        if (query.IsCanceled || query.IsFaulted) throw new InvalidOperationException("Flea query failed");
        var result = query.Result;
        if (result.Failed || result.Value == null) throw new InvalidOperationException(result.Error);
        var data = result.Value;
        var offers = data.offers;
        if (offers != null)
        {
            foreach (var offer in offers)
            {
                int cost = PriceOf(offer);
                if (cost <= 0 || (lowest > 0 && cost >= lowest)) continue;
                lowest = cost;
                best = offer;
            }
        }
        if ((page + 1L) * PageSize < data.offersCount)
        {
            if (offers == null || offers.Length == 0) throw new InvalidOperationException("Incomplete offer list");
            ++page;
            RequestPage();
            return false;
        }
        price = lowest;
        log.LogInfo($"Labs search: {data.offersCount} offers, lowest eligible price {price} RUB");
        return true;
    }

    public Issue Purchase(int price)
    {
        var issue = MarketStatus();
        if (issue != Issue.None) return issue;
        if (price <= 0 || price != PriceOf(best)) return Issue.NoOffers;
        if (controller.Inventory.Stash.Grid.FindLocationForItem(best.Item) == null) return Issue.StashFull;
        using var space = Destinations(best.Item).GetEnumerator();
        if (!space.MoveNext()) return Issue.NoSpace;
        var payment = Order.Payment(cash, price);
        if (payment == null) return Issue.InsufficientFunds;

        var references = new Native.List<ItemReference>();
        foreach (var part in payment)
            references.Add(new ItemReference { Id = part.Id, TemplateId = Order.Roubles, ExistingCount = part.Amount });
        var purchase = new CommoditiesToPurchase();
        purchase.Add(new CommodityToPurchase(best.Cast<IExchangeable>(), 1, references));
        log.LogInfo($"Submitting one Labs card purchase for {price} RUB");
        transaction = Market.Purchase(purchase);
        return Issue.None;
    }

    public Issue Move()
    {
        if (controller.Locked) return Issue.Busy;
        foreach (var destination in Destinations(card))
        {
            // Simulate first. The network transaction is the sole writer.
            var move = ItemManipulator.Move(card, destination, controller, simulate: true);
            if (move.Failed || move.Value.ItemsDestroyRequired || move.Value.DestroysMainItem ||
                !move.Value.CanExecute(controller)) continue;
            transaction = controller.TryRunNetworkTransaction(move, null);
            log.LogInfo("Moving one Labs card to equipment");
            return Issue.None;
        }
        return Issue.NoSpace;
    }

    public bool? TransactionResult()
    {
        if (!transaction.IsCompleted) return null;
        if (transaction.IsCanceled || transaction.IsFaulted)
            throw new InvalidOperationException("No transaction confirmation");
        var result = transaction.Result;
        if (result == null) throw new InvalidOperationException("Missing transaction result");
        if (result.Failed) log.LogWarning($"Transaction failed ({result.ErrorCode}): {result.Error}");
        return result.Succeed;
    }
}
