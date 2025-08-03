using Microsoft.AspNetCore.Mvc;
using System.Threading.Tasks;
using RappelonApi;

namespace RappelonApi.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class EmailController : ControllerBase
    {
        private readonly RappelonApi.EmailProcessor _processor;

        // Inject EmailProcessor via constructor
        public EmailController(RappelonApi.EmailProcessor processor)
        {
            _processor = processor;
        }

        [HttpGet("check")]
        public async Task<IActionResult> CheckEmails()
        {
            await _processor.ProcessEmailsAsync();
            return Ok(new { message = "Email processing completed." });
        }
    }
}
