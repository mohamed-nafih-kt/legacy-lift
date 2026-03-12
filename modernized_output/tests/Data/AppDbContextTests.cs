using System;
using System.Linq;
using Microsoft.EntityFrameworkCore;
using Moq;
using Xunit;

namespace ModernizedApp.Data.Tests
{
    public class AppDbContextTests
    {
        [Fact]
        public void Constructor_WithNullOptions_ThrowsArgumentNullException()
        {
            // Arrange
            DbContextOptions<AppDbContext> options = null!;

            // Act & Assert
            Assert.Throws<ArgumentNullException>(() => new AppDbContext(options));
        }

        [Fact]
        public void Constructor_WithMockedOptions_DoesNotThrowAndCreatesContextInstance()
        {
            // Arrange
            var mockOptions = new Mock<DbContextOptions<AppDbContext>>();

            // Act
            var ctx = new AppDbContext(mockOptions.Object);

            // Assert
            Assert.NotNull(ctx);
            Assert.IsType<AppDbContext>(ctx);
        }

        [Fact]
        public void OnModelCreating_EntityCustomer_IsMappedToCustomersTable()
        {
            // Arrange
            var dbName = $"TestDb_Model_{Guid.NewGuid():N}";
            var options = new DbContextOptionsBuilder<AppDbContext>()
                .UseInMemoryDatabase(dbName)
                .Options;

            // Act
            using var ctx = new AppDbContext(options);
            var entityType = ctx.Model.FindEntityType(typeof(Customer));
            var tableName = entityType?.GetTableName();

            // Assert
            Assert.NotNull(entityType);
            Assert.Equal("Customers", tableName);
        }

        [Fact]
        public void AddAndRetrieveCustomer_InMemoryDatabase_PersistsAndReadsEntity()
        {
            // Arrange
            var dbName = $"TestDb_CRUD_{Guid.NewGuid():N}";
            var options = new DbContextOptionsBuilder<AppDbContext>()
                .UseInMemoryDatabase(dbName)
                .Options;

            var customer = new Customer { Id = 1, Name = "Alice" };

            // Act - Add and save using first context instance
            using (var ctx = new AppDbContext(options))
            {
                ctx.Customers.Add(customer);
                ctx.SaveChanges();
            }

            // Act - Retrieve using a new context instance to simulate real usage
            using (var ctx = new AppDbContext(options))
            {
                var retrieved = ctx.Customers.SingleOrDefault(c => c.Id == 1);

                // Assert
                Assert.NotNull(retrieved);
                Assert.Equal(customer.Id, retrieved!.Id);
                Assert.Equal(customer.Name, retrieved.Name);
            }
        }

        [Fact]
        public void AddNullEntity_ThrowsArgumentNullException()
        {
            // Arrange
            var dbName = $"TestDb_AddNull_{Guid.NewGuid():N}";
            var options = new DbContextOptionsBuilder<AppDbContext>()
                .UseInMemoryDatabase(dbName)
                .Options;

            using var ctx = new AppDbContext(options);

            // Act & Assert
            Assert.Throws<ArgumentNullException>(() => ctx.Customers.Add(null!));
        }

        [Fact]
        public void MultipleContexts_SameDatabase_ShareDataBetweenInstances()
        {
            // Arrange
            var dbName = $"SharedDb_{Guid.NewGuid():N}";
            var options = new DbContextOptionsBuilder<AppDbContext>()
                .UseInMemoryDatabase(dbName)
                .Options;

            var c1 = new Customer { Id = 10, Name = "SharedUser" };

            // Act - add in first context
            using (var ctx1 = new AppDbContext(options))
            {
                ctx1.Customers.Add(c1);
                ctx1.SaveChanges();
            }

            // Act & Assert - read in second context
            using (var ctx2 = new AppDbContext(options))
            {
                var found = ctx2.Customers.SingleOrDefault(x => x.Id == 10);
                Assert.NotNull(found);
                Assert.Equal("SharedUser", found!.Name);
            }
        }

        [Fact]
        public void SaveChanges_AfterDispose_ThrowsObjectDisposedException()
        {
            // Arrange
            var dbName = $"DisposedDb_{Guid.NewGuid():N}";
            var options = new DbContextOptionsBuilder<AppDbContext>()
                .UseInMemoryDatabase(dbName)
                .Options;

            var context = new AppDbContext(options);
            context.Dispose();

            // Act & Assert
            Assert.Throws<ObjectDisposedException>(() => context.SaveChanges());
        }
    }
}

namespace ModernizedApp.Data
{
    // Minimal Customer entity used for tests
    public class Customer
    {
        public int Id { get; set; }
        public string? Name { get; set; }
    }
}