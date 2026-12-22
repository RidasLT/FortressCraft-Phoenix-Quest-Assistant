using System;

namespace InferSSD
{
    // Placement and visibility rules with no Unity types, so tests/HudLayout.ps1 can compile them as-is.

    // Native hotbar box as fractions (0..1) of the hotbar panel. The hotbar and the mission tracker use
    // different PanelSettings, so only normalized coordinates can be carried between the two panels.
    // Bottom is the visible outer edge of the hotbar's frame art, not the layout box.
    internal struct HotbarAnchor
    {
        public bool Known;
        public float Left, Top, Right, Bottom;

        // frameInset: distance from the box bottom up to the visible frame edge, in hotbar panel units.
        internal static HotbarAnchor FromPanel(float panelX, float panelY, float panelWidth, float panelHeight,
            float x, float y, float width, float height, float frameInset)
        {
            if (!(panelWidth > 0 && panelHeight > 0 && width > 0 && height > 0) ||
                float.IsNaN(x) || float.IsNaN(y) || float.IsInfinity(x + y + width + height)) return default;
            // HotbarPanelScript centres the strip (left 50%, translate -50%). Right after the surface is
            // rebuilt, the panel can report its new scale while the box still has the old layout
            // (e.g. 3840 wide with the box at x 516..1404); such a frame is not a measurement.
            float centre = x + width / 2 - panelX;
            if (Math.Abs(centre - panelWidth / 2) > panelWidth * CentreTolerance) return default;
            float inset = frameInset > 0 && frameInset < height / 2 ? frameInset : 0;
            return new HotbarAnchor
            {
                Known = true,
                Left = (x - panelX) / panelWidth,
                Top = (y - panelY) / panelHeight,
                Right = (x + width - panelX) / panelWidth,
                Bottom = (y + height - inset - panelY) / panelHeight,
            };
        }

        internal const float CentreTolerance = .02f;

        // The frame art (fc-panel__frame, SPR_SciFiMenus_Frame_Box_Large_01, 9-slice 460 texels) draws the
        // main border band's outer edge, outline included, 56 texels above the bottom of the bottom slice:
        // along the stretched middle and in both corner pieces. Rendered size = slice * -unity-slice-scale
        // (0.08 for ip-hotbar) * any transform scale on the hotbar, so the inset follows UI scaling.
        internal const float FrameEdgeOfSlice = 56f / 460f;
        internal const float DefaultSliceBottom = 460, DefaultSliceScale = .08f;

        internal static float FrameInset(float sliceBottom, float sliceScale, float transformScale)
        {
            if (!(sliceBottom > 0)) sliceBottom = DefaultSliceBottom;
            if (!(sliceScale > 0)) sliceScale = DefaultSliceScale;
            if (!(transformScale > 0) || float.IsInfinity(transformScale)) transformScale = 1;
            return sliceBottom * FrameEdgeOfSlice * sliceScale * transformScale;
        }

        internal bool Differs(HotbarAnchor other) =>
            Known != other.Known || Math.Abs(Bottom - other.Bottom) > .001f || Math.Abs(Top - other.Top) > .001f ||
            Math.Abs(Left - other.Left) > .001f || Math.Abs(Right - other.Right) > .001f;
    }

    // Offsets for an absolutely positioned element: style.right / style.bottom / style.width.
    // Anchoring with bottom (not top) lets UI Toolkit grow the panel upward in the same layout pass.
    internal struct HudPlacement
    {
        public float Width, Right, Bottom;
    }

    internal static class HudLayout
    {
        internal const float Gap = 8;
        // Used only until the Toolkit hotbar has been measured once (e.g. the game fell back to its legacy
        // hotbar): native 22 px bottom plus the default frame inset, on a 1080 reference.
        internal static readonly float FallbackBottomFraction = (22 + HotbarAnchor.FrameInset(0, 0, 1)) / 1080f;
        internal const float MaxHotbarSpan = .9f;
        // HudView.DrawFrame strokes its outer outline 1 unit wide on y = height - 1: the visible edge is
        // 0.5 unit above the layout box, in the assistant's own panel units.
        internal const float OwnBorderInset = .5f;

        // HudView element heights, used to estimate the panel before its first layout pass.
        internal const float HeaderHeight = 25, TitleHeight = 25, BottomPadding = 10, RowHeight = 28, CaptionHeight = 20;

        // Plain recipe: header, title and rows. Production chain: the materials caption replaces the title,
        // and each further section (machine, product, destination) adds a caption and one row.
        internal static float EstimatedHeight(int rows, int chainSections)
        {
            float h = HeaderHeight + BottomPadding + RowHeight * Math.Max(0, rows);
            return chainSections > 0
                ? h + CaptionHeight + (CaptionHeight + RowHeight) * chainSections
                : h + TitleHeight;
        }

        // screen: the assistant panel root. trackerRight/trackerWidth: the native mission row, same panel units.
        internal static HudPlacement Place(float screenWidth, float screenHeight, float trackerRight,
            float trackerWidth, float panelHeight, HotbarAnchor hotbar)
        {
            float width = Math.Max(0, Math.Min(screenWidth, trackerWidth));
            float right = Clamp(screenWidth - trackerRight, 0, Math.Max(0, screenWidth - width));
            // Our visible outline lands on the hotbar's visible frame edge.
            float visibleEdge = screenHeight * (hotbar.Known ? hotbar.Bottom : 1 - FallbackBottomFraction);
            float boxBottom = visibleEdge + OwnBorderInset;

            // Where the centred hotbar reaches under the panel (x2 hotbar at 1440p, 4:3, 5:4), stack above it.
            // A box spanning most of the screen is a container, not the hotbar strip, and is ignored.
            float left = screenWidth - right - width;
            if (hotbar.Known && hotbar.Right - hotbar.Left < MaxHotbarSpan &&
                left < hotbar.Right * screenWidth && left + width > hotbar.Left * screenWidth)
                boxBottom = hotbar.Top * screenHeight - Gap;

            float h = panelHeight > 0 ? panelHeight : 0;
            float bottom = Clamp(screenHeight - boxBottom, 0, Math.Max(0, screenHeight - h));
            return new HudPlacement { Width = width, Right = right, Bottom = bottom };
        }

        private static float Clamp(float v, float min, float max) => v < min ? min : v > max ? max : v;
    }

    // Snapshot of the game's own gameplay-hotbar state for one frame.
    internal struct NativeHud
    {
        public bool HotbarActive;      // the hotbar manager's HotBar object is activeInHierarchy
        public bool HotBarShown;       // UIManager.HotBarShown (UI-rule result, e.g. scanner -> false)
        public bool HudShown;          // UIManager.HudShown
        public bool Screenshot;        // CamDetail.mbPrepareForScreenshot
        public bool BlockPicker;       // UIManager.instance.BlockSelectPanel.activeInHierarchy
        public bool SurfaceFound;      // the "Hotbar (Toolkit)" document is bound
        public bool SurfaceDisplayed;  // its shortcut-screen root is not display:none
    }

    // Follows the native hotbar frame by frame; requests one content refresh each time it reappears.
    internal sealed class HudVisibility
    {
        private bool shown;

        internal bool Shown => shown;

        // Same predicate HotbarPanelScript passes to ShortcutToolkitSurface.SetVisible, plus the
        // surface's actual display state when it exists. A missing surface (being rebuilt, or the
        // legacy hotbar fallback) defers to the predicate alone.
        internal static bool Visible(NativeHud hud) =>
            hud.HotbarActive && hud.HotBarShown && hud.HudShown && !hud.Screenshot && !hud.BlockPicker &&
            (!hud.SurfaceFound || hud.SurfaceDisplayed);

        internal bool Step(NativeHud hud, out bool refresh)
        {
            bool visible = Visible(hud);
            refresh = visible && !shown;
            shown = visible;
            return visible;
        }

        internal void Reset() => shown = false;
    }
}
