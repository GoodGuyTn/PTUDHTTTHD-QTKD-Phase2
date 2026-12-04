<#
  Demo luồng tuần 06 (đề mục 13):
  tạo Customer → tạo Contract Draft → submit khi thiếu dữ liệu (thất bại) → bổ sung → submit lại (thành công)
  → submit lặp (không tạo thêm) → sửa khi PendingApproval (CTR-01) → xem trạng thái trong database.

  Cách chạy (API đang chạy ở http://localhost:5080, container qtkd-postgres đang chạy):
    ./docs/demo-week06.ps1
#>
param([string]$BaseUrl = "http://localhost:5080/api")

$ErrorActionPreference = "Stop"

# Gửi request JSON (mã hoá UTF-8 để giữ tiếng Việt), in status + body, trả về object kết quả.
function Invoke-Api {
    param([string]$Step, [string]$Method, [string]$Path, $Body = $null, [hashtable]$Headers = @{})
    Write-Host ""
    Write-Host "== $Step" -ForegroundColor Cyan
    Write-Host "$Method $Path"
    $params = @{ Method = $Method; Uri = "$BaseUrl$Path"; Headers = $Headers; UseBasicParsing = $true }
    if ($null -ne $Body) {
        $params.Body = [Text.Encoding]::UTF8.GetBytes(($Body | ConvertTo-Json -Depth 5))
        $params.ContentType = "application/json; charset=utf-8"
    }
    try {
        $resp = Invoke-WebRequest @params
        $text = [Text.Encoding]::UTF8.GetString($resp.RawContentStream.ToArray())
        Write-Host "-> $($resp.StatusCode)" -ForegroundColor Green
        Write-Host $text
        return ($text | ConvertFrom-Json)
    }
    catch [System.Net.WebException] {
        $r = $_.Exception.Response
        $reader = New-Object IO.StreamReader($r.GetResponseStream(), [Text.Encoding]::UTF8)
        Write-Host "-> $([int]$r.StatusCode)" -ForegroundColor Yellow
        Write-Host $reader.ReadToEnd()
        return $null
    }
}

$sales = @{ "X-User-Role" = "Sales" }
$contractNo = "HD-2026-$(Get-Random -Minimum 100 -Maximum 999)"

$customer = Invoke-Api "1. Tạo khách hàng" POST "/customers" @{ name = "Công ty TNHH Logistics Đông Á" }

$contract = Invoke-Api "2. Tạo hợp đồng Draft (chưa có điều khoản, chưa có tệp)" POST "/contracts" @{
    contractNo = $contractNo; customerId = $customer.id; startDate = "2027-01-01"; endDate = "2027-12-31" }
$id = $contract.id

Invoke-Api "3. Submit khi thiếu dữ liệu → 400 (CTR-02), hợp đồng vẫn Draft" POST "/contracts/$id/submit" @{ comment = "Gửi lần 1" } $sales | Out-Null
Invoke-Api "   Kiểm tra lại: trạng thái vẫn Draft" GET "/contracts/$id" | Out-Null

Invoke-Api "4a. Bổ sung điều khoản dịch vụ" PUT "/contracts/$id" @{
    contractNo = $contractNo; customerId = $customer.id; startDate = "2027-01-01"; endDate = "2027-12-31"
    serviceTerms = "Xếp dỡ và lưu bãi container theo bảng giá Port Services 2026." } | Out-Null
Invoke-Api "4b. Bổ sung tệp bản hợp đồng" POST "/contracts/$id/attachments" @{
    fileName = "$contractNo`_scan.pdf"; documentType = "SignedContract" } | Out-Null

$key = [guid]::NewGuid().ToString()
$headers = @{ "X-User-Role" = "Sales"; "Idempotency-Key" = $key }
Invoke-Api "5. Submit lại → 200 PendingApproval" POST "/contracts/$id/submit" @{ comment = "Đã bổ sung đủ hồ sơ" } $headers | Out-Null
Invoke-Api "6a. Submit lặp cùng Idempotency-Key → 200, cùng approvalId (không tạo thêm)" POST "/contracts/$id/submit" @{ comment = "Bấm lần 2" } $headers | Out-Null
Invoke-Api "6b. Submit lặp không có key → 409" POST "/contracts/$id/submit" @{} $sales | Out-Null
Invoke-Api "7. Sửa khi PendingApproval → 409 (CTR-01)" PUT "/contracts/$id" @{
    contractNo = $contractNo; customerId = $customer.id; startDate = "2027-01-01"; endDate = "2028-12-31" } | Out-Null

Write-Host ""
Write-Host "== 8. Dữ liệu trong PostgreSQL" -ForegroundColor Cyan
"SELECT ""Id"", ""ContractNo"", ""Status"", ""SubmittedAt"" FROM ""Contracts"" WHERE ""Id"" = $id; SELECT ""Id"", ""ContractId"", ""Status"", ""IdempotencyKey"", ""Comment"" FROM ""ApprovalRequests"" WHERE ""ContractId"" = $id;" |
    docker exec -i qtkd-postgres psql -U qtkd -d qtkd
