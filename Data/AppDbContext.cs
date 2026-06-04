using Microsoft.EntityFrameworkCore;
using FactoryMind.Models;
using FactoryMind.Services;
using System.IO;

namespace FactoryMind.Data;

public class AppDbContext : DbContext
{
    public DbSet<User> Users { get; set; } = null!;
    public DbSet<MachineLogEntry> MachineLog { get; set; } = null!;

    private readonly string _dbPath;

    public AppDbContext(string dbPath)
    {
        _dbPath = dbPath;
    }

    protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
    {
        optionsBuilder.UseSqlite($"Data Source={_dbPath}");
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        // User 테이블 구성
        modelBuilder.Entity<User>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Username).IsRequired();
            entity.HasIndex(e => e.Username).IsUnique();
        });

        // MachineLog 테이블 구성
        modelBuilder.Entity<MachineLogEntry>(entity =>
        {
            entity.ToTable("MachineLog");
            entity.HasKey(e => e.Id);
            entity.Ignore(e => e.IsAlert); // Calculated property
        });
    }
}
