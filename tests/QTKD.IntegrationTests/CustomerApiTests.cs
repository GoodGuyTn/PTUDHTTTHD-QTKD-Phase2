using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using QTKD.Application.Dtos;
using QTKD.Domain.Enums;

namespace QTKD.IntegrationTests;

[Collection(ApiCollection.Name)]
public class CustomerApiTests(QtkdApiFactory factory) : ApiTestBase(factory)
{
    [Fact]
    public async Task TC01_Tao_Customer_hop_le_thi_201_va_doc_lai_duoc_tu_DB()
    {
        var response = await Client.PostAsJsonAsync("/api/customers", new { name = "Công ty TNHH Logistics Đông Á" });

        // 1) HTTP status + header Location
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var body = (await response.Content.ReadFromJsonAsync<CustomerDto>())!;
        Assert.EndsWith($"/api/customers/{body.Id}", response.Headers.Location!.ToString());
        // 2) Nội dung trả về
        Assert.Equal("Công ty TNHH Logistics Đông Á", body.Name);
        Assert.Equal("Active", body.Status);
        // 3) Dữ liệu thật trong DB
        var row = await Factory.QueryDbAsync(db => db.Customers.AsNoTracking().SingleAsync(c => c.Id == body.Id));
        Assert.Equal("Công ty TNHH Logistics Đông Á", row.Name);
        Assert.Equal(CustomerStatus.Active, row.Status);
        // 4) Đọc lại qua API
        var get = await Client.GetFromJsonAsync<CustomerDto>($"/api/customers/{body.Id}");
        Assert.Equal(body, get);
    }

    [Theory]
    [InlineData("{}")]                       // không có trường name
    [InlineData("{\"name\": null}")]
    [InlineData("{\"name\": \"   \"}")]
    public async Task TC02_Tao_Customer_thieu_ten_thi_400_co_thong_bao_loi_va_khong_luu(string json)
    {
        var before = await Factory.QueryDbAsync(db => db.Customers.CountAsync());

        var response = await Client.PostAsync("/api/customers",
            new StringContent(json, System.Text.Encoding.UTF8, "application/json"));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await ReadProblemAsync(response);
        Assert.Equal("Tên khách hàng là bắt buộc.", problem.GetProperty("errors").GetProperty("Name")[0].GetString());
        Assert.Equal(before, await Factory.QueryDbAsync(db => db.Customers.CountAsync()));
    }

    [Fact]
    public async Task Xem_Customer_khong_ton_tai_thi_404()
    {
        var response = await Client.GetAsync("/api/customers/99999");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal(404, (await ReadProblemAsync(response)).GetProperty("status").GetInt32());
    }
}
