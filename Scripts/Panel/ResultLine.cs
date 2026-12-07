using System.Collections.Generic;
using UnityEngine;

namespace Hlight.Debug.Hub
{
    /// Khi nào chạy xong một lệnh thì hiện dòng kết quả. Luật (README › Dòng kết quả): **lỗi luôn hiện**; chạy thành công thì
    /// không hiện gì — row / chip loé lên đã là phản hồi — trừ khi node xin bằng `.Reports()` hoặc người dùng bật "Tất cả"
    /// (`hub.results`, `⋯`). `.Silent()` là không bao giờ (trừ lỗi). Giá trị gán từ row, −/+, chip không bao giờ in khi thành công.
    ///
    /// Chế độ lưu PlayerPrefs `DebugHub.ResultLine`, đọc lần đầu có người hỏi — máy chưa chạy lệnh nào không đọc gì.
    internal static class ResultLine
    {
        internal const string KEY = "DebugHub.ResultLine";

        /// Tên hai chế độ như hiện ở `hub.results` và `⋯`. Cũng là giá trị lưu.
        internal const string ERRORS = "Lỗi";
        internal const string ALL = "Tất cả";

        internal static readonly IReadOnlyList<string> Options = new[] { ERRORS, ALL };

        /// Bản trong RAM của kho này, giữ ở HubState (thay cả bộ là đọc lại HubStore).
        internal sealed class State
        {
            internal bool? savedAll;
        }

        private static State S => HubState.Current.Saved.resultLine;

        /// Bật "Tất cả": lệnh thành công mà có in gì cũng hiện. Mặc định tắt.
        internal static bool All
        {
            get => S.savedAll ??= HubStore.GetString(KEY, ERRORS) == ALL;
            set
            {
                if (All == value) return;
                S.savedAll = value;
                HubStore.SetString(KEY, value ? ALL : ERRORS);
                HubPrefs.Save();
            }
        }

        /// Chế độ dạng chữ (`Lỗi` / `Tất cả`) cho row chọn.
        internal static string Mode
        {
            get => All ? ALL : ERRORS;
            set => All = value == ALL;
        }

        /// Quên bản đã đọc: lần hỏi kế tiếp đọc lại PlayerPrefs. Cho test.
        internal static void Unload() => S.savedAll = null;
    }
}
