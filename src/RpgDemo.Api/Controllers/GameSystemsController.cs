using Microsoft.AspNetCore.Mvc;
using RpgDemo.Business.Interfaces;
using RpgDemo.Business.Models;

namespace RpgDemo.Controllers;

[ApiController]
[Route("api/[controller]")]
public class GameSystemsController(IGameSystemService service) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<List<GameSystemModel>>> GetAll()
    {
        return await service.GetAllAsync();
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<GameSystemModel>> GetById(Guid id)
    {
        var result = await service.GetByIdAsync(id);
        return result is null ? NotFound() : result;
    }

    [HttpPost]
    public async Task<ActionResult<GameSystemModel>> Create(GameSystemModel model)
    {
        var created = await service.CreateAsync(model);
        return CreatedAtAction(nameof(GetById), new { id = created.Id }, created);
    }

    [HttpPut("{id:guid}")]
    public async Task<ActionResult<GameSystemModel>> Update(Guid id, GameSystemModel model)
    {
        var result = await service.UpdateAsync(id, model);
        return result is null ? NotFound() : result;
    }

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id)
    {
        var deleted = await service.DeleteAsync(id);
        return deleted ? NoContent() : NotFound();
    }
}