using System;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using ECommons.ImGuiMethods;

namespace YABOT.Helpers
{
    public static class ImGuiHelper
    {
        /// <summary>
        /// Opens a combo with a search box on top of its rows. When it returns true, draw the rows that
        /// pass <see cref="Matches"/> and call ImGui.EndCombo. Set the width with SetNextItemWidth as usual.
        /// </summary>
        public static bool BeginSearchCombo(string id, string preview, ref string filter)
        {
            // read before BeginCombo consumes it. the popup auto-resizes, so a -1 width on the search box
            // would be measured against the size the popup had last frame, and it snaps for a frame when it opens
            var width = ImGui.CalcItemWidth();
            if (!ImGui.BeginCombo(id, preview)) return false;

            if (ImGui.IsWindowAppearing())
            {
                filter = string.Empty;
                ImGui.SetKeyboardFocusHere();
            }
            ImGui.SetNextItemWidth(width - ImGui.GetStyle().FramePadding.X * 2);
            ImGui.InputTextWithHint("##filter", "Search...", ref filter, 256);
            return true;
        }

        public static bool Matches(string name, string filter) =>
            string.IsNullOrEmpty(filter) || name.Contains(filter, StringComparison.OrdinalIgnoreCase);

        /// <summary>
        /// Draws a game icon at the given height, keeping its ratio (status icons aren't square).
        /// False, with nothing drawn, when there is no icon or it isn't loaded yet.
        /// </summary>
        public static bool Icon(uint iconId, float height)
        {
            if (iconId == 0 || !ThreadLoadImageHandler.TryGetIconTextureWrap(iconId, false, out var tex) || tex == null) return false;
            ImGui.Image(tex.Handle, new Vector2(height * tex.Width / tex.Height, height));
            return true;
        }
    }
}
