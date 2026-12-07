using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
#if UNITY_IOS
using System.IO;
using UnityEditor.iOS.Xcode;
#endif

namespace Hlight.Debug.Hub.Editor
{
    /// Dấu hiệu kiểu trang gọi một IP trong LAN → iOS hỏi quyền mạng cục bộ (chỉ tester: request chỉ gửi
    /// sau cử chỉ bí mật). Thiếu khoá này thì hộp thoại không có lời giải thích.
    ///
    /// Phần sửa Info.plist chỉ compile khi nền tảng đang chọn là iOS (`UnityEditor.iOS.Xcode` chỉ có khi cài module iOS);
    /// luật "có thêm khoá không" (<see cref="Needed"/>) compile ở mọi nền tảng để test được.
    public class LocalNetworkUsage : IPostprocessBuildWithReport
    {
        internal const string KEY = "NSLocalNetworkUsageDescription";

        /// Lời trung tính: chuỗi này nằm trong mọi build App Store, đừng để nó kể là có công cụ ẩn.
        internal const string DESCRIPTION = "Kết nối tới máy chủ trong mạng nội bộ.";

        public int callbackOrder => 0;

        /// Chỉ bản iOS có hub mới cần lời xin quyền. `DEBUG_HUB_DISABLE`: không có hub thì không gọi mạng cục bộ, khỏi thêm.
        internal static bool Needed(BuildTarget platform, bool disabled) => platform == BuildTarget.iOS && !disabled;

        public void OnPostprocessBuild(BuildReport report)
        {
            if (!Needed(report.summary.platform, HubBuild.Disabled)) return;
#if UNITY_IOS
            AddKey(Path.Combine(report.summary.outputPath, "Info.plist"));
#endif
        }

#if UNITY_IOS
        /// Thêm khoá vào Info.plist của project Xcode. Game đã tự khai thì giữ lời của game. true khi có ghi.
        internal static bool AddKey(string plistPath)
        {
            var plist = new PlistDocument();
            plist.ReadFromFile(plistPath);
            if (plist.root.values.ContainsKey(KEY)) return false;
            plist.root.SetString(KEY, DESCRIPTION);
            plist.WriteToFile(plistPath);
            return true;
        }
#endif
    }
}
