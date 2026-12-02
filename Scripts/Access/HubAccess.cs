using System;
using System.Security.Cryptography;
using System.Text;
using UnityEngine;

namespace Hlight.Debug.Hub
{
    /// Hai quyền tách bạch (spec ① §3.1). Ghi log vô hình, chỉ nằm trong RAM, nên cấp rộng hơn mở hub:
    /// reviewer Apple cài sandbox giống hệt TestFlight — bị ghi log cũng không thấy gì, nhưng mở được hub
    /// (bong bóng, lắc) thì lộ.
    ///
    /// Cờ mở khoá là một chữ ký theo máy và theo version của app, không phải một số: sửa PlayerPrefs thành giá trị
    /// đoán được, hay chép PlayerPrefs của máy đã mở khoá sang máy khác, không mở được hub. Lên version mới thì chữ ký
    /// cũ hết hiệu lực — mở khoá được ở bản cũ không có nghĩa là mở được bản sau (đã vá lỗ đó). Khoá ký nằm trong build
    /// nên người chịu dịch ngược vẫn tính ra được: đây là nâng rào, không phải bí mật thật. Bản store không muốn có hub
    /// thì bật `DEBUG_HUB_DISABLE` (<see cref="HubBuild"/>).
    internal static class HubAccess
    {
        internal const string UNLOCK_KEY = "DebugHub.Unlock";

        /// Cờ của bản ≤ 4.0 (số 2, không ký): không còn được tin, đọc thấy thì xoá.
        internal const string LEGACY_UNLOCK_KEY = "DebugHub.AuthenticationState";

        /// ponytail: khoá ký cố định trong code. Đổi chuỗi này = mọi máy phải mở khoá lại.
        private static readonly byte[] SigningKey = Encoding.UTF8.GetBytes("Hlight.Debug.Hub/unlock/v1");

        /// Máy và version đang chạy. Test thay để giả máy khác / bản mới.
        internal static Func<string> Device { get; set; } = () => SystemInfo.deviceUniqueIdentifier;
        internal static Func<string> Version { get; set; } = () => Application.version;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Device = () => SystemInfo.deviceUniqueIdentifier;
            Version = () => Application.version;
        }

        /// Cờ mở hub: password hoặc dấu hiệu mạng công ty đã ghi, đúng máy này và đúng version này.
        internal static bool ReadUnlocked()
        {
            if (HubBuild.Disabled) return false;
            if (PlayerPrefs.HasKey(LEGACY_UNLOCK_KEY)) PlayerPrefs.DeleteKey(LEGACY_UNLOCK_KEY);
            var stored = PlayerPrefs.GetString(UNLOCK_KEY, string.Empty);
            return stored.Length > 0 && FixedTimeEquals(stored, Token(Device(), Version()));
        }

        /// Save ngay: mở khoá là việc một lần, app bị giết trước lần auto-save là mất.
        internal static void SaveUnlocked()
        {
            if (HubBuild.Disabled) return;
            PlayerPrefs.SetString(UNLOCK_KEY, Token(Device(), Version()));
            HubPrefs.Save();
        }

        /// Chữ ký của cặp (máy, version). Hai máy hay hai version khác nhau ra chữ ký khác nhau.
        internal static string Token(string device, string version)
        {
            using var hmac = new HMACSHA256(SigningKey);
            var hash = hmac.ComputeHash(Encoding.UTF8.GetBytes((device ?? string.Empty) + "\n" + (version ?? string.Empty)));
            return HubPassword.Hex(hash);
        }

        /// So không dừng ở ký tự sai đầu tiên: thời gian so không lộ bao nhiêu ký tự đầu đã đúng.
        internal static bool FixedTimeEquals(string a, string b)
        {
            if (a.Length != b.Length) return false;
            var diff = 0;
            for (var i = 0; i < a.Length; i++) diff |= a[i] ^ b[i];
            return diff == 0;
        }
    }
}
