using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Moq;
using Xunit;
using LegacySampleApp.Data;
using LegacySampleApp.Models;
using LegacySampleApp.Services;

namespace LegacySampleApp.Tests.Services
{
    public class CustomerServiceTests
    {
        private static AppDbContext CreateInMemoryContext(string dbName)
        {
            var options = new DbContextOptionsBuilder<AppDbContext>()
                .UseInMemoryDatabase(databaseName: dbName)
                .Options;
            return new AppDbContext(options);
        }

        [Fact]
        public void Constructor_NullDbContext_ThrowsArgumentNullException()
        {
            // Arrange
            var configurationMock = new Mock<IConfiguration>();
            var loggerMock = new Mock<ILogger<CustomerService>>();

            // Act & Assert
            Assert.Throws<ArgumentNullException>(() =>
                new CustomerService(null!, configurationMock.Object, loggerMock.Object));
        }

        [Fact]
        public void Constructor_NullConfiguration_ThrowsArgumentNullException()
        {
            // Arrange
            using var context = CreateInMemoryContext(nameof(Constructor_NullConfiguration_ThrowsArgumentNullException));
            var loggerMock = new Mock<ILogger<CustomerService>>();

            // Act & Assert
            Assert.Throws<ArgumentNullException>(() =>
                new CustomerService(context, null!, loggerMock.Object));
        }

        [Fact]
        public void Constructor_NullLogger_ThrowsArgumentNullException()
        {
            // Arrange
            using var context = CreateInMemoryContext(nameof(Constructor_NullLogger_ThrowsArgumentNullException));
            var configurationMock = new Mock<IConfiguration>();

            // Act & Assert
            Assert.Throws<ArgumentNullException>(() =>
                new CustomerService(context, configurationMock.Object, null!));
        }

        [Fact]
        public async Task GetAllCustomers_ReturnsAllCustomers()
        {
            // Arrange
            var dbName = nameof(GetAllCustomers_ReturnsAllCustomers);
            using var context = CreateInMemoryContext(dbName);

            var customersSeed = new[]
            {
                new Customer { Id = 1, Name = "Alice", CreatedDate = DateTime.UtcNow.AddDays(-1) },
                new Customer { Id = 2, Name = "Bob", CreatedDate = DateTime.UtcNow.AddDays(-2) },
            };

            context.Customers.AddRange(customersSeed);
            await context.SaveChangesAsync();

            var configurationMock = new Mock<IConfiguration>();
            var loggerMock = new Mock<ILogger<CustomerService>>();
            var service = new CustomerService(context, configurationMock.Object, loggerMock.Object);

            // Act
            var result = await service.GetAllCustomers();

            // Assert
            Assert.NotNull(result);
            Assert.Equal(2, result.Count);
            Assert.Contains(result, c => c.Name == "Alice" && c.Id == 1);
            Assert.Contains(result, c => c.Name == "Bob" && c.Id == 2);
        }

        [Fact]
        public async Task GetAllCustomers_ReturnsEmptyList_WhenNoCustomers()
        {
            // Arrange
            var dbName = nameof(GetAllCustomers_ReturnsEmptyList_WhenNoCustomers);
            using var context = CreateInMemoryContext(dbName);

            var configurationMock = new Mock<IConfiguration>();
            var loggerMock = new Mock<ILogger<CustomerService>>();
            var service = new CustomerService(context, configurationMock.Object, loggerMock.Object);

            // Act
            var result = await service.GetAllCustomers();

            // Assert
            Assert.NotNull(result); // method guarantees not null
            Assert.Empty(result);
        }

        [Fact]
        public async Task GetCustomerById_ReturnsCustomer_WhenExists()
        {
            // Arrange
            var dbName = nameof(GetCustomerById_ReturnsCustomer_WhenExists);
            using var context = CreateInMemoryContext(dbName);

            var customer = new Customer { Id = 10, Name = "Charlie", CreatedDate = DateTime.UtcNow };
            context.Customers.Add(customer);
            await context.SaveChangesAsync();

            var configurationMock = new Mock<IConfiguration>();
            var loggerMock = new Mock<ILogger<CustomerService>>();
            var service = new CustomerService(context, configurationMock.Object, loggerMock.Object);

            // Act
            var result = await service.GetCustomerById(10);

            // Assert
            Assert.NotNull(result);
            Assert.Equal(10, result!.Id);
            Assert.Equal("Charlie", result.Name);
        }

        [Fact]
        public async Task GetCustomerById_ReturnsNull_WhenNotExists()
        {
            // Arrange
            var dbName = nameof(GetCustomerById_ReturnsNull_WhenNotExists);
            using var context = CreateInMemoryContext(dbName);

            var configurationMock = new Mock<IConfiguration>();
            var loggerMock = new Mock<ILogger<CustomerService>>();
            var service = new CustomerService(context, configurationMock.Object, loggerMock.Object);

            // Act
            var result = await service.GetCustomerById(999);

            // Assert
            Assert.Null(result);
        }

        [Fact]
        public async Task AddCustomer_NullCustomer_ThrowsArgumentNullException()
        {
            // Arrange
            var dbName = nameof(AddCustomer_NullCustomer_ThrowsArgumentNullException);
            using var context = CreateInMemoryContext(dbName);

            var configurationMock = new Mock<IConfiguration>();
            var loggerMock = new Mock<ILogger<CustomerService>>();
            var service = new CustomerService(context, configurationMock.Object, loggerMock.Object);

            // Act & Assert
            await Assert.ThrowsAsync<ArgumentNullException>(async () =>
                await service.AddCustomer(null!, CancellationToken.None));
        }

        [Fact]
        public async Task AddCustomer_SetsCreatedDate_AndPersists()
        {
            // Arrange
            var dbName = nameof(AddCustomer_SetsCreatedDate_AndPersists);
            using var context = CreateInMemoryContext(dbName);

            var configurationMock = new Mock<IConfiguration>();
            var loggerMock = new Mock<ILogger<CustomerService>>();
            var service = new CustomerService(context, configurationMock.Object, loggerMock.Object);

            var newCustomer = new Customer { Name = "Delta" };

            // Act
            var beforeAdd = DateTime.Now;
            await service.AddCustomer(newCustomer);
            var afterAdd = DateTime.Now;

            // Assert - entity persisted
            var saved = await context.Customers.FirstOrDefaultAsync(c => c.Name == "Delta");
            Assert.NotNull(saved);
            // CreatedDate was set by the service to DateTime.Now during add
            Assert.InRange(saved!.CreatedDate, beforeAdd.AddSeconds(-1), afterAdd.AddSeconds(1));
        }

        [Fact]
        public async Task DeleteCustomer_RemovesCustomer_WhenExists()
        {
            // Arrange
            var dbName = nameof(DeleteCustomer_RemovesCustomer_WhenExists);
            using var context = CreateInMemoryContext(dbName);

            var customer = new Customer { Id = 55, Name = "Echo", CreatedDate = DateTime.UtcNow };
            context.Customers.Add(customer);
            await context.SaveChangesAsync();

            var configurationMock = new Mock<IConfiguration>();
            var loggerMock = new Mock<ILogger<CustomerService>>();
            var service = new CustomerService(context, configurationMock.Object, loggerMock.Object);

            // Act
            await service.DeleteCustomer(55);

            // Assert
            var found = await context.Customers.FindAsync(55);
            Assert.Null(found);
        }

        [Fact]
        public async Task DeleteCustomer_LogsDebug_WhenNotFound()
        {
            // Arrange
            var dbName = nameof(DeleteCustomer_LogsDebug_WhenNotFound);
            using var context = CreateInMemoryContext(dbName);

            var configurationMock = new Mock<IConfiguration>();
            var loggerMock = new Mock<ILogger<CustomerService>>();

            var service = new CustomerService(context, configurationMock.Object, loggerMock.Object);

            // Act
            await service.DeleteCustomer(1234);

            // Assert - verify a debug log was written with the message that includes "not found for deletion."
            loggerMock.Verify(
                x => x.Log(
                    LogLevel.Debug,
                    It.IsAny<EventId>(),
                    It.Is<It.IsAnyType>((state, t) => state.ToString().Contains("not found for deletion")),
                    It.IsAny<Exception>(),
                    It.IsAny<Func<It.IsAnyType, Exception, string>>()),
                Times.Once);
        }
    }
}