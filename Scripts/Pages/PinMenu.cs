using System;
using UnityEngine;

namespace Hlight.Debug.Hub
{
    /// Menu ghim của một dòng lệnh (giữ dòng 0,45 s ở Thoáng, chuột phải ở Gọn): một trang như trang `…`, chọn xong tự lùi.
    ///
    /// "Ghim" ở đây luôn là **ghim ra màn hình** (dock + mục Đã ghim). Đưa một address vào Objects là "Theo dõi" — nút `…` của row
    /// giá trị, không nằm trong menu này.
    internal static class PinMenu
    {
        internal static DebugPage For(PinTarget target)
        {
            return new DebugPage(target.Name, page =>
            {
                // Mô tả đầy đủ (row chỉ còn một / hai dòng, có khi là trạng thái): dòng chữ đầu menu, không bấm được.
                var description = target.Node?.Description;
                if (!string.IsNullOrEmpty(description)) page.AddText(Palette.Wrap(description, TextStyle.Note));

                var arguments = target.Arguments();
                if (arguments == null)
                {
                    page.AddText(Palette.Wrap("Tham số đang nhập chưa hợp lệ (hoặc là object): sửa trên dòng rồi ghim lại.",
                        TextStyle.Warn));
                }
                else
                {
                    var pinned = Pins.Contains(target.Path, arguments);
                    var label = Pins.LabelOf(target.Name, arguments, target.IsValue);
                    page.AddButton(pinned ? "Bỏ ghim" : arguments.Length > 0 ? $"Ghim \"{label}\"" : "Ghim ra màn hình", () =>
                    {
                        page.Pop();
                        page.SetPinned(target, arguments, !pinned);
                    });
                }

                // Giá trị ghi được: ghim thêm một nút gán đúng giá trị đang có (`Coin = 50000`), bên cạnh điều khiển sống.
                if (target.Fixed == null && target.Node is ValueNode value && value.Set != null && TryCurrent(value, out var current))
                {
                    var preset = Pins.Contains(target.Path, current);
                    var presetLabel = Pins.LabelOf(target.Name, current, true);
                    page.AddButton(preset ? $"Bỏ ghim preset \"{presetLabel}\"" : $"Ghim preset \"{presetLabel}\"", () =>
                    {
                        page.Pop();
                        page.SetPinned(target, current, !preset);
                    });
                }

                // Widget không chạy được: không có dòng lệnh để copy; có bản đọc gọn thì copy chữ đó.
                if (target.Node is WidgetNode widget)
                {
                    if (!string.IsNullOrEmpty(WidgetReadout.Read(widget)))
                    {
                        page.AddButton("Copy giá trị", () =>
                        {
                            GUIUtility.systemCopyBuffer = WidgetReadout.Read(widget) ?? string.Empty;
                            page.Pop();
                            page.ShowResult($"đã copy {target.Name}", false);
                        });
                    }
                    return;
                }

                var line = target.Line(arguments ?? target.Fixed);
                page.AddButton("Copy dòng lệnh", () =>
                {
                    GUIUtility.systemCopyBuffer = line;
                    page.Pop();
                    page.ShowResult($"đã copy {LogText.Escape(line)}", false);
                });

                if (target.Node is ValueNode shown)
                {
                    page.AddButton("Copy giá trị", () =>
                    {
                        string text;
                        try { text = DebugValues.ToText(shown.Get()); }
                        catch (Exception exception)
                        {
                            page.ShowResult($"{target.Name}: {exception.Unwrap().Message}", true);
                            return;
                        }
                        GUIUtility.systemCopyBuffer = text;
                        page.Pop();
                        page.ShowResult($"đã copy {target.Name}", false);
                    });
                }
            }, searchable: false, subtitle: target.Path);
        }

        /// Giá trị hiện tại thành một đối số lưu được (string `$x` thành `$$x`, có dấu cách thì bọc nháy). false: getter ném,
        /// hoặc giá trị là reference.
        private static bool TryCurrent(ValueNode node, out string argument)
        {
            argument = null;
            object current;
            try { current = node.Get(); }
            catch (Exception) { return false; }
            return DebugValues.TryToArgument(current, node.Declared, out argument);
        }
    }
}
