using Microsoft.AspNetCore.Mvc;
using System.Threading.Tasks;

namespace RappelonApi.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class EmailController : ControllerBase
    {
        private readonly EmailProcessor _processor;

        // Inject EmailProcessor via constructor
        public EmailController(EmailProcessor processor)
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
