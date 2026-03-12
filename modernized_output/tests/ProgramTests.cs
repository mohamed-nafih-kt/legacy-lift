using System;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text.Json;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using Xunit;

namespace MyApp.Tests
{
    // NOTE:
    // These tests exercise the minimal-hosting Program (top-level statements) through
    // WebApplicationFactory<Program>. They assume the application assembly exposes the
    // implicit Program class generated for top-level statements (typical for .NET 6+).
    //
    // The tests use xUnit and Moq. They include:
    // - Health endpoint verification (payload & timestamp)
    // - CORS preflight behavior
    // - Swagger availability depending on environment
    // - Replacement of the AppDbContext registration with a mocked instance
    // - Unknown route handling (404)
    //
    // Arrange-Act-Assert pattern and descriptive test names are used throughout.

    public class ProgramTests : IClassFixture<WebApplicationFactory<Program>>
    {
        private readonly WebApplicationFactory<Program> _factory;

        public ProgramTests(WebApplicationFactory<Program> factory)
        {
            _factory = factory;
        }

        [Fact(DisplayName = "HealthEndpoint_ReturnsHealthyAndRecentTimestamp")]
        public async Task HealthEndpoint_ReturnsHealthyAndRecentTimestamp()
        {
            // Arrange
            using var client = _factory.CreateClient();

            // Act
            var response = await client.GetAsync("/health");

            // Assert
            Assert.True(response.IsSuccessStatusCode, "Expected successful status code from /health");
            var content = await response.Content.ReadAsStringAsync();
            Assert.False(string.IsNullOrWhiteSpace(content), "Response content should not be empty");

            using var doc = JsonDocument.Parse(content);
            var root = doc.RootElement;
            Assert.True(root.TryGetProperty("status", out var statusProp), "Response JSON must contain 'status'");
            Assert.Equal("healthy", statusProp.GetString());

            Assert.True(root.TryGetProperty("timestamp", out var tsProp), "Response JSON must contain 'timestamp'");
            var timestampString = tsProp.GetString();
            Assert.False(string.IsNullOrWhiteSpace(timestampString), "timestamp must be a non-empty string");

            // Verify timestamp is a parseable UTC datetime and not in the future by more than 1 minute
            Assert.True(DateTime.TryParse(timestampString, out var parsed), "timestamp should be parseable as DateTime");
            var nowUtc = DateTime.UtcNow;
            Assert.InRange(parsed, nowUtc.AddMinutes(-1), nowUtc.AddMinutes(1));
        }

        [Fact(DisplayName = "CORS_PreflightRequest_IsAllowedAndContainsAllowOriginHeader")]
        public async Task CORS_PreflightRequest_IsAllowedAndContainsAllowOriginHeader()
        {
            // Arrange
            using var client = _factory.CreateClient();

            var request = new HttpRequestMessage(HttpMethod.Options, "/health");
            request.Headers.Add("Origin", "http://example.com");
            request.Headers.Add("Access-Control-Request-Method", "GET");
            request.Headers.Add("Access-Control-Request-Headers", "X-Custom-Header");

            // Act
            var response = await client.SendAsync(request);

            // Assert
            Assert.True(response.IsSuccessStatusCode, "Expected CORS preflight to be successful");
            // Access-Control-Allow-Origin should be present and set to "*" because AllowAnyOrigin is used
            Assert.True(response.Headers.Contains("Access-Control-Allow-Origin"), "CORS response must contain Access-Control-Allow-Origin header");
            var allowOrigin = response.Headers.GetValues("Access-Control-Allow-Origin").FirstOrDefault();
            Assert.Equal("*", allowOrigin);
        }

        [Fact(DisplayName = "Swagger_IsAvailable_InDevelopmentEnvironment")]
        public async Task Swagger_IsAvailable_InDevelopmentEnvironment()
        {
            // Arrange
            using var factoryDev = new CustomWebApplicationFactory(environment: "Development");
            using var client = factoryDev.CreateClient();

            // Act
            var swaggerJsonResponse = await client.GetAsync("/swagger/v1/swagger.json");

            // Assert
            Assert.True(swaggerJsonResponse.IsSuccessStatusCode, "Swagger JSON should be available in Development environment");
            var json = await swaggerJsonResponse.Content.ReadAsStringAsync();
            Assert.False(string.IsNullOrWhiteSpace(json));
            // Basic sanity checks on swagger JSON (should contain "openapi" or "swagger")
            Assert.True(json.Contains("openapi", StringComparison.OrdinalIgnoreCase) || json.Contains("swagger", StringComparison.OrdinalIgnoreCase),
                "Returned swagger payload should contain 'openapi' or 'swagger' keywords");
        }

        [Fact(DisplayName = "Swagger_IsNotAvailable_InNonDevelopmentEnvironment")]
        public async Task Swagger_IsNotAvailable_InNonDevelopmentEnvironment()
        {
            // Arrange: default factory uses Production environment
            using var client = _factory.CreateClient();

            // Act
            var swaggerJsonResponse = await client.GetAsync("/swagger/v1/swagger.json");

            // Assert
            // Expect not found since middleware UseSwagger() is only added in Development
            Assert.Equal(HttpStatusCode.NotFound, swaggerJsonResponse.StatusCode);
        }

        [Fact(DisplayName = "UnknownRoute_ReturnsNotFound")]
        public async Task UnknownRoute_ReturnsNotFound()
        {
            // Arrange
            using var client = _factory.CreateClient();

            // Act
            var response = await client.GetAsync("/this-route-does-not-exist-12345");

            // Assert
            Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        }

        [Fact(DisplayName = "AppDbContext_CanBeReplacedWithMock_InstanceResolvedFromDIIsMock")]
        public async Task AppDbContext_CanBeReplacedWithMock_InstanceResolvedFromDIIsMock()
        {
            // Arrange
            // Create a mock AppDbContext and register it in the DI pipeline to replace the real DbContext
            var options = new DbContextOptionsBuilder<AppDbContext>().Options;
            var dbMock = new Mock<AppDbContext>(options);
            // Provide some simple behavior (optional): ensure that calling Dispose does not throw
            dbMock.Setup(d => d.Dispose());

            using var factoryWithMockDb = new CustomWebApplicationFactory(
                environment: "Production",
                configureServices: services =>
                {
                    // Remove existing AppDbContext registrations
                    var descriptors = services.Where(d => d.ServiceType == typeof(AppDbContext)).ToList();
                    foreach (var desc in descriptors)
                    {
                        services.Remove(desc);
                    }

                    // Register the mock instance as a singleton for AppDbContext
                    services.AddSingleton<AppDbContext>(sp => dbMock.Object);
                });

            // Act
            using var scopeClient = factoryWithMockDb.CreateClient();
            // Also directly assert resolution from the host's IServiceProvider
            using var scope = factoryWithMockDb.Services.CreateScope();
            var resolved = scope.ServiceProvider.GetService<AppDbContext>();

            // Assert
            Assert.NotNull(resolved);
            Assert.Same(dbMock.Object, resolved);

            // Sanity check: the application should still serve health endpoint
            var response = await scopeClient.GetAsync("/health");
            Assert.True(response.IsSuccessStatusCode, "Health endpoint should still work after replacing AppDbContext");
        }

        // Custom factory to allow environment override and service configuration for individual tests
        private class CustomWebApplicationFactory : WebApplicationFactory<Program>
        {
            private readonly string _environment;
            private readonly Action<IServiceCollection>? _configureServices;

            public CustomWebApplicationFactory(string environment = "Production", Action<IServiceCollection>? configureServices = null)
            {
                _environment = environment;
                _configureServices = configureServices;
            }

            protected override void ConfigureWebHost(IWebHostBuilder builder)
            {
                builder.UseEnvironment(_environment);
                if (_configureServices != null)
                {
                    builder.ConfigureServices(services =>
                    {
                        _configureServices(services);
                    });
                }

                base.ConfigureWebHost(builder);
            }
        }
    }

    // The AppDbContext type is referenced by the application under test. The tests assume the project
    // defines this type. If the real AppDbContext has additional constructor requirements, the
    // Mock<AppDbContext>(options) call used above should satisfy a typical DbContext-derived constructor
    // that accepts DbContextOptions<TContext>. If a different constructor is required in your project,
    // adjust the mock construction accordingly.
    public class AppDbContext : DbContext
    {
        // This minimal declaration is present so the test project compiles if the real AppDbContext
        // type is not available at test compile time. In a real test against the full application project,
        // this placeholder should be removed and the real AppDbContext from the application assembly used.
        public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }
    }
}