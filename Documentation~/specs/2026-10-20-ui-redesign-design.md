# Spec ⑧ — Redesign UI/UX của hub

Ngày: 2026-10-20. Nền: `main` 28eaa51 (4.0.0, UI Toolkit). Mockup: canvas **Debug Hub Redesign**
(https://claude.ai/artifact/EmvsFZVddaYiZ6sc5gxdLe) — 9 artboard, số ①…⑨ dưới đây trỏ vào đó.
Chưa duyệt. Plan: `Documentation~/plans/2026-10-20-ui-redesign.md`.

## 1. Tiêu chí (đặt trước, mọi quyết định dưới đây đo bằng nó)

| # | Tiêu chí | Đo bằng |
|---|---|---|
| T1 | Một màn thấy nhiều hơn, nhận ra loại row không cần đọc chữ | số row/màn ở cùng trang; Help không còn phải giải thích "màu xanh ngọc là bấm chạy" |
| T2 | Dùng một tay khi game đang chạy | chuyển khu vực (Lệnh/Log/Objects) một chạm, từ bất kỳ độ sâu |
| T3 | Đạt chuẩn đọc/chạm | chữ ≥ 4.5:1, rãnh/viền mang nghĩa ≥ 3:1, vùng chạm ≥ 132 px canvas (≈ 48 pt) |
| T4 | Không nặng build, không sửa project | 0 byte asset mới; chỉ sửa trong package |
| T5 | Project đổi được hết màu qua Theme Override | 0 màu cứng ngoài `--hub-*` (kể cả màu trong rich text) |
| T6 | Giữ các quyết định user đã chốt | bubble dọc kiểu IDC cỡ cố định; repeat dưới entry, thẳng mép; không `:hover`; window neo trên (bàn phím ảo) |

## 2. Hiện trạng — vì sao phải làm

Đọc từ code + ảnh `reports/uitk-vs-ugui/*.jpg`:

1. **Thưa.** Row nào cũng là một thẻ riêng 132 + khe 10; row giá trị 172 (nhãn trên, giá trị dưới), row ô nhập 216.
   Trang Camera thấy ~9 member trên cả màn. (T1)
2. **Không phân biệt loại row.** Action, nav, giá trị cùng nền, chỉ khác màu chữ accent — Help phải có mục "Đọc một dòng". (T1)
3. **Lối tắt chỉ có ở gốc.** Log / Advanced / Help chỉ hiện khi `ShowTools` (Commands gốc). Đang ở `prefs › set` muốn xem
   log: lùi về gốc rồi bấm. Advanced là trang trung gian chỉ chứa 2 nav (Objects, Duyệt) — thừa một chạm. (T2)
4. **Font hiển thị cho mọi chữ.** Lilita One là font display đậm, phải 54 px mới đọc nổi; stack trace, log, address dài đọc
   rất mệt. (T1)
5. **Tương phản hỏng ở chỗ quan trọng nhất.** `--hub-bad` #E5484D trên row 3.3:1 (chữ "Lỗi", số lỗi), rãnh switch tắt
   2.2:1. (T3 — divider chỉ trang trí, không tính.)
6. **Màu cứng.** ~25 literal trong USS (toast, repeat, entry, chip, log row…) + `Palette`/`LogText`/`LogDetailPage`
   chèn hex vào rich text — Theme Override không chạm tới. (T5)
7. **Mô tả nằm trong rich text của nhãn** (`label + "\n<size=90%>…"`) — không cắt một dòng được, row cao thất thường.
8. **Toast bấm được để mở log** nhưng không có dấu hiệu nào cho biết. Trang tác vụ (Params, Xác nhận, Gán…) đặt nút
   chính như một row giữa danh sách, không ở chỗ cố định.

## 3. Thiết kế

### 3.1 Khung panel (①②④⑤)

- **Tab bar dưới đáy window, 4 khu: Lệnh · Log (badge lỗi) · Objects · Duyệt.** Bỏ trang Advanced (2 khu của nó lên
  tab); Help thành nút `?` trên header của Lệnh. Đáp T2: đổi khu một chạm từ mọi độ sâu, và nằm ở vùng ngón cái.
- **Mỗi tab giữ stack riêng.** Bấm tab đang mở = về gốc tab đó. Đóng panel giữ cả 4 stack (như hiện giữ 1 stack).
- **Trang duyệt** (có tab bar) cao cố định 85% — tab bar đứng yên một chỗ giữa các trang. **Trang tác vụ** (có footer:
  Params, Xác nhận, Gán, Lưu biến, Nhập address, Chi tiết log) ẩn tab bar, cao theo nội dung — như hiện nay.
- Window vẫn neo trên (T6: bàn phím ảo che nửa dưới; lúc gõ thì tab bar bị che cũng không sao).

### 3.2 Header một dòng

`‹` (khi sâu > 1) · cột chữ [breadcrumb nhỏ "Commands › prefs ›" / address mono — bấm để copy như subtitle hiện nay]
trên [tiêu đề font game] · công cụ của trang (tìm, ghim, `⋯`) · `×`. Thay hàng subtitle riêng 72 px.
Gốc tab Lệnh có **ô tìm thường trực** (việc làm nhiều nhất ở gốc); trang khác giữ nút kính lúp như cũ.

### 3.3 Row và nhóm (②④, giải phẫu ở ⑧)

- **Nhóm kiểu inset-grouped:** các row liền nhau chung một nền `surface-2`, ngăn bằng divider 2 px, bo góc ở row đầu/cuối
  nhóm; trên nhóm là **tiêu đề mục** chữ caption hoa (thay row chữ `<b>Yêu thích</b>`, `<b>Giá trị</b>`…).
- **Cây element giữ phẳng** — row vẫn là con trực tiếp của content scroll; "nhóm" chỉ là class
  (`row--grouped`, `row--group-start`, `row--group-end`) do một lượt sau dựng gán (USS không có `:first-child`).
  Nhờ vậy cơ chế vá tại chỗ (`Acquire` theo kind + nhãn) và giả định `RowCount = contentContainer.childCount` không đổi.
- **Giải phẫu row:** `leading` (ô loại 72: ▶ chạy / thùng rác cho `.Confirms()` màu danger / thư mục; row giá trị không có
  leading) · `text` (nhãn + **mô tả là Label riêng `.row__desc`**; khi làm P2 đổi thành *xuống dòng, không cắt*: action
  không tham số chẳng còn chỗ nào khác để đọc đủ mô tả) · `trailing` (giá trị, switch, ô nhập,
  số đếm + `›`) · `more` (`⋯` 132 như cũ).
- **Giá trị nằm cùng dòng với nhãn:** giá trị chỉ đọc, ô nhập số/char, switch, enum (`Normal ›`), ô màu → bên phải, row 132
  (thay 172/216). Chuỗi (`string`) và kiểu còn lại vẫn xếp dọc vì cần bề ngang. Giá trị chỉ đọc / enum chỉ lên cùng dòng
  khi ≤ 16 ký tự: thiếu chỗ thì UI Toolkit cắt phía giá trị chứ không co nhãn (đo ở P2: `UsePlayerSettings` → `UsePl…`).
- Thư mục gốc: ngôi sao dời sang **leading** (ở gốc mọi row đều là thư mục nên ô loại thừa) — bật vàng, tắt xám 3:1.

### 3.4 Gốc tab Lệnh (①)

Ô tìm · **Ghim** (nhóm yêu thích hiện có) · **Vừa chạy** (mới, tuỳ chọn — 3 lệnh gần nhất kèm kết quả, nút chạy lại;
mở rộng thứ `RepeatButton` đang nhớ 1 lệnh) · **Tất cả · N**.

### 3.5 Trang tác vụ (③⑨)

- Nhãn + chip kiểu (`int`, `string`) trên ô; **lỗi parse ngay dưới ô** kèm ví dụ đúng, viền đỏ.
- **"Lệnh sẽ chạy"**: chuỗi đúng như `DebugHub.Execute` nhận (`prefs.set coins 12`), copy được — dạy luôn cú pháp console.
- Nút chính ở **footer** (đã có `DebugHubBar`), mờ + không bấm được khi còn ô lỗi. Xác nhận: `Huỷ` bên trái, nút phá màu
  `danger` bên phải.

### 3.6 Log (⑤⑥)

- Chip lọc rõ trạng thái: **bật = nền tô màu mức, tắt = chỉ viền** (thay mờ 0.45 — mờ trông như disabled).
- Row: vạch màu mức 3 px bên trái + nền nhạt cho warn/error; message ≤ 2 dòng; meta (giờ, nguồn) font mono; `×N` thành
  badge bên phải; tag native (AppLovinSdk, MIUIInput) thành chip nhỏ. `ROW_HEIGHT` 176 → đo lại sau khi đổi font.
- Chi tiết: tiêu đề màu theo mức; khung message bấm-copy; frame game nổi (tên mono + `File.cs:212` màu accent), **frame
  engine liền nhau gộp thành một dòng** "N frame engine" + công tắc hiện; footer Trước/Copy/Sau giữ nguyên.
  "Ngay trước đó" (2–3 log trước lỗi) là tuỳ chọn.

### 3.7 Ngoài panel (⑦)

- Bubble: **giữ nguyên bố cục** (T6), chỉ đổi màu theo token + viền mảnh. Repeat: giữ vị trí, mỏng lại.
- Toast: icon trạng thái (✓/✕) · dòng lệnh mono · kết quả · **`Log ›`** — biến hành vi bấm-mở-log sẵn có thành thứ nhìn
  thấy được.

### 3.8 Token (⑧)

- Màu (tương phản trên `surface-2` #1C2534): text-1 13.7 · text-2 7.5 · text-3 5.4 · accent 9.2 · warn 8.3 ·
  **bad #FF7A7E 6.1** (cũ 3.3) · good 8.6 · primary #2A6F69 chữ trắng 5.9 · danger #C73E44 chữ trắng 5.0 ·
  **switch-off #5E7290 3.1** (cũ 2.2).
- Chữ: title 56 (font game) · body 48 · detail 40 · caption 34 · mono 36 — px canvas 1080.
- Khoảng thang 8; bo control 24 · nhóm 32 · window 48; row/nút icon tối thiểu 132 (giữ).
- **Không dùng lớp trong suốt mỏng cho nền:** project chạy Linear color space, UI Toolkit trộn alpha tuyến tính — nền 7–16%
  hiện đậm gấp mấy lần mockup (đã gặp ở P1). Nền "nhạt theo mức" là màu đặc trộn sẵn trên `--hub-surface`.
- **Màu trong rich text cũng theo theme:** `Palette` đọc `--hub-good/warn/bad/dim/…` từ `customStyle` của root sau khi
  style resolve (`CustomStyleResolvedEvent`) rồi mới sinh chuỗi `<color=#…>`; giá trị hằng hiện nay làm mặc định.

### 3.9 Font nội dung — có điều kiện

Chữ nội dung dùng **font của hệ điều hành nạp lúc chạy** (`FontAsset.CreateFontAsset(familyName, styleName)` — có trong
UnityEngine.TextCoreTextEngineModule 6000.3; Android "Roboto", iOS SF, Windows "Segoe UI"), font game làm fallback
(`fallbackFontAssetTable`) và vẫn dùng cho tiêu đề. 0 byte build (T4); Roboto/SF có đủ dấu tiếng Việt.

Đây là **đảo một quyết định cũ** ("hub giữ font game cho mọi chữ", sau khi revert 135772d). Lý do cũ là font đọc nằm
trong build thì nặng và không chắc có tiếng Việt — font OS tránh được cả hai, nhưng chưa thử trên máy. Nên làm thành
bước riêng, có cổng: chỉ bật khi máy thật (Redmi K70 Pro + một iPhone) đạt — đủ dấu, thời gian tạo, bộ nhớ atlas. Trượt
thì giữ font game, cỡ chữ quay về 54/46, phần còn lại của spec vẫn đứng.

## 4. Không đổi

Model / `DebugRegistry` / bảng `NodeRenderer` (node nào ra loại row nào) / `Execute` / mở khoá / ghi log / hành vi
bubble (kéo, dính mép, thả vào ×) / cơ chế Live + vá tại chỗ / widget API (spec ⑥) / API public của package.

## 5. Rủi ro

- **Test ghim kích thước, chữ, màu, cây element** (đã liệt kê đủ trong plan): phần lớn ghim giá trị cũ chứ không ghim hành
  vi. Đổi có chủ đích, mỗi phase sửa test của chính nó.
- **Stack theo tab** đổi nghĩa `Show`/`Close`/`Pop`/`OpenLog`: phần rủi ro logic lớn nhất, làm sau khi phần nhìn ổn.
- **Font OS** — xem 3.9.
- Theme Override của project hiện để trống — đổi tên/thêm biến không làm hỏng project; `ThemeProbe.uss` của test sửa theo.
