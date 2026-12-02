using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace Hlight.Debug.Hub
{
    /// Xác nhận hai lần bấm (`.Confirms()`) thay trang xác nhận khi chạy từ một row, và hẹn giờ của row (gỡ lên cò, tooltip).
    /// P3b: row nhập ngay trên dòng (−/+, nút chọn, ô đối số + ▶, chip) thêm vào đây.
    public partial class DebugHubPanel
    {
        /// Giờ thật dùng cho lên cò / giữ dòng / hẹn giờ. Test thay bằng đồng hồ giả.
        internal static Func<float> Clock = () => Time.unscaledTime;

        private Arming rowArming;
        private string armedLabel;

        /// Chỗ trong row đang lên cò (null = nút chạy / cả row; `preset:i` = nút đặt sẵn thứ i) và chữ của nó trên nhãn lên cò.
        private string armedKey;
        private string armingNote;
        private string armedNote;
        private bool confirmedRun;

        /// Xác nhận hai lần bấm trên row; cùng một lớp với chip của dock.
        private Arming RowArming => rowArming ??= new Arming(PaintArmed);

        /// Lệnh đang chạy là lần bấm thứ hai của xác nhận trên row: trang xác nhận không hiện nữa.
        internal bool IsConfirmed => confirmedRun;

        /// Row đang lên cò, null khi không có. Test đọc.
        internal DebugHubRow ArmedRow => rowArming?.Armed as DebugHubRow;

        #region Timers

        /// Hẹn giờ của row: gỡ "lên cò" quá hạn, tooltip. Update gọi mỗi frame;
        /// test gọi tay.
        internal void TickTimers()
        {
            var now = Clock();
            rowArming?.Tick(now);
            TickTooltip(now);
        }

        /// Đang lên cò: trang Live bỏ nhịp dựng lại (mất cò = bấm lần hai thành lần đầu).
        private bool InlineBusy => rowArming?.Armed != null;

        #endregion

        #region Confirm

        /// Chạy <paramref name="run"/> như đã qua bước xác nhận: CommandsPage.Run / NodeRenderer.RunInspect không mở trang xác
        /// nhận trong lúc này. Đồng bộ — cờ tắt ngay khi run xong.
        internal void RunConfirmed(Action run)
        {
            var was = confirmedRun;
            confirmedRun = true;
            try { run?.Invoke(); }
            finally { confirmedRun = was; }
        }

        /// Bấm một row chạy lệnh. Không cần xác nhận thì chạy ngay; cần (`.Confirms()`) thì bấm lần đầu "lên cò" row (nền đỏ, chữ
        /// "Bấm lần nữa: …", <see cref="Arming.SECONDS"/> giây), bấm lần hai trên cùng row mới chạy. Chạy thì row loé.
        ///
        /// <paramref name="key"/>: chỗ bấm trong row (nút đặt sẵn). Lần hai phải đúng chỗ đã lên cò: bấm `+1k` rồi `+10k` là lên cò
        /// lại cho `+10k`, không chạy. <paramref name="note"/> đứng sau "Bấm lần nữa:" trên nhãn.
        internal void ArmOrRun(DebugHubRow row, bool confirm, Action run, string key = null, string note = null)
        {
            if (confirm && row != null && ReferenceEquals(RowArming.Armed, row) && armedKey != key) RowArming.Disarm();
            armingNote = note;
            if (!RowArming.Press(row, confirm, Clock()))
            {
                armedKey = key;
                return;
            }
            armedKey = null;
            // Loé trước khi chạy: lệnh đóng panel thì row rời panel theo, không sao.
            row?.Flash();
            if (confirm) RunConfirmed(run);
            else run?.Invoke();
        }

        private void PaintArmed(object target, bool armed)
        {
            if (target is not DebugHubRow row) return;
            if (armed)
            {
                armedNote = armingNote;
                armedLabel = row.label?.text;
                if (row.label != null) row.label.text = ArmedText(armedLabel);
                row.SetArmed(true);
                return;
            }
            if (row.label != null && armedLabel != null) row.label.text = armedLabel;
            armedLabel = null;
            row.SetArmed(false);
        }

        private string ArmedText(string label) =>
            Arming.PREFIX + (string.IsNullOrEmpty(armedNote) ? string.Empty : armedNote + " · ") + label;

        #endregion
    }
}
