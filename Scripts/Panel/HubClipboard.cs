using System;
using UnityEngine;

namespace Hlight.Debug.Hub
{
    /// Clipboard của hub, qua một cửa để test thay được (`GUIUtility.systemCopyBuffer` trong EditMode là clipboard thật của máy dev).
    internal static class HubClipboard
    {
        private static Func<string> read = () => GUIUtility.systemCopyBuffer;
        private static Action<string> write = text => GUIUtility.systemCopyBuffer = text;

        internal static string Text
        {
            get => read();
            set => write(value);
        }

        /// Test: thay clipboard bằng hai hàm của mình. Gọi <see cref="Reset"/> lúc TearDown.
        internal static void Use(Func<string> getter, Action<string> setter)
        {
            read = getter;
            write = setter;
        }

        internal static void Reset()
        {
            read = () => GUIUtility.systemCopyBuffer;
            write = text => GUIUtility.systemCopyBuffer = text;
        }
    }
}
