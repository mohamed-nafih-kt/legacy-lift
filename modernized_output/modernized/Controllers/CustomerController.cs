using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;

namespace LegacySampleApp.Controllers
{
    /// <summary>
    /// Controller responsible for customer-related views and actions.
    /// </summary>
    public class CustomerController : Controller
    {
        private readonly ICustomerService _service;
        private readonly IConfiguration _configuration;

        /// <summary>
        /// Initializes a new instance of the <see cref="CustomerController"/> class.
        /// </summary>
        /// <param name="service">The customer service (injected).</param>
        /// <param name="configuration">Application configuration (injected).</param>
        public CustomerController(ICustomerService service, IConfiguration configuration)
        {
            _service = service ?? throw new System.ArgumentNullException(nameof(service));
            _configuration = configuration ?? throw new System.ArgumentNullException(nameof(configuration));
        }

        /// <summary>
        /// Displays the list of all customers.
        /// </summary>
        /// <returns>A view containing the customers.</returns>
        public async Task<IActionResult> Index()
        {
            var customers = await _service.GetAllCustomersAsync()
                             ?? Enumerable.Empty<Customer>();
            return View(customers);
        }

        /// <summary>
        /// Displays details for a single customer.
        /// </summary>
        /// <param name="id">The customer identifier.</param>
        /// <returns>A view with customer details or a 404 if not found.</returns>
        public async Task<IActionResult> Details(int id)
        {
            var customer = await _service.GetCustomerByIdAsync(id);
            if (customer is null)
                return NotFound();
            return View(customer);
        }

        /// <summary>
        /// Creates a new customer.
        /// </summary>
        /// <param name="customer">The customer model.</param>
        /// <returns>Redirects to Index on success; otherwise returns the view with the model.</returns>
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create([FromForm] Customer customer)
        {
            if (ModelState.IsValid)
            {
                await _service.AddCustomerAsync(customer);
                return RedirectToAction("Index");
            }

            return View(customer);
        }

        /// <summary>
        /// Deletes a customer by id.
        /// </summary>
        /// <param name="id">The customer identifier.</param>
        /// <returns>Redirects to Index after deletion.</returns>
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Delete(int id)
        {
            await _service.DeleteCustomerAsync(id);
            return RedirectToAction("Index");
        }
    }

    // Interfaces and models referenced here are assumed to be implemented elsewhere
    // in the application according to the modernization requirements (EF Core, async methods, etc.).

    /// <summary>
    /// Service abstraction for customer operations.
    /// </summary>
    public interface ICustomerService
    {
        Task<IEnumerable<Customer>> GetAllCustomersAsync();
        Task<Customer?> GetCustomerByIdAsync(int id);
        Task AddCustomerAsync(Customer customer);
        Task DeleteCustomerAsync(int id);
    }

    /// <summary>
    /// Customer domain model.
    /// </summary>
    public record Customer
    {
        public int Id { get; init; }
        public string? Name { get; init; }
        public string? Email { get; init; }
    }
}