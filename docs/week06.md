# Tuần 06 — Chức năng nghiệp vụ và gửi hợp đồng trình duyệt (US03)

Tiếp tục dùng solution và database của tuần 05. Migration bổ sung: `ContractSubmission`. Migration này thêm cột `ServiceTerms` và `SubmittedAt` vào `Contracts`, và tạo hai bảng `ContractAttachments` và `ApprovalRequests`.

```powershell
dotnet ef database update --project src/QTKD.Infrastructure --startup-project src/QTKD.Api
```

Chạy lại toàn bộ luồng demo: `./docs/demo-week06.ps1`.

## 1. US03 — điều kiện, trạng thái và trường hợp từ chối

> **US03**: As a Sales Staff member, I want to submit a completed contract for approval, so it can be reviewed and approved through the defined process.

| | Nội dung |
|---|---|
| Trạng thái trước | `Draft` |
| Trạng thái sau (thành công) | `PendingApproval`, đồng thời tạo **đúng 1** bản ghi `ApprovalRequests` (Pending) |
| Điều kiện (CTR-02) | Khách hàng tồn tại và `Active`; `EndDate ≥ StartDate` và hợp đồng chưa hết hạn (`EndDate ≥ hôm nay`); có `ServiceTerms`; có ≥ 1 tệp đính kèm |
| Từ chối | Không có quyền → **403** (AC01) · Không phải `Draft` → **409** (AC02) · Thiếu điều kiện CTR-02 → **400** kèm **toàn bộ** điều kiện chưa đạt (AC03) · Không tồn tại → **404** |
| Khi bị từ chối | Không thay đổi gì: Contract giữ nguyên trạng thái, không tạo ApprovalRequest. Lý do: mọi kiểm tra chạy trước `SaveChanges`. |
| Gửi lặp (AC05) | Gửi lại tuần tự cùng `Idempotency-Key` → trả lại đúng kết quả lần đầu (cùng `approvalId`). Không có key → 409. Hai request đồng thời không có key → 1 thành công, các request còn lại nhận 409; cùng key → tất cả nhận cùng kết quả (sửa ở tuần 07). |

## 2. Đối chiếu US03 / CTR-01..03 với code

| Quy tắc | Ý nghĩa | Xử lý trong code | Kiểm chứng |
|---|---|---|---|
| **CTR-01** | Chỉ sửa hợp đồng ở Draft / RevisionRequested | `Contract.IsEditable`, `Contract.EnsureEditable()`, được gọi từ `UpdateDetails()` và `AddAttachment()` ([Contract.cs](../src/QTKD.Domain/Entities/Contract.cs)). `ContractService.UpdateAsync` / `AddAttachmentAsync` kiểm trạng thái **trước** khi kiểm dữ liệu. | `PUT /api/contracts/{id}` khi PendingApproval → 409, `ruleCode: "CTR-01"`, dữ liệu không đổi |
| **CTR-02** | Chỉ submit khi khách hàng, ngày hiệu lực, nội dung/tệp bắt buộc hợp lệ | `Contract.GetSubmitViolations(today)` gom **tất cả** lỗi. `Contract.Submit()` gọi `ThrowIfAny()` trước khi đổi trạng thái. | Submit khi thiếu `ServiceTerms` / tệp → 400, `errors` liệt kê từng điều kiện, trạng thái vẫn Draft |
| **CTR-03** | Không chuyển thẳng Draft → Approved | `Contract.Submit()` chỉ đặt `PendingApproval`. `Contract.Approve()` bắt buộc đang `PendingApproval`. `SaveContractRequest` **không có** trường `Status` nên tạo/sửa không đổi được trạng thái. | `POST /api/contracts/{id}/approve` với hợp đồng Draft → 409, `ruleCode: "CTR-03"` |
| US03-AC01 | Không có quyền → 403 | `ContractService.EnsureRole()` (header `X-User-Role`) | Submit không có header → 403 |
| US03-AC02 | Sai trạng thái → 409 | `Contract.Submit()`: `Status != Draft` → `BusinessRuleException("US03-AC02")` | Submit lần 2 không có key → 409 |
| US03-AC03 | CTR-02 không đạt → 400 + danh sách điều kiện | `ValidationException.Errors` → `ValidationProblemDetails` ([ExceptionMiddleware.cs](../src/QTKD.Api/Middleware/ExceptionMiddleware.cs)) | Xem mẫu 400 bên dưới |
| US03-AC04 | Hợp lệ → tạo approval + PendingApproval | `Contract.Submit()` tạo `ApprovalRequest` rồi `UnitOfWork.SaveChangesAsync()` lưu cả hai trong 1 transaction | 200 `{ contractId, status, approvalId }` |
| US03-AC05 | Lặp/đồng thời không tạo nhiều approval | `ContractService.SubmitAsync` tra `Idempotency-Key`. Concurrency token `xmin` trên Contract. Partial unique index `UX_ApprovalRequests_Contract_Pending`. Unique `IdempotencyKey`. | Thử thủ công bằng curl: 5 request submit song song → `200 409 409 409 409`, DB chỉ có 1 ApprovalRequest (tuần 07: integration test `TC08b`, `TC08c`) |

Kiểm tra dữ liệu Customer / Contract / Pricing (trước khi lưu):

| Chức năng | Kiểm tra | Code |
|---|---|---|
| Customer tạo/sửa | `Name` bắt buộc, ≤ 200 ký tự; `Status` ∈ {Active, Inactive}; không gửi `Status` → tạo mới là Active, cập nhật thì giữ nguyên | `CustomerService.Validate` |
| Contract tạo/sửa | `ContractNo` bắt buộc, ≤ 50, không trùng (409); `CustomerId` tồn tại **và Active**; có đủ 2 ngày, `EndDate ≥ StartDate` | `ContractService.ValidateAsync` |
| PriceList tạo | `Name` bắt buộc; `EffectiveDate` bắt buộc | `PriceListService.CreateAsync` |
| PriceItem thêm | Bảng giá `{id}` phải tồn tại (404); `ServiceCode` bắt buộc, không trùng trong bảng giá (409); `UnitPrice > 0`, tối đa 2 chữ số thập phân | `PriceListService.AddItemAsync` |

## 3. Giả định cần xác nhận (không phải yêu cầu chính thức)

Phase 1 chưa chốt danh sách tệp/nội dung bắt buộc và người được submit, nên bản demo dùng các giả định sau:

1. **Nội dung bắt buộc** = trường `ServiceTerms` (điều khoản dịch vụ) không rỗng.
2. **Tệp bắt buộc** = ít nhất 1 bản ghi `ContractAttachments`, loại tài liệu bất kỳ. Chưa phân biệt theo loại hợp đồng. Chỉ lưu metadata (tên tệp, loại), **chưa upload tệp thật**.
3. **Ngày hiệu lực hợp lệ** khi submit = `EndDate ≥ StartDate` và `EndDate ≥ ngày hiện tại`. Ngày bắt đầu được phép ở quá khứ, nên hợp đồng mẫu HD-2026-018 (bắt đầu 01/10/2026) vẫn submit được.
4. **Người được submit** = vai trò `Sales`, truyền qua header `X-User-Role`. Đây chỉ là mô phỏng: chưa có đăng nhập/JWT, ai gửi đúng header cũng qua.
5. Hợp đồng `RevisionRequested` được **sửa** (CTR-01) nhưng chưa được submit. Theo sơ đồ trạng thái, hợp đồng phải quay về `Draft` trước khi submit; bước này thuộc quy trình Approval, nằm ngoài phạm vi tuần 06.

## 4. Cách mô phỏng approval và giới hạn

- Mỗi lần submit thành công tạo 1 dòng trong `ApprovalRequests` (Pending). Dòng này đóng vai trò "approval instance" của AC04.
- `POST /api/contracts/{id}/approve` (header `X-User-Role: Approver`) **chỉ để minh hoạ CTR-03**. Endpoint này đổi ApprovalRequest sang Approved và Contract sang Approved.
- Chống xử lý trùng có 3 lớp:
  1. `Idempotency-Key`: gửi lại cùng key thì nhận lại kết quả cũ.
  2. Concurrency token `xmin` của PostgreSQL trên bảng Contracts: request lưu sau bị 409.
  3. Partial unique index: mỗi hợp đồng có tối đa 1 ApprovalRequest Pending, kể cả khi 2 request lọt qua bước kiểm tra cùng lúc.
- **Giới hạn hiện tại**:
  - Chưa có nhiều bước duyệt, người duyệt được giao (APR-01), reject / request revision, comment bắt buộc khi reject (APR-03).
  - Chưa có thông báo và ký điện tử.
  - Phân quyền chỉ là header.
  - Tệp đính kèm chỉ là metadata.
  - Idempotency-Key không hết hạn. *(Lỗi "hai request đồng thời cùng key nhận 409" đã được sửa ở tuần 07 — xem [week07.md](week07.md).)*
  - Thêm tệp đính kèm không cập nhật dòng Contracts nên không được `xmin` bảo vệ. Nếu thêm tệp đúng lúc hợp đồng đang được submit thì tệp vẫn có thể được ghi sau khi submit.
  - Gửi lại cùng key nhưng body khác vẫn nhận kết quả cũ, không báo lỗi.

## 5. Danh sách API và request/response mẫu

Base URL: `http://localhost:5080`. Mọi lỗi trả `application/problem+json`:

- 400 có thêm `errors` (tên trường → danh sách lỗi).
- 409 do quy tắc nghiệp vụ có thêm `ruleCode`.

| Method | URL | Thành công | Lỗi |
|---|---|---|---|
| GET | `/api/customers` | 200 | — |
| GET | `/api/customers/{id}` | 200 | 404 |
| POST | `/api/customers` | 201 | 400 |
| PUT | `/api/customers/{id}` | 200 | 400, 404 |
| GET | `/api/contracts` | 200 | — |
| GET | `/api/contracts/{id}` | 200 | 404 |
| POST | `/api/contracts` | 201 (Draft) | 400, 409 trùng số |
| PUT | `/api/contracts/{id}` | 200 | 400, 404, 409 CTR-01 / trùng số |
| POST | `/api/contracts/{id}/attachments` | 201 | 400, 404, 409 CTR-01 |
| POST | `/api/contracts/{id}/submit` | 200 | 400 CTR-02, 403, 404, 409 |
| POST | `/api/contracts/{id}/approve` *(mô phỏng)* | 200 | 403, 404, 409 CTR-03 |
| GET | `/api/price-lists` | 200 | — |
| GET | `/api/price-lists/{id}` | 200 | 404 |
| POST | `/api/price-lists` | 201 | 400 |
| GET | `/api/price-lists/{id}/items` | 200 | 404 |
| POST | `/api/price-lists/{id}/items` | 201 | 400, 404, 409 trùng mã |

### Tạo khách hàng

`POST /api/customers`

```json
{ "name": "Công ty TNHH Logistics Đông Á" }
```

→ `201 Created`, header `Location: /api/customers/100`

```json
{ "id": 100, "name": "Công ty TNHH Logistics Đông Á", "status": "Active" }
```

Thiếu tên / sai trạng thái → `400`

```json
{
  "title": "Bad Request", "status": 400, "detail": "Dữ liệu không hợp lệ.", "instance": "/api/customers",
  "errors": {
    "Name": ["Tên khách hàng là bắt buộc."],
    "Status": ["Trạng thái khách hàng chỉ nhận Active hoặc Inactive."]
  }
}
```

### Tạo hợp đồng

`POST /api/contracts`

```json
{ "contractNo": "HD-2026-031", "customerId": 100, "startDate": "2027-01-01", "endDate": "2027-12-31" }
```

→ `201 Created`

```json
{
  "id": 100, "contractNo": "HD-2026-031", "customerId": 100,
  "customerName": "Công ty TNHH Logistics Đông Á",
  "startDate": "2027-01-01", "endDate": "2027-12-31",
  "serviceTerms": null, "status": "Draft", "submittedAt": null, "attachments": []
}
```

Dữ liệu sai: thiếu số, khách hàng Inactive, ngày ngược → `400`

```json
{
  "title": "Bad Request", "status": 400, "detail": "Dữ liệu không hợp lệ.", "instance": "/api/contracts",
  "errors": {
    "ContractNo": ["Số hợp đồng là bắt buộc."],
    "CustomerId": ["Khách hàng 'Công ty CP Vận tải Sao Mai' đang Inactive, không được lập hợp đồng."],
    "EndDate": ["Ngày kết thúc phải lớn hơn hoặc bằng ngày bắt đầu."]
  }
}
```

Trùng số hợp đồng → `409` `{ "title": "Conflict", "detail": "Số hợp đồng 'HD-2026-031' đã tồn tại." }`

### Sửa hợp đồng và thêm tệp

`PUT /api/contracts/100`

```json
{
  "contractNo": "HD-2026-031", "customerId": 100, "startDate": "2027-01-01", "endDate": "2027-12-31",
  "serviceTerms": "Xếp dỡ và lưu bãi container theo bảng giá Port Services 2026."
}
```

→ `200` trả về hợp đồng đã sửa.

`POST /api/contracts/100/attachments`

```json
{ "fileName": "HD-2026-031_scan.pdf", "documentType": "SignedContract" }
```

→ `201`

```json
{ "id": 1, "fileName": "HD-2026-031_scan.pdf", "documentType": "SignedContract", "uploadedAt": "2026-12-03T14:38:17.25Z" }
```

Sửa khi đã PendingApproval → `409`

```json
{
  "title": "Conflict", "status": 409, "instance": "/api/contracts/100", "ruleCode": "CTR-01",
  "detail": "Chỉ được sửa hợp đồng ở trạng thái Draft hoặc RevisionRequested. Hợp đồng HD-2026-031 đang ở trạng thái PendingApproval."
}
```

### Gửi trình duyệt (US03)

```http
POST /api/contracts/100/submit
X-User-Role: Sales
Idempotency-Key: 41c9bad7-e7e2-425b-bf92-8d9dd0388b80
Content-Type: application/json

{ "comment": "Đã bổ sung đủ hồ sơ" }
```

Thành công → `200`. Gửi lại cùng key → `200` với **cùng** `approvalId`.

```json
{ "contractId": 100, "status": "PendingApproval", "approvalId": 1, "submittedAt": "2026-12-03T14:38:17.37Z" }
```

Thiếu dữ liệu (CTR-02) → `400`, hợp đồng vẫn Draft:

```json
{
  "title": "Bad Request", "status": 400, "instance": "/api/contracts/100/submit",
  "detail": "Hợp đồng chưa đủ điều kiện gửi trình duyệt (CTR-02).",
  "errors": {
    "ServiceTerms": ["Thiếu nội dung điều khoản dịch vụ (ServiceTerms)."],
    "Attachments": ["Cần ít nhất một tệp đính kèm bắt buộc (ví dụ bản hợp đồng)."]
  }
}
```

Không có header `X-User-Role: Sales` → `403`

```json
{ "title": "Forbidden", "status": 403, "detail": "Chỉ vai trò 'Sales' mới được gửi hợp đồng trình duyệt. Gửi header X-User-Role: Sales (mô phỏng phân quyền)." }
```

Đã PendingApproval, gửi lại không có key → `409`

```json
{ "title": "Conflict", "status": 409, "ruleCode": "US03-AC02", "detail": "Chỉ hợp đồng ở trạng thái Draft mới được gửi trình duyệt. Hợp đồng HD-2026-031 đang ở trạng thái PendingApproval." }
```

Dùng lại một key đã dùng cho hợp đồng khác → `409` `"Idempotency-Key này đã được dùng cho một hợp đồng khác."`

### Mô phỏng duyệt (CTR-03)

`POST /api/contracts/{id}/approve`, header `X-User-Role: Approver`. Gọi với hợp đồng Draft → `409`:

```json
{
  "title": "Conflict", "status": 409, "ruleCode": "CTR-03",
  "detail": "Chỉ hợp đồng đang PendingApproval mới được duyệt. Hợp đồng HD-2026-031 đang ở trạng thái Draft; không được chuyển thẳng sang Approved mà phải gửi trình duyệt trước."
}
```

### Bảng giá

`POST /api/price-lists`

```json
{ "name": "Bảng giá Port Services 2027", "effectiveDate": "2027-01-01" }
```

→ `201`

```json
{ "id": 100, "name": "Bảng giá Port Services 2027", "effectiveDate": "2027-01-01", "items": [] }
```

`POST /api/price-lists/1/items`

```json
{ "serviceCode": "PS-WEIGH", "unitPrice": 150000 }
```

→ `201`

```json
{ "priceListId": 1, "serviceCode": "PS-WEIGH", "unitPrice": 150000 }
```

Đơn giá ≤ 0 / thiếu mã dịch vụ → `400`:

```json
{ "errors": { "ServiceCode": ["Mã dịch vụ là bắt buộc, tối đa 50 ký tự."], "UnitPrice": ["Đơn giá phải lớn hơn 0."] } }
```

Mã đã có trong bảng giá → `409`; bảng giá không tồn tại → `404`.

## 6. Sơ đồ

- Luồng submit: [diagrams/submit_flow.puml](diagrams/submit_flow.puml)

  ![Luồng POST /api/contracts/{id}/submit](submit_flow.png)

- Mô hình dữ liệu sau tuần 06: [architecture_erd.png](architecture_erd.png)

## 7. Ảnh minh chứng

Chạy Postman collection "QTKD API - Tuan 06" theo thứ tự 01 → 17. Ảnh được chụp ngày 04/12/2026 và mọi test trong collection đều đạt. Ảnh 01–13 là luồng Customer → Contract → Submit, có cả trường hợp thất bại và thành công. Ảnh 14–17 là phần Pricing.

| # | Nội dung | Ảnh |
|---|---|---|
| 01 | Tạo Customer → 201 | [week06_postman_01_create_customer.png](screenshots/week06_postman_01_create_customer.png) |
| 02 | Tạo Contract → 201, Draft | [week06_postman_02_create_contract_draft.png](screenshots/week06_postman_02_create_contract_draft.png) |
| 03 | Submit khi thiếu dữ liệu → 400, liệt kê điều kiện CTR-02 chưa đạt | [week06_postman_03_submit_missing_data.png](screenshots/week06_postman_03_submit_missing_data.png) |
| 04 | Xem lại sau khi submit lỗi → vẫn Draft (không đổi dữ liệu) | [week06_postman_04_get_contract_still_draft.png](screenshots/week06_postman_04_get_contract_still_draft.png) |
| 05 | Bổ sung ServiceTerms → 200 | [week06_postman_05_put_service_terms.png](screenshots/week06_postman_05_put_service_terms.png) |
| 06 | Thêm tệp đính kèm → 201 | [week06_postman_06_add_attachment.png](screenshots/week06_postman_06_add_attachment.png) |
| 07 | Submit hợp lệ → 200 PendingApproval, có approvalId | [week06_postman_07_submit_ok_pending_approval.png](screenshots/week06_postman_07_submit_ok_pending_approval.png) |
| 08 | Submit lặp cùng Idempotency-Key → 200, cùng approvalId | [week06_postman_08_resubmit_same_idempotency_key.png](screenshots/week06_postman_08_resubmit_same_idempotency_key.png) |
| 09 | Submit lặp không có key → 409 (US03-AC02) | [week06_postman_09_resubmit_without_key_409.png](screenshots/week06_postman_09_resubmit_without_key_409.png) |
| 10 | Sửa khi PendingApproval → 409 (CTR-01) | [week06_postman_10_put_while_pending_409.png](screenshots/week06_postman_10_put_while_pending_409.png) |
| 11 | Submit không có quyền → 403 (AC01) | [week06_postman_11_submit_without_role_403.png](screenshots/week06_postman_11_submit_without_role_403.png) |
| 12 | Approve hợp đồng Draft → 409 (CTR-03) | [week06_postman_12_approve_draft_409.png](screenshots/week06_postman_12_approve_draft_409.png) |
| 13 | Tạo Contract dữ liệu sai → 400 | [week06_postman_13_create_contract_invalid_400.png](screenshots/week06_postman_13_create_contract_invalid_400.png) |
| 14 | Tạo PriceList → 201 | [week06_postman_14_create_pricelist.png](screenshots/week06_postman_14_create_pricelist.png) |
| 15 | Thêm PriceItem → 201 | [week06_postman_15_add_priceitem.png](screenshots/week06_postman_15_add_priceitem.png) |
| 16 | PriceItem đơn giá âm → 400 | [week06_postman_16_priceitem_negative_price_400.png](screenshots/week06_postman_16_priceitem_negative_price_400.png) |
| 17 | Xem PriceList kèm dòng giá → 200 | [week06_postman_17_get_pricelist_with_items.png](screenshots/week06_postman_17_get_pricelist_with_items.png) |

Dữ liệu trong PostgreSQL (Adminer) sau khi chạy collection. Hợp đồng demo là **103 / HD-2026-406**:

| Nội dung | Ảnh |
|---|---|
| Danh sách bảng sau migration `ContractSubmission` | [week06_db_01_tables.png](screenshots/week06_db_01_tables.png) |
| `Contracts`: 103 ở PendingApproval, có SubmittedAt; HD-2026-018 vẫn Draft | [week06_db_02_contracts.png](screenshots/week06_db_02_contracts.png) |
| `ApprovalRequests`: mỗi hợp đồng đúng 1 dòng; dòng của 103 ở Pending, có IdempotencyKey | [week06_db_03_approval_requests.png](screenshots/week06_db_03_approval_requests.png) |
| `ContractAttachments` | [week06_db_04_contract_attachments.png](screenshots/week06_db_04_contract_attachments.png) |
| `PriceItems`: dòng PS-LOAD mới của bảng giá 101 | [week06_db_05_price_items.png](screenshots/week06_db_05_price_items.png) |

Ghi chú: các hợp đồng 100–102 là dữ liệu chạy thử trước đó: chạy tay bằng curl, thử submit đồng thời (HD-RACE-01) và chạy `demo-week06.ps1`.
