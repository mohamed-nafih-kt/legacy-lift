using System;
using System.ComponentModel.DataAnnotations;

namespace LegacySampleApp.Models
{
    /// <summary>
    /// Represents a customer record.
    /// </summary>
    public record class Customer
    {
        /// <summary>
        /// Gets or sets the unique identifier for the customer.
        /// </summary>
        [Key]
        public int Id { get; set; }

        /// <summary>
        /// Gets or sets the customer's full name.
        /// Required for validation and persisted as non-null.
        /// </summary>
        [Required]
        public string Name { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets the customer's email address.
        /// May be null if an email was not provided.
        /// </summary>
        [EmailAddress]
        public string? Email { get; set; }

        /// <summary>
        /// Gets or sets the UTC date/time when the customer was created.
        /// Defaults to <see cref="DateTime.UtcNow"/> when a new instance is created.
        /// </summary>
        public DateTime CreatedDate { get; set; } = DateTime.UtcNow;

        /// <summary>
        /// Returns a display-friendly identifier for the customer: the name when available,
        /// otherwise the email, otherwise the literal "Unknown".
        /// Uses pattern matching and null-coalescing to avoid null/whitespace values.
        /// </summary>
        /// <returns>A non-empty string suitable for display.</returns>
        public string GetDisplayIdentifier() =>
            Name is string n && !string.IsNullOrWhiteSpace(n) ? n : (Email ?? "Unknown");
    }
}