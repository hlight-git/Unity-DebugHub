using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Hlight.Debug.Hub
{
    /// Ghim trong panel: biểu tượng ghim cuối row (RowPin), giữ row / chuột phải mở menu ghim (PinMenu), mục Đã ghim (tay nắm kéo
    /// để xếp, số 1–9 ở Gọn, ghim chết mờ và gạch ngang). Bộ ghim nằm ở <see cref="Pins"/>; dock trên màn game là PinDock.
    public partial class DebugHubPanel
    {
        /// Cột biểu tượng ghim ở mép phải row, đơn vị canvas Thoáng như mọi hằng layout khác.
        internal const float PIN_COLUMN = 104f;

        /// Giữ row chừng này giây (Thoáng) là mở menu ghim; ngón tay trượt quá chừng này pixel thì thôi (đang cuộn).
        internal const float LONG_PRESS_SECONDS = 0.45f;
        internal const float LONG_PRESS_SLOP = 8f;

        internal const string GRIP = "Grip";
        internal const string DROP_OVERLAY = "Drop";

        /// Màu accent (tên lệnh chạy ngay) cho thành phần ngoài panel: biểu tượng ghim, chip của dock.
        internal static Color Accent => AccentColor;

        private static readonly Color DropTint = new(0.60f, 0.87f, 0.83f, 0.22f);

        private RowPin pressing;
        private PointerEventData pressData;
        private Vector2 pressStart;
        private float pressDue;

        /// Row của mục Đã ghim theo thứ tự ghim, để kéo xếp tìm chỗ thả.
        private readonly List<DebugHubRow> pinRows = new();
        private int dragFrom = -1;
        private int dragTarget = -1;

        /// Nút cùng kiểu với tab / chip của header (nhân bản nút ‹: nền bo góc, font của hub) cho UI ngoài panel (dock ghim).
        internal Button CloneChip(string name, Transform parent, string text, float fontSize) =>
            CloneBack(name, parent, text, fontSize);

        /// Nút icon vuông như −/+ của row số.
        internal Button CloneIcon(string name, Transform parent, DebugHubIcon.Symbol symbol) =>
            CloneIconButton(name, parent, symbol);

        /// Dựng <paramref name="build"/> mà không ghép row hẹp thành hai cột (mục Đã ghim: row có tay nắm và số thứ tự).
        internal void WithoutGrid(Action build)
        {
            var was = buildingGrid;
            buildingGrid = false;
            try { build(); }
            finally { buildingGrid = was; }
        }

        /// Gắn ghim cho row vừa dựng (như AttachActions). CommandsPage gọi cho mọi row của lệnh đăng ký, dòng Gần đây và Đã ghim.
        internal void AttachPin(PinTarget target)
        {
            if (spawnedRows.Count == 0 || target == null) return;
            var row = spawnedRows[spawnedRows.Count - 1];
            if (!row.TryGetComponent<RowPin>(out var pin)) pin = row.gameObject.AddComponent<RowPin>();
            pin.Attach(this, target, density == DebugHubDensity.Compact);
        }

        /// Row vừa dựng là ghim thứ <paramref name="index"/> của mục Đã ghim: tay nắm ở đầu row, số 1–9 trước nhãn ở Gọn.
        internal void AttachPinOrder(int index)
        {
            if (spawnedRows.Count == 0) return;
            var row = spawnedRows[spawnedRows.Count - 1];
            pinRows.Add(row);
            // Bộ ghim đặt sẵn chỉ đọc: không có tay nắm để xếp.
            if (Pins.ReadOnly)
            {
                if (row.label && density == DebugHubDensity.Compact && index < 9) row.label.text = PinBadge(index) + row.label.text;
                return;
            }
            var grip = EnsureGrip(row);
            grip.Panel = this;
            grip.Index = index;
            if (!row.label) return;
            var label = row.label.rectTransform;
            label.offsetMin = new Vector2(INSET + 76f, label.offsetMin.y);
            if (density == DebugHubDensity.Compact && index < 9) row.label.text = PinBadge(index) + row.label.text;
        }

        /// Số thứ tự trước nhãn (Gọn): số của phím Alt+N ở bước bàn phím.
        internal static string PinBadge(int index) => $"<color={Palette.MUTED}><size=80%>{index + 1}</size></color>  ";

        /// Ghim chết: nhãn mờ gạch ngang, dòng phụ "chưa có trong cảnh này". Bấm là báo lại ở dòng kết quả.
        internal void AddDeadPin(string label, Action onClick)
        {
            var row = Spawn(buttonTemplate, $"<color={Palette.MUTED}><s>{label}</s></color>", "chưa có trong cảnh này");
            row.button.onClick.AddListener(() => onClick?.Invoke());
        }

        private PinGrip EnsureGrip(DebugHubRow row)
        {
            var found = row.transform.Find(GRIP) as RectTransform;
            if (!found)
            {
                found = NewRect(GRIP, row.transform);
                found.anchorMin = Vector2.zero;
                found.anchorMax = new Vector2(0f, 1f);
                found.pivot = new Vector2(0f, 0.5f);
                found.sizeDelta = new Vector2(INSET + 76f, 0f);
                found.anchoredPosition = Vector2.zero;
                // Cả dải trái là vùng nắm, không chỉ nét chấm.
                found.gameObject.AddComponent<Image>().color = Color.clear;
                found.gameObject.AddComponent<PinGrip>();
                var holder = NewRect("Icon", found);
                holder.anchorMin = holder.anchorMax = holder.pivot = new Vector2(0.5f, 0.5f);
                holder.sizeDelta = new Vector2(56f, 56f);
                var icon = holder.gameObject.AddComponent<DebugHubIcon>();
                icon.raycastTarget = false;
                icon.symbol = DebugHubIcon.Symbol.Grip;
                icon.color = Palette.ToColor(Palette.MUTED);
            }
            found.gameObject.SetActive(true);
            return found.GetComponent<PinGrip>();
        }

        #region Toggle

        /// Bấm biểu tượng ghim: ghim / bỏ ghim đúng đối số của dòng lúc này.
        internal void TogglePin(PinTarget target)
        {
            var arguments = target.Arguments();
            if (arguments == null)
            {
                ShowResult($"{target.Name}: tham số chưa hợp lệ (hoặc là object), không ghim được.", true);
                return;
            }
            SetPinned(target, arguments, !Pins.Contains(target.Path, arguments));
        }

        /// Ghim / bỏ ghim một dòng lệnh rồi dựng lại trang (biểu tượng, mục Đã ghim). Ghim mới thì dock mở ra nếu đang thu gọn.
        internal void SetPinned(PinTarget target, string arguments, bool pin)
        {
            var label = Pins.LabelOf(target.Name, arguments, target.IsValue);
            if (pin)
            {
                if (!Pins.Add(target.Path, arguments)) return;
                PinDock.Collapsed = false;
                ShowResult($"Đã ghim \"{label}\"", false);
            }
            else
            {
                if (!Pins.Remove(target.Path, arguments)) return;
                ShowResult($"Đã bỏ ghim \"{label}\"", false);
            }
            Refresh();
        }

        /// Menu ghim của một dòng (giữ / chuột phải): Ghim / Bỏ ghim, Ghim preset, Copy dòng lệnh, Copy giá trị.
        internal void OpenPinMenu(PinTarget target)
        {
            if (target == null || !IsOpen) return;
            CancelLongPress(null);
            Push(PinMenu.For(target));
        }

        #endregion

        #region Long press

        internal void BeginLongPress(RowPin pin, PointerEventData data)
        {
            pressing = pin;
            pressData = data;
            pressStart = data.position;
            pressDue = Clock() + LONG_PRESS_SECONDS;
        }

        /// <paramref name="pin"/> null = huỷ bất kể row nào.
        internal void CancelLongPress(RowPin pin)
        {
            if (pin != null && pressing != pin) return;
            pressing = null;
            pressData = null;
        }

        /// Đủ giờ mà ngón tay chưa trượt, chưa thành kéo: mở menu, và cú nhấc tay sau đó không còn là một lần bấm row.
        private void TickLongPress(float now)
        {
            if (!pressing) return;
            if (pressData == null || pressData.dragging ||
                (pressData.position - pressStart).sqrMagnitude > LONG_PRESS_SLOP * LONG_PRESS_SLOP)
            {
                CancelLongPress(null);
                return;
            }
            if (now < pressDue) return;
            var target = pressing.Target;
            pressData.eligibleForClick = false;
            CancelLongPress(null);
            if (target != null) OpenPinMenu(target);
        }

        #endregion

        #region Reorder

        internal void BeginPinDrag(int index)
        {
            EndPinDragState();
            if (index < 0 || index >= pinRows.Count) return;
            dragFrom = dragTarget = index;
            PaintDrop(dragTarget, true);
        }

        /// Ngón tay / chuột đang ở <paramref name="screen"/>: ghim sẽ thả vào chỗ của row gần nhất.
        internal void DragPin(Vector2 screen, Camera eventCamera)
        {
            if (dragFrom < 0) return;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(content, screen, eventCamera, out var local)) return;
            var centers = new List<float>(pinRows.Count);
            foreach (var row in pinRows)
            {
                if (!row)
                {
                    centers.Add(float.NaN);
                    continue;
                }
                var rect = (RectTransform)row.transform;
                centers.Add(LocalTop(rect) - rect.rect.height * 0.5f);
            }
            var target = PinDropIndex(local.y, centers);
            if (target < 0 || target == dragTarget) return;
            PaintDrop(dragTarget, false);
            dragTarget = target;
            PaintDrop(dragTarget, true);
        }

        internal void EndPinDrag()
        {
            var from = dragFrom;
            var to = dragTarget;
            EndPinDragState();
            if (from >= 0 && to >= 0 && from != to) MovePin(from, to);
        }

        /// Row gần <paramref name="y"/> nhất (tâm row, toạ độ dọc của Content). -1 khi không có row.
        internal static int PinDropIndex(float y, IReadOnlyList<float> centers)
        {
            var best = -1;
            var distance = float.PositiveInfinity;
            for (var i = 0; i < centers.Count; i++)
            {
                if (float.IsNaN(centers[i])) continue;
                var d = Mathf.Abs(centers[i] - y);
                if (d >= distance) continue;
                distance = d;
                best = i;
            }
            return best;
        }

        /// Dời ghim rồi dựng lại trang. Kéo tay nắm thả ra gọi cái này; Alt+↑/↓ ở bước bàn phím cũng gọi.
        internal void MovePin(int from, int to)
        {
            if (!Pins.Move(from, to)) return;
            var index = Mathf.Clamp(to, 0, Pins.Count - 1);
            var pin = Pins.All[index];
            ShowResult($"Đã xếp lại: \"{Pins.LabelOf(pin.Name, pin.Arguments, false)}\" là ghim {index + 1}", false);
            Refresh();
        }

        private void EndPinDragState()
        {
            PaintDrop(dragTarget, false);
            dragFrom = dragTarget = -1;
        }

        private void PaintDrop(int index, bool on)
        {
            if (index < 0 || index >= pinRows.Count || !pinRows[index]) return;
            var row = pinRows[index];
            if (on)
            {
                OverlayOf(row, DROP_OVERLAY, DropTint).gameObject.SetActive(true);
                return;
            }
            var overlay = row.transform.Find(DROP_OVERLAY);
            if (overlay) overlay.gameObject.SetActive(false);
        }

        #endregion
    }
}
