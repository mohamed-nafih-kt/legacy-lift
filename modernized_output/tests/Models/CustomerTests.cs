using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using Moq;
using Xunit;
using LegacySampleApp.Models;

namespace LegacySampleApp.Tests
{
    public class CustomerTests
    {
        [Fact(DisplayName = "New Customer has expected default values")]
        public void NewCustomer_Defaults_Are_Correct()
        {
            // Arrange & Act
            var before = DateTime.UtcNow;
            var customer = new Customer();
            var after = DateTime.UtcNow;

            // Assert - Id default
            Assert.Equal(0, customer.Id);

            // Assert - Name default is non-null (initialized to empty string)
            Assert.NotNull(customer.Name);
            Assert.Equal(string.Empty, customer.Name);

            // Assert - Email default is null
            Assert.Null(customer.Email);

            // Assert - CreatedDate is set and within reasonable bounds and is UTC
            Assert.True(customer.CreatedDate >= before && customer.CreatedDate <= after, 
                $"CreatedDate ({customer.CreatedDate:o}) should be between {before:o} and {after:o}");
            Assert.Equal(DateTimeKind.Utc, customer.CreatedDate.Kind);
        }

        [Fact(DisplayName = "GetDisplayIdentifier returns Name when Name is non-empty")]
        public void GetDisplayIdentifier_Returns_Name_When_Present()
        {
            // Arrange
            var customer = new Customer { Name = "Alice Smith", Email = "alice@example.com" };

            // Act
            var display = customer.GetDisplayIdentifier();

            // Assert
            Assert.Equal("Alice Smith", display);
        }

        [Fact(DisplayName = "GetDisplayIdentifier returns Email when Name is whitespace and Email provided")]
        public void GetDisplayIdentifier_Uses_Email_When_Name_Is_Whitespace()
        {
            // Arrange
            var customer = new Customer { Name = "   ", Email = "bob@example.com" };

            // Act
            var display = customer.GetDisplayIdentifier();

            // Assert
            Assert.Equal("bob@example.com", display);
        }

        [Fact(DisplayName = "GetDisplayIdentifier returns Unknown when Name empty and Email null")]
        public void GetDisplayIdentifier_Returns_Unknown_When_NoName_NoEmail()
        {
            // Arrange
            var customer = new Customer { Name = string.Empty, Email = null };

            // Act
            var display = customer.GetDisplayIdentifier();

            // Assert
            Assert.Equal("Unknown", display);
        }

        [Fact(DisplayName = "GetDisplayIdentifier handles Name being null (defensive) and falls back to Email")]
        public void GetDisplayIdentifier_Handles_Null_Name_And_Uses_Email()
        {
            // Arrange
            var customer = new Customer { Email = "carol@example.com" };
#pragma warning disable CS8625 // Allow assigning null to non-nullable for edge-case testing
            customer.Name = null;
#pragma warning restore CS8625

            // Act
            var display = customer.GetDisplayIdentifier();

            // Assert
            Assert.Equal("carol@example.com", display);
        }

        [Fact(DisplayName = "Setting Id persists value")]
        public void Setting_Id_Persists()
        {
            // Arrange
            var customer = new Customer();

            // Act
            customer.Id = 123;

            // Assert
            Assert.Equal(123, customer.Id);
        }

        [Fact(DisplayName = "Validation fails when Name is empty (Required attribute)")]
        public void Validation_Fails_When_Name_Is_Empty()
        {
            // Arrange
            var customer = new Customer { Name = string.Empty, Email = null };

            var serviceProviderMock = new Mock<IServiceProvider>();
            var validationContext = new ValidationContext(customer, serviceProviderMock.Object, null);
            var results = new List<ValidationResult>();

            // Act
            var isValid = Validator.TryValidateObject(customer, validationContext, results, validateAllProperties: true);

            // Assert
            Assert.False(isValid);
            Assert.Contains(results, r => r.MemberNames != null && System.Linq.Enumerable.Contains(r.MemberNames, nameof(Customer.Name)));
            // Verify service provider was available to the validator pipeline (no specific calls expected)
            serviceProviderMock.Verify(sp => sp.GetService(It.IsAny<Type>()), Times.AtMostOnce);
        }

        [Fact(DisplayName = "Validation fails when Email is invalid (EmailAddress attribute)")]
        public void Validation_Fails_For_Invalid_Email()
        {
            // Arrange
            var customer = new Customer { Name = "David", Email = "not-an-email" };

            var serviceProviderMock = new Mock<IServiceProvider>();
            var validationContext = new ValidationContext(customer, serviceProviderMock.Object, null);
            var results = new List<ValidationResult>();

            // Act
            var isValid = Validator.TryValidateObject(customer, validationContext, results, validateAllProperties: true);

            // Assert
            Assert.False(isValid);
            Assert.Contains(results, r =>
                r.ErrorMessage != null &&
                r.ErrorMessage.IndexOf("email", StringComparison.OrdinalIgnoreCase) >= 0
            );
            serviceProviderMock.Verify(sp => sp.GetService(It.IsAny<Type>()), Times.AtMostOnce);
        }

        [Fact(DisplayName = "Validation passes for a valid customer (Name required, Email valid)")]
        public void Validation_Passes_For_Valid_Customer()
        {
            // Arrange
            var customer = new Customer { Name = "Eve Adams", Email = "eve.adams@example.com" };

            var serviceProviderMock = new Mock<IServiceProvider>();
            var validationContext = new ValidationContext(customer, serviceProviderMock.Object, null);
            var results = new List<ValidationResult>();

            // Act
            var isValid = Validator.TryValidateObject(customer, validationContext, results, validateAllProperties: true);

            // Assert
            Assert.True(isValid);
            Assert.Empty(results);
            serviceProviderMock.Verify(sp => sp.GetService(It.IsAny<Type>()), Times.AtMostOnce);
        }

        [Fact(DisplayName = "Validation reports required error when Name is null (edge case, null assignment)")]
        public void Validation_Fails_When_Name_Is_Null_EdgeCase()
        {
            // Arrange
            var customer = new Customer { Email = "nullname@example.com" };
#pragma warning disable CS8625 // Allow assigning null to non-nullable for edge-case testing
            customer.Name = null;
#pragma warning restore CS8625

            var serviceProviderMock = new Mock<IServiceProvider>();
            var validationContext = new ValidationContext(customer, serviceProviderMock.Object, null);
            var results = new List<ValidationResult>();

            // Act
            var isValid = Validator.TryValidateObject(customer, validationContext, results, validateAllProperties: true);

            // Assert
            Assert.False(isValid);
            Assert.Contains(results, r => r.MemberNames != null && System.Linq.Enumerable.Contains(r.MemberNames, nameof(Customer.Name)));
            serviceProviderMock.Verify(sp => sp.GetService(It.IsAny<Type>()), Times.AtMostOnce);
        }
    }
}