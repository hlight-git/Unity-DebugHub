using System;
using UnityEngine;

namespace Hlight.Debug.Hub
{
    /// Xác nhận hai lần bấm của lệnh `.Confirms()`, dùng chung cho row của panel và chip của dock: bấm lần đầu chỉ "lên cò" chỗ vừa
    /// bấm (nền đỏ, chữ <see cref="PREFIX"/>…, <see cref="SECONDS"/> giây), bấm lần hai trên **cùng chỗ** trong hạn mới chạy. Một
    /// lúc chỉ một chỗ lên cò: lên cò chỗ khác thì chỗ cũ gỡ. Chỉ giữ thời gian và chỗ đang lên cò; vẽ do người dùng lớp này (paint).
    internal sealed class Arming
    {
        internal const float SECONDS = 2.5f;
        internal const string PREFIX = "Bấm lần nữa: ";

        /// Nền đỏ mờ của chỗ đang lên cò.
        internal static readonly Color Tint = new(0.90f, 0.28f, 0.30f, 0.32f);

        private readonly Action<object, bool> paint;
        private float until;

        /// paint(chỗ, true) khi lên cò, paint(chỗ, false) khi gỡ (hết hạn, bấm lần hai, lên cò chỗ khác).
        internal Arming(Action<object, bool> paint) => this.paint = paint;

        /// Chỗ đang lên cò; null khi không có.
        internal object Armed { get; private set; }

        /// Một lần bấm. true = chạy ngay (không cần xác nhận, hoặc là lần bấm thứ hai); false = vừa lên cò, chưa chạy.
        internal bool Press(object target, bool confirm, float now)
        {
            if (!confirm) return true;
            if (Armed != null && ReferenceEquals(Armed, target))
            {
                Disarm();
                return true;
            }
            Arm(target, now);
            return false;
        }

        internal void Arm(object target, float now)
        {
            Disarm();
            Armed = target;
            until = now + SECONDS;
            paint?.Invoke(target, true);
        }

        /// Gỡ chỗ đang lên cò khi quá hạn. Gọi mỗi frame (hoặc test gọi tay với giờ tự chọn).
        internal void Tick(float now)
        {
            if (Armed != null && now >= until) Disarm();
        }

        internal void Disarm()
        {
            var target = Armed;
            Armed = null;
            if (target != null) paint?.Invoke(target, false);
        }

        /// Quên mà không vẽ lại: chỗ đó sắp bị tái dùng (row về pool tự trả nhãn và nền).
        internal void Forget() => Armed = null;
    }
}
