using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using LegacySampleApp.Data;
using LegacySampleApp.Models;

namespace LegacySampleApp.Services
{
    /// <summary>
    /// Provides CRUD operations for customers using Entity Framework Core.
    /// This service is intended to be registered and consumed via dependency injection.
    /// </summary>
    public class CustomerService
    {
        private readonly AppDbContext _dbContext;
        private readonly IConfiguration _configuration;
        private readonly ILogger<CustomerService> _logger;

        /// <summary>
        /// Initializes a new instance of the <see cref="CustomerService"/> class.
        /// </summary>
        /// <param name="dbContext">The application's <see cref="AppDbContext"/>.</param>
        /// <param name="configuration">Application configuration (replaces ConfigurationManager).</param>
        /// <param name="logger">Logger instance.</param>
        /// <exception cref="ArgumentNullException">Thrown if <paramref name="dbContext"/> is null.</exception>
        public CustomerService(AppDbContext dbContext, IConfiguration configuration, ILogger<CustomerService> logger)
        {
            _dbContext = dbContext ?? throw new ArgumentNullException(nameof(dbContext));
            _configuration = configuration ?? throw new ArgumentNullException(nameof(configuration));
            _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        }

        /// <summary>
        /// Asynchronously retrieves all customers.
        /// </summary>
        /// <param name="cancellationToken">Cancellation token.</param>
        /// <returns>A task that represents the asynchronous operation. The task result contains the list of customers.</returns>
        public async Task<List<Customer>> GetAllCustomers(CancellationToken cancellationToken = default)
        {
            // Use AsNoTracking since this is a read-only operation to improve performance.
            var customers = await _dbContext.Customers
                .AsNoTracking()
                .ToListAsync(cancellationToken)
                .ConfigureAwait(false);

            // Ensure we never return null to callers.
            return customers ?? new List<Customer>();
        }

        /// <summary>
        /// Asynchronously retrieves a customer by id.
        /// </summary>
        /// <param name="id">Customer identifier.</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        /// <returns>A task that represents the asynchronous operation. The task result contains the customer or null if not found.</returns>
        public async Task<Customer?> GetCustomerById(int id, CancellationToken cancellationToken = default)
        {
            // Use AsNoTracking for read-only retrieval.
            var customer = await _dbContext.Customers
                .AsNoTracking()
                .FirstOrDefaultAsync(c => c.Id == id, cancellationToken)
                .ConfigureAwait(false);

            return customer;
        }

        /// <summary>
        /// Asynchronously adds a new customer. The CreatedDate will be set to the current time.
        /// </summary>
        /// <param name="customer">The customer to add.</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        /// <returns>A task that represents the asynchronous operation.</returns>
        /// <exception cref="ArgumentNullException">Thrown if <paramref name="customer"/> is null.</exception>
        public async Task AddCustomer(Customer customer, CancellationToken cancellationToken = default)
        {
            if (customer is null)
            {
                throw new ArgumentNullException(nameof(customer));
            }

            // Keep the original semantics: set CreatedDate to DateTime.Now.
            // Use pattern matching to set if the property is writable.
            switch (customer)
            {
                case { } c when true:
                    c.CreatedDate = DateTime.Now;
                    break;
            }

            await _dbContext.Customers.AddAsync(customer, cancellationToken).ConfigureAwait(false);
            await _dbContext.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }

        /// <summary>
        /// Asynchronously deletes the customer with the specified id.
        /// </summary>
        /// <param name="id">Customer identifier.</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        /// <returns>A task that represents the asynchronous operation.</returns>
        public async Task DeleteCustomer(int id, CancellationToken cancellationToken = default)
        {
            var entity = await _dbContext.Customers.FindAsync(new object[] { id }, cancellationToken).ConfigureAwait(false);

            // If the entity is not found, do nothing (preserves original behavior).
            if (entity is null)
            {
                _logger.LogDebug("Customer with id {CustomerId} not found for deletion.", id);
                return;
            }

            _dbContext.Customers.Remove(entity);
            await _dbContext.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }
    }
}