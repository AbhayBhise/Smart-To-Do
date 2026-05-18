using System;
using System.IO;
using System.Net;
using System.Text.Json;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;

namespace SmartTodoList.Services
{
    public class GlobalExceptionMiddleware
    {
        private readonly RequestDelegate _next;
        private readonly ILogger<GlobalExceptionMiddleware> _logger;

        public GlobalExceptionMiddleware(RequestDelegate next, ILogger<GlobalExceptionMiddleware> logger)
        {
            _next = next;
            _logger = logger;
        }

        public async Task InvokeAsync(HttpContext context)
        {
            try
            {
                await _next(context);
            }
            catch (Exception ex)
            {
                await HandleExceptionAsync(context, ex);
            }
        }

        private async Task HandleExceptionAsync(HttpContext context, Exception exception)
        {
            var traceId = context.TraceIdentifier;

            // 1. Separate client cancellation exceptions (Operational events rather than system crashes)
            if (exception is OperationCanceledException || exception is TaskCanceledException)
            {
                _logger.LogInformation("Request cancelled by client. [TraceId: {TraceId}] [Path: {Path}]", traceId, context.Request.Path);
                // Graceful termination for cancellations, do not trigger heavy server logs or error pages
                if (!context.Response.HasStarted)
                {
                    context.Response.StatusCode = (int)HttpStatusCode.BadRequest;
                    if (IsJsonRequest(context))
                    {
                        context.Response.ContentType = "application/json";
                        var cancelResponse = JsonSerializer.Serialize(new
                        {
                            success = false,
                            message = "The request was cancelled or aborted.",
                            requestId = traceId,
                            timestampUtc = DateTime.UtcNow.ToString("o")
                        });
                        await context.Response.WriteAsync(cancelResponse);
                    }
                }
                return;
            }

            // 2. Log full exception details internally (Observation and diagnostics)
            _logger.LogError(exception, "[TraceId: {TraceId}] Unhandled exception occurred during request execution on path {Path}.", traceId, context.Request.Path);

            if (context.Response.HasStarted)
            {
                _logger.LogWarning("[TraceId: {TraceId}] The response has already started. Cannot modify headers or write custom error response.", traceId);
                return;
            }

            // 3. Clear existing headers to guarantee fresh caching instructions
            context.Response.Headers.Clear();
            context.Response.Headers.Append("Cache-Control", "no-store, no-cache, must-revalidate");
            context.Response.Headers.Append("Pragma", "no-cache");
            context.Response.Headers.Append("Expires", "0");

            // 4. Route based on combined heuristic (JSON API vs Standard HTML view)
            if (IsJsonRequest(context))
            {
                context.Response.StatusCode = (int)HttpStatusCode.InternalServerError;
                context.Response.ContentType = "application/json";

                // Stable JSON schema format, strictly keeping user messages generic and sanitized
                var jsonPayload = JsonSerializer.Serialize(new
                {
                    success = false,
                    message = "An unexpected error occurred. Please contact support with Request ID.",
                    requestId = traceId,
                    timestampUtc = DateTime.UtcNow.ToString("o")
                });

                await context.Response.WriteAsync(jsonPayload);
            }
            else
            {
                // Fallback to standard error page redirect for regular browsers
                context.Response.Redirect($"/Home/Error?requestId={traceId}");
            }
        }

        private bool IsJsonRequest(HttpContext context)
        {
            var path = context.Request.Path.Value ?? "";

            // Combined heuristics to prevent header inconsistencies
            if (path.StartsWith("/api", StringComparison.OrdinalIgnoreCase)) return true;
            if (path.Contains("/ToggleComplete", StringComparison.OrdinalIgnoreCase)) return true;
            if (path.Contains("/SetTheme", StringComparison.OrdinalIgnoreCase)) return true;

            var xRequestedWith = context.Request.Headers["X-Requested-With"].ToString();
            if (string.Equals(xRequestedWith, "XMLHttpRequest", StringComparison.OrdinalIgnoreCase)) return true;

            var acceptHeader = context.Request.Headers["Accept"].ToString();
            if (acceptHeader.Contains("application/json", StringComparison.OrdinalIgnoreCase)) return true;

            return false;
        }
    }
}
