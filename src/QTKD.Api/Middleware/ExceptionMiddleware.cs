using Microsoft.AspNetCore.Mvc;
using QTKD.Application.Exceptions;
using QTKD.Domain.Exceptions;

namespace QTKD.Api.Middleware;

/// <summary>
/// Bắt mọi exception chưa xử lý và trả về JSON theo chuẩn ProblemDetails (RFC 7807),
/// để client luôn nhận được lỗi rõ ràng thay vì trang lỗi HTML.
///
/// Bảng ánh xạ lỗi → HTTP status:
///   ValidationException   → 400 (kèm "errors": trường → danh sách lỗi; dùng cho CTR-02 / US03-AC03)
///   ForbiddenException    → 403 (US03-AC01)
///   NotFoundException     → 404
///   BusinessRuleException → 409 (kèm "ruleCode": CTR-01, CTR-03, US03-AC02)
///   ConflictException     → 409 (trùng dữ liệu, ghi đè đồng thời)
///   còn lại               → 500
/// </summary>
public class ExceptionMiddleware(RequestDelegate next, ILogger<ExceptionMiddleware> logger)
{
    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await next(context);
        }
        catch (OperationCanceledException) when (context.RequestAborted.IsCancellationRequested)
        {
            // Client tự huỷ request (đóng kết nối) — không phải lỗi hệ thống, không ghi log 500.
        }
        catch (Exception ex)
        {
            // Nếu response đã bắt đầu gửi về client thì không thể đổi status code nữa.
            if (context.Response.HasStarted) throw;

            var problem = ex switch
            {
                ValidationException v => new ValidationProblemDetails(
                        v.Errors.ToDictionary(e => e.Key, e => e.Value))
                    { Status = StatusCodes.Status400BadRequest, Title = "Bad Request", Detail = v.Message },
                ForbiddenException => Problem(StatusCodes.Status403Forbidden, "Forbidden", ex.Message),
                NotFoundException => Problem(StatusCodes.Status404NotFound, "Not Found", ex.Message),
                BusinessRuleException b => WithRule(Problem(StatusCodes.Status409Conflict, "Conflict", b.Message), b.RuleCode),
                ConflictException => Problem(StatusCodes.Status409Conflict, "Conflict", ex.Message),
                // Không trả chi tiết lỗi hệ thống (500) ra ngoài để tránh lộ thông tin nội bộ.
                _ => Problem(StatusCodes.Status500InternalServerError, "Internal Server Error", "Đã xảy ra lỗi hệ thống.")
            };

            if (problem.Status == StatusCodes.Status500InternalServerError)
                logger.LogError(ex, "Lỗi không mong muốn khi xử lý {Path}", context.Request.Path);

            problem.Instance = context.Request.Path;
            context.Response.StatusCode = problem.Status!.Value;
            // Ghi theo kiểu runtime để giữ được trường "errors" của ValidationProblemDetails.
            await context.Response.WriteAsJsonAsync<object>(problem, options: null, contentType: "application/problem+json");
        }
    }

    private static ProblemDetails Problem(int status, string title, string detail)
        => new() { Status = status, Title = title, Detail = detail };

    private static ProblemDetails WithRule(ProblemDetails problem, string ruleCode)
    {
        problem.Extensions["ruleCode"] = ruleCode;
        return problem;
    }
}
