using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using QTKD.Application.Dtos;

namespace QTKD.IntegrationTests;

[Collection(ApiCollection.Name)]
public class PriceListApiTests(QtkdApiFactory factory) : ApiTestBase(factory)
{
    [Fact]
    public async Task Tao_PriceList_va_them_PriceItem_thi_lien_ket_dung()
    {
        var create = await Client.PostAsJsonAsync("/api/price-lists", new { name = "Bảng giá test", effectiveDate = "2027-01-01" });
        Assert.Equal(HttpStatusCode.Created, create.StatusCode);
        var list = (await create.Content.ReadFromJsonAsync<PriceListDto>())!;

        var add = await Client.PostAsJsonAsync($"/api/price-lists/{list.Id}/items", new { serviceCode = "ps-load", unitPrice = 1_300_000 });

        Assert.Equal(HttpStatusCode.Created, add.StatusCode);
        var item = (await add.Content.ReadFromJsonAsync<PriceItemDto>())!;
        Assert.Equal(list.Id, item.PriceListId);
        Assert.Equal("PS-LOAD", item.ServiceCode);
        var row = await Factory.QueryDbAsync(db => db.PriceItems.AsNoTracking().SingleAsync(i => i.PriceListId == list.Id));
        Assert.Equal(1_300_000m, row.UnitPrice);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-5000)]
    public async Task Them_PriceItem_don_gia_khong_hop_le_thi_400(decimal unitPrice)
    {
        var response = await Client.PostAsJsonAsync("/api/price-lists/1/items", new { serviceCode = "PS-BAD", unitPrice });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.True((await ReadProblemAsync(response)).GetProperty("errors").TryGetProperty("UnitPrice", out _));
        Assert.False(await Factory.QueryDbAsync(db => db.PriceItems.AnyAsync(i => i.ServiceCode == "PS-BAD")));
    }
}
