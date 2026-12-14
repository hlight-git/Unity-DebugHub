using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace Hlight.Debug.Hub
{
    /// Trang xem đủ một giá trị chỉ đọc (row giá trị của trang duyệt / Objects) hay lời lỗi của một mục: row chỉ có một dòng cắt `…`,
    /// giá trị dài như JSON của remote config không đọc được ở đó. Chữ xuống dòng theo bề ngang; JSON (object / mảng) xuống dòng thụt
    /// bậc cho dễ đọc. Copy ở footer luôn lấy nguyên văn (không thụt bậc, không cắt).
    internal static class ValueDetailPage
    {
        /// Mỗi đoạn chữ là một Label: đoạn quá dài thì một Label vượt trần đỉnh của mesh chữ. Cắt theo dòng, mỗi đoạn tới chừng này
        /// ký tự.
        internal const int CHUNK_CHARS = 1500;

        // Thụt bậc bằng no-break space: dấu cách thường ở đầu dòng có thể bị gộp lúc xuống dòng.
        private const string INDENT = "    ";

        internal static DebugPage For(string label, string value, bool error)
        {
            var raw = value ?? "null";
            var title = error ? $"<color={Palette.BAD}>{LogText.Escape(label)}</color>" : LogText.Escape(label);
            var json = TryIndentJson(raw, out var indented);
            var shown = json ? indented : raw;
            var subtitle = $"{raw.Length} ký tự" + (json ? " · JSON" : string.Empty) + (error ? " · lỗi" : string.Empty);
            return new DebugPage(title, panel =>
            {
                var cut = shown.Length > LogText.DETAIL_CHARS;
                var body = cut ? shown.Substring(0, LogText.DETAIL_CHARS) : shown;
                foreach (var chunk in Chunks(body))
                {
                    var text = LogText.Escape(chunk);
                    panel.AddText(error ? $"<color={Palette.BAD}>{text}</color>" : text);
                }
                if (body.Length == 0) panel.AddText($"<color={Palette.MUTED}>(chuỗi rỗng)</color>");
                if (cut)
                    panel.AddText($"<color={Palette.DIM}>… còn {shown.Length - LogText.DETAIL_CHARS} ký tự – Copy để lấy đủ</color>");
                panel.ShowBar(null, null, "Copy", () =>
                {
                    GUIUtility.systemCopyBuffer = raw;
                    panel.ShowResult($"đã copy {label}", false);
                }, null, null);
            }, searchable: false, subtitle: subtitle, fixedHeight: true);
        }

        /// Cắt theo dòng thành các đoạn tới <see cref="CHUNK_CHARS"/> ký tự; dòng dài hơn thì cắt giữa dòng.
        internal static List<string> Chunks(string text)
        {
            var chunks = new List<string>();
            var current = new StringBuilder();
            foreach (var line in text.Split('\n'))
            {
                var rest = line;
                while (rest.Length > CHUNK_CHARS)
                {
                    Flush(chunks, current);
                    chunks.Add(rest.Substring(0, CHUNK_CHARS));
                    rest = rest.Substring(CHUNK_CHARS);
                }
                if (current.Length > 0 && current.Length + 1 + rest.Length > CHUNK_CHARS) Flush(chunks, current);
                if (current.Length > 0) current.Append('\n');
                current.Append(rest);
            }
            Flush(chunks, current);
            return chunks;
        }

        private static void Flush(List<string> chunks, StringBuilder current)
        {
            if (current.Length == 0) return;
            chunks.Add(current.ToString());
            current.Clear();
        }

        /// JSON object / mảng (theo dấu ngoặc ở hai đầu, ngoặc khớp, chuỗi đóng đủ) thành từng dòng thụt bậc; không phải thì false.
        /// Chỉ đổi khoảng trắng ngoài chuỗi: nội dung chuỗi giữ nguyên.
        internal static bool TryIndentJson(string text, out string indented)
        {
            indented = null;
            var t = text.Trim();
            if (t.Length < 2) return false;
            var open = t[0];
            var close = t[t.Length - 1];
            if (!((open == '{' && close == '}') || (open == '[' && close == ']'))) return false;

            var output = new StringBuilder(t.Length * 2);
            var depth = 0;
            var inString = false;
            var escaped = false;
            for (var i = 0; i < t.Length; i++)
            {
                var c = t[i];
                if (inString)
                {
                    output.Append(c);
                    if (escaped) escaped = false;
                    else if (c == '\\') escaped = true;
                    else if (c == '"') inString = false;
                    continue;
                }
                switch (c)
                {
                    case '"':
                        inString = true;
                        output.Append(c);
                        break;
                    case '{':
                    case '[':
                        depth++;
                        output.Append(c);
                        // Rỗng ({} / []): giữ một dòng.
                        if (NextSignificant(t, i + 1) is '}' or ']') break;
                        NewLine(output, depth);
                        break;
                    case '}':
                    case ']':
                        depth--;
                        if (depth < 0) return false;
                        if (PreviousSignificant(t, i - 1) is not ('{' or '[')) NewLine(output, depth);
                        output.Append(c);
                        break;
                    case ',':
                        output.Append(c);
                        NewLine(output, depth);
                        break;
                    case ':':
                        output.Append(": ");
                        break;
                    default:
                        if (!char.IsWhiteSpace(c)) output.Append(c);
                        break;
                }
            }
            if (inString || depth != 0) return false;
            indented = output.ToString();
            return true;
        }

        private static void NewLine(StringBuilder output, int depth)
        {
            output.Append('\n');
            for (var i = 0; i < depth; i++) output.Append(INDENT);
        }

        private static char NextSignificant(string text, int from)
        {
            for (var i = from; i < text.Length; i++)
                if (!char.IsWhiteSpace(text[i])) return text[i];
            return '\0';
        }

        private static char PreviousSignificant(string text, int from)
        {
            for (var i = from; i >= 0; i--)
                if (!char.IsWhiteSpace(text[i])) return text[i];
            return '\0';
        }
    }
}
