using System.Web.Mvc;

namespace LegacySampleApp.Controllers
{
    public class CustomerController : Controller
    {
        private readonly CustomerService _service = new CustomerService();

        public ActionResult Index()
        {
            var customers = _service.GetAllCustomers();
            return View(customers);
        }

        public ActionResult Details(int id)
        {
            var customer = _service.GetCustomerById(id);
            if (customer == null)
                return HttpNotFound();
            return View(customer);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult Create(Customer customer)
        {
            if (ModelState.IsValid)
            {
                _service.AddCustomer(customer);
                return RedirectToAction("Index");
            }
            return View(customer);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult Delete(int id)
        {
            _service.DeleteCustomer(id);
            return RedirectToAction("Index");
        }
    }
}
