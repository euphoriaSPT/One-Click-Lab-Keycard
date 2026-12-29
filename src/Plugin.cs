using System;
using BepInEx;
using BepInEx.Unity.IL2CPP;
using EFT;
using EFT.UI.Matchmaker;
using HarmonyLib;
using UnityEngine;

namespace LabsKeycard;

[BepInPlugin(Id, "One-Click Lab Keycard", "1.0.0")]
[BepInDependency("com.sptushonka.core", BepInDependency.DependencyFlags.HardDependency)]
[BepInProcess("EscapeFromTarkov.exe")]
public sealed class Plugin : BasePlugin
{
    private const string Id = "local.spt.labskeycard";
    private readonly Harmony hooks = new(Id);
    private MatchmakerKeyAccessScreen screen;
    private KeyAccessScreenController controller;
    private CardButton controls;
    private Order order;
    private IntPtr inventory;

    public override void Load()
    {
        hooks.Patch(AccessTools.Method(typeof(MatchmakerKeyAccessScreen), "Show", new[] { typeof(KeyAccessScreenController) }),
            postfix: new HarmonyMethod(typeof(Plugin), nameof(Shown)));
        MenuLoop.Owner = this;
        AddComponent<MenuLoop>();
        Log.LogInfo("Labs Keycard loaded for SPT 5");
    }

    private static void Shown(MatchmakerKeyAccessScreen __instance, KeyAccessScreenController __0)
    {
        var plugin = MenuLoop.Owner;
        if (plugin == null) return;
        try { plugin.Open(__instance, __0); }
        catch (Exception ex) { plugin.OnError(ex); }
    }

    private void Open(MatchmakerKeyAccessScreen view, KeyAccessScreenController access)
    {
        Detach();
        if (access?.ItemController == null || !view._backButton || access.RequiredKeyCount == null ||
            !access.RequiredKeyCount.TryGetValue(Order.Card, out int required) || required != 1) return;

        var players = access.MatchmakerPlayersController;
        var settings = players?._currentRaidSettings;
        var location = settings?.SelectedLocation?.Id ?? players?.SelectedLocation?.Id;
        if (!Order.IsLabs(location) || settings?.Side == ESideType.Savage ||
            access.ItemController.Side == EPlayerSide.Savage) return;

        var session = players._eftSession;
        if (session == null) return;
        // A re-opened window may still have a server transaction running.
        if (order == null || inventory != access.ItemController.Pointer)
        {
            inventory = access.ItemController.Pointer;
            order = new Order(new GameTrade(access.ItemController, session, Log));
        }
        screen = view;
        controller = access;
        controls = new CardButton(view._backButton);
        controls.Create(order);
        Log.LogInfo($"Labs key required ({location})");
    }

    internal void UpdateOrder()
    {
        if (order == null) return;
        try
        {
            if (controls != null && (!screen || !screen.isActiveAndEnabled || controller.Closed ||
                                     screen.ScreenController?.Pointer != controller.Pointer)) Detach();
            if (order == null) return;

            var before = order.State;
            order.Tick(Time.unscaledTimeAsDouble);
            if (order.State == Stage.Done)
            {
                var finished = controller;
                Log.LogInfo("Labs card confirmed in equipment");
                Detach();
                // Close only the missing-key warning. Never press Ready for the player.
                if (finished != null && !finished.Closed) finished.CloseScreen();
                return;
            }
            if (order.State == Stage.Failed && before != Stage.Failed)
                Log.LogWarning($"Labs card: {order.Problem}");
            if (controls == null)
            {
                if (!order.Committed) order = null;
                return;
            }
            controls.Render(order);
        }
        catch (Exception ex) { OnError(ex); }
    }

    private void OnError(Exception ex)
    {
        Log.LogError(ex);
        if (order != null && controls != null && order.State != Stage.Failed)
        {
            order.Fail(order.Committed || order.State == Stage.Recheck ? Issue.Pending : Issue.SearchFailed);
            try { controls.Render(order); return; }
            catch (Exception renderError) { Log.LogError(renderError); }
        }
        Detach();
    }

    private void Detach()
    {
        controls?.Dispose();
        controls = null;
        screen = null;
        controller = null;
        if (order?.Committed != true) order = null;
    }

    public override bool Unload()
    {
        MenuLoop.Owner = null;
        hooks.UnpatchSelf();
        Detach();
        return true;
    }
}

public sealed class MenuLoop(IntPtr pointer) : MonoBehaviour(pointer)
{
    internal static Plugin Owner;
    private void LateUpdate() => Owner?.UpdateOrder();
}
