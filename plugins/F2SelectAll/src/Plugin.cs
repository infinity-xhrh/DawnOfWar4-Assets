using System;
using System.IO;
using System.Reflection;
using BepInEx;
using BepInEx.Unity.IL2CPP;
using HarmonyLib;
using KingArt.GameLib;
using KingArt.Input.InputModes;
using KingArt.Selection;
using KingArt.UI.DataBindingItems.InGameHud;
using KingArt.UI.DataBindingItems.InGameHud.Strategem;
using UnityEngine;
using UnityEngine.InputSystem;
using NativeIds = Il2CppSystem.Collections.Generic.List<int>;

namespace F2SelectAll;

[BepInPlugin(Id, "F2 Select All", "1.0.0")]
[BepInProcess("DawnOfWar4.exe")]
public sealed class Plugin : BasePlugin
{
    private const string Id = "local.dow4.f2selectall";
    private const string Build = "7153.120364.";
    private static readonly Roster roster = new();
    private static readonly Press key = new();
    private static Plugin instance = null!;
    private static bool enabled, trace;
    private static UnitSelectionInputMode? input;
    private static int seen = -4, checkAt = -1, errors;
    private static int expected;

    public override void Load()
    {
        instance = this;
        string version = Path.Combine(Paths.GameRootPath, "..", "version.txt");
        if (!File.Exists(version) || !File.ReadAllText(version).Trim().StartsWith(Build, StringComparison.Ordinal))
        {
            Log.LogWarning("Unsupported game build. No bindings changed.");
            return;
        }
        if (!Config.Bind("Hotkey", "Enabled", true,
            "Use unmodified F2 to select the local player's unit cards. Restart after changing.").Value) return;
        trace = Config.Bind("Hotkey", "Diagnostics", false,
            "Log the button route and selection counts for F2. No text input is recorded.").Value;
        var h = new Harmony(Id);
        try
        {
            // Install as one unit. A failed guard must never leave F2 running two commands.
            Patch(h, typeof(StratagemSkillViewModel), "OnHotKeyPressed", nameof(Skill), true);
            Patch(h, typeof(UnitSelectionInputMode), "Update", nameof(SelectionFrame), false);
            Patch(h, typeof(UnitSelectionInputMode), "Deactivate", nameof(Forget), true);
            Patch(h, typeof(UnitCardModuleViewModel), "Update", nameof(Cards), false);
            enabled = true;
            Log.LogInfo("F2 ready. Local unit cards only. Slot 2 remains clickable.");
        }
        catch (Exception e)
        {
            enabled = false;
            h.UnpatchSelf();
            Log.LogError("Hotkey disabled during setup. " + e);
        }
    }

    private static void Patch(Harmony h, Type type, string method, string callback, bool prefix)
    {
        MethodInfo target = AccessTools.Method(type, method) ?? throw new MissingMethodException(type.Name, method);
        var patch = new HarmonyMethod(typeof(Plugin), callback);
        if (prefix) h.Patch(target, prefix: patch);
        else h.Patch(target, postfix: patch);
    }

    private static void SelectionFrame(UnitSelectionInputMode __instance)
    {
        input = __instance;
        seen = Time.frameCount;
    }

    private static void Forget()
    {
        input = null;
        checkAt = -1;
        seen = -4;
        key.Reset();
        roster.Start(0);
    }

    private static bool Modified(Keyboard kb) => kb.shiftKey.isPressed || kb.ctrlKey.isPressed ||
        kb.altKey.isPressed || kb.leftMetaKey.isPressed || kb.rightMetaKey.isPressed;

    // Only the keyboard handler is hooked. Execute() and mouse activation are untouched.
    private static bool Skill(StratagemSkillViewModel __instance, bool __0, ref bool __result)
    {
        if (!enabled) return true;
        try
        {
            var kb = Keyboard.current;
            if (kb == null) return true;
            var f = kb.f2Key;
            if (!key.ConsumeSkill(__instance._inputAction, __0, f.wasPressedThisFrame, Modified(kb)))
                return true;
            __result = true;
            if (trace) instance.Log.LogInfo($"F2 consumed {__instance._inputAction} value={__0}.");
            return false;
        }
        catch (Exception ex) { Failure(ex); return true; }
    }

    private static void Cards(UnitCardModuleViewModel __instance)
    {
        if (!enabled) return;
        try
        {
            int now = Time.frameCount;
            if (checkAt >= 0 && now >= checkAt && IsMainBar(__instance))
            {
                checkAt = -1;
                var selection = __instance.SelectionManager;
                int match = 0;
                foreach (int id in roster.Ids) if (selection.IsSelected(id)) match++;
                instance.Log.LogInfo($"F2 check selected={selection.CurrentlySelectedEntities.Count}, matched={match}/{expected}.");
            }

            var kb = Keyboard.current;
            if (kb == null) return;
            var f = kb.f2Key;
            bool pressed = f.wasPressedThisFrame;
            if (!pressed)
            {
                key.Once(now, false, f.isPressed, false, false);
                return;
            }
            if (!IsMainBar(__instance) || !key.Once(now, true, f.isPressed, Modified(kb), Application.isFocused))
                return;
            Activate(__instance, now);
        }
        catch (Exception ex) { Failure(ex); }
    }

    private static bool IsMainBar(UnitCardModuleViewModel bar)
    {
        var hud = bar._inGameHudViewModel;
        return hud != null && hud.MainUnitCardModule?.Pointer == bar.Pointer;
    }

    private static void Activate(UnitCardModuleViewModel bar, int now)
    {
        var hud = bar._inGameHudViewModel;
        var game = bar.Game;
        var mode = input;
        var chat = hud.ChatModule;
        bool typing = chat != null && (chat.ChatBoxSelect || chat.ChatOpen);
        int slot = (int)bar._owningBattleSlot;
        var selection = bar.SelectionManager.TryCast<SelectionManager>();
        bool recent = mode != null && (uint)(now - seen) <= 1u;
        if (trace)
        {
            instance.Log.LogInfo($"F2 bar slot={slot}/{(int)game.LocalPlayerBattleSlotId} state={game.State}, " +
                $"visible={hud.WindowVisible}, bar={hud._isUnitBarEnabled}, registered={hud._inputRegistered}, " +
                $"pause={hud._pauseDialog}, chat={typing}, recent={recent}, mode={mode?.Active}, " +
                $"drag={mode?.Dragging}, layer={mode?.Layer?.Enabled}, allowAll={selection?.MayMultiSelectAll()}.");
        }
        if (slot <= 0 || game.LocalPlayerBattleSlotId != bar._owningBattleSlot ||
            (game.State != GameState.LocalPlaying && game.State != GameState.RemotePlaying) ||
            selection == null || selection._multiplayerMatchEnded || !hud._isUnitBarEnabled ||
            !hud.WindowVisible || !hud._inputRegistered || hud._pauseDialog || typing || !recent || mode == null ||
            !mode.Active || mode.Dragging || mode.Layer?.Enabled != true ||
            mode.SelectionManager.Pointer != selection.Pointer) return;
        Select(bar, selection, slot, now);
    }

    private static void Select(UnitCardModuleViewModel bar, SelectionManager manager, int slot, int now)
    {
        roster.Start(slot);
        var entities = bar.EntityService;
        var units = bar.UnitService;
        int cards = 0;
        void Read(UnitCardQuickSelectionViewModel? group)
        {
            var items = group?.Units;
            if (items == null) return;
            int size = items.Count;
            for (int i = 0; i < size; ++i)
            {
                var card = items[i]?.TryCast<UnitCardViewModel>();
                if (card == null) continue;
                cards++;
                int id = card.EntityId;
                if (!roster.Candidate(id, (int)card.BattleSlotId, card.IsTempLostControlEntity)) continue;
                if (!entities.DoesEntityStillExist(id) || !entities.IsSelectable(id) || !units.IsUnit(id)) continue;
                if (entities.GetBattleSlotId(id) != bar._owningBattleSlot) continue;
                bool canSelect = manager.CanBeSelected(id, out bool relation, out var owner);
                bool lost = units.IsUncontrollable(id), reserve = units.IsInReserve(id);
                if (trace) instance.Log.LogInfo($"F2 candidate owner={(int)owner}, selectable={canSelect}, relation={relation}, lost={lost}, reserve={reserve}.");
                roster.Accept(id, (int)owner, canSelect, lost, reserve);
            }
        }
        // UnitGroups usually contains the ungrouped view as its last entry.
        // Preserve the displayed order, including a numbered group on the left.
        var groups = bar.UnitGroups;
        var ungrouped = bar.UnitUnGroups;
        int count = groups?.Count ?? 0;
        bool included = false;
        for (int i = 0; i < count; ++i)
        {
            var group = groups![i];
            if (group == null) continue;
            included |= group.Pointer == ungrouped?.Pointer;
            Read(group);
        }
        if (!included) Read(ungrouped);

        if (trace) instance.Log.LogInfo($"F2 cards={cards}, groups={count}, eligible={roster.Ids.Count}.");
        if (roster.Ids.Count == 0) return;
        var ids = new NativeIds();
        foreach (int id in roster.Ids) ids.Add(id);
        manager.ReplaceSelectionInDisplayOrder(ids, bar._owningBattleSlot);
        if (trace)
        {
            expected = roster.Ids.Count;
            checkAt = now + 10;
        }
    }

    private static void Failure(Exception e)
    {
        if (++errors <= 3) instance.Log.LogWarning(e);
        if (errors >= 3)
        {
            enabled = false;
            Forget();
            instance.Log.LogWarning("F2 disabled for this session. Original shortcuts restored.");
        }
    }
}
