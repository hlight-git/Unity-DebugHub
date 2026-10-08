# Spec ⑦ — Trang Live vá row tại chỗ (giai đoạn 2 của spec ⑥)

Ngày: 2026-10-08. User đã duyệt trong chat theo ba phần (cơ chế vá, từng loại row, biên + test + đo). Nền: nhánh `uitk`
(eb94858). Không đổi API public.

## 1. Vì sao

Mỗi `Refresh()` — nhịp Live 4 lần/giây, cùng vài chỗ khác — xoá sạch row rồi dựng lại. Đo trên trang demo
`hub.demo.widgets` (Editor, 15 row):

- frame có nhịp dựng lại 12.0 ms (trung vị) so với frame thường 9.3 ms; rác GC ~30 KB mỗi nhịp → user thấy "cả trang khựng
  định kỳ";
- row bị gỡ dưới tay người dùng: đã phải vá từng chỗ (giữ vị trí khi kéo lố biên, row công tắc dùng Clickable, Live bỏ nhịp
  khi giữ pointer / khi gõ).

Spec ⑥ §6 để giai đoạn 2 với điều kiện "trang Live thật khựng mỗi 0.25 s" — user đã báo đúng triệu chứng đó.

Tiêu chí:

1. Nhịp Live mà cấu trúc trang không đổi: không tạo / không gỡ element nào; rác GC chỉ còn phần chuỗi dữ liệu.
2. Element dưới tay (nút đang nhấn, ô đang gõ, chỗ đang kéo) không bao giờ bị nhịp Live gỡ — các luật "Live bỏ nhịp" chỉ còn
   là lưới an toàn.
3. Callback của row chạy theo node mới nhất, không đóng băng ở lần dựng đầu (cùng hợp đồng với widget).
4. Cấu trúc đổi (thêm / bớt / đổi thứ tự / đổi loại row): vẫn đúng, bằng cách quay về dựng lại toàn bộ như hiện nay.
5. Không đổi API: `Add*`, `NodeRenderer`, code project giữ nguyên.
6. Đo được trước / sau.

## 2. Cơ chế

**Khi nào vá.** Điều hướng (Push, Pop, Replace, ShowFromRoot, đổi `Query`, `ChangePage`) vẫn gọi `Rebuild` — dựng lại toàn
bộ. Chỉ `Refresh()` thử vá, trừ trang Log (`page.IsLog`: danh sách log có `logView.Tick` riêng). Nơi gọi `Refresh`: nhịp
Live, `RefreshLater` (trang Duyệt), bấm sao yêu thích, gỡ trong Objects, ghim, `hub.bench.rows`.

**Một lượt vá.**

1. Chạy lại `page.Build` (hoặc `page.Search` khi đang tìm) — cùng đường code với `Rebuild`, nhưng không gọi `Clear()`. Panel
   giữ con trỏ `patchCursor` chạy từ row đầu.
2. Mỗi `Add*` gọi `Acquire(kind, key, out fresh)`:
   - đang vá và `spawnedRows[patchCursor]` có cùng `kind` + `key` → trả row đó, `fresh = false`, tiến con trỏ;
   - đang vá mà lệch → đánh dấu `patchFailed`; từ đó `Acquire` trả một row tạm không gắn vào cây (để code trang không lỗi,
     `AddText` vẫn có `Label` để trả);
   - không vá (dựng lại toàn bộ) → `Spawn` row mới, `fresh = true`.
3. Hết hàm dựng mà `patchCursor != spawnedRows.Count` (trang ngắn lại) → lệch.
4. Lệch, hoặc trang ném exception lúc vá → `Rebuild()` như hiện nay (gồm cả luật giữ vị trí cuộn khi đang lố biên).
5. Vá thành công: không row nào bị gỡ → không gọi `RestoreScroll`. Widget: `BeginWidgets` / `EndWidgets` chạy quanh lượt vá
   như quanh `Rebuild`; element của widget nằm yên trong row cũ (không tháo ra gắn lại).

**Khoá.** `kind` = loại row (`button`, `action`, `primary`, `error`, `nav`, `choice`, `copy`, `text`, `toggle`, `input`,
`widget`); `key` = nhãn gốc nơi gọi truyền vào (không phải chuỗi hiển thị — mô tả, chữ phụ, giá trị không nằm trong khoá).
Riêng `text`: khoá theo vị trí (nội dung thường chính là dữ liệu). `input`: chỉ nhãn (nối tên kiểu vào khoá tốn chuỗi mỗi
nhịp) — cùng nhãn mà đổi kiểu là lệch, xem §3. `widget`: khoá của khe widget.

**Header / footer.** Phần đặt header của `Rebuild` (tiêu đề, nút back / tìm / công cụ / `…`, badge log, subtitle, chiều cao
window) tách thành một hàm chung, chạy ở cả hai đường — chỉ gán giá trị, không tạo element. Footer: trang gọi `ShowBar` thì
`footer.Set` (vốn cập nhật tại chỗ); lượt vá mà trang không gọi `ShowBar` thì ẩn footer — như `Clear()` đang làm.

## 3. Từng loại row

Mỗi `Add*` theo một khuôn: `Acquire` → nếu `fresh` thì tạo element và đăng ký sự kiện **một lần**, sự kiện gọi qua field
của row → phần "điền" (chữ, giá trị, callback) chạy cả lúc dựng mới lẫn lúc vá.

`DebugHubRow` thêm field `internal`: `kind`, `key`, `onClick` (`Action`), `onToggle` (`Action<bool>`), `onMore` (`Action`),
và trạng thái ô nhập (`onChanged`, `onSubmit`, giá trị đang chốt, kiểu, `allowVars`, nhãn báo lỗi). Element luôn gọi qua các
field này.

| Hàm | `kind` / `key` | Lượt vá cập nhật |
|---|---|---|
| `AddButton`, `AddAction`, `AddPrimary`, `AddError` | loại / nhãn | chữ (nhãn + mô tả), `onClick` |
| `AddNavigation` | `nav` / nhãn | chữ, chữ phụ, `onClick` (Push trang mới) |
| `AddChoice` | `choice` / nhãn gốc | chữ "nhãn: **giá trị**" (qua Escape), `onClick` (trang chọn mới) |
| `AddCopyRow` | `copy` / nhãn | giá trị (qua Escape), `onClick` copy giá trị mới |
| `AddText` | `text` / vị trí | nội dung, ẩn khi rỗng; trả `Label` |
| `AddToggle` | `toggle` / nhãn | chữ, giá trị (`SetValueWithoutNotify`, không bắn sự kiện), `onToggle` |
| `AddField` (ô nhập) | `input` / nhãn | chữ, trạng thái ô; giá trị + class `--invalid` **chỉ khi ô không focus** |
| `AddWidget` | `widget` / khoá widget | như hiện nay (khe widget) |
| `AttachActions`, `AttachTrailingAction` | theo row vừa lấy | `onMore`; nút sao: icon + màu |
| `AttachSwatch` | theo row vừa lấy | màu |
| `AddPaged` | tổ hợp các hàm trên | tự vá theo |

Lệch (→ dựng lại toàn bộ): khác `kind` hoặc `key`; khác số row; phần gắn thêm (`…`, chữ phụ, ô màu) có ở lượt này mà không
có ở lượt trước hoặc ngược lại; ô nhập cùng nhãn mà đổi kiểu (bàn phím, placeholder, cách parse khác); ô nhập không focus
chuyển giữa rỗng ↔ có chữ (class chữ gợi ý chỉ được tính lúc gán placeholder).

## 4. Biên

- Ô đang gõ: lượt vá không đè giá trị, không gỡ ô → focus và bàn phím ảo còn nguyên; `Refresh` ngoài nhịp Live (gợi ý trang
  Duyệt) cũng không cướp focus.
- Đang nhấn / đang kéo: element không bị gỡ; `LiveRefreshPaused` giữ lại làm lưới an toàn cho đường dựng lại.
- Trang ném exception lúc vá: dựng lại → dòng "Trang này bị lỗi"; cùng lỗi chỉ log một lần (`lastBuildError`).
- Trang có cấu trúc đổi mỗi nhịp: lượt nào cũng lệch → chạy hàm dựng hai lần mỗi nhịp, tệ hơn hiện nay một chút. Chấp nhận:
  trang Live của game hiện có cấu trúc cố định.
- `AddText` khoá theo vị trí: chèn chữ lên đầu trang làm các row sau lệch → dựng lại (đúng, chỉ không được lợi ở nhịp đó).

## 5. Test

EditMode, `TestPanel`:

1. Cấu trúc không đổi: sau `Refresh`, mọi row là đúng object cũ (`AreSame`); chữ phụ, giá trị công tắc, chữ của ô không focus
   đã theo dữ liệu mới.
2. Callback theo node mới cho từng loại row (nút, nav, copy, công tắc, chọn, nhập + chốt, `…`): dựng với hành động A, vá với
   B, bấm → B chạy.
3. Vá giá trị công tắc không bắn `onChanged`.
4. Ô focus không bị đè; ô không focus nhận giá trị mới.
5. Cấu trúc đổi (thêm, bớt, đổi loại cùng nhãn) → đúng trang mới.
6. Trang thôi gọi `ShowBar` → footer ẩn.
7. Trang ném exception lúc vá → dòng lỗi, log một lần.
8. 510 test hiện có xanh.

## 6. Đo

- Trang demo trong Editor, driver từng frame (như lần đo 2026-10-08): frame có nhịp Live so với frame thường, rác GC mỗi nhịp.
  Đạt: frame có nhịp ngang frame thường; rác GC mỗi nhịp dưới ~2 KB.
- `hub.bench.rows 55` / `170` trong Editor (gọi `Refresh` mỗi frame) trước / sau. Máy thật: bản Development do user chạy.

## 7. Không làm

- Vá trang Log; diff thông minh (chèn / xoá giữa danh sách mà không dựng lại); pool row cho đường dựng lại.
- Bỏ các luật `LiveRefreshPaused` (giữ làm lưới an toàn).

## 8. Kết quả đo (2026-10-08)

Điều kiện: Editor Unity 6000.3, Play mode scene Root, Editor không focus (`Application.runInBackground = true` đặt lúc chạy
qua eval, không ghi ProjectSettings), sau khi game đã ổn định (rác nền ~23.5 KB/frame). "Trước" = 10adac7 (dựng lại toàn bộ
mỗi nhịp); "sau" = 0580e0b.

`hub.bench.rows` (`Refresh` mỗi frame, 120 frame đo; median / p95):

| n | trước: frame | trước: GC/frame | sau: frame | sau: GC/frame | base (hub đóng) |
|---|---|---|---|---|---|
| 55 | 41.72 / 60.50 ms | 567.9 KB | 9.88 / 12.14 ms | 33.9 KB | 9.81 ms, 23.2 KB |
| 170 | 91.46 / 99.26 ms | 1712.1 KB | 10.25 / 11.99 ms | 56.3 KB | 9.69 ms, 23.2 KB |

Trang Live, driver từng frame (1500 frame; frame có nhịp so với frame thường, median). Hai dòng demo đo ở hai lúc khác điều
kiện (frame thường 9.3 so với 10.67 ms): so chênh trong từng dòng, đừng so số tuyệt đối giữa các dòng.

| trang | frame có nhịp | frame thường | ValidateLayout (nhịp / thường) | PrepareRepaint (nhịp / thường) | GC thêm mỗi nhịp |
|---|---|---|---|---|---|
| demo `hub.demo.widgets`, trước (đo sáng 2026-10-08) | 12.0 ms | 9.3 ms | — | — | ~30.6 KB |
| demo `hub.demo.widgets`, sau (65 nhịp vá, 0 dựng lại) | 11.82 ms | 10.67 ms | 0.66 / 0.46 ms | 1.04 / 0.50 ms | ~10.2 KB |
| Live tĩnh 15 row (`HubBench.MixedRows`), sau (63 nhịp vá) | 10.26 ms | 10.04 ms | 0.01 / 0.01 ms | 0.07 / 0.07 ms | ~3.0 KB |

Tách rác trên trang demo (sau, ghi theo frame recorder, 10 lần gọi/frame): ~10.2 KB mỗi `Refresh`, trong đó ~4.4 KB là chính
hàm `Page()` của demo tạo node mới mỗi nhịp (phía game, không phải hub).

Đọc số:

- Lượt vá không làm layout / repaint chạy thừa: trang tĩnh có nhịp chỉ +0.2 ms, layout / repaint không đổi. Bench 55 / 170
  row: frame từ 41.72 / 91.46 ms xuống gần mức nền (9.88 / 10.25 ms so với 9.8 / 9.7 ms), rác từ 568 / 1712 KB xuống 34 / 56 KB.
- Trang demo còn +1.2 ms ở frame có nhịp vì widget thật sự đổi dữ liệu (layout +0.2, repaint +0.5 ms) — chi phí của dữ liệu
  đổi, không phải của cơ chế vá.
- Mục tiêu §6 ("frame có nhịp ngang frame thường; rác GC mỗi nhịp dưới ~2 KB" — plan đọc "ngang" là chênh ≤ 1 ms): **đạt về
  thời gian trên trang Live tĩnh** (+0.2 ms); GC 3 KB cho 15 row, hơi trên ngưỡng, phần lớn là chuỗi / closure của hàm dựng.
  **Chưa đạt trên trang demo widget**: +1.2 ms, ~10 KB/nhịp, trong đó ~4.4 KB là node của chính trang demo. Phần còn lại chủ
  yếu là thay đổi nội dung thật (widget cập nhật nên layout và repaint chạy), không phải chi phí của lượt vá. Muốn thấp hơn
  phải cache chuỗi / closure qua các nhịp — ngoài phạm vi, không làm.
- Máy thật (bản Development): chưa đo.
