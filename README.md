# Photo Booking

Photo Booking là ứng dụng đặt lịch chụp ảnh cho studio **thereal.binn**. Khách có thể xem ảnh, chọn gói và khung giờ, rồi theo dõi lịch đã đặt. Studio có trang quản trị để xử lý đơn, cấu hình lịch làm việc và theo dõi doanh thu.

[Mở trang đặt lịch](https://therealbinn-studio.vercel.app/)

## Tính năng

| Khu vực | Tính năng |
| --- | --- |
| Khách hàng | Xem thư viện ảnh, đăng ký bằng email và mật khẩu, đăng nhập qua Google khi đã cấu hình Supabase Auth, sửa hồ sơ và xem các đơn của mình. |
| Đặt lịch | Chọn gói, ngày và giờ trống. Xem tạm tính với phí makeup và ưu đãi 10% cho lần đặt thứ tư đủ điều kiện. Nhận thông báo khi khung giờ vừa được khách khác đặt. |
| Quản lý đơn | Xác nhận, hoàn thành hoặc hủy đơn. Ghi chú cho khách, nhập giờ kết thúc thực tế và tính phụ phí chụp thêm theo mỗi 10 phút. |
| Quản lý studio | Cập nhật gói chụp, phụ phí, giờ làm việc, ngày nghỉ và ảnh trong thư viện. |
| Doanh thu | Xem doanh thu theo ngày chụp tại Việt Nam từ các đơn hoàn thành. Báo cáo hiển thị riêng số đơn thiếu dữ liệu giá. |
| Email | Gửi thông báo đã nhận đơn, xác nhận, hủy và nhắc khách trước lịch chụp khoảng 24 giờ. Email có thể chứa link xem hoặc hủy lịch. |

## Luồng đặt lịch và phân quyền

1. Khách chọn gói và khung giờ trên giao diện. Lựa chọn này nằm trong trạng thái trình duyệt cho đến khi khách gửi đơn.
2. API kiểm tra lại giờ trống, sau đó lưu đơn ở trạng thái `Pending` cùng các mốc 30 phút trong `BookingSlots`. Khóa chính của mốc giờ chặn hai yêu cầu ghi cùng một mốc. Nếu gặp xung đột, API trả `409 Conflict` để giao diện báo khách chọn giờ khác.
3. Quản trị chuyển đơn sang `Confirmed`, sau đó có thể đánh dấu `Completed`. Khi đơn trở thành `Cancelled`, hệ thống giải phóng khung giờ và giữ đơn trong lịch sử.

ASP.NET Core Identity cấp phiên qua cookie. API quản trị yêu cầu vai trò `Admin`. Vai trò `Customer` cho phép đặt lịch và xem đơn thuộc tài khoản của mình. Khách chưa đăng nhập có thể xem thư viện, gói chụp và giờ trống. Link `/manage/:token` cho phép xem đơn hoặc hủy nếu đủ điều kiện, nên cần giữ link riêng.

## Kiến trúc và công nghệ

```mermaid
flowchart LR
    Browser["Trình duyệt"] --> Web["Angular trên Vercel"]
    Web -->|"/api/*"| API["ASP.NET Core trên Render"]
    API --> DB["PostgreSQL trên Supabase"]
    API --> Auth["Supabase Auth cho đăng nhập Google"]
    API --> Mail["Gmail API hoặc SMTP"]
```

- **Frontend** dùng Angular 22, TypeScript và Tailwind CSS.
- **Backend** dùng ASP.NET Core .NET 10, Entity Framework Core, Npgsql và FluentValidation.
- **Dữ liệu** nằm trong schema `photobooking` của PostgreSQL. Email chờ gửi được lưu trong `EmailOutbox` cùng giao dịch tạo đơn, rồi worker xử lý ở chế độ nền.
- **Triển khai** dùng [Vercel rewrite](src/web/vercel.json) để chuyển tiếp API tới Render. Repo cũng có [Docker Compose production](docker-compose.prod.yml) với Caddy và kết nối Supabase qua TLS.

### Cấu trúc repo

| Đường dẫn | Nội dung |
| --- | --- |
| [`src/web/`](src/web/) | Giao diện đặt lịch, tài khoản khách hàng, thư viện ảnh và quản trị |
| [`src/Api/`](src/Api/) | API, nghiệp vụ, xác thực và worker gửi email |
| [`src/Api/Infrastructure/Persistence/Migrations/`](src/Api/Infrastructure/Persistence/Migrations/) | Migrations EF Core cho PostgreSQL |
| [`tests/Api.Tests/`](tests/Api.Tests/) | Kiểm thử API và kiểm thử tích hợp với PostgreSQL Testcontainers |
| [`.github/workflows/ci.yml`](.github/workflows/ci.yml) | Kiểm thử, build và xuất bản Docker image lên GHCR khi push vào `main` |

## Chạy trên máy local

Yêu cầu Docker và Docker Compose. Nếu muốn dùng trang quản trị, tạo file `.env` ở thư mục gốc và điền thông tin tài khoản dùng riêng cho local.

```dotenv
ADMIN_EMAIL=admin@example.test
ADMIN_PASSWORD=Replace-This-Local-Password-123!
```

Chạy lệnh sau từ thư mục gốc.

```sh
docker compose up -d --build
```

| Địa chỉ | Mục đích |
| --- | --- |
| [127.0.0.1:8080](http://127.0.0.1:8080/) | Trang khách hàng |
| [Đăng nhập quản trị](http://127.0.0.1:8080/admin/login) | Dùng tài khoản admin được khởi tạo từ `.env` |
| [Mailpit](http://127.0.0.1:8025/) | Xem các email gửi trong môi trường local |
| `127.0.0.1:5433` | Kết nối vào PostgreSQL local |

Khi chạy local lần đầu, API áp dụng migration và tạo dữ liệu mẫu cho gói chụp và giờ làm việc.

## Cấu hình production

Trên Render, đặt các biến môi trường cho backend. Giữ mật khẩu, OAuth Client Secret và Refresh Token trong phần biến môi trường của dịch vụ.

| Mục | Biến môi trường chính |
| --- | --- |
| Database Supabase | `ConnectionStrings__Default` theo định dạng Npgsql và `Database__MigrateOnStartup=true` khi muốn API chạy migrations lúc khởi động. |
| Tài khoản quản trị | `Admin__Email`, `Admin__Password` để khởi tạo tài khoản admin mới. |
| Đăng nhập Google | `Supabase__Url`, `Supabase__PublishableKey`, `Supabase__CallbackUrl`. Thêm callback `/api/customer/google/callback` trên domain frontend vào danh sách Redirect URLs của Supabase Auth. |
| Email Gmail API | `Email__Provider=Gmail`, `Email__From`, `Email__GmailClientId`, `Email__GmailClientSecret`, `Email__GmailRefreshToken`. Hộp thư gửi cấp quyền OAuth `gmail.send`. |
| Link trong email | `App__PublicBaseUrl` trỏ tới địa chỉ frontend mà khách truy cập. |

## Kiểm thử

Để chạy kiểm thử API, cài .NET SDK 10 và bật Docker để Testcontainers khởi tạo PostgreSQL.

```sh
dotnet test PhotoBooking.sln -c Release
```

Frontend dùng Node.js 22 theo cấu hình CI. Chạy các lệnh sau từ thư mục gốc.

```sh
cd src/web
npm ci
npm test -- --watch=false
npm run build
```
