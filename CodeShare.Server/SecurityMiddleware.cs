using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;

namespace CodeShare.Server
{
    public class BearerTokenMiddleware
    {
        private readonly RequestDelegate _next;
        private readonly string? _token;

        public BearerTokenMiddleware(RequestDelegate next, IConfiguration configuration)
        {
            _next = next;
            _token = configuration["Security:BearerToken"];
        }

        public async Task InvokeAsync(HttpContext context)
        {
            // If no token is configured, skip authentication
            if (string.IsNullOrEmpty(_token))
            {
                await _next(context);
                return;
            }

            // Simple Bearer token check
            if (!context.Request.Headers.TryGetValue("Authorization", out var authHeaderValue) ||
                !authHeaderValue.ToString().StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase) ||
                !System.Security.Cryptography.CryptographicOperations.FixedTimeEquals(
                    System.Text.Encoding.UTF8.GetBytes(authHeaderValue.ToString().Substring(7)),
                    System.Text.Encoding.UTF8.GetBytes(_token!)))
            {
                context.Response.StatusCode = 401;
                context.Response.ContentType = "text/plain";
                await context.Response.WriteAsync("Unauthorized: Missing or invalid bearer token.");
                return;
            }

            await _next(context);
        }
    }
}
