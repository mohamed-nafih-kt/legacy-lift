using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using LegacySampleApp.Controllers;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;
using Moq;
using Xunit;

namespace LegacySampleApp.Tests
{
    public class CustomerControllerTests
    {
        [Fact]
        public void Constructor_ThrowsArgumentNullException_WhenServiceIsNull()
        {
            // Arrange
            var configurationMock = new Mock<IConfiguration>();

            // Act & Assert
            var ex = Assert.Throws<ArgumentNullException>(() => new CustomerController(null!, configurationMock.Object));
            Assert.Contains("service", ex.ParamName, StringComparison.OrdinalIgnoreCase);
        }

        [Fact]
        public void Constructor_ThrowsArgumentNullException_WhenConfigurationIsNull()
        {
            // Arrange
            var serviceMock = new Mock<ICustomerService>();

            // Act & Assert
            var ex = Assert.Throws<ArgumentNullException>(() => new CustomerController(serviceMock.Object, null!));
            Assert.Contains("configuration", ex.ParamName, StringComparison.OrdinalIgnoreCase);
        }

        [Fact]
        public async Task Index_ReturnsViewWithCustomers_WhenServiceReturnsCustomers()
        {
            // Arrange
            var customers = new List<Customer>
            {
                new Customer { Id = 1, Name = "Alice", Email = "alice@example.com" },
                new Customer { Id = 2, Name = "Bob", Email = "bob@example.com" }
            };

            var serviceMock = new Mock<ICustomerService>();
            serviceMock.Setup(s => s.GetAllCustomersAsync()).ReturnsAsync(customers);

            var configurationMock = new Mock<IConfiguration>();

            var controller = new CustomerController(serviceMock.Object, configurationMock.Object);

            // Act
            var result = await controller.Index();

            // Assert
            var viewResult = Assert.IsType<ViewResult>(result);
            var model = Assert.IsAssignableFrom<IEnumerable<Customer>>(viewResult.Model);
            Assert.Equal(2, model.Count());
            serviceMock.Verify(s => s.GetAllCustomersAsync(), Times.Once);
        }

        [Fact]
        public async Task Index_ReturnsViewWithEmptyList_WhenServiceReturnsNull()
        {
            // Arrange
            var serviceMock = new Mock<ICustomerService>();
            serviceMock.Setup(s => s.GetAllCustomersAsync()).ReturnsAsync((IEnumerable<Customer>?)null);

            var configurationMock = new Mock<IConfiguration>();
            var controller = new CustomerController(serviceMock.Object, configurationMock.Object);

            // Act
            var result = await controller.Index();

            // Assert
            var viewResult = Assert.IsType<ViewResult>(result);
            var model = Assert.IsAssignableFrom<IEnumerable<Customer>>(viewResult.Model);
            Assert.Empty(model);
            serviceMock.Verify(s => s.GetAllCustomersAsync(), Times.Once);
        }

        [Fact]
        public async Task Details_ReturnsNotFound_WhenCustomerNotFound()
        {
            // Arrange
            int missingId = 42;
            var serviceMock = new Mock<ICustomerService>();
            serviceMock.Setup(s => s.GetCustomerByIdAsync(missingId)).ReturnsAsync((Customer?)null);

            var configurationMock = new Mock<IConfiguration>();
            var controller = new CustomerController(serviceMock.Object, configurationMock.Object);

            // Act
            var result = await controller.Details(missingId);

            // Assert
            Assert.IsType<NotFoundResult>(result);
            serviceMock.Verify(s => s.GetCustomerByIdAsync(missingId), Times.Once);
        }

        [Fact]
        public async Task Details_ReturnsViewWithCustomer_WhenCustomerFound()
        {
            // Arrange
            var customer = new Customer { Id = 5, Name = "Eve", Email = "eve@example.com" };
            var serviceMock = new Mock<ICustomerService>();
            serviceMock.Setup(s => s.GetCustomerByIdAsync(customer.Id)).ReturnsAsync(customer);

            var configurationMock = new Mock<IConfiguration>();
            var controller = new CustomerController(serviceMock.Object, configurationMock.Object);

            // Act
            var result = await controller.Details(customer.Id);

            // Assert
            var viewResult = Assert.IsType<ViewResult>(result);
            var model = Assert.IsType<Customer>(viewResult.Model);
            Assert.Equal(customer.Id, model.Id);
            Assert.Equal(customer.Name, model.Name);
            Assert.Equal(customer.Email, model.Email);
            serviceMock.Verify(s => s.GetCustomerByIdAsync(customer.Id), Times.Once);
        }

        [Fact]
        public async Task Create_Post_RedirectsToIndexAndAddsCustomer_WhenModelStateValid()
        {
            // Arrange
            var customer = new Customer { Id = 10, Name = "New", Email = "new@example.com" };
            var serviceMock = new Mock<ICustomerService>();
            serviceMock.Setup(s => s.AddCustomerAsync(customer)).Returns(Task.CompletedTask).Verifiable();

            var configurationMock = new Mock<IConfiguration>();
            var controller = new CustomerController(serviceMock.Object, configurationMock.Object);

            // Act
            var result = await controller.Create(customer);

            // Assert
            var redirect = Assert.IsType<RedirectToActionResult>(result);
            Assert.Equal("Index", redirect.ActionName);
            serviceMock.Verify(s => s.AddCustomerAsync(customer), Times.Once);
        }

        [Fact]
        public async Task Create_Post_ReturnsViewWithModel_WhenModelStateInvalid()
        {
            // Arrange
            var customer = new Customer { Id = 11, Name = "Invalid", Email = "invalid@example.com" };
            var serviceMock = new Mock<ICustomerService>();
            var configurationMock = new Mock<IConfiguration>();
            var controller = new CustomerController(serviceMock.Object, configurationMock.Object);

            // Make model state invalid to simulate validation errors
            controller.ModelState.AddModelError("Name", "Required");

            // Act
            var result = await controller.Create(customer);

            // Assert
            var viewResult = Assert.IsType<ViewResult>(result);
            var model = Assert.IsType<Customer>(viewResult.Model);
            Assert.Equal(customer.Id, model.Id);
            // Ensure service was not called when model state is invalid
            serviceMock.Verify(s => s.AddCustomerAsync(It.IsAny<Customer>()), Times.Never);
        }

        [Fact]
        public async Task Create_Post_WithNullCustomer_StillAddsAndRedirects_WhenModelStateValid()
        {
            // Edge case: customer is null but ModelState is valid (binder produced null)
            // Arrange
            Customer? customer = null;
            var serviceMock = new Mock<ICustomerService>();
            serviceMock.Setup(s => s.AddCustomerAsync(null)).Returns(Task.CompletedTask).Verifiable();

            var configurationMock = new Mock<IConfiguration>();
            var controller = new CustomerController(serviceMock.Object, configurationMock.Object);

            // Act
            var result = await controller.Create(customer!); // intentionally passing null

            // Assert
            var redirect = Assert.IsType<RedirectToActionResult>(result);
            Assert.Equal("Index", redirect.ActionName);
            // Verify the service was called with null (as the controller will pass through)
            serviceMock.Verify(s => s.AddCustomerAsync(null), Times.Once);
        }

        [Fact]
        public async Task Delete_Post_CallsServiceAndRedirectsToIndex()
        {
            // Arrange
            int idToDelete = 7;
            var serviceMock = new Mock<ICustomerService>();
            serviceMock.Setup(s => s.DeleteCustomerAsync(idToDelete)).Returns(Task.CompletedTask).Verifiable();

            var configurationMock = new Mock<IConfiguration>();
            var controller = new CustomerController(serviceMock.Object, configurationMock.Object);

            // Act
            var result = await controller.Delete(idToDelete);

            // Assert
            var redirect = Assert.IsType<RedirectToActionResult>(result);
            Assert.Equal("Index", redirect.ActionName);
            serviceMock.Verify(s => s.DeleteCustomerAsync(idToDelete), Times.Once);
        }
    }
}