# QTKD — Hệ thống Quản trị Kinh doanh (TH Phase 2)

Backend quản lý **Khách hàng – Hợp đồng – Bảng giá** cho Công ty ABC (logistics/cảng), xây dựng dần qua 3 tuần:

| Tuần | Nội dung | Trạng thái |
|---|---|---|
| 05 | Solution phân lớp, entity, `QtkdDbContext`, migration, seed, `GET /api/customers`, `GET /api/contracts/{id}` | ✅ |
| 06 | CRUD Customer/Contract/PriceList, `POST /api/contracts/{id}/submit` (US03, CTR-01..03) | ✅ |
| 07 | xUnit: unit test + integration test (TC01–TC08), sửa lỗi tìm thấy | ✅ |

**Công nghệ:** .NET 10 · ASP.NET Core Web API · EF Core 10 · PostgreSQL 16 (Docker) · Swagger · xUnit + Testcontainers.

## Cấu trúc thư mục

```
BaiTapTH02/
├── src/
│   ├── QTKD.Domain/          # Entity + enum, không phụ thuộc gì
│   ├── QTKD.Application/     # Service nghiệp vụ, DTO, interface Repository, exception
│   ├── QTKD.Infrastructure/  # QtkdDbContext, cấu hình EF, seed, migration, Repository
│   └── QTKD.Api/             # Controller, middleware lỗi, Program.cs (composition root)
├── tests/
│   ├── QTKD.UnitTests/        # Unit test CTR-01..03 + Service (không cần DB)
│   └── QTKD.IntegrationTests/ # Gọi API thật + PostgreSQL test riêng (Testcontainers)
├── docs/                     # Sơ đồ thành phần, ảnh minh chứng
├── docker-compose.yml        # PostgreSQL + Adminer
├── .env.example              # Mẫu biến môi trường (copy thành .env)
└── QTKD.slnx
```

Sơ đồ thành phần và luồng phụ thuộc: [docs/architecture.md](docs/architecture.md).

## Yêu cầu cài đặt

- .NET SDK 10
- Docker Desktop
- Công cụ EF Core: `dotnet tool install --global dotnet-ef`

## 1. Cấu hình cơ sở dữ liệu

Mật khẩu **không** được lưu trong mã nguồn. Chỉ cần **một** file `.env` ở thư mục gốc (đã nằm trong `.gitignore`):

```powershell
Copy-Item .env.example .env
# Mở .env và đổi POSTGRES_PASSWORD
```

File này được dùng cho cả hai việc:

- **Docker Compose** đọc `.env` để tạo container PostgreSQL với mật khẩu đó.
- **API** (khi chạy ở môi trường Development, gồm cả `dotnet run` và `dotnet ef`) tự ghép chuỗi kết nối từ các giá trị `POSTGRES_*` trong `.env`, nếu chưa có chuỗi kết nối nào khác. Code ở [Program.cs](src/QTKD.Api/Program.cs) và [DotEnvConnectionString.cs](src/QTKD.Api/Configuration/DotEnvConnectionString.cs).

Muốn trỏ API sang database khác thì đặt `ConnectionStrings:QtkdDb` bằng một trong hai cách dưới. Cả hai đều được ưu tiên hơn `.env`:

- [user-secrets](https://learn.microsoft.com/aspnet/core/security/app-secrets):

```powershell
dotnet user-secrets set "ConnectionStrings:QtkdDb" "Host=...;Port=...;Database=...;Username=...;Password=..." --project src/QTKD.Api
```

- biến môi trường `ConnectionStrings__QtkdDb`, ví dụ trên máy CI hoặc production.

Khởi động PostgreSQL và Adminer:

```powershell
docker compose up -d
```

PostgreSQL chạy ở cổng **5433** (tránh trùng Postgres khác ở 5432). Adminer ở http://localhost:8081.

## 2. Chạy migration

Migration nằm trong `src/QTKD.Infrastructure/Persistence/Migrations`. Với bản vừa clone, cần build một lần trước (để tải package NuGet), nếu không `dotnet ef` báo lỗi `NETSDK1004: Assets file ... not found`:

```powershell
dotnet build
```

Lệnh sau tạo bảng **và** nạp dữ liệu mẫu:

```powershell
dotnet ef database update --project src/QTKD.Infrastructure --startup-project src/QTKD.Api
```

Khi thay đổi entity, tạo migration mới:

```powershell
dotnet ef migrations add <TenMigration> --project src/QTKD.Infrastructure --startup-project src/QTKD.Api --output-dir Persistence/Migrations
```

### Dữ liệu mẫu (seed)

Khai báo trong `src/QTKD.Infrastructure/Persistence/Seed/SeedData.cs`, đưa vào migration bằng `HasData`:

| Bảng | Dữ liệu |
|---|---|
| Customers | 1 Công ty Minh Phát (Active), 2 Công ty TNHH Hải Long (Active), 3 Công ty CP Vận tải Sao Mai (Inactive) |
| Contracts | 1 `HD-2026-018` — Minh Phát — 01/10/2026 → 30/09/2027 — **Draft** |
| PriceLists | 1 Bảng giá Port Services 2026 — áp dụng từ 01/10/2026 |
| PriceItems | (1, `PS-LOAD`, 1.250.000) · (1, `PS-STORAGE`, 85.000) |

Sequence Id của các bảng bắt đầu từ 100 để bản ghi tạo mới qua API không trùng Id với dữ liệu seed.

## 3. Chạy API

```powershell
dotnet run --project src/QTKD.Api
```

API chạy tại http://localhost:5080. Swagger UI mở ngay ở trang gốc http://localhost:5080/.

## 4. Thử endpoint

| Method | URL | Kết quả mong đợi |
|---|---|---|
| GET | `/api/customers` | 200 — danh sách 3 khách hàng |
| GET | `/api/contracts/1` | 200 — hợp đồng HD-2026-018, `status: "Draft"` |
| GET | `/api/contracts/999` | 404 — ProblemDetails "Không tìm thấy hợp đồng có Id = 999." |

```powershell
Invoke-RestMethod http://localhost:5080/api/customers
```

```powershell
Invoke-RestMethod http://localhost:5080/api/contracts/1
```

Mẫu phản hồi `GET /api/contracts/1`:

```json
{
  "id": 1,
  "contractNo": "HD-2026-018",
  "customerId": 1,
  "customerName": "Công ty Minh Phát",
  "startDate": "2026-10-01",
  "endDate": "2027-09-30",
  "serviceTerms": null,
  "status": "Draft",
  "submittedAt": null,
  "attachments": []
}
```

Mẫu lỗi `GET /api/contracts/999` (`application/problem+json`):

```json
{
  "title": "Not Found",
  "status": 404,
  "detail": "Không tìm thấy hợp đồng có Id = 999.",
  "instance": "/api/contracts/999"
}
```

### Tuần 06 — CRUD và gửi hợp đồng trình duyệt (US03)

| Method | URL | Mô tả |
|---|---|---|
| GET/POST | `/api/customers` | Danh sách / tạo khách hàng |
| GET/PUT | `/api/customers/{id}` | Xem / sửa khách hàng |
| GET/POST | `/api/contracts` | Danh sách / tạo hợp đồng (luôn Draft) |
| GET/PUT | `/api/contracts/{id}` | Xem / sửa hợp đồng (CTR-01) |
| POST | `/api/contracts/{id}/attachments` | Thêm tệp/hạng mục nội dung (CTR-01) |
| POST | `/api/contracts/{id}/submit` | **US03** — gửi trình duyệt (CTR-02, CTR-03), header `X-User-Role: Sales`, `Idempotency-Key` tuỳ chọn |
| POST | `/api/contracts/{id}/approve` | *Mô phỏng* người duyệt (minh hoạ CTR-03), header `X-User-Role: Approver` |
| GET/POST | `/api/price-lists` | Danh sách / tạo bảng giá |
| GET | `/api/price-lists/{id}` | Xem bảng giá kèm dòng giá |
| GET/POST | `/api/price-lists/{id}/items` | Xem / thêm dòng giá |

Request/response mẫu, bảng đối chiếu US03/CTR-01..03 với code, giả định CTR-02 và cách mô phỏng approval: **[docs/week06.md](docs/week06.md)**.

Chạy nhanh luồng demo tuần 06 (PowerShell, API đang chạy):

```powershell
./docs/demo-week06.ps1
```

## 5. Xem dữ liệu trong PostgreSQL

- **Adminer:** http://localhost:8081 → System `PostgreSQL`, Server `postgres`, Username `qtkd`, Password (trong `.env`), Database `qtkd`.
- **Dòng lệnh** (không cần cài `psql` trên máy). Câu SQL được đưa vào qua stdin vì Windows PowerShell 5.1 làm mất dấu `"` khi truyền tham số cho chương trình ngoài:

```powershell
'SELECT * FROM "Contracts";' | docker exec -i qtkd-postgres psql -U qtkd -d qtkd
```

## 6. Chạy test (tuần 07)

Cần Docker Desktop đang chạy. Integration test **tự tạo một container PostgreSQL riêng** (`postgres:16-alpine`) rồi xoá khi xong, nên không đụng database dev và không cần `.env` hay user-secrets.

```powershell
dotnet test
```

Kết quả mong đợi: `QTKD.UnitTests` 47/47 Passed, `QTKD.IntegrationTests` 22/22 Passed. Chạy riêng từng loại:

```powershell
dotnet test tests/QTKD.UnitTests
```

```powershell
dotnet test tests/QTKD.IntegrationTests
```

Bảng TC01–TC08, lỗi đã tìm thấy và cách sửa, lỗi còn tồn tại: **[docs/week07.md](docs/week07.md)**.

## 7. Chạy lại từ đầu trên máy mới

1. `git clone` repo rồi `cd` vào thư mục.
2. Copy `.env.example` thành `.env`, đổi `POSTGRES_PASSWORD`; chạy `docker compose up -d`. API tự lấy chuỗi kết nối từ `.env`, không cần cấu hình thêm.
3. `dotnet build`, rồi `dotnet ef database update --project src/QTKD.Infrastructure --startup-project src/QTKD.Api`
4. `dotnet run --project src/QTKD.Api --launch-profile http` → mở http://localhost:5080. Ở cửa sổ khác có thể chạy `./docs/demo-week06.ps1` để chạy luồng demo.
5. Dừng API (`Ctrl` + `C`), rồi chạy `dotnet test`.

## Ảnh minh chứng

Ảnh nằm trong [docs/screenshots](docs/screenshots).
