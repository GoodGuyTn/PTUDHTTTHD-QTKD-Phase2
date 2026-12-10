using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using QTKD.Infrastructure.Persistence;
using Testcontainers.PostgreSql;

namespace QTKD.IntegrationTests;

/// <summary>
/// Chạy API thật (Program.cs) trong bộ nhớ, nối tới một PostgreSQL RIÊNG cho test:
/// Testcontainers tạo container postgres:16-alpine mới mỗi lần chạy test và xoá khi xong,
/// nên không bao giờ đụng tới database dev (cổng 5433) hay mật khẩu trong .env / user-secrets.
/// Chỉ cần Docker đang chạy.
/// </summary>
public sealed class QtkdApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:16-alpine")
        .WithDatabase("qtkd_test")
        .Build();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        // "Testing": không nạp user-secrets (chỉ nạp ở Development).
        builder.UseEnvironment("Testing");
        // Lớp bảo vệ chính: UseSetting được truyền cho app như tham số dòng lệnh, nên GHI ĐÈ mọi nguồn
        // khác (user-secrets, biến môi trường ConnectionStrings__QtkdDb) → API luôn dùng container test.
        builder.UseSetting("ConnectionStrings:QtkdDb", _postgres.GetConnectionString());

        // TC08 cố ý tạo xung đột (unique index / xmin): EF Core ghi log lỗi cho các câu lệnh bị DB chặn
        // (category Database.Command và Update). Đó là kết quả mong đợi nên tắt 2 log này cho gọn.
        builder.ConfigureLogging(logging => logging
            .AddFilter("Microsoft.EntityFrameworkCore.Database.Command", LogLevel.None)
            .AddFilter("Microsoft.EntityFrameworkCore.Update", LogLevel.None));
    }

    public async Task InitializeAsync()
    {
        await _postgres.StartAsync();

        // Tạo schema bằng đúng các migration của dự án (InitialCreate + ContractSubmission),
        // nên DB test cũng có dữ liệu seed: 3 Customer (Id 1..3), hợp đồng HD-2026-018 (Id 1, Draft), PriceList 1.
        using var scope = Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<QtkdDbContext>();

        // Chốt an toàn: nếu vì lý do nào đó API không trỏ vào container test thì dừng ngay,
        // KHÔNG chạy migration lên database khác (ví dụ DB dev ở cổng 5433).
        var port = _postgres.GetMappedPublicPort(5432).ToString();
        var connection = db.Database.GetConnectionString() ?? string.Empty;
        if (!connection.Contains($"Port={port}") || !connection.Contains("Database=qtkd_test"))
            throw new InvalidOperationException("Integration test không trỏ vào PostgreSQL test (Testcontainers) — dừng để bảo vệ dữ liệu.");

        await db.Database.MigrateAsync();
    }

    /// <summary>Đọc thẳng DB (DbContext mới, không cache) để kiểm tra dữ liệu sau khi gọi API.</summary>
    public async Task<T> QueryDbAsync<T>(Func<QtkdDbContext, Task<T>> query)
    {
        using var scope = Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<QtkdDbContext>();
        return await query(db);
    }

    async Task IAsyncLifetime.DisposeAsync()
    {
        await _postgres.DisposeAsync();
        await base.DisposeAsync();
    }
}

/// <summary>Mọi test integration dùng chung một API + một container (khởi động 1 lần).</summary>
[CollectionDefinition(Name)]
public sealed class ApiCollection : ICollectionFixture<QtkdApiFactory>
{
    public const string Name = "API + PostgreSQL test";
}
