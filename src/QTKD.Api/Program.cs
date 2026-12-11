using QTKD.Api.Configuration;
using QTKD.Api.Middleware;
using QTKD.Application;
using QTKD.Infrastructure;

var builder = WebApplication.CreateBuilder(args);

// 0. Máy dev: nếu chưa cấu hình chuỗi kết nối (user-secrets / biến môi trường / tham số),
//    tự ghép từ file .env ở thư mục gốc — cùng file docker compose dùng → mật khẩu chỉ khai báo một lần.
if (builder.Environment.IsDevelopment() && string.IsNullOrEmpty(builder.Configuration.GetConnectionString("QtkdDb"))
    && DotEnvConnectionString.FindDotEnv(builder.Environment.ContentRootPath) is { } envFile
    && DotEnvConnectionString.Build(DotEnvConnectionString.Parse(File.ReadAllLines(envFile))) is { } connectionString)
{
    builder.Configuration["ConnectionStrings:QtkdDb"] = connectionString;
}

// 1. Controllers + Swagger (tài liệu API, thử endpoint ngay trên trình duyệt)
builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

// 2. Đăng ký các tầng theo kiến trúc phân lớp:
//    Api (Controller) → Application (Service, interface Repository) → Infrastructure (EF Core, PostgreSQL)
builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration);

var app = builder.Build();

// 3. Middleware bắt lỗi toàn cục đặt đầu pipeline để bao toàn bộ request.
app.UseMiddleware<ExceptionMiddleware>();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI(options =>
    {
        options.RoutePrefix = string.Empty;   // Swagger UI mở tại http://localhost:5080/
        options.SwaggerEndpoint("/swagger/v1/swagger.json", "QTKD API v1");
    });
}

app.MapControllers();

app.Run();

// Cho phép project integration test (tuần 07) dùng WebApplicationFactory<Program>.
public partial class Program;
