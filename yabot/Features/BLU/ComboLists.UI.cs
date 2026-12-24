using YABOT.Helpers;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Game.ClientState.Objects.Types;
using Dalamud.Interface;
using Dalamud.Interface.Colors;
using Dalamud.Interface.Components;
using ECommons.DalamudServices;
using ECommons.ImGuiMethods;
using ActionManager = FFXIVClientStructs.FFXIV.Client.Game.ActionManager;
using Lumina.Excel.Sheets;

namespace YABOT.Features.BLU
{
    public unsafe partial class ComboLists
    {
        private static readonly string[] KindLabels = { "My buff", "Target debuff", "My MP", "Target distance", "Charges", "Target", "Spell" };
        private static readonly string[] StatusCompareLabels = { "missing or under", "up for more than" };
        private static readonly string[] ValueCompareLabels = { "at or below", "above" };
        private static readonly string[] TypeLabels = { "Priority", "Sequence" };
        private static readonly string[] RoleNames = { "None", "Tank", "DPS", "Healer" };
        private static readonly string[] RoleLabels = { "None", "Tank: Mighty Guard up", "DPS: DPS mimicry up", "Healer: healer mimicry up" };
        private static readonly string[] BossCompareLabels = { "is a boss", "is not a boss" };
        private static readonly string[] SpellCompareLabels = { "is ready", "is on cooldown" };

        private static (uint Id, string Name)[]? _bluSpells, _entrySpells, _statuses;

        // a list hangs off a spell of the Blue Magic spellbook
        private static (uint Id, string Name)[] BluSpells => _bluSpells ??= Svc.Data.GetExcelSheet<AozAction>()
            .Where(a => a.Action.RowId != 0)
            .Select(a => (a.Action.RowId, a.Action.Value.Name.ToString()))
            .OrderBy(a => a.Item2)
            .ToArray();

        // its entries can also be the caster role actions (Lucid Dreaming, Swiftcast...)
        private static (uint Id, string Name)[] EntrySpells => _entrySpells ??= Svc.Data.GetExcelSheet<Lumina.Excel.Sheets.Action>()
            .Where(a => a.IsRoleAction && a.ClassJobCategory.ValueNullable?.BLU == true)
            .Select(a => (a.RowId, a.Name.ToString()))
            .Concat(BluSpells)
            .ToArray();

        // several statuses share a name (boss and player versions), the id tells them apart
        private static (uint Id, string Name)[] Statuses => _statuses ??= Svc.Data.GetExcelSheet<Status>()
            .Where(s => !s.Name.IsEmpty)
            .Select(s => (s.RowId, StatusLabel(s)))
            .ToArray();

        private static string StatusLabel(Status s) => $"{s.Name} ({s.RowId})";

        private static string ActionName(uint id) => id == 0 ? "" : ActionRow(id).Name.ToString();

        // frame-high game icon in front of what follows. status icons aren't square, keep their ratio
        private static void Icon(uint iconId)
        {
            if (ImGuiHelper.Icon(iconId, ImGui.GetFrameHeight())) ImGui.SameLine();
        }

        // a spell left out of the active set can't be cast: the list skips it without a word, and a base
        // spell in that case does nothing at all. only known while on BLU
        private static void UnslottedMark(uint action)
        {
            try
            {
                if (Svc.Objects.LocalPlayer?.ClassJob.RowId != BlueMage || Slotted(action)) return;
            }
            catch (Exception e)
            {
                Svc.Log.Error(e, "[Combo Lists] active spell lookup failed");
                return;
            }

            ImGui.SameLine();
            ImGui.TextColored(ImGuiColors.DalamudRed, "not in your active spells");
        }

        // deleting takes ctrl, so a stray click doesn't throw a list away
        private static bool DeleteButton(string id, FontAwesomeIcon icon, string what)
        {
            ImGui.BeginDisabled(!ImGui.GetIO().KeyCtrl);
            var clicked = ImGuiComponents.IconButton(id, icon);
            ImGui.EndDisabled();
            if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled)) ImGui.SetTooltip($"Ctrl+click to delete this {what}");
            return clicked;
        }

        // only one combo is open at a time, so they share the search box text
        private string _filter = string.Empty;

        protected override DrawConfigDelegate DrawConfigTree => (ref bool hasChanged) =>
        {
            if (PluginMods.WrathComboInterop.TryGetWrath(out _))
                ImGui.TextColored(ImGuiColors.DalamudYellow,
                    "WrathCombo is installed: with this feature on, its Blue Mage combos are disabled, and its auto-rotation is off while you are a Blue Mage.");
            hasChanged |= PresetButton(TankIcon, "Create default tank Goblin Punch list", GoblinPunch, Role.Tank, DefaultTankGoblinPunch);
            hasChanged |= PresetButton(DpsIcon, "Create default DPS Sonic Boom list", SonicBoom, Role.Dps, DefaultDpsSonicBoom);
            hasChanged |= PresetButton(DpsIcon, "Create default DPS Winged Reprobation opener", WingedReprobation, Role.Dps, DefaultOpenerWingedReprobation);
            hasChanged |= PresetButton(DpsIcon, "Create default DPS Mortal Flame opener", MortalFlame, Role.Dps, DefaultOpenerMortalFlame);
            // no role, so the spell's own icon
            hasChanged |= PresetButton(ActionRow(FinalSting).Icon, "Create default Final Sting sequence", FinalSting, Role.None, DefaultFinalSting);

            int? removeList = null;
            for (var i = 0; i < Config.Lists.Count; i++)
            {
                var list = Config.Lists[i];
                ImGui.PushID(i);
                if (ImGui.TreeNode($"{ActionName(list.Trigger)}{(list.Roles.Count == 0 ? "" : $" ({RolesText(list)})")}###list"))
                {
                    if (list.Sequence)
                    {
                        ImGui.TextDisabled($"Each press of {ActionName(list.Trigger)} casts the next spell below, once the previous one has gone out.");
                        ImGui.TextDisabled("A spell that is on cooldown, not active or with a condition not met is skipped.");
                    }
                    else
                    {
                        ImGui.TextDisabled($"Pressing {ActionName(list.Trigger)} casts the first spell below that is ready, in range and has all its conditions met.");
                        var fallback = !list.NoFallback;
                        if (ImGui.Checkbox($"When none is, cast {ActionName(list.Trigger)}", ref fallback))
                        {
                            list.NoFallback = !fallback;
                            hasChanged = true;
                        }
                        if (ImGui.IsItemHovered()) ImGui.SetTooltip("Unticked, the press does nothing when no spell of the list can go out.");
                    }

                    hasChanged |= DrawEntries(list);

                    ImGui.Separator();
                    if (Picker("##addEntry", "Add a spell...", 200, EntrySpells, out var added))
                    {
                        list.Entries.Add(NewEntry(added));
                        hasChanged = true;
                    }

                    if (ImGui.Checkbox("Enabled", ref list.Enabled)) hasChanged = true;
                    ImGui.SameLine();
                    var type = list.Sequence ? 1 : 0;
                    ImGui.SetNextItemWidth(100);
                    if (ImGui.Combo("##type", ref type, TypeLabels, TypeLabels.Length))
                    {
                        list.Sequence = type == 1;
                        hasChanged = true;
                    }
                    ImGui.SameLine();
                    ImGui.SetNextItemWidth(190);
                    if (ImGui.BeginCombo("Roles", RolesText(list)))
                    {
                        // one list per spell and role: what the spell's other lists hold can't be picked,
                        // and that goes for "no role" too
                        var noneHeld = Taken(list.Trigger, Role.None, list);
                        if (ImGui.Selectable(RoleLabels[0], list.Roles.Count == 0, noneHeld ? ImGuiSelectableFlags.Disabled : ImGuiSelectableFlags.None))
                        {
                            list.Roles.Clear();
                            hasChanged = true;
                        }

                        for (var r = 1; r < RoleLabels.Length; r++)
                        {
                            var role = (Role)r;
                            var has = list.Roles.Contains(role);
                            // unticking the last one leaves the list without a role
                            var blocked = has ? noneHeld && list.Roles.Count == 1 : Taken(list.Trigger, role, list);
                            var flags = ImGuiSelectableFlags.DontClosePopups | (blocked ? ImGuiSelectableFlags.Disabled : ImGuiSelectableFlags.None);
                            if (!ImGui.Selectable(RoleLabels[r], has, flags)) continue;

                            if (has) list.Roles.Remove(role);
                            else list.Roles.Add(role);
                            list.Roles.Sort();
                            hasChanged = true;
                        }
                        ImGui.EndCombo();
                    }
                    if (ImGui.IsItemHovered()) ImGui.SetTooltip("The list only runs while you have the status of one of its roles.\nWithout it, the spell is cast as usual.");
                    ImGui.SameLine();
                    if (ImGui.Checkbox("Avoid reflects", ref list.AvoidReflect)) hasChanged = true;
                    if (ImGui.IsItemHovered()) ImGui.SetTooltip("Spells the target would reflect are not cast: magic spells into a magic reflect,\nphysical ones into a physical counter, and so on.");
                    ImGui.SameLine();
                    if (list.Sequence)
                    {
                        if (ImGui.Checkbox("Reserve spells", ref list.Reserve)) hasChanged = true;
                        if (ImGui.IsItemHovered()) ImGui.SetTooltip("In a duty for 8 players or more, priority lists don't cast an ability of this list\nwhen it wouldn't be back in time for the next run of the sequence.");
                        ImGui.SameLine();
                    }
                    if (DeleteButton("##rmList", FontAwesomeIcon.TrashAlt, "list")) removeList = i;
                    ImGui.SameLine();
                    Icon(ActionRow(list.Trigger).Icon);
                    if (Picker("Base spell", ActionName(list.Trigger), 200, FreeSpells(list), out var moved))
                    {
                        list.Trigger = moved;
                        hasChanged = true;
                    }
                    UnslottedMark(list.Trigger);
                    ImGui.TreePop();
                }
                ImGui.PopID();
            }

            if (removeList.HasValue)
            {
                Config.Lists.RemoveAt(removeList.Value);
                hasChanged = true;
            }

            if (Picker("##addList", "New list on spell...", 200, FreeSpells(null), out var trigger))
            {
                Config.Lists.Add(new ComboList { Trigger = trigger });
                hasChanged = true;
            }
        };

        // role icons of the duty finder
        private const uint TankIcon = 62581, DpsIcon = 62584;

        // adds a ready-made list, with the role icon inside the button. one list per spell and role:
        // nothing to create while its spell already carries one for that role
        private bool PresetButton(uint iconId, string label, uint trigger, Role role, Func<ComboList> preset)
        {
            var taken = Taken(trigger, role);

            var height = ImGui.GetFrameHeight();
            var pos = ImGui.GetCursorScreenPos() + new Vector2(ImGui.GetStyle().FramePadding.X, 0);
            // the leading spaces leave room for the icon
            var room = new string(' ', (int)MathF.Ceiling(height / ImGui.CalcTextSize(" ").X) + 1);

            ImGui.BeginDisabled(taken);
            var clicked = ImGui.Button(room + label);
            ImGui.EndDisabled();
            if (taken && ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled))
                ImGui.SetTooltip($"{ActionName(trigger)} already has a {RoleNames[(int)role]} list");

            if (ThreadLoadImageHandler.TryGetIconTextureWrap(iconId, false, out var tex) && tex != null)
                ImGui.GetWindowDrawList().AddImage(tex.Handle, pos, pos + new Vector2(height, height));

            if (clicked) Config.Lists.Add(preset());
            return clicked;
        }

        private static string RolesText(ComboList list) =>
            list.Roles.Count == 0 ? RoleNames[0] : string.Join(", ", list.Roles.Select(r => RoleNames[(int)r]));

        // whether a list of that spell, other than the one given, holds the role. None is "no role at all"
        private bool Taken(uint trigger, Role role, ComboList? except = null) =>
            Config.Lists.Any(l => l != except && l.Trigger == trigger && (role == Role.None ? l.Roles.Count == 0 : l.Roles.Contains(role)));

        // one list per spell and role: the spells the list could move to with the roles it has.
        // null is a new list, which starts without a role
        private IEnumerable<(uint Id, string Name)> FreeSpells(ComboList? list) =>
            BluSpells.Where(s => list == null || list.Roles.Count == 0
                ? !Taken(s.Id, Role.None, list)
                : !list.Roles.Any(r => Taken(s.Id, r, list)));

        private bool DrawEntries(ComboList list)
        {
            var changed = false;
            (int From, int To)? move = null;
            int? remove = null;
            // one payload type per list, so a spell can't be dropped into another list
            var payload = $"yabotPrio{list.Trigger}";

            for (var i = 0; i < list.Entries.Count; i++)
            {
                var entry = list.Entries[i];
                if (i > 0) ImGui.Separator();
                ImGui.PushID(i);
                // the group is the drop target: entries have different heights with their conditions
                ImGui.BeginGroup();

                ImGuiComponents.IconButton("##drag", FontAwesomeIcon.ArrowsUpDownLeftRight);
                if (ImGui.IsItemHovered()) ImGui.SetMouseCursor(ImGuiMouseCursor.ResizeAll);
                if (ImGui.BeginDragDropSource())
                {
                    ImGuiDragDrop.SetDragDropPayload(payload, i);
                    ImGui.TextUnformatted(ActionName(entry.Action));
                    ImGui.EndDragDropSource();
                }
                ImGui.SameLine();
                if (DeleteButton("##rm", FontAwesomeIcon.TrashAlt, "spell")) remove = i;
                ImGui.SameLine();
                Icon(ActionRow(entry.Action).Icon);
                ImGui.AlignTextToFramePadding();
                ImGui.TextUnformatted($"{i + 1}. {ActionName(entry.Action)}");
                UnslottedMark(entry.Action);
                ImGui.SameLine();
                if (ImGui.SmallButton("+ condition"))
                {
                    entry.Conditions.Add(new Condition { Kind = ConditionKind.TargetStatus });
                    changed = true;
                }

                ImGui.Indent();
                changed |= DrawConditions(entry);
                ImGui.Unindent();

                ImGui.EndGroup();
                if (ImGui.BeginDragDropTarget())
                {
                    if (ImGuiDragDrop.AcceptDragDropPayload<int>(payload, out var dragged)) move = (dragged, i);
                    ImGui.EndDragDropTarget();
                }

                ImGui.PopID();
            }

            if (move is var (from, to) && from != to)
            {
                var entry = list.Entries[from];
                list.Entries.RemoveAt(from);
                list.Entries.Insert(to, entry);
                changed = true;
            }
            if (remove.HasValue)
            {
                list.Entries.RemoveAt(remove.Value);
                changed = true;
            }
            return changed;
        }

        private bool DrawConditions(Entry entry)
        {
            var changed = false;
            int? remove = null;

            for (var i = 0; i < entry.Conditions.Count; i++)
            {
                var c = entry.Conditions[i];
                ImGui.PushID(i);

                var kind = (int)c.Kind;
                ImGui.SetNextItemWidth(120);
                if (ImGui.Combo("##kind", ref kind, KindLabels, KindLabels.Length))
                {
                    c.Kind = (ConditionKind)kind;
                    changed = true;
                }

                var isStatus = c.Kind is ConditionKind.MyStatus or ConditionKind.TargetStatus;
                if (isStatus)
                {
                    ImGui.SameLine();
                    if (c.Status != 0) Icon(Svc.Data.GetExcelSheet<Status>().GetRow(c.Status).Icon);
                    var preview = c.Status == 0 ? "Pick a status..." : StatusLabel(Svc.Data.GetExcelSheet<Status>().GetRow(c.Status));
                    if (Picker("##status", preview, 220, StatusChoices(c.Kind), out var status))
                    {
                        c.Status = status;
                        changed = true;
                    }
                }

                var isSpell = c.Kind == ConditionKind.SpellReady;
                if (isSpell)
                {
                    ImGui.SameLine();
                    if (c.Action != 0) Icon(ActionRow(c.Action).Icon);
                    if (Picker("##spell", c.Action == 0 ? "Pick a spell..." : ActionName(c.Action), 200, EntrySpells, out var spell))
                    {
                        c.Action = spell;
                        changed = true;
                    }
                }

                var isCharges = c.Kind == ConditionKind.Charges;
                // these two are a plain yes or no, without a number
                var isBoss = c.Kind == ConditionKind.TargetIsBoss || isSpell;
                if (!isCharges)
                {
                    ImGui.SameLine();
                    var above = c.Above ? 1 : 0;
                    var labels = isStatus ? StatusCompareLabels : isSpell ? SpellCompareLabels : isBoss ? BossCompareLabels : ValueCompareLabels;
                    ImGui.SetNextItemWidth(150);
                    if (ImGui.Combo("##compare", ref above, labels, labels.Length))
                    {
                        c.Above = above == 1;
                        changed = true;
                    }
                }

                if (!isBoss)
                {
                    ImGui.SameLine();
                    ImGui.SetNextItemWidth(70);
                }
                if (!isBoss && ImGui.InputFloat(isStatus ? "s" : c.Kind == ConditionKind.Mp ? "%" : isCharges ? "or more to start, then all of them" : "y", ref c.Value, 0, 0, "%.0f"))
                {
                    c.Value = MathF.Max(c.Value, 0);
                    changed = true;
                }

                if (isStatus)
                {
                    ImGui.SameLine();
                    var shared = c.Status == MortalFlameStatus;
                    if (shared) c.Mine = false;
                    ImGui.BeginDisabled(shared);
                    if (ImGui.Checkbox("mine only", ref c.Mine)) changed = true;
                    ImGui.EndDisabled();
                    if (shared && ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled))
                        ImGui.SetTooltip("A target only ever has one Mortal Flame, whoever cast it");
                }

                ImGui.SameLine();
                if (DeleteButton("##rm", FontAwesomeIcon.Times, "condition")) remove = i;

                ImGui.PopID();
            }

            if (remove.HasValue)
            {
                entry.Conditions.RemoveAt(remove.Value);
                changed = true;
            }
            return changed;
        }

        // what is on you or your target right now comes first, so a status can be picked by looking at it
        private static IEnumerable<(uint Id, string Name)> StatusChoices(ConditionKind kind)
        {
            var chara = kind == ConditionKind.MyStatus ? Svc.Objects.LocalPlayer : Svc.Targets.Target as IBattleChara;
            var current = chara?.StatusList
                .Where(s => s.StatusId != 0)
                .Select(s => (s.StatusId, StatusLabel(s.GameData.Value))) ?? [];
            return current.Concat(Statuses).DistinctBy(s => s.Item1);
        }

        // combo with a search box. true when a row was picked
        private bool Picker(string id, string preview, float width, IEnumerable<(uint Id, string Name)> rows, out uint picked)
        {
            picked = 0;
            ImGui.SetNextItemWidth(width);
            if (!ImGuiHelper.BeginSearchCombo(id, preview, ref _filter)) return false;

            // the status sheet has thousands of rows, a search narrows it down
            var done = false;
            foreach (var (rowId, name) in rows.Where(r => ImGuiHelper.Matches(r.Name, _filter)).Take(200))
            {
                if (!ImGui.Selectable($"{name}##{rowId}")) continue;
                picked = rowId;
                done = true;
            }

            ImGui.EndCombo();
            return done;
        }
    }
}
