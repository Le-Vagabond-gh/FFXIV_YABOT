using System;
using Dalamud.Plugin.Ipc.Exceptions;
using ECommons.DalamudServices;
using YABOT.Features.PluginMods;

namespace YABOT.Features.BLU
{
    // WrathCombo is kept out of Blue Mage for as long as this feature is on:
    // - its combos, by putting the job on its own list of disabled jobs, whatever the current job is.
    //   its hook would swap a list's pick for its own otherwise
    // - its auto-rotation while on Blue Mage, through a lease of its IPC: Wrath's own setting isn't
    //   touched and is back once the lease is released. on 2026-12-15 Wrath's framework update went
    //   over 50ms in 11 of 12 A12S add phases with it on
    public unsafe partial class ComboLists
    {
        private const double WrathCheckSeconds = 5;

        private DateTime _jobCheck;
        private bool _onBlue;
        private Guid? _lease;
        private DateTime _leaseCheck;

        // Wrath calls this when it drops the lease. it drops every lease on a job change, the switch to
        // Blue Mage included: the next frame takes a new one
        private static string LeaseCallback => $"{Svc.PluginInterface.InternalName}.WrathComboCallback";

        private void WatchWrath() =>
            Svc.PluginInterface.GetIpcProvider<int, string, object>(LeaseCallback).RegisterAction((_, _) =>
            {
                _lease = null;
                _leaseCheck = default;
            });

        private void UnwatchWrath()
        {
            ReleaseLease();
            _jobCheck = default;
            WrathComboInterop.SetJobDisabled(BlueMage, false);
            Svc.PluginInterface.GetIpcProvider<int, string, object>(LeaseCallback).UnregisterAction();
        }

        // both are done again every few seconds: Wrath can be loaded later, and a reload empties its list
        private void KeepWrathOff()
        {
            if (DateTime.UtcNow >= _jobCheck)
            {
                _jobCheck = DateTime.UtcNow.AddSeconds(WrathCheckSeconds);
                WrathComboInterop.SetJobDisabled(BlueMage, true);
            }

            // no player while zoning: the lease is kept, releasing it there would take a new one in every zone
            if (Svc.Objects.LocalPlayer is not { } me) return;
            try
            {
                if (me.ClassJob.RowId != BlueMage)
                {
                    ReleaseLease();
                    return;
                }

                // ponytail: a lease revoked from Wrath's UI is refused for a while, and Wrath logs a warning on every try
                if (DateTime.UtcNow < _leaseCheck) return;
                _leaseCheck = DateTime.UtcNow.AddSeconds(WrathCheckSeconds);

                // just switched to Blue Mage: the lease waits a second, for Wrath to be done dropping
                // the leases of the job change. taken now, it is dropped right away and taken again
                if (!_onBlue)
                {
                    _onBlue = true;
                    _leaseCheck = DateTime.UtcNow.AddSeconds(1);
                    return;
                }

                if (!Svc.PluginInterface.GetIpcSubscriber<bool>("WrathCombo.GetAutoRotationState").InvokeFunc()) return;

                // registering twice under the same name gives the same lease back
                _lease = Svc.PluginInterface.GetIpcSubscriber<string, string, string?, Guid?>("WrathCombo.RegisterForLeaseWithCallback")
                    .InvokeFunc(Svc.PluginInterface.InternalName, "YABOT", Svc.PluginInterface.InternalName);
                if (_lease is { } lease)
                    Svc.PluginInterface.GetIpcSubscriber<Guid, bool, int>("WrathCombo.SetAutoRotationState").InvokeFunc(lease, false);
            }
            catch (IpcError)
            {
                // Wrath isn't loaded
            }
            catch (Exception e)
            {
                Svc.Log.Warning($"[{Name}] WrathCombo auto-rotation lease failed: {e.Message}");
            }
        }

        private void ReleaseLease()
        {
            if (!_onBlue) return;
            _onBlue = false;
            _leaseCheck = default;

            if (_lease is not { } lease) return;
            _lease = null;
            try
            {
                Svc.PluginInterface.GetIpcSubscriber<Guid, object>("WrathCombo.ReleaseControl").InvokeAction(lease);
            }
            catch (IpcError)
            {
                // Wrath is gone, and the lease with it
            }
        }
    }
}
