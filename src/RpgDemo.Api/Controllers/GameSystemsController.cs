using Microsoft.AspNetCore.Mvc;
using RpgDemo.Business.Interfaces;
using RpgDemo.Mappers;
using RpgDemo.Models;

namespace RpgDemo.Controllers;

[ApiController]
[Route("api/[controller]")]
public class GameSystemsController(IGameSystemService service) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<List<GameSystemResponse>>> GetAll([FromQuery] int page = 1, [FromQuery] int pageSize = 20, CancellationToken ct = default)
    {
        var entities = await service.GetAllAsync(page, pageSize, ct);
        return entities.Select(e => e.ToResponse()).ToList();
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<GameSystemResponse>> GetById(Guid id, CancellationToken ct)
    {
        var entity = await service.GetByIdAsync(id, ct);
        return entity is null ? NotFound() : entity.ToResponse();
    }

    [HttpPost]
    public async Task<ActionResult<GameSystemResponse>> Create(CreateGameSystemRequest request, CancellationToken ct)
    {
        var created = await service.CreateAsync(request.Name, request.Description, request.CoverImageUrl, ct);
        var response = created.ToResponse();
        return CreatedAtAction(nameof(GetById), new { id = response.Id }, response);
    }

    [HttpPut("{id:guid}")]
    public async Task<ActionResult<GameSystemResponse>> Update(Guid id, UpdateGameSystemRequest request, CancellationToken ct)
    {
        var updated = await service.UpdateAsync(id, request.Name, request.Description, request.CoverImageUrl, ct);
        return updated is null ? NotFound() : updated.ToResponse();
    }

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        var deleted = await service.DeleteAsync(id, ct);
        return deleted ? NoContent() : NotFound();
    }
}