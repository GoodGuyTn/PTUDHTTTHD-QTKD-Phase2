using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using QTKD.Application.Dtos;
using QTKD.Domain.Enums;

namespace QTKD.IntegrationTests;

[Collection(ApiCollection.Name)]
public class ContractApiTests(QtkdApiFactory factory) : ApiTestBase(factory)
{
    [Fact]
    public async Task TC03_Sua_Contract_Draft_voi_du_lieu_hop_le_thi_200_va_DB_cap_nhat()
    {
        var draft = await CreateDraftContractAsync();

        var response = await Client.PutAsJsonAsync($"/api/contracts/{draft.Id}",
            UpdateBody(draft, "Điều khoản mới", endDate: "2028-06-30"));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = (await response.Content.ReadFromJsonAsync<ContractDto>())!;
        Assert.Equal("Điều khoản mới", body.ServiceTerms);
        Assert.Equal(new DateOnly(2028, 6, 30), body.EndDate);
        Assert.Equal("Draft", body.Status);

        var row = await Factory.QueryDbAsync(db => db.Contracts.AsNoTracking().SingleAsync(c => c.Id == draft.Id));
        Assert.Equal("Điều khoản mới", row.ServiceTerms);
        Assert.Equal(new DateOnly(2028, 6, 30), row.EndDate);
    }

    [Fact]
    public async Task TC04_Sua_Contract_PendingApproval_thi_409_CTR01_va_du_lieu_giu_nguyen()
    {
        var contract = await CreateSubmittableContractAsync();
        Assert.Equal(HttpStatusCode.OK, (await SubmitAsync(contract.Id)).StatusCode);
        var before = await Factory.QueryDbAsync(db => db.Contracts.AsNoTracking().SingleAsync(c => c.Id == contract.Id));

        var response = await Client.PutAsJsonAsync($"/api/contracts/{contract.Id}",
            UpdateBody(contract, "Sửa sau khi đã gửi", endDate: "2030-12-31"));

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("CTR-01", (await ReadProblemAsync(response)).GetProperty("ruleCode").GetString());

        var after = await Factory.QueryDbAsync(db => db.Contracts.AsNoTracking().SingleAsync(c => c.Id == contract.Id));
        Assert.Equal(before.ServiceTerms, after.ServiceTerms);
        Assert.Equal(before.EndDate, after.EndDate);
        Assert.Equal(ContractStatus.PendingApproval, after.Status);
        Assert.Equal(before.Version, after.Version);   // xmin không đổi → dòng không hề bị UPDATE
    }

    [Fact]
    public async Task TC05_Submit_thieu_dieu_kien_CTR02_thi_400_va_van_Draft()
    {
        var draft = await CreateDraftContractAsync();   // chưa có điều khoản, chưa có tệp

        var response = await SubmitAsync(draft.Id);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var errors = (await ReadProblemAsync(response)).GetProperty("errors");
        Assert.True(errors.TryGetProperty("ServiceTerms", out _));
        Assert.True(errors.TryGetProperty("Attachments", out _));

        var (status, approvals) = await Factory.QueryDbAsync(async db => (
            (await db.Contracts.AsNoTracking().SingleAsync(c => c.Id == draft.Id)).Status,
            await db.ApprovalRequests.CountAsync(a => a.ContractId == draft.Id)));
        Assert.Equal(ContractStatus.Draft, status);
        Assert.Equal(0, approvals);   // AC03: không tạo workflow
    }

    [Fact]
    public async Task TC06_Submit_hop_le_thi_200_PendingApproval_va_tao_dung_1_ApprovalRequest()
    {
        var contract = await CreateSubmittableContractAsync();

        var response = await SubmitAsync(contract.Id, idempotencyKey: Guid.NewGuid().ToString());

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = (await response.Content.ReadFromJsonAsync<SubmitContractResponse>())!;
        Assert.Equal(contract.Id, body.ContractId);
        Assert.Equal("PendingApproval", body.Status);

        var row = await Factory.QueryDbAsync(db => db.Contracts.AsNoTracking()
            .Include(c => c.ApprovalRequests).SingleAsync(c => c.Id == contract.Id));
        Assert.Equal(ContractStatus.PendingApproval, row.Status);
        Assert.NotNull(row.SubmittedAt);
        var approval = Assert.Single(row.ApprovalRequests);
        Assert.Equal(body.ApprovalId, approval.Id);
        Assert.Equal(ApprovalStatus.Pending, approval.Status);

        var readBack = await Client.GetFromJsonAsync<ContractDto>($"/api/contracts/{contract.Id}");
        Assert.Equal("PendingApproval", readBack!.Status);
    }

    [Fact]
    public async Task TC07_Chuyen_Draft_thang_Approved_bi_tu_choi()
    {
        var contract = await CreateSubmittableContractAsync();

        // Cách 1: gọi approve khi còn Draft.
        var approve = new HttpRequestMessage(HttpMethod.Post, $"/api/contracts/{contract.Id}/approve")
        {
            Content = JsonContent.Create(new { comment = "Duyệt luôn" })
        };
        approve.Headers.Add("X-User-Role", "Approver");
        var response = await Client.SendAsync(approve);
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("CTR-03", (await ReadProblemAsync(response)).GetProperty("ruleCode").GetString());

        // Cách 2: gửi "status": "Approved" trong body sửa hợp đồng → trường này bị bỏ qua.
        var put = await Client.PutAsJsonAsync($"/api/contracts/{contract.Id}", new
        {
            contractNo = contract.ContractNo, customerId = contract.CustomerId,
            startDate = "2027-01-01", endDate = "2027-12-31", serviceTerms = "x", status = "Approved"
        });
        Assert.Equal(HttpStatusCode.OK, put.StatusCode);
        Assert.Equal("Draft", (await put.Content.ReadFromJsonAsync<ContractDto>())!.Status);

        var (status, approvals) = await Factory.QueryDbAsync(async db => (
            (await db.Contracts.AsNoTracking().SingleAsync(c => c.Id == contract.Id)).Status,
            await db.ApprovalRequests.CountAsync(a => a.ContractId == contract.Id)));
        Assert.Equal(ContractStatus.Draft, status);
        Assert.Equal(0, approvals);
    }

    [Fact]
    public async Task TC08a_Submit_lap_tuan_tu_khong_tao_them_ApprovalRequest()
    {
        var contract = await CreateSubmittableContractAsync();
        var key = Guid.NewGuid().ToString();

        var first = await SubmitAsync(contract.Id, idempotencyKey: key);
        var replay = await SubmitAsync(contract.Id, idempotencyKey: key);
        var noKey = await SubmitAsync(contract.Id);

        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        Assert.Equal(HttpStatusCode.OK, replay.StatusCode);
        var firstBody = await first.Content.ReadFromJsonAsync<SubmitContractResponse>();
        Assert.Equal(firstBody, await replay.Content.ReadFromJsonAsync<SubmitContractResponse>());
        Assert.Equal(HttpStatusCode.Conflict, noKey.StatusCode);
        Assert.Equal("US03-AC02", (await ReadProblemAsync(noKey)).GetProperty("ruleCode").GetString());

        Assert.Equal(1, await Factory.QueryDbAsync(db => db.ApprovalRequests.CountAsync(a => a.ContractId == contract.Id)));
    }

    [Fact]
    public async Task TC08b_Submit_dong_thoi_khong_co_key_chi_1_thanh_cong()
    {
        var contract = await CreateSubmittableContractAsync();

        var responses = await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => SubmitAsync(contract.Id)));

        Assert.Single(responses, r => r.StatusCode == HttpStatusCode.OK);
        Assert.All(responses.Where(r => r.StatusCode != HttpStatusCode.OK),
            r => Assert.Equal(HttpStatusCode.Conflict, r.StatusCode));
        Assert.Equal(1, await Factory.QueryDbAsync(db => db.ApprovalRequests.CountAsync(a => a.ContractId == contract.Id)));
    }

    [Fact]
    public async Task TC08c_Submit_dong_thoi_cung_IdempotencyKey_deu_nhan_cung_ket_qua()
    {
        var contract = await CreateSubmittableContractAsync();
        var key = Guid.NewGuid().ToString();

        // Mô phỏng client retry ngay khi chưa nhận phản hồi: 5 request cùng key gửi cùng lúc.
        var responses = await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => SubmitAsync(contract.Id, idempotencyKey: key)));

        Assert.All(responses, r => Assert.Equal(HttpStatusCode.OK, r.StatusCode));
        var bodies = await Task.WhenAll(responses.Select(r => r.Content.ReadFromJsonAsync<SubmitContractResponse>()));
        Assert.Single(bodies.Select(b => b!.ApprovalId).Distinct());
        Assert.Equal(1, await Factory.QueryDbAsync(db => db.ApprovalRequests.CountAsync(a => a.ContractId == contract.Id)));
    }

    [Fact]
    public async Task Submit_khong_co_quyen_thi_403_va_khong_doi()   // US03-AC01
    {
        var contract = await CreateSubmittableContractAsync();

        var response = await SubmitAsync(contract.Id, role: null);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal(ContractStatus.Draft,
            await Factory.QueryDbAsync(async db => (await db.Contracts.AsNoTracking().SingleAsync(c => c.Id == contract.Id)).Status));
    }

    [Fact]
    public async Task Hop_dong_seed_HD_2026_018_doc_duoc_qua_API()
    {
        var contract = await Client.GetFromJsonAsync<ContractDto>("/api/contracts/1");

        Assert.Equal("HD-2026-018", contract!.ContractNo);
        Assert.Equal("Công ty Minh Phát", contract.CustomerName);
    }
}
