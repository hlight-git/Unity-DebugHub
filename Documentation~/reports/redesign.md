# Redesign UI/UX (spec ⑧) — trước / sau

Ngày 2026-10-20. 4.0.0 (28eaa51) → 5.0.0 (nhánh `redesign`). Chụp bằng `Tests/Editor/HubShots.cs` trong Play mode của
Editor, canvas 1080×2400, ảnh thu nửa. Bộ đủ: `redesign/before/` và `redesign/after/`; ảnh từng phase ở `redesign/p1…p7/`.

Ảnh "sau" chụp trong Editor Windows nên chữ nội dung là **Segoe UI** (font OS, P7). Trên Android sẽ là Roboto, iOS là
SF / Helvetica Neue — **chưa kiểm trên máy thật**.

| Trang | Ảnh |
|---|---|
| Gốc Lệnh (ô tìm luôn mở, Vừa chạy, sao ở đầu row, tab bar) | ![](redesign/compare-root-recent.jpg) |
| Nhập tham số (nút Chạy ở footer, Lệnh sẽ chạy) | ![](redesign/compare-params.jpg) |
| Inspect Camera (giá trị cùng dòng, khối row) | ![](redesign/compare-member.jpg) |
| Log (chip bật/tắt, vạch màu mức) | ![](redesign/compare-log.jpg) |
| Chi tiết log | ![](redesign/compare-log-detail.jpg) |
| Trợ giúp (tiêu đề mục, font OS) | ![](redesign/compare-help.jpg) |

Cảnh chỉ có ở bản sau: `after/folder.jpg` (ô đầu ▶ / thùng rác / ô số cùng dòng / switch), `after/confirm.jpg`
(Huỷ | Chạy đỏ), `after/toast.jpg` (✓/✕ + Log ›).

## Đo theo tiêu chí của spec

| # | Tiêu chí | Kết quả |
|---|---|---|
| T1 | Thấy nhiều hơn, nhận ra loại row | Camera: 12 member thấy đủ trên một màn (trước 8). Loại row nói bằng ô đầu (▶ / thùng rác / thư mục), Help bỏ câu "tên màu xanh ngọc là chạy". |
| T2 | Một tay, đổi khu một chạm | Tab bar ở đáy. `prefs › set` → Log → quay lại `prefs › set`: 2 chạm (trước: lùi 2 lần, bấm Log, lùi, mở lại 2 tầng = 6). |
| T3 | Tương phản, vùng chạm | Chữ lỗi 6.1:1 (3.3), rãnh switch tắt 3.1:1 (2.2), chữ trắng trên nút chính 5.9 / nút phá 5.0. Row và nút icon ≥ 132 (giữ). |
| T4 | Không nặng build, không sửa project | 0 asset mới (font OS lấy từ máy). Chỉ sửa trong package. |
| T5 | Theme Override đổi được hết màu | Màu literal chỉ còn ở `UI/Tokens.uss` + mặc định trong `Palette.cs`; rich text đọc lại biến (test `ThemeOverride_AlsoRecolorsRichText`). |
| T6 | Giữ quyết định đã chốt | Bubble dọc kiểu IDC cỡ cố định, repeat dưới entry thẳng mép, không `:hover`, window neo trên — không đổi. |

Test EditMode: 526 (4.0.0) → 543, xanh hết.

## Còn lại — cần máy thật

- **Cổng P7 (font OS)**: Redmi K70 Pro + một iPhone — đủ dấu tiếng Việt ở log và nhãn, thời gian tạo font lần đầu, bộ
  nhớ atlas sau 5 phút cuộn log, chữ không nhoè ở cỡ caption. Trượt: tắt `HubDocument › System Font` (không cần revert).
- Checklist P9: bàn phím ảo có che ô đang gõ không (tab bar bị che lúc gõ là chấp nhận), cảm giác kéo / cuộn, tab bar
  nằm trong vùng ngón cái, tương phản ngoài nắng.
- Sau cổng P7: đo lại `LogView.ROW_HEIGHT` (đang 176, chữ font OS nhỏ hơn nên row log còn dư chỗ).
