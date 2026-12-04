using Microsoft.EntityFrameworkCore;
using QTKD.Application.Abstractions;
using QTKD.Domain.Entities;
using QTKD.Infrastructure.Persistence;

namespace QTKD.Infrastructure.Repositories;

public class PriceListRepository(QtkdDbContext db) : IPriceListRepository
{
    public async Task<IReadOnlyList<PriceList>> GetAllAsync(CancellationToken ct = default) =>
        await db.PriceLists.AsNoTracking().Include(p => p.Items).OrderBy(p => p.Id).ToListAsync(ct);

    public Task<PriceList?> GetByIdAsync(int id, CancellationToken ct = default) =>
        db.PriceLists.Include(p => p.Items).FirstOrDefaultAsync(p => p.Id == id, ct);

    public void Add(PriceList priceList) => db.PriceLists.Add(priceList);
}
