using System;
using System.Collections.Generic;
using System.Linq;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using Dalamud.Interface.Components;
using ECommons.DalamudServices;
using ECommons.UIHelpers.AddonMasterImplementations;
using FFXIVClientStructs.FFXIV.Client.UI.Agent;
using Lumina.Excel.Sheets;
using YABOT.FeaturesSetup;
using YABOT.Helpers;
using static ECommons.GenericHelpers;

namespace YABOT.Features.Other;

// a preset is a raw copy of the agent's StoredRecruitmentInfo, which is what
// the Recruitment Criteria window is filled from when it opens, so applying one is: write it back, open the
// window, click Recruit Members. approach taken from Krepyn/PartyFinderPresets and Marobotic/PfPresets
public unsafe class PartyFinderPresets : BaseFeature
{
    public override string Name => "Party Finder Presets";
    public override string Description =>
        "Saves the current Party Finder recruitment settings as named presets. Applying one starts recruiting with it.";
    public override FeatureType FeatureType => FeatureType.Other;

    public class Preset
    {
        public byte[] Data = [];
        public ushort AvgItemLv;
        public byte AvgItemLvEnabled;
        public byte GroupTypeTab;
    }

    public class Configs : FeatureConfig
    {
        public Dictionary<string, Preset> Presets = new();
    }

    public Configs Config { get; private set; } = null!;

    // the windows report ready a little before their buttons react to a click (seen with Party Finder already open)
    private const int StepDelayMs = 250;

    private string _newName = string.Empty;
    // timeouts are silent in the feature task manager, so each step leaves what it is waiting on here
    private string _status = string.Empty;

    public override void Enable()
    {
        Config = LoadConfig<Configs>() ?? new Configs();
        base.Enable();
    }

    public override void Disable()
    {
        SaveConfig(Config);
        base.Disable();
    }

    private void Apply(string name, Preset preset)
    {
        // the struct is copied raw, so a preset saved before a patch resized it would write garbage
        if (preset.Data.Length != sizeof(AgentLookingForGroup.RecruitmentSub))
        {
            Svc.Chat.PrintError($"[YABOT] Party Finder preset \"{name}\" was saved on another game version, save it again.");
            return;
        }

        TaskManager.Abort();
        // online status 26 is "Recruiting Party Members". ConditionFlag.UsingPartyFinder is NOT a substitute,
        // it is set whenever the Party Finder window is open
        var recruiting = Svc.Objects.LocalPlayer?.OnlineStatus.RowId == 26;
        // an already open criteria window keeps its own widget state, it has to be reopened to pick up the preset
        TaskManager.EnqueueWithTimeout(() =>
        {
            _status = $"{name}: could not close the open Recruitment Criteria window";
            if (!TryGetAddonMaster<AddonMaster.LookingForGroupCondition>(out var m)) return true;
            if (m.IsAddonReady) m.Cancel();
            return false;
        }, 3000, "close criteria");
        TaskManager.EnqueueDelay(StepDelayMs);
        TaskManager.Enqueue(() =>
        {
            var agent = AgentLookingForGroup.Instance();
            Write(agent, preset);
            // Recruit Members only exists on the Data Center tab
            agent->SearchAreaTab = 0;
            _status = $"{name}: could not open Party Finder";
            // with a listing up, the Party Finder button did not get to the listing details (seen 2026-12-10),
            // so open them directly, same as RecruitmentRefresher
            if (recruiting) agent->OpenListingByContentId(Svc.PlayerState.ContentId);
            // Recruit Members on a Party Finder window that was already open does nothing when clicked from here
            // (seen 2026-12-10, cause unknown), on a freshly opened one it works, so reopen it
            else if (TryGetAddonMaster<AddonMaster.LookingForGroup>(out _)) agent->Hide();
        }, "write + open party finder");
        TaskManager.EnqueueWithTimeout(() =>
        {
            if (recruiting) return true;
            if (TryGetAddonMaster<AddonMaster.LookingForGroup>(out _)) return false;
            AgentLookingForGroup.Instance()->Show();
            return true;
        }, 3000, "reopen party finder");
        TaskManager.EnqueueDelay(StepDelayMs);
        TaskManager.EnqueueWithTimeout(() =>
            recruiting
            || (TryGetAddonMaster<AddonMaster.LookingForGroup>(out var m) && m.IsAddonReady && m.RecruitMembersOrDetails()), 5000, "open criteria");
        TaskManager.EnqueueDelay(StepDelayMs);
        // with a listing already up the same button opens the listing details instead, and Edit leads to the criteria
        TaskManager.EnqueueWithTimeout(() =>
        {
            _status = $"{name}: Recruitment Criteria did not open";
            if (TryGetAddonMaster<AddonMaster.LookingForGroupCondition>(out _)) return true;
            if (!TryGetAddonMaster<AddonMaster.LookingForGroupDetail>(out var d) || !d.IsAddonReady) return false;
            Write(AgentLookingForGroup.Instance(), preset);
            return d.JoinEdit();
        }, 5000, "edit listing");
        TaskManager.EnqueueDelay(StepDelayMs);
        TaskManager.EnqueueWithTimeout(() =>
        {
            _status = $"{name}: Recruit Members could not be clicked";
            if (!TryGetAddonMaster<AddonMaster.LookingForGroupCondition>(out var m) || !m.IsAddonReady) return false;
            // written again on the click frame: the duty id is read from the agent on submit, not from the dropdown
            Write(AgentLookingForGroup.Instance(), preset);
            return m.Recruit();
        }, 5000, "recruit");
        // "You cannot carry out the selected objective with this party composition. Proceed anyway?" (Addon 2297),
        // raised e.g. with a crafter in the party. no dialog is the normal case, so the timeout does not abort
        TaskManager.EnqueueWithTimeout(() =>
        {
            if (!TryGetAddonMaster<AddonMaster.SelectYesno>(out var m) || !m.IsAddonReady) return false;
            var expected = Svc.Data.GetExcelSheet<Addon>().GetRow(2297).Text.ExtractText();
            if (Squash(m.Text) != Squash(expected)) return false;
            m.Yes();
            return true;
        }, 1500, "confirm composition", abortOnTimeout: false);
        TaskManager.Enqueue(() => { _status = $"{name}: applied"; });
    }

    // the dialog wraps the prompt with its own line breaks
    private static string Squash(string text) => string.Concat(text.Where(c => !char.IsWhiteSpace(c)));

    private static Preset Capture()
    {
        var agent = AgentLookingForGroup.Instance();
        return new Preset
        {
            Data = new Span<byte>(&agent->StoredRecruitmentInfo, sizeof(AgentLookingForGroup.RecruitmentSub)).ToArray(),
            AvgItemLv = agent->AvgItemLv,
            AvgItemLvEnabled = agent->AvgItemLvEnabled,
            GroupTypeTab = agent->GroupTypeTab,
        };
    }

    // ponytail: slot flags are restored as saved, so a preset saved with members in the party puts their
    // slots back as they were. save presets while solo, add slot shifting if that ever matters
    private static void Write(AgentLookingForGroup* agent, Preset preset)
    {
        var info = &agent->StoredRecruitmentInfo;
        // the members are whoever is in the party right now, not whoever was there when the preset was saved
        var members = info->MemberContentIds.ToArray();
        preset.Data.CopyTo(new Span<byte>(info, sizeof(AgentLookingForGroup.RecruitmentSub)));
        members.CopyTo(info->MemberContentIds);
        agent->AvgItemLv = preset.AvgItemLv;
        agent->AvgItemLvEnabled = preset.AvgItemLvEnabled;
        agent->GroupTypeTab = preset.GroupTypeTab;
    }

    protected override DrawConfigDelegate DrawConfigTree => (ref bool hasChanged) =>
    {
        ImGui.TextDisabled("Saves the criteria of your last listing: recruit once in Party Finder, then save. Save while solo.");

        string? toRemove = null, toApply = null;
        foreach (var name in Config.Presets.Keys)
        {
            if (ImGuiComponents.IconButton($"##ypf_rm_{name}", FontAwesomeIcon.TrashAlt)) toRemove = name;
            if (ImGui.IsItemHovered()) ImGui.SetTooltip("Remove");
            ImGui.SameLine();
            if (ImGui.Button($"Apply##ypf_{name}")) toApply = name;
            ImGui.SameLine();
            ImGui.TextUnformatted(name);
        }
        if (toApply != null) Apply(toApply, Config.Presets[toApply]);
        if (_status.Length > 0) ImGui.TextDisabled(_status);
        if (toRemove != null)
        {
            Config.Presets.Remove(toRemove);
            hasChanged = true;
        }

        ImGui.SetNextItemWidth(200);
        ImGui.InputTextWithHint("##ypf_new", "Preset name", ref _newName, 32);
        ImGui.SameLine();
        var trimmed = _newName.Trim();
        ImGui.BeginDisabled(trimmed.Length == 0);
        if (ImGui.Button(Config.Presets.ContainsKey(trimmed) ? "Overwrite with current" : "Save current"))
        {
            try
            {
                Config.Presets[trimmed] = Capture();
                _newName = string.Empty;
                hasChanged = true;
            }
            catch (Exception ex)
            {
                Svc.Log.Error(ex, $"[{Name}] capture failed");
            }
        }
        ImGui.EndDisabled();
    };
}
