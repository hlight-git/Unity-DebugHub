using System;
using System.Text;

namespace Hlight.Debug.Hub
{
    /// Page nhập liệu cho ActionNode nhiều tham số.
    ///
    /// Giá trị nằm ở DebugRegistry.ArgsByKey chứ không phải trong closure: page được dựng lại mỗi
    /// lần điều hướng (kể cả khi back từ page chọn enum) nên để trong closure là mất cái vừa nhập,
    /// và giữ ở registry thì lần sau vào không phải gõ lại.
    internal static class ParamsPage
    {
        public static DebugPage For(ActionNode node, Action<DebugNode, string[]> run)
        {
            return new DebugPage(node.Label, panel =>
            {
                var values = DebugRegistry.ArgsFor(node);
                var path = DebugRegistry.PathOf(node);
                UnityEngine.UIElements.Label preview = null;

                if (!string.IsNullOrEmpty(node.Description)) panel.AddText(node.Description);

                for (var i = 0; i < node.Parameters.Length; i++)
                {
                    var index = i;
                    var parameter = node.Parameters[index];
                    panel.AddField(parameter.Name, parameter.Type, values[index], value =>
                    {
                        values[index] = value;
                        DebugRegistry.StoreArgs(node, values);
                        if (preview != null) preview.text = Preview(path, node, values);
                        panel.SetBarPrimaryEnabled(Valid(node, values));
                    }, allowVars: true);
                }

                if (node.Awaitable)
                {
                    panel.AddToggle("Chờ kết quả", DebugRegistry.AwaitEnabled(node),
                        on => DebugRegistry.SetAwait(node, on),
                        "Tắt thì chỉ gọi rồi thôi, in ra chính object Task/UniTask.");
                }

                // Đúng chuỗi DebugHub.Execute nhận: thấy trước lệnh sắp chạy, và học luôn cú pháp gõ tay. Node con của
                // folder động không có path thì không có dòng này.
                if (path != null)
                {
                    panel.AddSection("Lệnh sẽ chạy");
                    preview = panel.AddText(Preview(path, node, values));
                }

                panel.ShowBar(null, null, "Chạy", () =>
                {
                    for (var i = 0; i < values.Length; i++)
                    {
                        if (DebugValues.TryParse(values[i], node.Parameters[i].Type, out _, out var error, allowVars: true)) continue;
                        panel.ShowResult($"{node.Parameters[i].Name}: {error}", true);
                        return;
                    }
                    run(node, (string[])values.Clone());
                }, null, null);
                panel.SetBarPrimaryEnabled(Valid(node, values));
            }, searchable: false, subtitle: FolderOf(node));
        }

        /// Ô nào kiểm được ngay (số, enum, vector…) mà sai thì chưa cho chạy. Kiểu cần quét scene (GameObject, Component)
        /// chỉ kiểm lúc bấm Chạy, như ô nhập.
        private static bool Valid(ActionNode node, string[] values)
        {
            for (var i = 0; i < values.Length; i++)
            {
                var type = node.Parameters[i].Type;
                if (!DebugValues.IsInlineValue(type)) continue;
                if (!DebugValues.TryParse(values[i], type, out _, out _, allowVars: true)) return false;
            }
            return true;
        }

        /// Giá trị parse được thì mã hoá như nút repeat ghi (quote, escape); `$biến` và giá trị còn sai thì hiện nguyên chữ
        /// đang gõ — dòng này là để đọc, không phải để chạy lại.
        private static string Preview(string path, ActionNode node, string[] values)
        {
            var line = new StringBuilder(path);
            for (var i = 0; i < values.Length; i++)
            {
                var text = values[i] ?? string.Empty;
                var type = node.Parameters[i].Type;
                if (!text.StartsWith("$") && DebugValues.TryParse(text, type, out var parsed, out _) &&
                    DebugValues.TryToArgument(parsed, type, out var encoded))
                    text = encoded;
                line.Append(' ').Append(text.Length == 0 ? "?" : text);
            }
            return $"<color={Palette.MUTED}>{LogText.Escape(line.ToString())}</color>";
        }

        /// Thư mục chứa lệnh, cùng dạng với trang thư mục (Commands › hub › bench): tiêu đề chỉ còn tên lá.
        private static string FolderOf(DebugNode node)
        {
            var path = DebugRegistry.PathOf(node);
            var cut = path?.LastIndexOf('.') ?? -1;
            return cut < 0 ? null : "Commands › " + path.Substring(0, cut).Replace(".", " › ");
        }
    }
}
