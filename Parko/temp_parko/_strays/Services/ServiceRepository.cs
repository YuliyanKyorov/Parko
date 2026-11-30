using Parko.Models;
using Microsoft.AspNetCore.Mvc;

namespace Parko.Controllers.Services
{
    [ApiController]
    [Route("api/[controller]")]
    public class ServicesController : ControllerBase
    {
        private readonly ServiceRepository _repository;

#pragma warning disable CS8618 // Non-nullable field must contain a non-null value when exiting constructor. Consider adding the 'required' modifier or declaring as nullable.
        public ServicesController(ServiceRepository repository) => _repository = repository;

        [HttpGet]
        public IActionResult GetServices()
        {
            return Ok(_repository.GetAllServices());
        }
    }
}
