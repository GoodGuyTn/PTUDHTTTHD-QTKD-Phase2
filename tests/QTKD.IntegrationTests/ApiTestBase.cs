using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using QTKD.Application.Dtos;

namespace QTKD.IntegrationTests;

/// <summary>Các bước dựng dữ liệu dùng chung, gọi qua HTTP như client thật.</summary>
public abstract class ApiTestBase(QtkdApiFactory factory)
{
    protected readonly QtkdApiFactory Factory = factory;
    protected readonly HttpClient Client = factory.CreateClient();

    /// <summary>Số hợp đồng duy nhất cho mỗi test → các test độc lập, chạy lại không trùng.</summary>
    protected static string NewContractNo() => $"HD-T-{Guid.NewGuid():N}"[..20];

    protected async Task<CustomerDto> CreateCustomerAsync(string name = "Công ty TNHH Logistics Đông Á")
    {
        var response = await Client.PostAsJsonAsync("/api/customers", new { name });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<CustomerDto>())!;
    }

    /// <summary>Tạo hợp đồng Draft CHƯA đủ điều kiện CTR-02 (không có điều khoản, không có tệp).</summary>
    protected async Task<ContractDto> CreateDraftContractAsync(int? customerId = null)
    {
        customerId ??= (await CreateCustomerAsync()).Id;
        var response = await Client.PostAsJsonAsync("/api/contracts", new
        {
            contractNo = NewContractNo(), customerId, startDate = "2027-01-01", endDate = "2027-12-31"
        });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<ContractDto>())!;
    }

    /// <summary>Bổ sung điều khoản + 1 tệp để hợp đồng đủ điều kiện submit.</summary>
    protected async Task<ContractDto> CreateSubmittableContractAsync()
    {
        var draft = await CreateDraftContractAsync();
        var put = await Client.PutAsJsonAsync($"/api/contracts/{draft.Id}", UpdateBody(draft, "Xếp dỡ và lưu bãi container."));
        Assert.Equal(HttpStatusCode.OK, put.StatusCode);
        var attach = await Client.PostAsJsonAsync($"/api/contracts/{draft.Id}/attachments",
            new { fileName = "scan.pdf", documentType = "SignedContract" });
        Assert.Equal(HttpStatusCode.Created, attach.StatusCode);
        return (await put.Content.ReadFromJsonAsync<ContractDto>())!;
    }

    protected static object UpdateBody(ContractDto c, string? serviceTerms, string endDate = "2027-12-31") => new
    {
        contractNo = c.ContractNo, customerId = c.CustomerId, startDate = "2027-01-01", endDate, serviceTerms
    };

    protected Task<HttpResponseMessage> SubmitAsync(int contractId, string? role = "Sales", string? idempotencyKey = null)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, $"/api/contracts/{contractId}/submit")
        {
            Content = JsonContent.Create(new { comment = "Gửi duyệt" })
        };
        if (role is not null) request.Headers.Add("X-User-Role", role);
        if (idempotencyKey is not null) request.Headers.Add("Idempotency-Key", idempotencyKey);
        return Client.SendAsync(request);
    }

    /// <summary>Đọc body lỗi ProblemDetails dạng JSON thô.</summary>
    protected static async Task<JsonElement> ReadProblemAsync(HttpResponseMessage response)
    {
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        return (await response.Content.ReadFromJsonAsync<JsonElement>())!;
    }
}
