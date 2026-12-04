namespace QTKD.Application;

/// <summary>
/// Vai trò người gọi API, mô phỏng qua header X-User-Role (chưa có đăng nhập thật — xem docs/week06.md).
/// </summary>
public static class ActorRoles
{
    /// <summary>Nhân viên kinh doanh: được gửi hợp đồng trình duyệt (US03).</summary>
    public const string Sales = "Sales";

    /// <summary>Người duyệt: dùng cho endpoint mô phỏng approve.</summary>
    public const string Approver = "Approver";
}
