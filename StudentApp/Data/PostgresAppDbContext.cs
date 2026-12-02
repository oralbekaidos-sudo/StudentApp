using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace StudentApp.Data;

/// <summary>
/// PostgreSQL үшін контекст. Модель AppDbContext-пен бірдей, бірақ миграциялары бөлек
/// (Migrations/Postgres бумасы), себебі SQLite пен PostgreSQL миграциялары бір-біріне сәйкес келмейді.
/// Қосу: Database:Provider = PostgreSql және ConnectionStrings:Postgres.
/// </summary>
public class PostgresAppDbContext : AppDbContext
{
    public PostgresAppDbContext(DbContextOptions<PostgresAppDbContext> options) : base(options) { }
}

/// <summary>dotnet ef migrations add X --context PostgresAppDbContext -o Migrations/Postgres үшін (дерекқорға қосылмайды).</summary>
public class PostgresAppDbContextFactory : IDesignTimeDbContextFactory<PostgresAppDbContext>
{
    public PostgresAppDbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<PostgresAppDbContext>()
            .UseNpgsql("Host=localhost;Database=studentapp;Username=studentapp;Password=design-time-only")
            .Options;
        return new PostgresAppDbContext(options);
    }
}

/// <summary>
/// SQLite миграциялары үшін (dotnet ef ... --context StudentApp.Data.AppDbContext).
/// Бұл болмаса, EF туынды PostgresAppDbContext фабрикасын AppDbContext үшін де қолданып жібереді.
/// </summary>
public class SqliteAppDbContextFactory : IDesignTimeDbContextFactory<AppDbContext>
{
    public AppDbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite("Data Source=studentapp.db")
            .Options;
        return new AppDbContext(options);
    }
}
