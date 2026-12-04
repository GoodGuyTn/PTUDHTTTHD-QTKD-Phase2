using Microsoft.Extensions.DependencyInjection;
using QTKD.Application.Services;

namespace QTKD.Application;

public static class DependencyInjection
{
    /// <summary>Đăng ký các service nghiệp vụ (Scoped: cùng vòng đời với DbContext).</summary>
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        // Đồng hồ hệ thống được inject để test (tuần 07) có thể giả lập "ngày hôm nay".
        services.AddSingleton(TimeProvider.System);

        services.AddScoped<ICustomerService, CustomerService>();
        services.AddScoped<IContractService, ContractService>();
        services.AddScoped<IPriceListService, PriceListService>();
        return services;
    }
}
