namespace Hlight.Debug.Hub
{
    /// Off đứng đầu để `default(Status)` đọc là Off (không có trạng thái), không phải Good.
    public enum StatusLevel { Off, Good, Warn, Bad }

    /// Trạng thái ngắn có mức cho Node.Status: chấm màu + chữ. Màu theo mức nằm ở USS (--hub-accent/warn/bad/dim), project
    /// ghi đè được — không lấy từ Palette.
    public readonly struct Status
    {
        public StatusLevel Level { get; }
        public string Text { get; }

        public Status(StatusLevel level, string text)
        {
            Level = level;
            Text = text ?? string.Empty;
        }

        public static Status Good(string text) => new(StatusLevel.Good, text);
        public static Status Warn(string text) => new(StatusLevel.Warn, text);
        public static Status Bad(string text) => new(StatusLevel.Bad, text);
        public static Status Off(string text) => new(StatusLevel.Off, text);
    }
}
