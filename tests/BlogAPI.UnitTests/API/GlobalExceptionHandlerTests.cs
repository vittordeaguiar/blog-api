using BlogAPI.API.Configuration;
using BlogAPI.Domain.Exceptions;
using FluentAssertions;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging.Abstractions;

namespace BlogAPI.UnitTests.API;

public class GlobalExceptionHandlerTests
{
    private static async Task<(int Status, string Body)> HandleAsync(Exception exception)
    {
        var handler = new GlobalExceptionHandler(NullLogger<GlobalExceptionHandler>.Instance);
        var httpContext = new DefaultHttpContext();
        httpContext.Response.Body = new MemoryStream();

        await handler.TryHandleAsync(httpContext, exception, CancellationToken.None);

        httpContext.Response.Body.Position = 0;
        var body = await new StreamReader(httpContext.Response.Body).ReadToEndAsync();
        return (httpContext.Response.StatusCode, body);
    }

    [Fact]
    public async Task TryHandleAsync_WithWrongCredentials_Returns401()
    {
        var (status, body) = await HandleAsync(new UnauthorizedAccessException("Invalid credentials"));

        status.Should().Be(401);
        body.Should().Contain("Invalid credentials");
    }

    [Fact]
    public async Task TryHandleAsync_WithDomainError_Returns400()
    {
        var (status, body) = await HandleAsync(new DomainException("Title cannot be empty"));

        status.Should().Be(400);
        body.Should().Contain("Title cannot be empty");
    }

    [Fact]
    public async Task TryHandleAsync_WithInvalidArgument_Returns400()
    {
        var (status, _) = await HandleAsync(new ArgumentException("Page must be greater than 0"));

        status.Should().Be(400);
    }

    [Fact]
    public async Task TryHandleAsync_WithUnexpectedError_Returns500WithoutDetails()
    {
        var (status, body) = await HandleAsync(new InvalidOperationException("internal detail"));

        status.Should().Be(500);
        body.Should().NotContain("internal detail");
    }
}
