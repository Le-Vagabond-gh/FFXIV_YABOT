using Dalamud.Game.Addon.Lifecycle;
using Dalamud.Game.Addon.Lifecycle.AddonArgTypes;
using ECommons.DalamudServices;
using ECommons.Reflection;
using System;
using System.Numerics;

namespace YABOT.Features.PluginMods
{
    public class BetterInBlueSearchTooltip : PluginModFeature
    {
        public override string Name => "Better in Blue: Search Tooltip Position";

        public override string Description =>
            "Moves the help tooltip of Better in Blue's spellbook search box 1.2 times its width to the right, onto the right page, " +
            "so it stops covering the spell list. Restores the original position when disabled.";

        public override string RequiredPluginName => PluginName;

        private const string PluginName = "BetterInBlue";

        // background first: its X is what tells shifted from not shifted
        private static readonly string[] TooltipNodes = { "inputTooltipBg", "inputTooltip", "inputTooltipExtraText" };

        private bool warned;

        public override void Enable()
        {
            base.Enable();
            Svc.AddonLifecycle.RegisterListener(AddonEvent.PreDraw, "AOZNotebook", OnPreDraw);
        }

        public override void Disable()
        {
            Svc.AddonLifecycle.UnregisterListener(OnPreDraw);
            Shift(restore: true);
            base.Disable();
        }

        private void OnPreDraw(AddonEvent type, AddonArgs args) => Shift(restore: false);

        // Better in Blue puts the three tooltip nodes back on every keystroke, always with the
        // background at X = 0, so this runs every frame and X = 0 means "shift again".
        // the search box is recreated each time the spellbook opens, so nothing is cached.
        private void Shift(bool restore)
        {
            try
            {
                if (!DalamudReflector.TryGetDalamudPlugin(PluginName, out var plugin, suppressErrors: true, ignoreCache: false))
                    return;

                var input = plugin.GetType().GetStaticFoP("Spellbook")?.GetFoP("searchInput");
                if (input == null) return; // spellbook closed

                var background = input.GetFoP(TooltipNodes[0]);
                var x = background.GetFoP<Vector2>("Position").X;
                if (restore == (x == 0)) return; // already where it should be

                var offset = new Vector2(restore ? -x : background.GetFoP<float>("Width") * 1.2f, 0);
                foreach (var name in TooltipNodes)
                {
                    var node = input.GetFoP(name);
                    node.SetFoP("Position", node.GetFoP<Vector2>("Position") + offset);
                }
            }
            catch (Exception ex)
            {
                // a Better in Blue update that renames these fields would otherwise log every frame
                if (warned) return;
                warned = true;
                Svc.Log.Warning($"[{Name}] failed: {ex.Message}");
            }
        }
    }
}
