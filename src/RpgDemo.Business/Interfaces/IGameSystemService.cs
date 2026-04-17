using RpgDemo.Business.Models;

namespace RpgDemo.Business.Interfaces;

public interface IGameSystemService
{
    Task<List<GameSystemModel>> GetAllAsync();
    Task<GameSystemModel?> GetByIdAsync(Guid id);
    Task<GameSystemModel> CreateAsync(GameSystemModel model);
    Task<GameSystemModel?> UpdateAsync(Guid id, GameSystemModel model);
    Task<bool> DeleteAsync(Guid id);
}