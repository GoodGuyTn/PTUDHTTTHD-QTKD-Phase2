using Npgsql;

namespace QTKD.Api.Configuration;

/// <summary>
/// Máy dev: dùng luôn file .env ở thư mục gốc repo (file mà docker compose đọc để tạo PostgreSQL)
/// để ghép chuỗi kết nối cho API → mật khẩu chỉ khai báo MỘT lần.
/// Chỉ dùng khi chưa có "ConnectionStrings:QtkdDb" từ nguồn khác (user-secrets, biến môi trường, tham số).
/// </summary>
public static class DotEnvConnectionString
{
    /// <summary>Tìm file .env nằm cạnh docker-compose.yml, đi ngược lên từ <paramref name="startDirectory"/>.</summary>
    public static string? FindDotEnv(string startDirectory)
    {
        for (var dir = new DirectoryInfo(startDirectory); dir is not null; dir = dir.Parent)
        {
            var envPath = Path.Combine(dir.FullName, ".env");
            if (File.Exists(envPath) && File.Exists(Path.Combine(dir.FullName, "docker-compose.yml")))
                return envPath;
        }
        return null;
    }

    /// <summary>Đọc các dòng KEY=VALUE; bỏ dòng trống, dòng chú thích (#) và dấu nháy bao quanh giá trị.</summary>
    public static Dictionary<string, string> Parse(IEnumerable<string> lines)
    {
        var values = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var raw in lines)
        {
            var line = raw.Trim();
            if (line.Length == 0 || line.StartsWith('#')) continue;
            var eq = line.IndexOf('=');
            if (eq <= 0) continue;
            var value = line[(eq + 1)..].Trim();
            if (value.Length >= 2 && (value[0] == '"' || value[0] == '\'') && value[^1] == value[0])
                value = value[1..^1];
            values[line[..eq].Trim()] = value;
        }
        return values;
    }

    /// <summary>
    /// Ghép chuỗi kết nối từ POSTGRES_* (cùng giá trị mặc định với docker-compose.yml).
    /// Trả về null nếu .env không có POSTGRES_PASSWORD.
    /// </summary>
    public static string? Build(IReadOnlyDictionary<string, string> env)
    {
        if (!env.TryGetValue("POSTGRES_PASSWORD", out var password) || password.Length == 0) return null;

        var builder = new NpgsqlConnectionStringBuilder
        {
            Host = "localhost",
            Port = env.TryGetValue("POSTGRES_PORT", out var port) && int.TryParse(port, out var p) ? p : 5433,
            Database = env.GetValueOrDefault("POSTGRES_DB", "qtkd"),
            Username = env.GetValueOrDefault("POSTGRES_USER", "qtkd"),
            Password = password   // builder tự đặt dấu nháy nếu mật khẩu có ký tự đặc biệt như ';'
        };
        return builder.ConnectionString;
    }
}
