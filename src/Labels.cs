using System;
using System.Globalization;

namespace LabsKeycard;

internal readonly record struct Labels(string Culture)
{
    private bool Russian => Culture?.StartsWith("ru", StringComparison.OrdinalIgnoreCase) == true;
    private string Pick(string ru, string en) => Russian ? ru : en;

    internal string Action(Stage state) => state switch
    {
        Stage.Start or Stage.Search => Pick("ПОИСК…", "SEARCHING…"),
        Stage.Quote => Pick("КУПИТЬ", "BUY"),
        Stage.Recheck => Pick("ПРОВЕРКА…", "CHECKING…"),
        Stage.Purchase => Pick("ПОКУПКА…", "BUYING…"),
        Stage.Delivery => Pick("ОЖИДАНИЕ…", "WAITING…"),
        Stage.Move or Stage.Verify => Pick("ПЕРЕНОС…", "MOVING…"),
        Stage.Failed => Pick("ПОВТОРИТЬ", "RETRY"),
        Stage.Done => Pick("ГОТОВО", "DONE"),
        _ => throw new ArgumentOutOfRangeException(nameof(state))
    };

    internal string Amount(int price) =>
        price.ToString("N0", CultureInfo.InvariantCulture).Replace(',', ' ') + " ₽";

    internal string Message(Issue issue) => issue switch
    {
        Issue.None => "",
        Issue.LockedCard => Pick("Карту в схроне нельзя перенести", "The card in your stash cannot be moved"),
        Issue.NoSpace => Pick("Нет места для карты в снаряжении", "No room for the card in your equipment"),
        Issue.StashFull => Pick("Освободите одну ячейку в схроне", "Free up one slot in your stash"),
        Issue.MarketLocked => Pick("Покупка карты на барахолке недоступна", "Flea market access to this card is locked"),
        Issue.Busy => Pick("Инвентарь занят. Повторите попытку", "Inventory busy. Please try again"),
        Issue.NoOffers => Pick("На барахолке нет доступных карт за рубли", "No cards available for roubles on the flea market"),
        Issue.HigherPrice => Pick("Цена выросла. Нажмите «Купить», чтобы принять новую цену",
                                  "Price increased. Press BUY to accept the new price"),
        Issue.InsufficientFunds => Pick("В схроне не хватает рублей", "Not enough roubles in your stash"),
        Issue.SearchFailed => Pick("Не удалось получить цены с барахолки", "Could not load flea market prices"),
        Issue.PurchaseFailed => Pick("Не удалось купить карту", "Could not buy the card"),
        Issue.MoveFailed => Pick("Не удалось подтвердить перенос карты", "Card transfer was not confirmed"),
        Issue.Pending => Pick("Нет подтверждения от сервера. Проверьте инвентарь", "No server confirmation. Check your inventory"),
        Issue.NotDelivered => Pick("Покупка прошла. Проверьте схрон", "Purchase successful. Check your stash"),
        _ => throw new ArgumentOutOfRangeException(nameof(issue))
    };
}
