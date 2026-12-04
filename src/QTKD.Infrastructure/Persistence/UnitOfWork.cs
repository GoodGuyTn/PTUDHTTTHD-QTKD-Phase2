using Microsoft.EntityFrameworkCore;
using Npgsql;
using QTKD.Application.Abstractions;
using QTKD.Application.Exceptions;

namespace QTKD.Infrastructure.Persistence;

/// <summary>
/// Gọi SaveChanges (EF Core tự bọc trong một transaction) và đổi lỗi DB thành lỗi nghiệp vụ
/// để tầng Application không phải biết tới EF Core/Npgsql.
/// </summary>
public class UnitOfWork(QtkdDbContext db) : IUnitOfWork
{
    public async Task SaveChangesAsync(CancellationToken ct = default)
    {
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            // xmin đã đổi: một request khác vừa sửa/submit cùng hợp đồng.
            throw new ConflictException("Dữ liệu vừa được thay đổi bởi một yêu cầu khác. Hãy tải lại rồi thử lại.");
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation } pg)
        {
            var message = pg.ConstraintName switch
            {
                "IX_Contracts_ContractNo" => "Số hợp đồng đã tồn tại.",
                "UX_ApprovalRequests_Contract_Pending" => "Hợp đồng đã có một yêu cầu phê duyệt đang chờ.",
                "IX_ApprovalRequests_IdempotencyKey" => "Idempotency-Key đã được sử dụng.",
                _ => "Dữ liệu bị trùng."
            };
            throw new ConflictException(message);
        }
    }
}
