using System;
using System.Collections.Generic;

namespace LabsKeycard;

internal enum Stock { Missing, Equipped, InStash, Locked }
internal enum Stage { Start, Search, Quote, Recheck, Purchase, Delivery, Move, Verify, Failed, Done }
internal enum Issue
{
    None, LockedCard, NoSpace, StashFull, MarketLocked, Busy, NoOffers, HigherPrice,
    InsufficientFunds, SearchFailed, PurchaseFailed, MoveFailed, Pending, NotDelivered
}

internal readonly record struct Listing(string Template, string Currency, int Price,
    int Quantity, bool Bundle, bool Available, bool SellerAllowed)
{
    internal bool Eligible => Template == Order.Card && Currency == Order.Roubles && Price > 0
        && Quantity > 0 && (!Bundle || Quantity == 1) && Available && SellerAllowed;
}

internal readonly record struct Stack(string Id, int Amount);

internal interface ITrade
{
    Stock FindCard();
    Issue Search();
    bool ReadPrice(out int price);
    Issue Purchase(int price);
    Issue Move();
    bool? TransactionResult();
}

// All calls into Unity and the IL2CPP backend stay on the menu thread.
internal sealed class Order(ITrade trade)
{
    internal const string Card = "5c94bbff86f7747ee735c08f";
    internal const string Roubles = "5449016a4bdc2d6f028b456f";
    internal Stage State { get; private set; }
    internal Issue Problem { get; private set; }
    internal int Price { get; private set; }
    internal bool Committed => State is Stage.Purchase or Stage.Delivery or Stage.Move or Stage.Verify;
    internal bool CanRetry => State == Stage.Failed && Problem is not (Issue.Pending or Issue.NotDelivered);
    private double deadline, nextScan;

    internal static bool IsLabs(string id) => id?.ToLowerInvariant() is
        "laboratory" or "laboratory_dark" or "laboratory_event";

    internal static List<Stack> Payment(IEnumerable<Stack> cash, int price)
    {
        if (price <= 0) return null;
        var result = new List<Stack>();
        var seen = new HashSet<string>();
        foreach (var stack in cash)
        {
            if (stack.Amount <= 0 || string.IsNullOrEmpty(stack.Id) || !seen.Add(stack.Id)) continue;
            int amount = Math.Min(price, stack.Amount);
            result.Add(new Stack(stack.Id, amount));
            price -= amount;
            if (price == 0) return result;
        }
        return null;
    }

    // Click never sends a payment directly. Re-read stock and the live market first.
    internal void Click()
    {
        if (State != Stage.Quote && !CanRetry) return;
        if (State != Stage.Quote) Price = 0;
        State = Stage.Start;
        Problem = Issue.None;
    }

    internal void Fail(Issue issue)
    {
        Problem = issue;
        State = Stage.Failed;
    }

    private void Begin(Stage step, Issue error, double now)
    {
        if (error != Issue.None) { Fail(error); return; }
        State = step;
        deadline = now + 30;
    }

    private bool UseExisting(double now)
    {
        switch (trade.FindCard())
        {
            case Stock.Equipped: State = Stage.Done; break;
            case Stock.Locked: Fail(Issue.LockedCard); break;
            case Stock.InStash: Begin(Stage.Move, trade.Move(), now); break;
            default: return false;
        }
        return true;
    }

    internal void Tick(double now)
    {
        switch (State)
        {
            case Stage.Start:
                if (!UseExisting(now))
                    Begin(Price > 0 ? Stage.Recheck : Stage.Search, trade.Search(), now);
                break;
            case Stage.Search:
            case Stage.Recheck:
                if (now >= deadline) { Fail(Issue.SearchFailed); break; }
                if (!trade.ReadPrice(out int current)) break;
                if (UseExisting(now)) break;
                if (current <= 0) { Fail(Issue.NoOffers); break; }
                int approved = Price;
                Price = current;
                if (State == Stage.Search || current > approved)
                {
                    if (State == Stage.Recheck) Problem = Issue.HigherPrice;
                    State = Stage.Quote;
                    break;
                }
                Begin(Stage.Purchase, trade.Purchase(current), now);
                break;
            case Stage.Purchase:
            case Stage.Move:
                bool? success = trade.TransactionResult();
                if (!success.HasValue)
                {
                    if (now >= deadline) Problem = Issue.Pending;
                    break; // An outstanding request must never be resubmitted.
                }
                if (!success.Value)
                {
                    Fail(State == Stage.Move ? Issue.MoveFailed : Issue.PurchaseFailed);
                    break;
                }
                Problem = Issue.None;
                State = State == Stage.Move ? Stage.Verify : Stage.Delivery;
                deadline = now + 10;
                nextScan = now;
                break;
            case Stage.Delivery:
            case Stage.Verify:
                if (now < nextScan) break;
                nextScan = now + 0.25;
                if (State == Stage.Delivery)
                {
                    if (!UseExisting(now) && now >= deadline) Fail(Issue.NotDelivered);
                }
                else if (trade.FindCard() == Stock.Equipped) State = Stage.Done;
                else if (now >= deadline) Fail(Issue.MoveFailed);
                break;
        }
    }
}
