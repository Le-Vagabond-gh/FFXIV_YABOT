using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Dalamud.Game.ClientState.Objects.Types;
using Dalamud.Plugin.Services;
using ECommons.DalamudServices;
using ECommons.Hooks;
using ECommons.Hooks.ActionEffectTypes;
using FFXIVClientStructs.FFXIV.Client.Game;
using YABOT.Features.PluginMods;
using YABOT.FeaturesSetup;
using YABOT.Helpers;
using GameObject = FFXIVClientStructs.FFXIV.Client.Game.Object.GameObject;

namespace YABOT.Features.BLU
{
    // one press of a list's spell = the top entry of that list that can go out, WrathCombo style,
    // or the next entry of the list for a sequence list.
    // the config UI is in ComboLists.UI.cs
    public unsafe partial class ComboLists : BaseFeature
    {
        private const uint BlueMage = 36;

        // what a hotbar press carries when the game is left to find the target
        private const ulong NoTarget = 0xE000_0000;

        public override string Name => "Combo Lists";

        public override string Description =>
            "Attach a list of spells to a Blue Mage spell, so one button plays a rotation or an opener. A priority list casts, on each press, " +
            "the first of its spells that is ready and has its conditions met, and the spell itself when none is. A sequence list casts its spells in order, one per press.";

        public override FeatureType FeatureType => FeatureType.BLU;

        public enum ConditionKind { MyStatus, TargetStatus, Mp, TargetDistance, Charges, TargetIsBoss, SpellReady }

        public class Condition
        {
            public ConditionKind Kind;
            public uint Status;
            // SpellReady: the other spell that is looked at
            public uint Action;
            // false: missing, or with Value seconds or less left (MP %, distance: at or below Value)
            // true: up with more than Value seconds left (MP, distance: above Value)
            // Charges has no direction: Value charges or more to start, then until they run out
            // TargetIsBoss has no Value: false is a boss, true is not
            // SpellReady has no Value: false is Action ready, true is Action on cooldown
            public bool Above;
            public float Value;
            // only statuses applied by you count
            public bool Mine;
        }

        public class Entry
        {
            public uint Action;
            public List<Condition> Conditions = new();
        }

        // what you are set up as: Mighty Guard for a tank, Aetheric Mimicry's buff for the other two
        public enum Role { None, Tank, Dps, Healer }

        private static readonly uint[] RoleStatus = { 0, 1719, 2125, 2126 };

        public class ComboList
        {
            public uint Trigger;
            public bool Enabled = true;
            // false: each press casts the first entry that can go out
            // true: each press casts the next entry, in order
            public bool Sequence;
            // priority lists: true leaves the press without effect when no entry can go out, instead of
            // casting the base spell. for a list that recasts its own base spell until a status shows up
            public bool NoFallback;
            // the list only runs with the status of one of these roles up, and always when there is none.
            // without it the press is a normal one
            public List<Role> Roles = new();
            // spells the target would reflect are left out, see ComboLists.Reflect.cs
            public bool AvoidReflect;
            // sequence only: in a duty for 8 or more, priority lists leave its spells alone, see ComboLists.Reserve.cs
            public bool Reserve;

            // 42.27 saved a single role here: still read, moved into Roles on load, never written back
            public Role Role;
            public bool ShouldSerializeRole() => false;
            public List<Entry> Entries = new();
        }

        public class Configs : FeatureConfig
        {
            public List<ComboList> Lists = new();
        }

        public Configs Config { get; private set; } = null!;

        // when each action was last accepted by the game. a status shows up well after the press
        // (queue + cast + server delay), without this the next press picks the same action again
        private readonly Dictionary<uint, DateTime> _used = new();

        // Surpanakha's Fury lasts 3s, the next charge has to go out within that
        private const double ChainSeconds = 3;

        // a press stays armed this long, same as the game's own queue window
        private const double ArmedSeconds = 0.5;
        private ComboList? _armed;
        private DateTime _armedUntil;

        // where a sequence list is at. the step only moves on once the game reports the spell as cast:
        // an interrupted cast, or one the server refused, is tried again on the next press
        private ComboList? _sequence;
        private int _step;
        private uint _pending;
        private DateTime _pendingUntil;
        private DateTime _progress;

        // a sequence left alone this long starts over. same once it's finished, so mashing through the
        // end of an opener doesn't start the next one
        private const double SequenceResetSeconds = 15;

        // a step that won't be ready within this is skipped. longer than a GCD, so a spell that is only
        // waiting for the GCD is waited for
        private const float SkipCooldownSeconds = 3;

        // set while we cast, so our own UseAction on a list's spell isn't taken for a new press
        private bool _firing;

        public override void Enable()
        {
            Config = LoadConfig<Configs>() ?? new Configs();
            foreach (var list in Config.Lists.Where(l => l.Role != Role.None))
            {
                if (!list.Roles.Contains(list.Role)) list.Roles.Add(list.Role);
                list.Role = Role.None;
            }
            UseActionHook.Subscribe(OnUseAction);
            Svc.Framework.Update += OnUpdate;
            ActionEffect.ActionEffectEvent += OnActionEffect;
            WatchWrath();
            base.Enable();
        }

        public override void Disable()
        {
            SaveConfig(Config);
            UseActionHook.Unsubscribe(OnUseAction);
            Svc.Framework.Update -= OnUpdate;
            ActionEffect.ActionEffectEvent -= OnActionEffect;
            UnwatchWrath();
            _armed = null;
            _sequence = null;
            _pending = 0;
            base.Disable();
        }

        private bool OnUseAction(ActionManager* am, ActionType type, uint id, ulong target, ActionManager.UseActionMode mode)
        {
            // macro lines (/ac, /blueaction) are left to the game: a list only takes over button presses
            if (_firing || mode == ActionManager.UseActionMode.Macro || type != ActionType.Action || Svc.Objects.LocalPlayer?.ClassJob.RowId != BlueMage)
                return false;

            // a spell can carry one list per role: the one for the role you are in goes before the one without a role
            var list = Config.Lists.Where(l => l.Enabled && l.Trigger == id && RoleUp(l)).MaxBy(l => l.Roles.Count > 0);
            if (list == null) return false;

            // Phantom Flurry is a channel and any cast ends it: the press is dropped, moving is the way out.
            // its status only shows up once the server answers, the second after the cast is covered by its time of use
            if (UsedWithin(PhantomFlurry, 1) || Remaining(Svc.Objects.LocalPlayer, PhantomFlurryStatus, null) > 0) return true;

            _armed = list;
            _armedUntil = DateTime.UtcNow.AddSeconds(ArmedSeconds);
            return true;
        }

        private const uint PhantomFlurryStatus = 2502;

        private static bool RoleUp(ComboList list) =>
            list.Roles.Count == 0
            || (Svc.Objects.LocalPlayer is { } me && list.Roles.Any(role => Remaining(me, RoleStatus[(int)role], null) > 0));

        // an edited list makes the step index and a held press stale
        protected override void ConfigChanged()
        {
            base.ConfigChanged();
            _armed = null;
            _sequence = null;
            _pending = 0;
        }

        // the press is held here and not in the game's queue: the pick is made when it can go out,
        // on what is ready and up at that time, not at the time of the press
        private void OnUpdate(IFramework framework)
        {
            KeepWrathOff();
            if (_armed == null || DateTime.UtcNow > _armedUntil) return;
            try
            {
                var me = Svc.Objects.LocalPlayer;
                if (me == null) return;

                var am = ActionManager.Instance();
                if (am->AnimationLock > 0) return;

                if ((_armed.Sequence ? PickStep(me, _armed) : Pick(me, _armed)) is not var (action, targetId)) return;

                // handed to the game once, whatever it answers: retrying every frame would repeat its error
                if (targetId == NoTarget)
                {
                    _armed = null;
                    Cast(action, targetId);
                    return;
                }

                // a spell placed on the ground goes on the target's spot, without the placement circle
                // same target as the one the pick was made on
                var area = ActionRow(action).TargetArea;
                Vector3? spot = area ? (Svc.Targets.Target as IBattleChara)?.Position : null;
                if (area && spot == null) return;
                if (am->GetActionStatus(ActionType.Action, action, area ? me.GameObjectId : targetId) != 0) return;
                if (!Cast(action, targetId, spot)) return;

                _used[action] = DateTime.UtcNow;
                if (_armed.Sequence)
                {
                    _pending = action;
                    _pendingUntil = DateTime.UtcNow.AddSeconds(ConfirmSeconds(action));
                }
                _armed = null;
            }
            catch (Exception e)
            {
                Svc.Log.Error(e, $"[{Name}] update failed");
            }
        }

        // casts through the game, with our own hook out of the way. Wrath's is off on Blue Mage, see ComboLists.Wrath.cs
        private bool Cast(uint action, ulong targetId, Vector3? spot = null)
        {
            _firing = true;
            try
            {
                if (spot is not { } location) return ActionManager.Instance()->UseAction(ActionType.Action, action, targetId);
                return ActionManager.Instance()->UseActionLocation(ActionType.Action, action, location: &location);
            }
            finally
            {
                _firing = false;
            }
        }

        private void OnActionEffect(ActionEffectSet set)
        {
            if (_pending == 0 || set.Action?.RowId != _pending || set.Source?.GameObjectId != Svc.Objects.LocalPlayer?.GameObjectId) return;

            _pending = 0;
            _step++;
            _progress = DateTime.UtcNow;
        }

        // the next step of a sequence list. null while there is nothing to cast: the last cast isn't
        // confirmed yet, the step needs a target, or the sequence is finished
        private (uint Action, ulong Target)? PickStep(IBattleChara me, ComboList list)
        {
            var now = DateTime.UtcNow;
            if (_pending != 0 && now < _pendingUntil)
            {
                // a cast bar gone before its time is an interrupted cast: the step is free again. the first
                // half second is left alone, the cast bar isn't up yet.
                // ponytail: a Swiftcast spell confirmed later than that is taken for interrupted and tried again
                var since = (now - _used[_pending]).TotalSeconds;
                if (me.IsCasting || since < 0.5 || since > ActionRow(_pending).Cast100ms / 10f) return null;
            }
            _pending = 0;

            if (_sequence != list || (now - _progress).TotalSeconds > SequenceResetSeconds)
            {
                _sequence = list;
                _step = 0;
                _progress = now;
            }

            var target = Svc.Targets.Target as IBattleChara;
            for (; _step < list.Entries.Count; _step++)
            {
                var entry = list.Entries[_step];
                // an ability has no GCD to wait for: not ready now, it's skipped. waiting for one eats
                // into Waxing Nocturne and cuts the end of the opener
                if (!Slotted(entry.Action) || CooldownLeft(entry.Action) > (IsAbility(entry.Action) ? 0 : SkipCooldownSeconds)) continue;

                // without a target the step waits, and so does one out of range: neither is skipped
                var onSelf = !NeedsTarget(entry.Action);
                if (!onSelf && target == null) return null;
                if (list.AvoidReflect && Reflected(entry.Action, target)) continue;
                if (!entry.Conditions.All(c => Met(c, entry, me, target))) continue;
                if (!onSelf && !Usable(me, entry.Action, target)) return null;

                return (entry.Action, (onSelf ? me : target!).GameObjectId);
            }
            return null;
        }

        private (uint Action, ulong Target)? Pick(IBattleChara me, ComboList list)
        {
            var target = Svc.Targets.Target as IBattleChara;

            // a chain of charges already started goes first: a higher entry coming off cooldown in the
            // middle of it would drop the Surpanakha's Fury stacks
            var chain = list.Entries.FirstOrDefault(e => e.Conditions.Any(c => c.Kind == ConditionKind.Charges) && UsedWithin(e.Action, ChainSeconds));

            foreach (var entry in chain == null ? list.Entries : list.Entries.Prepend(chain))
            {
                // ponytail: anything that can't hit an enemy is cast on yourself, add a per-entry target
                // choice if a list needs to heal or buff someone else
                var onSelf = !NeedsTarget(entry.Action);
                if (!onSelf && target == null) continue;
                if (list.AvoidReflect && Reflected(entry.Action, target)) continue;
                if (Reserved(entry.Action)) continue;

                // ponytail: an interrupted cast still counts as used until its window runs out, track cast results if that bites
                if (entry.Conditions.Any(c => c.Kind is ConditionKind.MyStatus or ConditionKind.TargetStatus && !c.Above) && Recent(entry.Action)) continue;

                if (!entry.Conditions.All(c => Met(c, entry, me, target))) continue;
                if (!OffCooldown(entry.Action) || !Usable(me, entry.Action, onSelf ? null : target)) continue;

                return (entry.Action, (onSelf ? me : target!).GameObjectId);
            }

            // a base spell that would be reflected isn't cast either: the press does nothing
            if (list.AvoidReflect && Reflected(list.Trigger, target)) return null;

            if (list.NoFallback) return null;

            // the base spell. a hotbar press carries a placeholder target the game only resolves later, and
            // the usability check done here refuses it, so the target is resolved here. with no target to
            // give it, the press goes to the game as it came, for its own auto-target or error
            if (!NeedsTarget(list.Trigger)) return (list.Trigger, me.GameObjectId);
            if (target == null) return (list.Trigger, NoTarget);

            // placed on the ground: same range check as an entry, nothing else would refuse it
            if (ActionRow(list.Trigger).TargetArea && !Usable(me, list.Trigger, target)) return null;
            return (list.Trigger, target.GameObjectId);
        }

        // Mortal Flame: a target only ever carries one, whoever cast it, so "mine only" makes no sense
        private const uint MortalFlameStatus = 3643;

        private static ulong? Source(Condition c, IBattleChara me) =>
            c.Mine && c.Status != MortalFlameStatus ? me.GameObjectId : null;

        private bool Met(Condition c, Entry entry, IBattleChara me, IBattleChara? target)
        {
            float value;
            switch (c.Kind)
            {
                case ConditionKind.Charges:
                    // held until enough charges are stored, then every press spends one: anything else
                    // cast in between would drop the Surpanakha's Fury stacks
                    return ActionManager.Instance()->GetCurrentCharges(entry.Action) >= c.Value || UsedWithin(entry.Action, ChainSeconds);
                case ConditionKind.SpellReady:
                    return (Slotted(c.Action) && OffCooldown(c.Action)) != c.Above;
                case ConditionKind.TargetIsBoss:
                    // rank 2 or 6 is what WrathCombo calls a boss too
                    return target != null
                        && (Svc.Data.GetExcelSheet<Lumina.Excel.Sheets.BNpcBase>().TryGetRow(target.DataId, out var npc) && npc.Rank is 2 or 6) != c.Above;
                case ConditionKind.Mp:
                    value = me.MaxMp == 0 ? 0 : me.CurrentMp * 100f / me.MaxMp;
                    break;
                case ConditionKind.MyStatus:
                    value = Remaining(me, c.Status, Source(c, me));
                    break;
                case ConditionKind.TargetDistance:
                    if (target == null) return false;
                    // to the edge of the hitbox, like the game's own range checks. spells that start on you
                    // (cones, point blank circles) have no cast range for the game to refuse them on
                    var flat = new Vector2(target.Position.X - me.Position.X, target.Position.Z - me.Position.Z);
                    value = MathF.Max(flat.Length() - target.HitboxRadius, 0);
                    break;
                default:
                    if (target == null) return false;
                    value = Remaining(target, c.Status, Source(c, me));
                    break;
            }
            return c.Above ? value > c.Value : value <= c.Value;
        }

        private static Lumina.Excel.Sheets.Action ActionRow(uint action) =>
            Svc.Data.GetExcelSheet<Lumina.Excel.Sheets.Action>().GetRow(action);

        // cast time plus the time the server takes to show the result
        private bool Recent(uint action) => UsedWithin(action, ConfirmSeconds(action));

        private static float ConfirmSeconds(uint action) => ActionRow(action).Cast100ms / 10f + 1.5f;

        private bool UsedWithin(uint action, double seconds) =>
            _used.TryGetValue(action, out var at) && (DateTime.UtcNow - at).TotalSeconds < seconds;

        // in the active set of the spellbook. role actions aren't slotted, they are always there
        private static bool Slotted(uint action)
        {
            if (action == 0) return false;
            if (ActionRow(action).IsRoleAction) return true;

            var am = ActionManager.Instance();
            for (var slot = 0; slot < 24; slot++)
                if (am->GetActiveBlueMageActionInSlot(slot) == action) return true;
            return false;
        }

        // seconds before the spell's own recast is over, 0 with a charge in store
        private static float CooldownLeft(uint action)
        {
            var am = ActionManager.Instance();
            if (ActionRow(action).MaxCharges > 1 && am->GetCurrentCharges(action) > 0) return 0;
            return UntilFull(action);
        }

        // off the GCD, weaved between two spells. 4 is the Ability row of ActionCategory
        private static bool IsAbility(uint action) => ActionRow(action).ActionCategory.RowId == 4;

        private static bool OffCooldown(uint action) =>
            ActionManager.Instance()->IsActionOffCooldown(ActionType.Action, action);

        // spells aimed at an enemy, and spells placed on the ground: those are put on the target's spot
        private static bool NeedsTarget(uint action)
        {
            var row = ActionRow(action);
            return row.CanTargetHostile || row.TargetArea;
        }

        // recast and casting checks are off so a press during the GCD still picks the spell
        private static bool Usable(IBattleChara me, uint action, IBattleChara? target)
        {
            var area = ActionRow(action).TargetArea;
            var targetId = area ? me.GameObjectId : target?.GameObjectId ?? me.GameObjectId;
            if (ActionManager.Instance()->GetActionStatus(ActionType.Action, action, targetId, false, false) != 0) return false;
            if (target == null) return true;

            // nothing checks the range of a cast on a spot, the server just drops it
            if (area) return Vector3.Distance(me.Position, target.Position) <= ActionManager.GetActionRange(action);

            // 565 is "not facing", auto-face deals with it
            return ActionManager.GetActionInRangeOrLoS(action, (GameObject*)me.Address, (GameObject*)target.Address) is 0 or 565;
        }

        // seconds left, 0 when absent. a status reads a negative time until the server confirms it, so take
        // the absolute value. a permanent one (Mighty Guard, Basic Instinct) reads 0 and counts as never ending
        private static float Remaining(IBattleChara chara, uint status, ulong? source)
        {
            var s = chara.StatusList.FirstOrDefault(s => s.StatusId == status && (source == null || s.SourceId == source));
            if (s == null) return 0;
            return s.RemainingTime == 0 ? float.MaxValue : MathF.Abs(s.RemainingTime);
        }
    }
}
