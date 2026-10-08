# So bản uGUI với bản UI Toolkit của debug hub

Ngày 2026-10-07. Spec: `Documentation~/specs/2026-10-07-uitk-port-design.md` (tiêu chí ở §7). Bản uGUI là nhánh `bench`
(2c5e29d), bản UI Toolkit là nhánh `uitk` (d73f20d). Số đo lấy trong Unity 6000.3.21f1 Editor, Play mode `Root.unity`,
hai nhánh chạy trong cùng một phiên Editor. **Số Editor chỉ dùng để so hai bản với nhau. Số tuyệt đối phải lấy trên máy.**

## 1. Kết luận

Spec §1 nêu hai lý do để xét đổi. Một là thêm một kiểu row ở bản uGUI tốn kém: phải sửa prefab, template và toán
RectTransform. Hai là đợt 2 (ảnh/video, progress) sẽ cần thêm widget. Tiêu chí 4 đo đúng chi phí này, và UI Toolkit thắng
rõ. Với đường kẻ ngăn nhóm, bản UI Toolkit sửa 2 file, +9 dòng (8 dòng C# và 1 dòng USS), không đụng prefab. Bản uGUI
cần +134 dòng YAML trong prefab cộng một script Editor. Có thêm một điểm cộng ngoài hai lý do trên: project đổi được
accent và chiều cao row (tiêu chí 5) bằng 1 dòng USS của mình, không sửa package. Bản uGUI muốn làm vậy phải sửa 23 chỗ
trong 5 file của package; con số này chưa gồm 11 chỗ phải đổi theo, mà bản nào cũng có. Về tốc độ trong Editor, kết quả
lẫn lộn. Chỉ một kết quả ổn định giữa hai lần đo: UI Toolkit dựng trang 170 row nhanh hơn khoảng 24% (98 so với 129
ms/frame). Trang 55 row và trang Log thì đổi chiều 15–25% giữa hai lần đo. Trang 55 row: lần A UI Toolkit nhanh hơn
15%, lần B hoà ở trung vị (50.65 so với 50.54 ms) nhưng UI Toolkit có p95 cao hơn 16% (62.95 so với 54.36) và dao động
rộng hơn (43.07–52.23 so với 50.52–50.61). Trang Log: lần A hoà, lần B UI Toolkit chậm hơn 16% (16.7 so với 14.3 ms).
Hai kết quả này nhạy với nhiễu, phải chờ số máy. Có hai điểm chắc chắn hơn. Mỗi lần dựng lại trang, UI Toolkit sinh rác
gấp khoảng 7 lần vì không pool row (554 so với 82 KB ở 55 row). Nó cũng tốn thêm khoảng 2.6 MB texture cho atlas font
thứ hai. Về chức năng, bản UI Toolkit còn thua ở bốn chỗ: vùng chạm của thanh cuộn chỉ khoảng 13 dp (uGUI nới thêm 44
px), ô số không lọc ký tự, không có Esc để huỷ, và khi hub focus ô bằng code thì có thể phải chạm vào ô bàn phím ảo mới
bật. Hình hai bản gần như trùng ở 11 cảnh, test xanh ở cả hai nhánh (439 và 457). **Khuyến nghị: chọn UI Toolkit nếu
các điều kiện ở §1.1 trên Redmi K70 Pro đạt. Bàn phím ảo hỏng thì giữ uGUI.**

### 1.1 Điều kiện chọn

Mọi điều kiện đều kiểm trên máy theo checklist §5. Số bench lấy trung vị của 3 lần chạy, so UITK với uGUI trên cùng
máy.

| Kiểm | Đạt | Không đạt thì |
|---|---|---|
| Bàn phím ảo ở ô password, ô tìm, ô tham số | Bàn phím bật khi chạm vào ô. Nếu hub focus ô bằng code mà bàn phím chưa bật, chạm một lần là bật, thì vẫn tính đạt. Gõ Telex có dấu, xoá, dán, Xong đều đúng | Chạm vào ô mà bàn phím vẫn không bật, hoặc Telex/xoá/dán/Xong hỏng ở bất kỳ ô nào → **giữ uGUI** |
| Hub nằm trên popup của game và bấm được; header không bị tai thỏ che | Đúng ở mọi popup đã thử | Phải sửa được trước khi merge, không thì **giữ uGUI** |
| Chữ: dấu tiếng Việt, `› ‹ … – — ×` | Không có ô vuông, logcat không có cảnh báo `[DebugHub] Font TMP` | Sửa font trước khi merge (§4) |
| Kéo bubble, cuộn có quán tính, kéo thanh cuộn bằng ngón tay | **User tự cảm nhận**, cầm hai bản cạnh nhau: bản UITK không kém rõ rệt | User quyết. Thanh cuộn khó kéo thì vẫn kéo nội dung để cuộn được (giới hạn đã biết) |
| `hub.bench.rows 170` | UITK ≤ uGUI | Không phải lý do để bỏ UITK, nhưng ưu thế tốc độ duy nhất của nó mất. Khi đó quyết định chỉ còn dựa vào tiêu chí 4 |
| `hub.bench.log`, và cuộn trang Log bằng tay | UITK ≤ 1.25 × uGUI. Hoặc vượt mức đó mà cuộn bằng tay không thấy giật | Vượt 1.25 × và thấy giật khi cuộn → **giữ uGUI**, vì trang Log là trang dùng nhiều nhất |
| `hub.bench.rows 55` (p95), và trang Live của game (`economy.booster`, `view.ui`) | p95 UITK ≤ 1.25 × uGUI, và trang Live không khựng mỗi 0.25 s | **Làm pool row trước khi merge**, rồi đo lại `rows` |

Về pool row: spec để chính bộ đo này quyết định có cần pool hay không. §8 ghi "pool row (trừ khi bench đòi)", §9 ghi
"không pool thì trang Live có thể sinh nhiều rác; bench trả lời". Số Editor nghiêng về phía cần pool: rác gấp 7 lần,
p95 ở 55 row cao hơn 16%. Nhưng rác đó có gây khựng thật hay không thì chỉ máy trả lời, nên dòng cuối của bảng là cái
quyết định. Pool chưa được làm, nên chưa ai đo nó cải thiện được bao nhiêu. Nếu pool rồi mà `rows 55` vẫn không đạt
thì phải xét lại lựa chọn.

## 2. Bảng 8 tiêu chí

Số trong bảng là trung vị của 3 lần chạy, trong ngoặc là thấp nhất–cao nhất. Bảng dùng **lần B**, tức lần chạy sau khi
nhiễu GC của Editor đã tắt (xem §2.1). Cột "Trên máy" để trống, chờ user chạy.

| # | Tiêu chí | uGUI (`bench`) | UI Toolkit (`uitk`) | Bên hơn (Editor) | Trên máy uGUI / UITK |
|---|---|---|---|---|---|
| 1 | Dựng trang 55 row, ms/frame | 50.54 (50.52–50.61), p95 54.36 | 50.65 (43.07–52.23), p95 62.95 | hoà ở trung vị, nhưng p95 của UITK cao hơn 16% và dao động rộng hơn. Lần A: UITK −15%. Đổi chiều giữa hai lần đo nên nhạy nhiễu | |
| 1 | Dựng trang 170 row, ms/frame | 128.79 (127.52–130.29), p95 148.93 | 98.17 (97.85–99.31), p95 105.24 | **UITK** −24%, p95 −29% | |
| 1 | Rác mỗi frame dựng lại, 55 / 170 row | 81.9 / 223.8 KB | 553.9 / 1688.9 KB | **uGUI**: UITK gấp 6.8 / 7.5 lần (không pool) | |
| 2 | Cuộn trang Log 15k dòng, ms/frame | 14.32 (14.31–14.37), p95 17.46 | 16.67 (16.27–17.76), p95 20.28 | **uGUI**: UITK +16%. Lần A hoà (17.19 so với 17.29), nên nhạy nhiễu | |
| 2 | Rác mỗi frame lúc cuộn Log | 24.5 KB | 27.8 KB | hoà | |
| 3 | Texture: hub đóng → mở trang gốc → trang Log (lần đầu sau Play, phiên 1) | 337.0 → 337.0 → 337.0 MB | 337.6 → 339.6 → 339.6 MB | **uGUI**: UITK +0.6 MB lúc hub còn đóng, +2.0 MB ở lần mở đầu, không trả lại khi đóng | |
| 3 | Total Used Memory | 18–34 GB là cả process Editor; chênh giữa hai lần chụp liền nhau từ −57.6 tới +30.0 MB ở cả hai bản, toàn nhiễu | như bên trái | không kết luận được, chờ máy | |
| 4 | Dễ mở rộng (đường kẻ ngăn nhóm `.Priority`) | phía panel 3 file +138 dòng, trong đó prefab +134; cần script Editor sửa prefab | phía panel 2 file +9 dòng (8 C#, 1 USS); không prefab, không script | **UITK** | — |
| 5 | Đổi accent + chiều cao row từ project | không làm được nếu không sửa package; 23 chỗ trong 5 file của package (chưa gồm 11 chỗ kéo theo) | 1 dòng USS của project, 0 sửa package (chưa gồm 11 selector kéo theo, ghi đè được từ project) | **UITK** | — |
| 6 | Nhìn (11 cảnh) | chuẩn | đủ phần tử, đúng dữ liệu; còn khác ở §3 và §4 | gần hoà; UITK thiếu bóng đổ và không tự co tiêu đề | |
| 7 | Đúng: test EditMode | 439/439 | 457/457 | hoà (đều xanh) | — |
| 8 | Trên máy (checklist §5) | | | chờ user | |

### 2.1 Số đo Editor chi tiết

Chạy trong Play mode `Root.unity`. Editor không focus nên lúc chạy bật `Application.runInBackground` (ProjectSettings
không đổi). Mỗi lệnh chờ dòng `[hub.bench]` của nó rồi mới chạy lệnh sau. Thứ tự trong cùng một phiên Editor:
`bench` (lần A) → `uitk` (lần A) → `bench` (lần B) → `uitk` (lần B).

- **Lần A** chạy đúng theo brief, khoảng 1–2 phút sau khi vào Play. Lúc này Editor có nhiễu GC. Frame nền, lúc hub đóng,
  cấp 0.6–1.2 MB mỗi frame. Số GC lúc dựng trang cũng bị thổi lên theo số row ở **cả hai** bản (5–15 MB/frame). Trong
  lúc nhiễu, heap managed của Editor tăng khoảng 10 GB ở cả hai nhánh rồi đứng yên. Nhiễu tự tắt sau khoảng 5–7 phút
  Play: frame nền về 22.9 KB ở cả hai bản. **Không rõ nguồn nhiễu.** Tôi chỉ loại trừ được code của hub, vì nhiễu có ở
  cả hai nhánh và có cả lúc hub đóng; không tìm tiếp.
- **Lần B** chờ nhiễu tắt rồi mới chạy lại cùng bộ lệnh. Cách dò: chạy `hub.bench.rows 55` tới khi gc nền dưới 100 KB.
  **Số GC chỉ tin lần B.** Về số ms: chỉ `rows 170` khớp nhau giữa hai lần (uGUI 128.3/128.8, UITK 99.4/98.2). Kết
  quả của `rows 55` và `log` dịch 15–25% giữa hai lần và đổi chiều. `rows 55` UITK từ 40.50 lên 50.65 (+25%): lần A
  UITK −15%, lần B hoà. `log` uGUI từ 17.19 xuống 14.32 (−17%): lần A hoà, lần B UITK +16%. Hai kết quả này nhạy với
  nhiễu của Editor, chỉ số máy mới chốt được.

| Lệnh | Số | uGUI A | UITK A | uGUI B | UITK B |
|---|---|---|---|---|---|
| `rows 55` | ms trung vị (min–max) | 47.72 (47.65–50.33) | 40.50 (39.70–45.54) | 50.54 (50.52–50.61) | 50.65 (43.07–52.23) |
| | p95 ms | 54.05 (52.88–79.16) | 48.27 (44.38–107.35) | 54.36 (54.28–55.44) | 62.95 (61.35–64.16) |
| | GC KB/frame | 5736.8 (5727.5–5803.0) | 5081.8 (5074.3–5159.4) | 81.9 (81.9–81.9) | 553.9 (553.8–554.9) |
| `rows 170` | ms trung vị (min–max) | 128.34 (128.06–132.54) | 99.41 (98.84–99.76) | 128.79 (127.52–130.29) | 98.17 (97.85–99.31) |
| | p95 ms | 192.39 (184.69–244.04) | 199.51 (198.18–260.66) | 148.93 (140.21–152.16) | 105.24 (103.09–105.26) |
| | GC KB/frame | 15308.0 (15226.0–15640.3) | 12932.1 (12734.0–13041.3) | 223.8 (223.7–223.8) | 1688.9 (1677.5–1704.9) |
| `log` | ms trung vị (min–max) | 17.19 (14.22–21.07) | 17.29 (16.69–22.59) | 14.32 (14.31–14.37) | 16.67 (16.27–17.76) |
| | p95 ms | 24.04 (17.35–30.59) | 19.75 (19.24–32.69) | 17.46 (17.10–17.52) | 20.28 (18.08–20.70) |
| | GC KB/frame | 1264.5 (926.9–1742.7) | 2011.1 (1323.9–2034.7) | 24.5 (24.5–42.2) | 27.8 (27.6–43.5) |
| frame nền (hub đóng) | ms | 9.3–17.1 | 9.6–12.9 | 9.5–10.5 | 9.5–10.8 |
| | GC KB/frame | 22.9–1138.4 | 697.5–1183.2 | 22.9 | 22.9–27.6 |

- Bench `rows` gọi `Refresh()` **mỗi frame**, nên đây là bài ép tải. Khi dùng thật, trang chỉ dựng lại lúc chuyển trang
  và ở trang Live (4 lần mỗi giây). Phần hub tự tốn là số ms trừ frame nền (khoảng 10 ms). Lấy 170 row làm ví dụ: uGUI
  tốn khoảng 119 ms, UITK khoảng 88 ms.
- Gộp mọi lần chạy, kể cả lần dò nhiễu (`Temp/debughub/all-*.txt`): `rows 55` uGUI 50.4 (47.65–51.76, n=10), UITK
  41.8 (38.87–52.23, n=12). `rows 170` uGUI 130.3 (127.52–167.07, n=9), UITK 98.8 (97.77–99.76, n=7). `log` uGUI 14.37
  (14.04–21.07, n=9), UITK 17.1 (16.27–22.59, n=7). UITK ở 55 row dao động rộng hơn uGUI.

**Bộ nhớ** (`hub.bench.memory`, `Total Used Memory` / `Texture Memory`, MB):

| Lúc đo | uGUI | UITK |
|---|---|---|
| Lần đầu sau Play, phiên 1: đóng / gốc / Log | 18980.7/337.0 · 18983.0/337.0 · 18989.3/337.0 | 19745.6/337.6 · 19754.9/339.6 · 19766.7/339.6 |
| Lần đầu sau Play, phiên 2 | 20243.5/337.0 · 20247.5/337.0 · 20255.0/337.0 | 18664.6/337.6 · 18645.6/339.7 · 18654.3/339.7 |
| Lần B, ring log đầy, 3 lần: chênh đóng→gốc / gốc→Log, trung vị | +0.5 / +0.1 (texture 337.2) | −4.3 / −0.1 (texture 339.7) |

Kết luận phần bộ nhớ. Texture của UITK cao hơn khoảng 2.6 MB. Khoảng 0.6 MB có ngay lúc hub còn đóng, vì entry đã vẽ
bằng UI Toolkit. Khoảng 2.0 MB thêm vào ở lần mở đầu: atlas font thứ hai và atlas động của UI Toolkit. Phần này không
trả lại khi đóng hub. Trong Editor, `Total Used Memory` là bộ nhớ của cả process Editor. Chênh lệch giữa hai lần chụp liền nhau
chạy từ −57.6 tới +30.0 MB ở cả hai bản (tính mọi lần chạy, `Temp/debughub/all-*.txt`), có cả số âm, nên không kết luận được gì. Số này phải lấy trên máy.

### 2.2 Tiêu chí 4: dễ mở rộng

Tính năng dùng để đo: đường kẻ ngăn nhóm theo `.Priority`. Hai mục liền nhau có priority chênh nhau hơn 10 thì có một
đường kẻ ngăn giữa chúng. Đo bằng diff của hai nhánh vứt đi so với nhánh cha: `bench..bench-divider` (7b83ec8) và
`uitk..uitk-divider` (8c4a2c3).

- **Phần chung**, giống hệt ở hai bên: `CommandsPage.cs` +19 −5, test +12, README +1 −1. Tổng cộng 3 file, +32 −6.
- **Phía panel, uGUI**: 3 file, +138. Gồm prefab +134, `DebugHubPanel.Rows.cs` +3, `DebugHubPanel.cs` +1 (field
  `dividerTemplate`). Toàn nhánh +170 −6. Diff thô cho prefab là +136. Trong đó có 2 dòng Unity serialize lại field
  `reporter`/`messenger`, không thuộc tính năng, nên đã trừ ra. Muốn sửa prefab thì phải dùng một script Editor 27 dòng,
  và phải chạy đúng thứ tự: code có field phải compile xong rồi mới chạy script.
- **Phía panel, UITK**: 2 file, +9. Gồm `DebugHubPanel.Rows.cs` +8 (tạo `VisualElement` và gắn class) và
  `DebugHub.uss` +1 (dùng biến `--hub-divider` có sẵn). Toàn nhánh +41 −6. Không prefab, không script.
- Nếu chỉ đếm code: uGUI +4 dòng C#, UITK +8 dòng C# và +1 dòng USS. uGUI ít code hơn vì toàn bộ hình dạng nằm trong prefab. Ảnh kiểm của
  hai bản: `Temp/debughub/divider-ugui.png`, `divider-uitk.png`. Test: 440/440 và 457/457.

### 2.3 Tiêu chí 5: style từ project

Việc cần làm: đổi accent từ #99DED4 sang #FFB86B và chiều cao row từ 132 lên 160.

- **UITK**: thêm một file USS của project, kéo vào ô `Theme Override` của `HubDocument`:
  `.hub { --hub-accent: #FFB86B; --hub-row-height: 160px; }`. Không sửa file nào của package. Có test ghim:
  `HubDocumentTests.ThemeOverride_ChangesAccentAndRowHeight_WithoutTouchingThePackage` đo row cao 160 và chevron đổi màu.
  Giới hạn: biến `--hub-row-height` chỉ lo `min-height` của row. Còn 11 phần tử khác đặt cứng số 132/144/148/172 (ô
  nhập, nút `…`, header, ô tìm, footer, ô password, row giá trị). Muốn đổi đồng bộ thì project phải ghi đè thêm 11
  selector trong USS của mình, vẫn không sửa package. Chiều cao hàng log (`LogView.ROW_HEIGHT` = 176) nằm trong C# ở cả
  hai bản.
- **uGUI**: project không đổi được nếu không sửa package. Accent nằm ở 9 chỗ: 2 hằng trong code và 7 giá trị trong
  prefab, và hai bản sao đã lệch nhau một bậc (#99DED4 so với #9ADFD3). Chiều cao row nằm ở 14 chỗ: 3 hằng và 11 giá trị
  trong prefab. 14 là cận trên; bỏ `HEADER_HEIGHT` thì còn 13. Tổng cộng 23 chỗ trong 5 file. Ngoài ra có 11 chỗ nữa
  phải đổi theo nếu muốn đồng bộ.

### 2.4 Số phụ

**Code lớp UI**, tính bằng `git show <nhánh>:<file> | wc -l` theo danh sách của brief: `Scripts/Panel/*`,
`Logs/LogView.cs`, `Logs/LogRowView.cs`, `FloatingBubble.cs`, `DebugHubEntry.cs`, `RepeatButton.cs`; riêng `uitk` thêm
`UI/DebugHub.uss`.

| File | uGUI | UITK |
|---|---|---|
| `Panel/DebugHubPanel.cs` | 380 | 330 |
| `Panel/DebugHubPanel.Rows.cs` | 490 | 337 |
| `Panel/DebugHubPanel.Layout.cs` | 180 | 136 |
| `Panel/DebugHubIcon.cs` | 190 (MaskableGraphic) | 198 (VisualElement + Painter2D) |
| `Panel/DebugHubToast.cs` · `DebugHubBar.cs` · `DebugHubRow.cs` | 107 · 48 · 29 | 103 · 51 · 32 |
| `Panel/EmbeddedEventSystem.cs` | 61 | — |
| `Panel/HubDocument.cs` · `Panel/Ui.cs` | — | 108 · 69 |
| `Panel/DebugPage.cs` · `NodeRenderer.cs` · `Palette.cs` (không phải UI, nằm trong `Panel/`) | 54 · 298 · 31 | 54 · 298 · 31 |
| `Logs/LogView.cs` · `Logs/LogRowView.cs` | 313 · 83 | 336 · 103 |
| `FloatingBubble.cs` · `DebugHubEntry.cs` · `RepeatButton.cs` | 339 · 62 · 111 | 440 · 102 · 121 |
| `UI/DebugHub.uss` | — | 280 |
| **Cộng** | **16 file C#, 2776 dòng** | **17 file C# 2849 dòng + 1 file USS 280 dòng = 3129** |

- `git diff --shortstat bench..uitk -- Scripts`: 22 file đổi, +1372 −1281.
- **Asset**: `Prefabs/DebugHub.prefab` bên uGUI là 16177 dòng / 483 KB, bên UITK là 457 dòng / 14.5 KB. uGUI có thêm
  `Sprites/HubSurface.asset` 13.9 KB, bên UITK đã xoá. UITK có thêm `UI/DebugHub.uss` 15.2 KB,
  `UI/DebugHubPanelSettings.asset` 1.9 KB và `UI/DebugHubTheme.tss` 38 B.
- Như vậy, code C# hai bản dài gần bằng nhau. UITK chuyển phần mô tả hình từ 16k dòng YAML prefab sang 280 dòng USS.
  Code C# của bubble và entry dài thêm vì phải tự xử lý pointer, thay cho các handler drag của uGUI.

## 3. Ảnh

Bên trái là uGUI (`bench`), bên phải là UI Toolkit (`uitk`). Ảnh chụp 1080×2400 bằng `Tests/Editor/HubShots` trong
Play mode, ghép lại rồi thu về rộng 1080. Hai cảnh bubble đã cắt lấy vùng bubble. Dòng kiểm hiện ở mọi cảnh: chữ raster
khác nhau vì TextCore của UI Toolkit khác TMP. Window UITK cao 2039 px (bằng 85%), uGUI cao 2027 px vì sprite 9-slice có
viền trong suốt khoảng 6 px. Giờ ghi trên log khác nhau vì chụp ở hai phiên.

**Trang gốc Commands.** Tiêu đề UITK bắt đầu ở x=50, uGUI ở x=66, vì UITK không tự co chữ (xem §4). Trang không cuộn:
UITK không chừa rãnh thanh cuộn nên row rộng hơn khoảng 44 px.

![root](uitk-vs-ugui/root.jpg)

**Trang nhập tham số.** Row và footer UITK rộng hơn, vì cùng lý do không có rãnh thanh cuộn.

![params](uitk-vs-ugui/params.jpg)

**Trang member.** Giá trị nearClip/farClip khác nhau, nhưng đó là dữ liệu chứ không phải UI: `Camera[0]` đánh số theo
InstanceID nên mỗi phiên là một camera khác. Nút `…` của row có ô nhập nằm thấp hơn khoảng 16 px. Tiêu đề lệch như ở
trang gốc.

![member](uitk-vs-ugui/member.jpg)

**Trợ giúp.** Dòng trong một đoạn sát nhau hơn khoảng 2 px mỗi dòng, vì USS không có line-height. Tiêu đề lệch như ở
trang gốc.

![help](uitk-vs-ugui/help.jpg)

**Trang Log.** Dòng phụ `TrackerManager.SetUserProperty:55` hiện đủ ở UITK, còn uGUI cắt bằng `…`, vì bề rộng glyph
khác nhau.

![log](uitk-vs-ugui/log.jpg)

**Log, đã cuộn về đầu.** Vạch lệnh `› level.goto 5` có màu accent ở cả hai bản. Viên "3 log mới" khớp nhau.

![log-top](uitk-vs-ugui/log-top.jpg)

**Chi tiết log.** Footer UITK rộng hơn vì không có rãnh thanh cuộn.

![log-detail](uitk-vs-ugui/log-detail.jpg)

![log-detail-last](uitk-vs-ugui/log-detail-last.jpg)

![log-detail-long](uitk-vs-ugui/log-detail-long.jpg)

**Bubble.** Có ba chỗ khác. Không có bóng đổ dưới entry; uGUI có bóng đen 34%, lệch 8 px. Số đếm lệch phải khoảng
16 px. Nút repeat cao 92 px so với 84 px của uGUI.

![bubble](uitk-vs-ugui/bubble.jpg)

![bubble-99](uitk-vs-ugui/bubble-99.jpg)

## 4. Khác biệt đã biết của bản UI Toolkit

**Sửa sau khi đo.** Các sửa sau đến từ review cuối nhánh, làm **sau** mọi số đo ở mục 2. Số đo giữ nguyên, không đo lại.

- Toast vẽ trên panel. Thứ tự lớp đổi thành bubble → ô password → panel → toast, giống Canvas bản uGUI. Trước đó toast
  hiện lúc panel mở bị nền tối che, và bấm vào toast trúng nền nên panel đóng.
- Máy chưa mở khoá không dựng UI nào. Trước đó frame đầu đã dựng gốc, bốn lớp, entry và tạo `FontAsset`, còn
  `DebugHub.Visible = false` dựng cả panel dù chưa mở lần nào. Giờ không dựng element nào và không tạo font.
- Tắt rồi bật UIDocument (component hoặc cả object) không còn làm mất hub. Bốn lớp cũ được gắn lại vào gốc mới.
- `LogView.Settled` nới sai số từ 1 pt lên nửa hàng (88 pt). Màn hẹp hơn 1080 px làm tròn pixel lệch khoảng 1.5 pt, nên
  bám đáy và thôi bám có thể hỏng ở vài số hàng.
- Kiểm glyph dùng chính font của hub, không tra font TMP nữa, và không còn nạp glyph vào atlas TMP của game.
- Chuột (Editor, bản Windows) kéo nội dung là cuộn, như ScrollRect. ScrollView của UI Toolkit chỉ kéo-cuộn bằng chạm,
  nên trước đó chuột chỉ cuộn được bằng bánh xe hoặc thanh cuộn. Kéo bằng chuột chạy đúng toán của ScrollRect: kéo lố
  biên thì giãn, thả ra trôi theo đà, lố biên lò xo kéo về — kể cả trang ngắn như Commands. Kéo bằng tay dùng cùng hệ số
  của prefab uGUI (Elastic 0.12, quán tính 0.08; trước đó mặc định của UI Toolkit 0.1 / 0.135). Một nấc bánh xe giờ đi
  288 px, bằng bản uGUI; trước đó là 108 px. Bộ đo cuộn bằng code nên số đo không đổi.

Dòng "hub đóng" của tiêu chí 3 (mục 2 và 2.1) đo khi UI **đã dựng**, vì bộ đo chạy từ chính hub. Nó không phải chi phí
của người chơi chưa mở khoá. Cần đo lại trên máy khi hub còn khoá.

- **Thanh cuộn hẹp vùng chạm.** Vùng chạm chỉ rộng bằng hình, tức 40 px tham chiếu (khoảng 13 dp trên máy rộng 1080 px).
  uGUI nới vùng chạm thêm 44 px bằng `raycastPadding`, còn UI Toolkit không có cơ chế tương tự. Kéo nội dung vẫn cuộn
  được.
- **Ô số không lọc ký tự.** Ô chỉ đổi kiểu bàn phím ảo, không có `contentType` như TMP. Gõ sai thì chữ đỏ và giá trị
  không được chốt.
- **Không có Esc để huỷ** khi đang sửa ô.
- **Bàn phím ảo có thể không tự bật khi hub focus ô bằng code**, ví dụ ô password hoặc ô tìm. Chạm vào ô thì bàn phím
  bật.
- **Entry không có bóng đổ**, vì USS không có `box-shadow`.
- **Tiêu đề không tự co chữ.** Trang không có nút back thì tiêu đề lệch trái khoảng 16 px so với uGUI. Tiêu đề dài thì
  bị cắt bằng `…` thay vì co nhỏ lại.
- **Atlas font thứ hai.** Hub tạo `FontAsset` riêng từ TTF của game, nên tốn thêm khoảng 2 MB texture từ lần mở đầu và
  không trả lại khi đóng hub (tiêu chí 3).
- **Font của hub không có fallback.** Ký tự mà TTF của font TMP mặc định không có sẽ hiện thành `?`, kể cả khi fallback
  TMP của game có ký tự đó. (Đã sửa: trước đó bước kiểm tra font TMP, nên ký tự chỉ có trong fallback lọt qua rồi vẽ ra ô
  vuông.)
- **Không pool row.** Mỗi lần dựng lại sinh rác gấp khoảng 7 lần uGUI (tiêu chí 1). Ảnh hưởng nhiều nhất ở trang Live,
  vì trang này dựng lại 4 lần mỗi giây.
- **Cảm giác kéo bubble.** Toán giống bản cũ, nhưng nhịp sự kiện pointer khác uGUI. Chỉ kiểm được trên máy.
- **Tìm trên trang Log khi Follow đang tắt thì nhảy về đầu danh sách.** Đây là hành vi mới, bản uGUI giữ nguyên chỗ
  đang đọc.
- **Cần font TMP mặc định của game ở chế độ Dynamic.** Hub dựng font từ TTF mà font TMP mặc định đang giữ. Nếu font đó
  không giữ TTF, hub log cảnh báo `[DebugHub] Font TMP mặc định không giữ TTF (không phải Dynamic) — hub dùng font của
  theme, có thể thiếu dấu tiếng Việt.` rồi dùng font của theme. Font game hiện tại là Dynamic, nhưng đổi font sau này
  có thể làm hỏng điều này.
- **Dấu vết bên project khi chọn UITK.** `Packages/packages-lock.json` có thêm `com.unity.modules.uielements`. Unity tự
  sinh thư mục `Assets/UI Toolkit/` (chứa `UnityDefaultRuntimeTheme.tss`), hiện chưa được track. Ngoài ra, mỗi lần đổi
  nhánh package thì project thấy con trỏ submodule `Packages/com.hlight.debug-hub` bị đổi; con trỏ này không được
  commit khi đang thử. Chọn xong thì quyết luôn: giữ hay xoá `Assets/UI Toolkit/`, và commit con trỏ mới.
- **Bộ chụp `HubShots` phải chạy trong Play mode**, vì UI Toolkit không dựng chữ ở EditMode.

## 5. Checklist máy thật (tiêu chí 8)

Máy Redmi K70 Pro. Mỗi nhánh build một bản **Development Build**, vì counter của bench chỉ có ở Editor và Development
Build. Cách đổi nhánh để build: `git -C Packages/com.hlight.debug-hub switch bench` (hoặc `uitk`), đợi Unity compile
xong rồi mới build. Khi chuyển sang `uitk`, Unity có thể tự ghi `com.unity.modules.uielements` vào
`Packages/packages-lock.json` của project.

| Việc | uGUI | UITK |
|---|---|---|
| Mở khoá bằng password: bàn phím ảo có bật, gõ được, chữ bị che bằng dấu chấm | | |
| Trợ giúp: đủ dấu tiếng Việt, đủ `› ‹ … – — ×`, thụt lề treo đúng | | |
| Ô tìm và ô nhập tham số: gõ Telex có dấu, xoá, dán, bấm Xong trên bàn phím | | |
| Cuộn trang dài và trang Log: có quán tính, không giật | | |
| Kéo thanh cuộn bằng ngón tay (trang dài và trang Log): bắt được, kéo theo tay | | |
| Trang Live của game (`economy.booster`, `view.ui`): mở, cuộn, không khựng mỗi 0.25 s | | |
| Kéo bubble: dính tay, ném được sang mép kia, kéo vào X để ẩn; bấm bubble mở được panel | | |
| Mở một popup của game rồi gọi hub: hub nằm trên popup và bấm được | | |
| Máy tai thỏ: header không bị che, toast nằm trên vạch home | | |
| Chạy `hub.bench.rows 55`, `hub.bench.rows 170`, `hub.bench.log`, `hub.bench.memory`, mỗi lệnh 3 lần | | |

Cách tôi đọc số trên máy (máy cắm USB, đã bật USB debugging). Lọc cả cảnh báo font của hub:

```bash
adb logcat -s Unity | grep -E "\[hub.bench\]|\[DebugHub\] Font TMP"
```

Những việc tương tác chưa ai bấm tay, vì Editor không có chuột/phím thật trong suốt phiên làm. Thử luôn trên máy:

- Bấm vào dòng kết quả trên toast phải mở trang Log tại vạch của lần chạy đó. Thử cả khi panel chưa từng mở.
- Nút repeat chạy lại lệnh cuối.
- Ô password đang mở và còn trống, chạm ra chỗ trống của màn hình: ô có đóng lại không.
- Bấm row, bật/tắt chip của trang Log, footer Trước/Sau ở trang chi tiết log.

## 6. Cách tái hiện

Chạy từ root của project, với Editor đang mở project.

```bash
git -C Packages/com.hlight.debug-hub switch bench        # hoặc uitk
unity cmd --project-path . recompile                       # lặp recompile_status tới completed
unity cmd --project-path . eval --code 'return System.Type.GetType("Hlight.Debug.Hub.HubDocument, Hlight.Debug.Hub") != null;'
                                                           # uitk: true, bench: false
unity cmd --project-path . list_open_scenes                # Root.unity, isDirty false
unity cmd --project-path . set_autotick --enable true
unity cmd --project-path . editor_play
unity cmd --project-path . eval --code "UnityEngine.Application.runInBackground = true; return 0;"
# chờ gc nền < 100 KB (chạy thử rows 55), rồi mỗi lệnh chạy một lần và chờ dòng [hub.bench] của nó:
unity cmd --project-path . eval --code "Hlight.Debug.Hub.DebugHub.Execute(\"hub.bench.rows 55\"); return 0;"
unity cmd --project-path . get_console_logs
# thứ tự: memory; rows 55 ×3; rows 170 ×3; log ×3; memory ×3
unity cmd --project-path . eval --code "UnityEngine.Application.runInBackground = false; return 0;"
unity cmd --project-path . editor_stop
```

Bộ chụp: `Tests/Editor/HubShots.cs`. Vào Play khoảng 40 giây, đợi game yên rồi chạy:

```bash
unity cmd --project-path . eval --code 'return System.Type.GetType("Hlight.Debug.Hub.Tests.HubShots, Hlight.Debug.Hub.Tests").GetMethod("Start").Invoke(null, null);'
```

Ảnh ra `Temp/debughub-shots/`; chạy xong khi có `done.txt`. Bản đã chụp nằm ở `Temp/debughub/shots-ugui/` và
`Temp/debughub/shots-uitk/`, ảnh ghép ở `Temp/debughub/compare/`.

Lưu ý:

- **Play mode không chạy frame khi Editor không focus**, vì project đặt `runInBackground` = 0. Phải bật lúc chạy bằng
  `eval` như trên và trả về `false` trước `editor_stop`. Không sửa ProjectSettings.
- **Nhiễu GC của Editor** kéo dài 5–7 phút đầu mỗi lần vào Play (§2.1). Đo GC trước lúc đó là đo nhiễu.
- **Đừng chạy lại một `eval` đã báo "Main thread operation timed out".** Lệnh đó vẫn chạy. Ví dụ `hub.bench.memory` gọi
  `GC.Collect` ngay trong frame đầu, và với heap lớn của Editor việc này mất hơn 5 giây. Nếu chạy lại sẽ có hai coroutine
  chồng nhau, và cái đầu in `huỷ`. Bench không chặn chạy chồng.
- **Sự cố trong phiên làm.** Probe input của Task 3 (thử Input System) làm Editor mất hết thiết bị Input System thật:
  chuột và phím không vào Game view được nữa cho tới khi restart Editor. Không file nào của project bị đổi. Khi đo hoặc
  chụp, đừng đụng `InputSystem.settings` và đừng thêm hay bớt thiết bị.
- `capture_game_view --save_path` luôn ghi vào `Assets/Temp/`. Chụp xong phải chuyển ảnh ra chỗ khác rồi xoá
  `Assets/Temp` và `Assets/Temp.meta`.

<details>
<summary>Dòng <code>[hub.bench]</code> gốc</summary>

Lần A, `bench`:

```
[hub.bench] ui=uGUI memory closed=18980.7/337.0MB root=18983.0/337.0MB log=18989.3/337.0MB
[hub.bench] ui=uGUI rows=55 base=9.30/14.91ms gc=1112.7/1799.7KB n=60 rebuild=47.65/54.05ms gc=5803.0/6245.5KB n=120
[hub.bench] ui=uGUI rows=55 base=14.43/20.36ms gc=614.9/763.2KB n=60 rebuild=47.72/52.88ms gc=5736.8/6160.9KB n=120
[hub.bench] ui=uGUI rows=55 base=9.50/14.94ms gc=1128.5/1801.0KB n=60 rebuild=50.33/79.16ms gc=5727.5/6126.5KB n=120
[hub.bench] ui=uGUI rows=170 base=9.57/15.04ms gc=1138.4/1793.3KB n=60 rebuild=132.54/192.39ms gc=15308.0/15970.3KB n=120
[hub.bench] ui=uGUI rows=170 base=11.08/14.39ms gc=22.9/1262.8KB n=60 rebuild=128.06/244.04ms gc=15226.0/16293.8KB n=120
[hub.bench] ui=uGUI rows=170 base=17.08/26.70ms gc=707.4/1269.0KB n=60 rebuild=128.34/184.69ms gc=15640.3/16581.8KB n=120
[hub.bench] ui=uGUI log=21.07/30.59ms gc=926.9/1520.2KB n=240 rows=15029
[hub.bench] ui=uGUI log=17.19/24.04ms gc=1264.5/1876.2KB n=240 rows=15031
[hub.bench] ui=uGUI log=14.22/17.35ms gc=1742.7/1984.1KB n=240 rows=15033
```

Lần A, `uitk`:

```
[hub.bench] ui=UITK memory closed=19745.6/337.6MB root=19754.9/339.6MB log=19766.7/339.6MB
[hub.bench] ui=UITK rows=55 base=9.98/11.94ms gc=1183.2/1315.3KB n=60 rebuild=40.50/48.27ms gc=5159.4/5585.1KB n=120
[hub.bench] ui=UITK rows=55 base=9.88/12.65ms gc=1161.2/1433.8KB n=60 rebuild=45.54/107.35ms gc=5074.3/5516.3KB n=120
[hub.bench] ui=UITK rows=55 base=9.98/11.57ms gc=1159.3/1308.1KB n=60 rebuild=39.70/44.38ms gc=5081.8/5368.5KB n=120
[hub.bench] ui=UITK rows=170 base=9.61/14.76ms gc=1147.2/1784.1KB n=60 rebuild=99.41/260.66ms gc=12734.0/13251.9KB n=120
[hub.bench] ui=UITK rows=170 base=12.92/18.80ms gc=697.5/1061.0KB n=60 rebuild=98.84/198.18ms gc=12932.1/13431.5KB n=120
[hub.bench] ui=UITK rows=170 base=11.17/13.67ms gc=885.3/1096.7KB n=60 rebuild=99.76/199.51ms gc=13041.3/14133.0KB n=120
[hub.bench] ui=UITK log=22.59/32.69ms gc=1323.9/2097.6KB n=240 rows=15029
[hub.bench] ui=UITK log=17.29/19.75ms gc=2034.7/2234.6KB n=240 rows=15031
[hub.bench] ui=UITK log=16.69/19.24ms gc=2011.1/2192.8KB n=240 rows=15033
```

Lần B, `bench`, khi Editor đã hết nhiễu:

```
[hub.bench] ui=uGUI rows=55 base=9.53/15.07ms gc=22.9/43.1KB n=60 rebuild=50.52/55.44ms gc=81.9/106.4KB n=120
[hub.bench] ui=uGUI rows=55 base=9.72/11.64ms gc=22.9/44.1KB n=60 rebuild=50.54/54.28ms gc=81.9/100.4KB n=120
[hub.bench] ui=uGUI rows=55 base=9.64/14.82ms gc=22.9/43.1KB n=60 rebuild=50.61/54.36ms gc=81.9/101.7KB n=120
[hub.bench] ui=uGUI rows=170 base=10.49/19.07ms gc=22.9/38.4KB n=60 rebuild=128.79/152.16ms gc=223.8/258.6KB n=120
[hub.bench] ui=uGUI rows=170 base=10.08/14.46ms gc=22.9/42.6KB n=60 rebuild=127.52/140.21ms gc=223.8/259.4KB n=120
[hub.bench] ui=uGUI rows=170 base=10.26/14.18ms gc=22.9/43.1KB n=60 rebuild=130.29/148.93ms gc=223.7/258.6KB n=120
[hub.bench] ui=uGUI log=14.31/17.10ms gc=42.2/56.1KB n=240 rows=15063
[hub.bench] ui=uGUI log=14.32/17.46ms gc=24.5/38.4KB n=240 rows=15065
[hub.bench] ui=uGUI log=14.37/17.52ms gc=24.5/39.2KB n=240 rows=15067
[hub.bench] ui=uGUI memory closed=33320.0/337.2MB root=33262.4/337.2MB log=33251.4/337.2MB
[hub.bench] ui=uGUI memory closed=33250.9/337.2MB root=33251.4/337.2MB log=33251.5/337.2MB
[hub.bench] ui=uGUI memory closed=33250.6/337.2MB root=33251.5/337.2MB log=33251.6/337.2MB
```

Lần B, `uitk`, khi Editor đã hết nhiễu:

```
[hub.bench] ui=UITK rows=55 base=10.79/15.62ms gc=22.9/37.9KB n=60 rebuild=52.23/62.95ms gc=554.9/585.7KB n=120
[hub.bench] ui=UITK rows=55 base=10.47/17.67ms gc=22.9/43.2KB n=60 rebuild=43.07/64.16ms gc=553.8/575.6KB n=120
[hub.bench] ui=UITK rows=55 base=9.70/12.62ms gc=22.9/43.1KB n=60 rebuild=50.65/61.35ms gc=553.9/585.7KB n=120
[hub.bench] ui=UITK rows=170 base=9.92/12.99ms gc=22.9/43.1KB n=60 rebuild=99.31/105.24ms gc=1704.9/2287.2KB n=120
[hub.bench] ui=UITK rows=170 base=9.50/15.59ms gc=27.6/63.8KB n=60 rebuild=98.17/103.09ms gc=1688.9/1731.2KB n=120
[hub.bench] ui=UITK rows=170 base=9.79/14.58ms gc=22.9/43.1KB n=60 rebuild=97.85/105.26ms gc=1677.5/1712.3KB n=120
[hub.bench] ui=UITK log=17.76/20.28ms gc=43.5/60.5KB n=240 rows=15019
[hub.bench] ui=UITK log=16.27/18.08ms gc=27.6/42.8KB n=240 rows=15021
[hub.bench] ui=UITK log=16.67/20.70ms gc=27.8/42.8KB n=240 rows=15023
[hub.bench] ui=UITK memory closed=34375.4/339.7MB root=34362.4/339.7MB log=34322.1/339.7MB
[hub.bench] ui=UITK memory closed=33670.4/339.7MB root=33666.1/339.7MB log=33666.0/339.7MB
[hub.bench] ui=UITK memory closed=33664.0/339.7MB root=33664.7/339.7MB log=33664.6/339.7MB
```

</details>
