using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace InferSSD
{
    // One retained tree per world. Only quantities change on a normal inventory tick.
    internal sealed class HudView : VisualElement
    {
        private static readonly Color Aqua = new Color32(43, 244, 222, 255);
        private static readonly Color Good = new Color32(85, 255, 126, 255);
        private static readonly Color Short = new Color32(255, 100, 120, 255);
        private static readonly Color Muted = new Color32(165, 224, 236, 255);
        private readonly ResearchIconAtlas atlas = Resources.Load<ResearchIconAtlas>("ResearchIconAtlas");
        private readonly Label title;
        private readonly List<Row> rows = new List<Row>();
        private QuestEngine.Recipe shown;

        internal HudView()
        {
            pickingMode = PickingMode.Ignore;
            style.position = Position.Absolute;
            style.paddingLeft = style.paddingRight = 13;
            style.paddingBottom = 10;
            generateVisualContent += DrawFrame;
            var header = Text("QUEST ASSISTANT", 15, new Color32(182, 245, 255, 255), true);
            header.style.marginLeft = 40;
            header.style.height = 25;
            Add(header);
            title = Text("", 15, Muted, false);
            title.style.marginLeft = 9;
            title.style.minHeight = 25;
            title.style.whiteSpace = WhiteSpace.Normal;
            Add(title);
        }

        // Hide or reveal the retained tree; writes the style only on a real change.
        internal void SetShown(bool visible)
        {
            var display = visible ? DisplayStyle.Flex : DisplayStyle.None;
            if (style.display.value != display || style.display.keyword != StyleKeyword.Undefined)
                style.display = display;
        }

        internal void Show(QuestEngine.Recipe recipe, Rect tracker, Rect screen, HotbarAnchor hotbar)
        {
            if (shown != recipe)
            {
                title.text = recipe.Title;
                while (rows.Count < recipe.Rows.Count)
                {
                    var row = new Row(rows.Count > 0);
                    rows.Add(row);
                    Add(row);
                }
                for (int i = 0; i < rows.Count; i++)
                {
                    bool visible = i < recipe.Rows.Count;
                    rows[i].style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
                    if (visible) rows[i].Bind(recipe.Rows[i], atlas);
                }
                shown = recipe;
                Debug.Log($"[QuestAssistant] {Screen.width}x{Screen.height} tracker={tracker} {recipe.Title} rows={recipe.Rows.Count}");
            }
            for (int i = 0; i < recipe.Rows.Count; i++) rows[i].Refresh();

            // Fixed bottom-right anchor: the bottom edge sits on the native hotbar's bottom edge and the
            // right margin matches the mission tracker, so extra rows grow the panel upward only.
            float h = resolvedStyle.height;
            if (!(h > 0)) h = 60 + 28 * recipe.Rows.Count;
            var place = HudLayout.Place(screen.width, screen.height, tracker.xMax - screen.x, tracker.width, h, hotbar);
            style.width = place.Width;
            style.right = place.Right;
            style.bottom = place.Bottom;
            SetShown(true);
        }

        private static Label Text(string text, int size, Color color, bool bold)
        {
            var label = new Label(text) { pickingMode = PickingMode.Ignore, enableRichText = false };
            var s = label.style;
            s.paddingLeft = s.paddingRight = s.paddingTop = s.paddingBottom = 0;
            s.marginLeft = s.marginRight = s.marginTop = s.marginBottom = 0;
            s.fontSize = size;
            s.unityFontStyleAndWeight = bold ? FontStyle.Bold : FontStyle.Normal;
            s.color = color;
            s.unityTextAlign = TextAnchor.MiddleLeft;
            return label;
        }

        private sealed class Row : VisualElement
        {
            private readonly Label item = Text("", 15, Color.white, true);
            private readonly Label quantity = Text("", 16, Muted, true);
            private readonly Image icon = new Image { pickingMode = PickingMode.Ignore };
            private readonly VisualElement check = new VisualElement { pickingMode = PickingMode.Ignore };
            private QuestEngine.Ingredient ingredient;
            private int previous;

            internal Row(bool separator)
            {
                pickingMode = PickingMode.Ignore;
                style.flexDirection = FlexDirection.Row;
                style.alignItems = Align.Center;
                style.minHeight = 28;
                style.backgroundColor = (Color)new Color32(17, 36, 47, 204);
                if (separator)
                {
                    style.borderTopWidth = 1;
                    style.borderTopColor = (Color)new Color32(48, 116, 133, 135);
                }
                var slot = new VisualElement { pickingMode = PickingMode.Ignore };
                slot.style.width = 34;
                slot.style.height = 23;
                slot.style.flexShrink = 0;
                slot.style.marginLeft = 11;
                slot.style.marginRight = 12;
                slot.generateVisualContent += DrawSlot;
                icon.style.width = 32;
                icon.style.height = 21;
                icon.style.marginLeft = icon.style.marginTop = 1;
                slot.Add(icon);
                Add(slot);
                item.style.flexGrow = 1;
                item.style.flexShrink = 1;
                item.style.minWidth = 0;
                item.style.whiteSpace = WhiteSpace.Normal;
                Add(item);
                quantity.style.unityTextAlign = TextAnchor.MiddleRight;
                quantity.style.marginLeft = 6;
                quantity.style.flexShrink = 0;
                Add(quantity);
                check.style.width = 16;
                check.style.height = 16;
                check.style.flexShrink = 0;
                check.style.marginLeft = check.style.marginRight = 9;
                check.generateVisualContent += ctx => Tick(ctx.painter2D, 2, 3, 12, Good, 2.8f);
                Add(check);
            }

            internal void Bind(QuestEngine.Ingredient input, ResearchIconAtlas atlas)
            {
                ingredient = input;
                previous = int.MinValue;
                item.text = input.Name;
                icon.image = null;
                var cost = input.Cost;
                if (cost == null || atlas == null || atlas.Texture == null || atlas.Entries == null) return;

                // Same keys and atlas UVs as ShortcutHotbarView / InventoryToolkitSurface.
                string key = null;
                if (cost.ItemType >= 0 && ItemEntry.mEntries != null && cost.ItemType < ItemEntry.mEntries.Length)
                    key = ItemManager.GetItemIcon(cost.ItemType);
                else if (cost.CubeType != 0 && TerrainData.mEntries != null && cost.CubeType < TerrainData.mEntries.Length)
                    key = TerrainData.GetIconNameForValue(cost.CubeType, cost.CubeValue);
                if (string.IsNullOrEmpty(key)) return;
                atlas.Resolve(key, out var texture, out var uv);
                if (texture == null || uv.width <= 0 || uv.height <= 0) return;
                icon.image = texture;
                icon.uv = uv;
                icon.MarkDirtyRepaint();
            }

            internal void Refresh()
            {
                int count = ingredient.Count;
                if (previous == count) return;
                previous = count;
                bool enough = ingredient.Enough(count);
                quantity.text = $"{(count < 0 ? "?" : count.ToString())} / {ingredient.Required}";
                quantity.style.color = count < 0 ? Muted : enough ? Good : Short;
                check.style.visibility = enough ? Visibility.Visible : Visibility.Hidden;
            }
        }

        // Vector decoration only; no baked text or copied game textures.
        private static void Polygon(Painter2D p, Color fill, Color stroke, float line, params float[] xy)
        {
            p.BeginPath();
            p.MoveTo(new Vector2(xy[0], xy[1]));
            for (int i = 2; i < xy.Length; i += 2) p.LineTo(new Vector2(xy[i], xy[i+1]));
            p.ClosePath();
            p.fillColor = fill;
            p.Fill();
            if (line <= 0) return;
            p.strokeColor = stroke;
            p.lineWidth = line;
            p.Stroke();
        }

        private static void Tick(Painter2D p, float x, float y, float size, Color color, float line)
        {
            p.BeginPath();
            p.MoveTo(new Vector2(x, y + size * .42f));
            p.LineTo(new Vector2(x + size * .36f, y + size * .77f));
            p.LineTo(new Vector2(x + size, y));
            p.strokeColor = color;
            p.lineWidth = line;
            p.Stroke();
        }

        private static void DrawSlot(MeshGenerationContext ctx) =>
            Polygon(ctx.painter2D, new Color32(2, 15, 23, 230), new Color32(39, 169, 170, 180), .8f,
                1,3, 3,1, 31,1, 33,3, 33,20, 31,22, 3,22, 1,20);

        private void DrawFrame(MeshGenerationContext ctx)
        {
            var p = ctx.painter2D;
            float w = layout.width, h = layout.height;
            if (w < 120 || h < 50) return;
            float tab = w * .52f;
            Polygon(p, new Color32(3, 15, 25, 226), new Color32(32, 186, 186, 222), 1,
                1,9, 9,1, tab,1, tab+10,6, w-8,6, w-1,13, w-1,h-8, w-8,h-1, 9,h-1, 1,h-9);
            Polygon(p, new Color32(10, 81, 95, 105), default, 0,
                1,9, 9,1, tab,1, tab+10,6, tab-7,25, 14,25, 1,38);
            Polygon(p, new Color32(3, 17, 29, 185), default, 0, 16,2, 50,2, 50,24, 16,24);
            p.BeginPath();
            p.MoveTo(new Vector2(1,38)); p.LineTo(new Vector2(14,25)); p.LineTo(new Vector2(w-13,25));
            p.strokeColor = new Color32(50, 216, 220, 165);
            p.lineWidth = .7f;
            p.Stroke();
            // Bright cut corners.
            foreach (float x in new[] { 1f, w-1 })
            {
                float d = x == 1 ? 1 : -1;
                foreach (float y in new[] { x == 1 ? 1f : 6f, h-1 })
                {
                    float v = y < 10 ? 1 : -1;
                    p.BeginPath();
                    p.MoveTo(new Vector2(x + d*18, y));
                    p.LineTo(new Vector2(x + d*8, y));
                    p.LineTo(new Vector2(x, y + v*8));
                    p.LineTo(new Vector2(x, y + v*17));
                    p.strokeColor = Aqua;
                    p.lineWidth = 1.6f;
                    p.Stroke();
                }
            }
            // Checklist and graduated hazard stripes.
            Polygon(p, new Color32(3, 20, 29, 255), Aqua, 1.8f, 25,7, 41,7, 41,22, 25,22);
            Polygon(p, Aqua, default, 0, 29,8, 29,5, 32,5, 32,3, 35,3, 35,5, 38,5, 38,8);
            for (int y = 10; y <= 15; y += 5)
            {
                Tick(p, 27, y, 3.7f, Aqua, 1.1f);
                Polygon(p, Aqua, default, 0, 33,y+1, 38,y+1, 38,y+2, 33,y+2);
            }
            if (w < 260) return;
            for (int i = 0; i < 5; i++)
            {
                float x = w - 72 + 11*i;
                Polygon(p, new Color(.12f, .95f, .82f, .10f + .2f*i), default, 0,
                    x,22, x+10,12, x+17,12, x+7,22);
            }
        }
    }
}
