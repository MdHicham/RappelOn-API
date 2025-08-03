using Microsoft.AspNetCore.Mvc;
using System.IO;
using Newtonsoft.Json;

[ApiController]
[Route("api/[controller]")]
public class ConfigController : ControllerBase
{
    private const string ConfigPath = "config.json";

    [HttpGet]
    public ActionResult<Config> Get()
    {
        try
        {
            var config = ConfigLoader.Load(ConfigPath);
            return Ok(config);
        }
        catch (Exception ex)
        {
            return BadRequest(ex.Message);
        }
    }

    [HttpPut]
    public ActionResult Put([FromBody] Config newConfig)
    {
        try
        {
            var json = JsonConvert.SerializeObject(newConfig, Formatting.Indented);
            System.IO.File.WriteAllText(ConfigPath, json);
            return NoContent(); // 204 No Content on success
        }
        catch (Exception ex)
        {
            return BadRequest(ex.Message);
        }
    }
}
