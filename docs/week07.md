# Tuần 07 — Kiểm thử phần đã làm ở tuần 06

Không xây thêm chức năng mới. Tuần này viết test cho chính mã nguồn tuần 06, sửa các lỗi test tìm ra và chạy lại luồng demo.

## 1. Cấu trúc test

| Project | Loại | Tham chiếu | Database |
|---|---|---|---|
| [tests/QTKD.UnitTests](../tests/QTKD.UnitTests) | Unit test nghiệp vụ | `QTKD.Domain`, `QTKD.Application` | **Không dùng DB**. Repository giả trong bộ nhớ ([Fakes](../tests/QTKD.UnitTests/Fakes/InMemoryRepositories.cs)), đồng hồ giả `FakeTimeProvider` |
| [tests/QTKD.IntegrationTests](../tests/QTKD.IntegrationTests) | Integration test gọi API + DB | `QTKD.Api`, `QTKD.Infrastructure` | **PostgreSQL riêng cho test**, do Testcontainers tạo mới mỗi lần chạy rồi xoá |

Integration test dùng `WebApplicationFactory<Program>` để chạy đúng `Program.cs`, middleware, controller, service và EF Core như khi chạy thật. Code nằm ở [QtkdApiFactory.cs](../tests/QTKD.IntegrationTests/QtkdApiFactory.cs).

- **Database test riêng:**
  - Container `postgres:16-alpine` có cổng ngẫu nhiên, database `qtkd_test`, tài khoản do Testcontainers sinh ra.
  - Chuỗi kết nối tới container được truyền bằng `UseSetting`. WebApplicationFactory đưa giá trị này vào app như tham số dòng lệnh, nên nó **ghi đè** user-secrets và biến môi trường `ConnectionStrings__QtkdDb`.
  - Môi trường `Testing` cũng không nạp user-secrets.
  - Chốt an toàn: trước khi chạy migration, factory kiểm tra chuỗi kết nối phải trỏ đúng cổng của container và database `qtkd_test`. Nếu sai thì dừng ngay, không bao giờ ghi vào database dev ở cổng 5433.
- **Schema:** tạo bằng đúng các migration của dự án (`Database.MigrateAsync()`). Vì vậy DB test cũng có dữ liệu seed: 3 khách hàng và HD-2026-018.
- **Dữ liệu test:** mỗi test tự tạo khách hàng/hợp đồng riêng, với số hợp đồng ngẫu nhiên, nên các test độc lập với nhau.
- **Kiểm tra 3 lớp:** HTTP status, nội dung trả về, và **dữ liệu đọc thẳng từ DB** (`Factory.QueryDbAsync`) sau khi gọi API. Không kết luận đạt chỉ vì API trả 200.

Chạy test (cần Docker đang chạy):

```powershell
dotnet test
```

## 2. Bảng TC01–TC08

Tất cả TC đều **tự động**. Ngoài ra, cả 8 TC còn được chạy **thủ công** bằng Postman collection "QTKD API - Tuan 06" (ảnh ở [week06.md](week06.md#7-ảnh-minh-chứng)).

| TC | Dữ liệu / thao tác | Kết quả mong đợi | Test tự động (integration) | Test bổ trợ (unit) | Tự động / Thủ công | Kết quả |
|---|---|---|---|---|---|---|
| TC01 | Tạo Customer hợp lệ | 201, đọc lại được từ DB | `CustomerApiTests.TC01_…`: kiểm 201 + Location, body, dòng trong `Customers`, GET lại | `CustomerServiceTests.Tao_Customer_hop_le_…` | Tự động + thủ công (Postman 01) | ✅ Pass |
| TC02 | Tạo Customer thiếu tên | 400, có thông báo lỗi | `CustomerApiTests.TC02_…` với 3 body `{}`, `name: null`, `name: "   "`: kiểm 400, `errors.Name`, số dòng `Customers` không đổi | `Tao_Customer_thieu_ten_…` (null, "", "   ") | Tự động | ✅ Pass |
| TC03 | Sửa Contract ở Draft | Thành công khi dữ liệu hợp lệ | `ContractApiTests.TC03_…`: kiểm 200, body, DB đã cập nhật | `Ctr01EditRuleTests.UpdateDetails_khi_Draft_hoac_RevisionRequested…`, `ContractServiceTests.Sua_Contract_Draft…` | Tự động + thủ công (Postman 05) | ✅ Pass |
| TC04 | Sửa Contract ở PendingApproval | Bị từ chối; dữ liệu giữ nguyên | `ContractApiTests.TC04_…`: kiểm 409 `CTR-01`; DB giữ nguyên ServiceTerms, EndDate, Status và cả `xmin` (dòng không bị UPDATE) | `Ctr01EditRuleTests.UpdateDetails_khi_trang_thai_khac…` (4 trạng thái) | Tự động + thủ công (Postman 10) | ✅ Pass |
| TC05 | Submit thiếu điều kiện CTR-02 | Bị từ chối; vẫn Draft | `ContractApiTests.TC05_…`: kiểm 400 có `errors.ServiceTerms` + `errors.Attachments`; DB vẫn Draft, 0 ApprovalRequest | `Ctr02SubmitConditionTests` (6 điều kiện thiếu + thiếu nhiều điều kiện) | Tự động + thủ công (Postman 03, 04) | ✅ Pass |
| TC06 | Submit hợp lệ | PendingApproval | `ContractApiTests.TC06_…`: kiểm 200 body; DB PendingApproval, có SubmittedAt, đúng 1 ApprovalRequest khớp `approvalId`; GET lại | `Ctr02…Submit_khi_du_dieu_kien…` | Tự động + thủ công (Postman 07) | ✅ Pass |
| TC07 | Chuyển Draft thẳng Approved | Bị từ chối | `ContractApiTests.TC07_…`: approve khi Draft → 409 `CTR-03`; PUT kèm `"status":"Approved"` → vẫn Draft; DB Draft, 0 ApprovalRequest | `Ctr03ApprovalFlowTests` | Tự động + thủ công (Postman 12) | ✅ Pass |
| TC08 | Submit lặp một Contract | Không tạo thêm kết quả xử lý trùng | `TC08a` lặp tuần tự (cùng key → cùng kết quả; không key → 409). `TC08b` 5 request đồng thời không key → 1×200 + 4×409. `TC08c` 5 request đồng thời cùng key → 5×200 cùng `approvalId`. Cả 3 đều kiểm DB chỉ có 1 ApprovalRequest | `ContractServiceTests.Submit_lap_cung_IdempotencyKey…`, `Thua_cuoc_dua_…`, `Ctr03…Submit_khi_khong_phai_Draft…` | Tự động + thủ công (Postman 08, 09) | ✅ Pass (sau khi sửa lỗi 1 và 2) |

Ngoài TC01–TC08 còn có các test bổ sung:

- **Integration:** 403 khi không có quyền (AC01), 404 khách hàng, đọc hợp đồng seed, PriceList + PriceItem liên kết đúng, đơn giá 0 / âm → 400.
- **Unit:**
  - Tạo hợp đồng luôn Draft; trùng số → 409; khách hàng không tồn tại → 400.
  - Trạng thái Customer sai → 400; sửa Customer không gửi Status thì giữ nguyên.
  - "Hôm nay" tính theo múi giờ của `TimeProvider`.
  - Thời điểm submit được làm tròn xuống micro giây (lỗi 1).
  - Thua cuộc đua cùng key → nhận kết quả của request thắng; không có key → vẫn 409 (lỗi 2). Test này không phụ thuộc thời điểm chạy.
  - Key đã dùng cho hợp đồng khác → 409; hợp đồng không tồn tại → 404.

**Kết quả cuối**: `QTKD.UnitTests` 47/47 Passed, `QTKD.IntegrationTests` 22/22 Passed. Trong đó có 4 test cho phần API tự đọc `.env`, thêm sau khi viết báo cáo; xem `DotEnvConnectionStringTests`. Xem:

- [test-results/week07_unit_tests.trx](test-results/week07_unit_tests.trx)
- [test-results/week07_integration_tests.trx](test-results/week07_integration_tests.trx)
- [screenshots/week07_dotnet_test.png](screenshots/week07_dotnet_test.png)

Integration test đã được chạy lặp 5 lần liên tiếp đều đạt, nên các test đồng thời (TC08b/c) không chập chờn.

## 3. Lỗi đã tìm thấy và đã sửa

Cả hai lỗi đều do integration test TC08 phát hiện ở lần chạy đầu. Lần chạy đó cho kết quả `Failed: 2, Passed: 14`. Sau đó mình thêm unit test tái hiện từng lỗi một cách cố định, không phụ thuộc thời điểm chạy: `SubmittedAt_duoc_lam_tron_xuong_micro_giay…` và `Thua_cuoc_dua_cung_IdempotencyKey…`.

### Lỗi 1 — Gửi lại cùng Idempotency-Key trả về `submittedAt` khác lần đầu

- **Tái hiện:**
  - Test `TC08a_Submit_lap_tuan_tu_khong_tao_them_ApprovalRequest`.
  - Thủ công: submit 2 lần cùng header `Idempotency-Key`. Lần 1 trả `"submittedAt": "…17.3775499Z"`, lần 2 trả `"…17.377549Z"`. Hai response lẽ ra phải giống hệt nhau.
- **Nguyên nhân:**
  - `DateTime` của .NET có độ chính xác 100 ns (7 chữ số thập phân), còn kiểu `timestamp with time zone` của PostgreSQL chỉ lưu tới micro giây (6 chữ số).
  - Lần 1 trả về giá trị trong bộ nhớ (7 chữ số). Lần 2 đọc lại từ DB (6 chữ số).
  - Ảnh hưởng tương tự tới `uploadedAt` của tệp đính kèm và `DecidedAt`.
- **Sửa:**
  - Thêm `ContractService.UtcNowForDb()`, làm tròn xuống micro giây trước khi gán vào entity.
  - Dùng hàm này cho submit, thêm tệp và approve.
  - Giá trị trả về giờ luôn bằng giá trị lưu trong DB.

### Lỗi 2 — Nhiều request đồng thời cùng Idempotency-Key: request thua bị 409 thay vì nhận lại kết quả

- **Tái hiện:** test `TC08c_Submit_dong_thoi_cung_IdempotencyKey_deu_nhan_cung_ket_qua` gửi cùng lúc 5 request với cùng key. Kết quả trước khi sửa là 1×200 và 4×409. Đây là tình huống client retry khi mạng chậm.
- **Nguyên nhân:**
  - Cả 5 request tra key cùng lúc, lúc đó chưa thấy bản ghi nào.
  - Khi lưu, request thắng được ghi. Các request còn lại bị chặn theo hai cách:
    - bởi `xmin` hoặc unique index (`ConflictException`);
    - hoặc, nếu đọc hợp đồng sau khi request thắng đã lưu, bởi lỗi sai trạng thái (`US03-AC02`).
  - Dữ liệu không bị trùng (AC05 vẫn đúng), nhưng client nhận 409 dù yêu cầu của nó thực chất đã thành công.
- **Sửa:**
  - Trong `ContractService.SubmitAsync`, khi có key mà gặp `ConflictException` hoặc `BusinessRuleException("US03-AC02")`, service tra lại key bằng `TryReplayAsync`.
  - Nếu request thắng đã lưu với key này thì trả đúng kết quả đó (200, cùng `approvalId`). Nếu không thì giữ nguyên lỗi 409.
  - Request **không có** key vẫn nhận 409 như trước (TC08b).

| Bước | Commit |
|---|---|
| Thêm test tái hiện lỗi. Ở commit này `dotnet test` cho 2 unit test + TC08a + TC08c fail | [`4868065`](https://github.com/GoodGuyTn/PTUDHTTTHD-QTKD-Phase2/commit/4868065) |
| Sửa lỗi 1 và 2. Từ commit này tất cả test đều đạt | [`cf42a8d`](https://github.com/GoodGuyTn/PTUDHTTTHD-QTKD-Phase2/commit/cf42a8d) |

Để tự tái hiện: `git checkout 4868065` rồi `dotnet test`. TC08a fail khoảng 9/10 lần chạy, vì chỉ lộ ra khi chữ số thập phân thứ 7 của thời điểm khác 0. Unit test `SubmittedAt_duoc_lam_tron…` thì luôn fail.

## 4. Các tình huống đã thử nhưng không phát hiện lỗi

- CTR-01 với cả 6 trạng thái hợp đồng. Thêm tệp khi PendingApproval cũng bị chặn.
- CTR-02 với từng điều kiện thiếu riêng lẻ và thiếu nhiều điều kiện cùng lúc:
  - khách hàng Inactive / không có khách hàng;
  - ngày ngược;
  - hợp đồng hết hạn, kể cả biên "hết hạn đúng hôm nay vẫn hợp lệ".
- CTR-03 bằng hai đường: gọi approve khi Draft, và gửi `status` trong body PUT.
- Submit từ các trạng thái PendingApproval / Approved / RevisionRequested / Rejected.
- Phân quyền: không có header, hoặc sai vai trò.
- 5 request submit đồng thời không có key.

## 5. Chạy lại luồng demo tuần 06 sau khi sửa

Đã chạy lại `./docs/demo-week06.ps1` trên API thật (DB dev) ngày 10/12/2026. Kết quả đúng như tuần 06:

1. Tạo Customer → 201.
2. Tạo Contract → 201 Draft.
3. Submit thiếu → 400, vẫn Draft.
4. Bổ sung điều khoản và tệp.
5. Submit → 200 PendingApproval.
6. Submit lặp cùng key → 200, `submittedAt` **giống hệt** lần đầu (`2026-12-10T08:16:08.277835Z`); không key → 409.
7. Sửa khi PendingApproval → 409 CTR-01.
8. DB có đúng 1 ApprovalRequest.

## 6. Lỗi / giới hạn còn tồn tại

| # | Mô tả | Ảnh hưởng | Hướng xử lý |
|---|---|---|---|
| 1 | Thêm tệp đính kèm không cập nhật dòng `Contracts`, nên không được `xmin` bảo vệ. Thêm tệp đúng lúc hợp đồng đang được submit thì tệp vẫn được ghi sau khi submit. | Hiếm; chỉ khi 2 thao tác trùng thời điểm | Cập nhật một cột của Contract (ví dụ `UpdatedAt`) khi thêm tệp, để `xmin` được kiểm |
| 2 | DB cho phép `UnitPrice = 0` (`CHECK >= 0`) trong khi API yêu cầu `> 0` | Không ảnh hưởng qua API; chỉ khi ghi thẳng DB | Migration đổi check constraint thành `> 0` |
| 3 | Lỗi khoá ngoại / check constraint từ DB (SQLSTATE 23503 / 23514) trả 500 thay vì 400/409 | Không xảy ra qua API hiện tại vì Service đã kiểm trước | Map thêm trong `UnitOfWork` |
| 4 | Phân quyền chỉ mô phỏng bằng header `X-User-Role`; tệp đính kèm chỉ là metadata; Idempotency-Key không hết hạn, và gửi lại cùng key với body khác vẫn nhận kết quả cũ | Đúng phạm vi đề (chưa làm Approval đầy đủ, chưa đăng nhập) | Ngoài phạm vi Phase 2 |

## 7. Demo cuối: clone → cấu hình → migration → chạy API → chạy test

Các bước chi tiết ở [README mục 7](../README.md#7-chạy-lại-từ-đầu-trên-máy-mới). Tóm tắt:

```powershell
git clone https://github.com/GoodGuyTn/PTUDHTTTHD-QTKD-Phase2.git
```

```powershell
cd PTUDHTTTHD-QTKD-Phase2; Copy-Item .env.example .env
```

Sau đó:

1. Sửa `POSTGRES_PASSWORD` trong `.env`, rồi chạy `docker compose up -d`.
2. Không cần đặt chuỗi kết nối riêng: API tự đọc `.env`.
3. Chạy `dotnet build`, rồi `dotnet ef database update --project src/QTKD.Infrastructure --startup-project src/QTKD.Api`.
4. Chạy `dotnet run --project src/QTKD.Api --launch-profile http`.
5. Dừng API, rồi chạy `dotnet test`.
