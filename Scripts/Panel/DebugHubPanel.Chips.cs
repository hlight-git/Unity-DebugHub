using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Hlight.Debug.Hub
{
    /// Dải chip trong row (<see cref="ChipStrip"/>): nút đặt sẵn của `.Presets()` dưới nhãn row, và hàng chip chọn bộ ghim của mục Đã
    /// ghim. Chip nhân bản từ nút ‹ như tab / nút chọn trong row (cùng nền, font); pool cùng row.
    public partial class DebugHubPanel
    {
        /// Chip cao chừng này: Gọn cho chuột, Thoáng vẫn đủ cho ngón tay (112 ≈ 37 px ở viewport 360, chip cạnh nhau cách 12).
        private float ChipHeightOf() => density == DebugHubDensity.Compact ? 80f : 112f;

        /// Dải chip của row: tạo lần đầu, lần sau dùng lại (chip dư tắt). <paramref name="alone"/> = cả row là dải.
        private ChipStrip AttachChips(DebugHubRow row, IReadOnlyList<string> labels, bool alone)
        {
            if (!row.TryGetComponent<ChipStrip>(out var strip))
            {
                strip = row.gameObject.AddComponent<ChipStrip>();
                strip.Rect = NewRect(ChipStrip.NAME, row.transform);
            }
            while (strip.Chips.Count < labels.Count)
                strip.Chips.Add(CloneBack("Chip " + strip.Chips.Count, strip.Rect, string.Empty, CHIP_FONT));

            var left = row.label ? row.label.rectTransform.offsetMin.x : INSET;
            strip.Begin(labels.Count, ChipHeightOf(), Mathf.Max(INSET, left), RIGHT_MARGIN, alone);
            var pad = InlineSizeOf().Pad;
            for (var i = 0; i < labels.Count; i++)
            {
                var text = strip.TextOf(i);
                text.text = labels[i];
                text.fontStyle = FontStyles.Normal;
                text.color = Palette.Accent;
                strip.Chips[i].image.color = Palette.Sunken;
                strip.SetWidth(i, Mathf.Max(strip.ChipHeight, text.preferredWidth + pad * 2f));
            }
            strip.Rect.SetAsLastSibling();
            return strip;
        }

        /// Nút đặt sẵn dưới nhãn của row vừa dựng. Bấm chip <c>i</c> gọi <paramref name="press"/>(i).
        private void AttachPresets(DebugHubRow row, IReadOnlyList<NodePreset> presets, bool isValue, Action<int> press)
        {
            var labels = new string[presets.Count];
            // Nhãn do code đặt (như mô tả): rich text của TMP dùng được.
            for (var i = 0; i < labels.Length; i++) labels[i] = NodeExtras.LabelOf(presets[i], isValue);
            var strip = AttachChips(row, labels, false);
            for (var i = 0; i < labels.Length; i++)
            {
                var index = i;
                strip.Chips[i].onClick.AddListener(() => press(index));
            }
        }

        /// Nút đặt sẵn của một giá trị số (row vừa dựng: −/+ hoặc ô nhập): bấm là gán qua đúng đường của ô giá trị
        /// (<paramref name="submit"/>), rồi ô hiện lại giá trị setter thật sự giữ.
        internal void AttachValuePresets(ValueNode node, Action<string> submit)
        {
            var presets = NodeExtras.PresetsOf(node);
            if (presets == null || spawnedRows.Count == 0) return;
            var row = spawnedRows[spawnedRows.Count - 1];
            AttachPresets(row, presets, true, index =>
            {
                var text = NodeExtras.ArgumentOf(presets[index].Value, node.Declared);
                var depth = stack.Count;
                FlashOverlay.Play(row.transform);
                submit(text);
                // `.Confirms()` mở trang xác nhận: row này đã về pool.
                if (stack.Count != depth || !row || !row.gameObject.activeInHierarchy) return;
                string now;
                try { now = DebugValues.ToText(node.Get()); }
                catch (Exception) { now = text; }
                var inline = row.Inline;
                if (inline && inline.HasStepper) inline.SetValueText(now);
                else if (row.input)
                {
                    row.input.SetTextWithoutNotify(now);
                    row.Committed = now;
                }
            });
        }

        /// Hàng chip chọn một trong vài lựa chọn (bộ ghim): chip đang chọn sáng, bấm chip khác gọi <paramref name="pick"/>.
        internal void AddChipRow(IReadOnlyList<string> labels, int selected, Action<int> pick)
        {
            var row = Spawn(buttonTemplate, string.Empty);
            // Không phải một dòng bấm được: không nền, không sáng khi rê chuột.
            if (row.TryGetComponent<Image>(out var background)) background.color = Color.clear;
            if (row.TryGetComponent<RowHover>(out var hover)) hover.enabled = false;
            var escaped = new string[labels.Count];
            for (var i = 0; i < escaped.Length; i++) escaped[i] = LogText.Escape(labels[i]);
            var strip = AttachChips(row, escaped, true);
            for (var i = 0; i < escaped.Length; i++)
            {
                var on = i == selected;
                var text = strip.TextOf(i);
                strip.Chips[i].image.color = on ? Palette.Raised : Palette.Sunken;
                text.color = on ? Palette.Accent : Palette.MutedColor;
                text.fontStyle = on ? FontStyles.Bold : FontStyles.Normal;
                var index = i;
                strip.Chips[i].onClick.AddListener(() =>
                {
                    if (index != selected) pick(index);
                });
            }
        }

        /// Xếp mọi dải chip theo bề ngang row vừa layout (FitWindowToContent, giữa hai lượt layout).
        private void FlowStrips()
        {
            foreach (var row in spawnedRows)
            {
                if (row && row.gameObject.activeSelf && row.TryGetComponent<ChipStrip>(out var strip) && strip.Count > 0)
                    strip.Flow();
            }
        }
    }
}
