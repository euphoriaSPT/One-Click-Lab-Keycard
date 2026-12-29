using System;
using EFT.UI;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace LabsKeycard;

internal sealed class CardButton(DefaultUIButton back) : IDisposable
{
    private DefaultUIButton buy;
    private TextMeshProUGUI price, hint;
    private RectTransform rect;
    private (Stage, Issue, int, string)? last;
    private double enableAt;

    internal void Create(Order order)
    {
        // Keep the entire native hierarchy, including the hover animation and click sound.
        var copy = Object.Instantiate(back.gameObject, back.transform.parent, false);
        rect = copy.transform.Cast<RectTransform>();
        copy.name = "LabsKeycard.Buy";
        IgnoreLayout(copy);
        buy = copy.GetComponent<DefaultUIButton>();
        buy.OnClick = new UnityEvent();
        buy.OnClick.AddListener(() =>
        {
            if (buy && buy.isActiveAndEnabled && buy.Interactable && Time.unscaledTimeAsDouble >= enableAt)
                order.Click();
        });
        buy.SetTooltips("", "");
        price = MakeLabel("Price", back._headerLabel.fontSize);
        hint = MakeLabel("Hint", back._headerLabel.fontSize * 0.72f);
        copy.SetActive(true);
    }

    private static void IgnoreLayout(GameObject obj)
    {
        var layout = obj.GetComponent<LayoutElement>();
        if (!layout) layout = obj.AddComponent<LayoutElement>();
        layout.ignoreLayout = true;
    }

    private TextMeshProUGUI MakeLabel(string name, float size)
    {
        var original = back._headerLabel;
        var obj = new GameObject("LabsKeycard." + name, Il2CppInterop.Runtime.Il2CppType.Of<RectTransform>(),
            Il2CppInterop.Runtime.Il2CppType.Of<TextMeshProUGUI>());
        obj.layer = back.gameObject.layer;
        obj.transform.SetParent(rect.parent, false);
        IgnoreLayout(obj);
        var text = obj.GetComponent<TextMeshProUGUI>();
        text.font = original.font;
        text.fontSize = size;
        text.color = original.color;
        text.alignment = TextAlignmentOptions.Center;
        text.raycastTarget = false;
        text.overflowMode = TextOverflowModes.Overflow;
        return text;
    }

    internal void Render(Order order)
    {
        var locale = new Labels(EFT.LocalizationManager.Instance?.Culture);
        var key = (order.State, order.Problem, order.Price, locale.Culture);
        if (last != key)
        {
            if (order.Problem == Issue.HigherPrice) enableAt = Time.unscaledTimeAsDouble + 0.45;
            buy.SetRawText(locale.Action(order.State), back.HeaderSize);
            buy.Interactable = order.State == Stage.Quote || order.CanRetry;
            buy.gameObject.SetActive(order.State != Stage.Failed || order.CanRetry);
            price.text = order.Price > 0 && order.State is Stage.Quote or Stage.Recheck or Stage.Purchase
                ? locale.Amount(order.Price) : "";
            hint.text = locale.Message(order.Problem);
            last = key;
        }

        // Follow the original button in canvas units even when the UI scale or locale changes.
        var source = back.transform.Cast<RectTransform>();
        var center = rect.parent.InverseTransformPoint(source.TransformPoint(source.rect.center));
        float height = Mathf.Max(source.rect.height, back._headerLabel.fontSize * 1.4f);
        float padding = Mathf.Clamp(source.rect.width - back._headerLabel.preferredWidth, 24, 80);
        float width = buy._headerLabel.preferredWidth + padding;
        float edge = center.x + (back._headerLabel.preferredWidth + padding) / 2f + 24;
        rect.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, width);
        rect.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, height);
        rect.localPosition = new Vector3(edge + width * rect.pivot.x, center.y + (rect.pivot.y - .5f) * height, center.z);

        var p = price.rectTransform;
        p.sizeDelta = new Vector2(price.preferredWidth + 8, height);
        p.localPosition = new Vector3(edge + width + 42 + p.sizeDelta.x / 2, center.y, center.z);
        var h = hint.rectTransform;
        h.sizeDelta = new Vector2(Mathf.Max(950, hint.preferredWidth + 8), height);
        h.localPosition = center + Vector3.up * (back._headerLabel.fontSize * 2f);
    }

    public void Dispose()
    {
        if (buy) buy.OnClick.RemoveAllListeners();
        if (rect) Object.Destroy(rect.gameObject);
        if (price) Object.Destroy(price.gameObject);
        if (hint) Object.Destroy(hint.gameObject);
    }
}
