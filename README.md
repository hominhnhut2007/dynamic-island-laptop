# Dynamic Island cho laptop Windows

Một "đảo" nhỏ nổi ở mép màn hình, lấy cảm hứng từ Dynamic Island trên điện thoại, dành cho laptop Windows 10/11:
xem giờ, pin, bài nhạc/video đang phát… và có thể kéo đi bất kỳ đâu, đổi theme có chuyển động.

![Một số theme](docs/themes.png)

## Tính năng

- **Đồng hồ, pin** – thu gọn thành viên thuốc nhỏ, rê chuột hoặc bấm để mở rộng.
- **Bài đang phát** – Spotify, YouTube trên trình duyệt, Zing MP3, VLC… (mọi app báo nhạc cho Windows): khi mở rộng,
  ảnh bìa nằm ở góc trên trái cạnh đồng hồ, tên bài bên dưới, thanh tiến trình và nút lùi/phát/tới. Báo khi đổi bài.
  Giữa đảo để trống cho nhân vật trong theme; khi không có nhạc, đảo mở rộng chỉ hiện đồng hồ.
- **Lời bài hát chạy theo nhạc (Spotify)** – khi mở rộng, dòng lời đang hát hiện ở góc trên phải;
  thu gọn thì vẫn chỉ hiện tên bài. Hai kiểu: chữ nghiêng, hoặc kiểu story Instagram (in hoa, rất đậm). Lời lấy từ [LRCLIB](https://lrclib.net) (chỉ gửi tên bài, nghệ sĩ, độ dài bài).
  Tắt được trong Tùy chỉnh → "Hiện lời bài hát".
- **Thông báo**: cắm/rút sạc, pin yếu, sạc đầy, Caps Lock.
- **Kéo đi tự do** – đảo luôn nằm trong màn hình và tự mở về phía còn trống. Tự ẩn khi xem phim/chơi game toàn màn hình.
- **Theme có chuyển động nhẹ**: Cực quang, Hoàng hôn, Đại dương, Neon, Thiên hà, Phố pixel, Thế giới khối, Anime, Mèo…
- **Ảnh của bạn** – nhập ảnh bất kỳ, rồi bấm vào mắt nhân vật để đảo luôn căn vào đó (kể cả khi thu gọn).
- **Font chữ tùy chọn** – chọn bất kỳ font nào có trong Windows hoặc thêm từ file TTF/OTF, đảo đổi ngay.
- Chỉnh kích thước, màu nhấn, độ đậm nền, độ tối, đồng hồ 12/24 giờ, khởi động cùng Windows…

## Cài đặt (cách nhanh nhất)

1. Vào mục **[Releases](../../releases/latest)** và tải file **`DynamicIsland-CaiDat.cmd`**.
2. **Nhấp đúp** vào file vừa tải.
3. Chờ vài giây: app được cài vào `%LOCALAPPDATA%\Programs\DynamicIsland`, tạo shortcut **Dynamic Island**
   trên Desktop và trong Start, rồi tự mở. Đảo hiện ở giữa mép trên màn hình.

> **Windows chặn file?** File tải từ mạng có thể bị cảnh báo "Windows protected your PC".
> Bấm **More info → Run anyway**. Hoặc chuột phải vào file → **Properties** → tích **Unblock** → **OK**, rồi mở lại.

Không cần quyền quản trị, không cần cài thêm gì: app dùng PowerShell và .NET Framework có sẵn trong Windows.

### Yêu cầu

- Windows 10 (bản 1809 trở lên) hoặc Windows 11.
- Phần hiện bài đang phát cần app/trình duyệt hỗ trợ điều khiển nhạc của Windows (hầu hết đều có).

## Cài từ mã nguồn

```powershell
git clone https://github.com/hominhnhut2007/dynamic-island-laptop.git
cd dynamic-island-laptop
```

Sau đó chọn một trong hai cách:

- **Tạo file cài đặt rồi chạy nó** (giống bản Release):
  ```powershell
  powershell -ExecutionPolicy Bypass -File .\TaoBoCaiDat.ps1
  .\DynamicIsland-CaiDat.cmd
  ```
- **Chạy thẳng tại thư mục này** (không cài):
  ```powershell
  powershell -ExecutionPolicy Bypass -File .\TaoShortcut.ps1 -Desktop
  ```
  rồi mở shortcut **Dynamic Island** vừa tạo trên Desktop.

Không tải bằng git? Bấm **Code → Download ZIP**, giải nén, rồi làm như trên.

## Sử dụng

| Thao tác | Kết quả |
|---|---|
| Rê chuột / bấm vào đảo | Mở rộng: đồng hồ, bài đang phát |
| Giữ chuột và kéo | Di chuyển đảo tới bất kỳ đâu |
| `Ctrl + Alt + I` | Ẩn / hiện đảo |
| Nút ⚙ (góc dưới phải khi mở rộng), hoặc chuột phải icon ở khay hệ thống | Mở **Tùy chỉnh** |
| Nút ⏻ (góc dưới trái khi mở rộng, bấm 2 lần) | Tắt app |

Trong **Tùy chỉnh** bạn đổi theme, font chữ, kích thước, màu, độ tối, bật **Khởi động cùng Windows**…
Đổi font: **Giao diện → Font chữ → Đổi font**, rồi bấm một font trong danh sách, hoặc **Thêm từ file…** (nên chọn cả bản thường lẫn bản đậm).
Với theme **Ảnh của bạn**: chọn ảnh, rồi bấm vào giữa hai mắt nhân vật; nút **Vị trí mắt** để chỉnh lại sau.

## Gỡ cài đặt

Tìm **Gỡ Dynamic Island** trong Start và chọn **Yes**. App, shortcut và cài đặt sẽ được xóa.


## Vì sao app chạy bằng PowerShell?

Windows 11 có **Smart App Control** chặn file `.exe` chưa được ký số. Vì vậy app được viết bằng C#/WPF nhưng
**biên dịch ngay trong bộ nhớ** bởi PowerShell (`Add-Type`) mỗi lần mở – mất khoảng 2–3 giây – và không có file `.exe` nào cần chạy.
Shortcut dùng `conhost --headless` nên không hiện cửa sổ đen.

## Cấu trúc thư mục

| File | Vai trò |
|---|---|
| `DynamicIsland.cs` | Toàn bộ mã nguồn app (C# 5, WPF, không XAML) |
| `DynamicIsland.ps1` | Trình khởi chạy: biên dịch `DynamicIsland.cs` trong bộ nhớ rồi chạy |
| `TaoShortcut.ps1` | Vẽ icon và tạo shortcut chạy tại chỗ |
| `TaoBoCaiDat.ps1` | Đóng gói mọi thứ thành **một** file `DynamicIsland-CaiDat.cmd` |
| `GoCaiDat.ps1` | Trình gỡ cài đặt (được cài kèm) |
| `build.bat` | Chỉ để kiểm tra lỗi biên dịch bằng `csc.exe` (file `.exe` tạo ra có thể bị Smart App Control chặn) |
| `fonts/`, `themes/` | Font và ảnh theme tùy chọn (không có trong repo) |

Cài đặt của app lưu ở registry `HKCU\Software\DynamicIslandLaptop`; ảnh và font bạn nhập được chép vào `%APPDATA%\DynamicIslandLaptop`.
