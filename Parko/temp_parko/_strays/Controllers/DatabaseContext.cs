using Parko.Models;
using Microsoft.AspNetCore.Mvc;

namespace Parko.Controllers.Services
{
    [ApiController]
    [Route("api/[controller]")]
    public class ServicesController : ControllerBase
    {
        private readonly DatabaseContext _context;

        public ServicesController(DatabaseContext context)
        {
            _context = context;
        }

        [HttpGet]
        public IActionResult GetServices()
        {
            return Ok(_context.Services.ToList());
        }
    }
}
