using Microsoft.EntityFrameworkCore;
using RpgDemo.Data.Entities;

namespace RpgDemo.Data;

public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }

    public DbSet<GameSystem> GameSystems => Set<GameSystem>();
}