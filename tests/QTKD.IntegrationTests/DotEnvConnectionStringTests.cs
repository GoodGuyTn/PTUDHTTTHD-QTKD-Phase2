using Npgsql;
using QTKD.Api.Configuration;

namespace QTKD.IntegrationTests;

/// <summary>API tự ghép chuỗi kết nối từ file .env (máy dev) — kiểm tra phần đọc file, không cần DB.</summary>
public class DotEnvConnectionStringTests
{
    [Fact]
    public void Doc_env_bo_qua_chu_thich_dong_trong_va_dau_nhay()
    {
        var env = DotEnvConnectionString.Parse([
            "# Copy file này thành .env",
            "",
            "POSTGRES_USER=qtkd",
            "POSTGRES_PASSWORD=\"a;b=c\"",
            "POSTGRES_PORT = 5433 ",
            "dong_khong_hop_le"
        ]);

        Assert.Equal("qtkd", env["POSTGRES_USER"]);
        Assert.Equal("a;b=c", env["POSTGRES_PASSWORD"]);
        Assert.Equal("5433", env["POSTGRES_PORT"]);
        Assert.Equal(3, env.Count);
    }

    [Fact]
    public void Ghep_chuoi_ket_noi_dung_cong_db_user_va_giu_nguyen_mat_khau_co_ky_tu_dac_biet()
    {
        var cs = DotEnvConnectionString.Build(new Dictionary<string, string>
        {
            ["POSTGRES_USER"] = "qtkd", ["POSTGRES_PASSWORD"] = "a;b=c", ["POSTGRES_DB"] = "qtkd", ["POSTGRES_PORT"] = "5433"
        });

        var parsed = new NpgsqlConnectionStringBuilder(cs);
        Assert.Equal("localhost", parsed.Host);
        Assert.Equal(5433, parsed.Port);
        Assert.Equal("qtkd", parsed.Database);
        Assert.Equal("qtkd", parsed.Username);
        Assert.Equal("a;b=c", parsed.Password);
    }

    [Fact]
    public void Thieu_POSTGRES_PASSWORD_thi_khong_ghep()
    {
        Assert.Null(DotEnvConnectionString.Build(new Dictionary<string, string> { ["POSTGRES_USER"] = "qtkd" }));
    }

    [Fact]
    public void Tim_env_nam_canh_docker_compose_khi_di_nguoc_tu_thu_muc_con()
    {
        var root = Directory.CreateTempSubdirectory("qtkd-env-");
        try
        {
            File.WriteAllText(Path.Combine(root.FullName, ".env"), "POSTGRES_PASSWORD=x");
            File.WriteAllText(Path.Combine(root.FullName, "docker-compose.yml"), "services: {}");
            var api = Directory.CreateDirectory(Path.Combine(root.FullName, "src", "QTKD.Api"));

            Assert.Equal(Path.Combine(root.FullName, ".env"), DotEnvConnectionString.FindDotEnv(api.FullName));
        }
        finally
        {
            root.Delete(recursive: true);
        }
    }
}
