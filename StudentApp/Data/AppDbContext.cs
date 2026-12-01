using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using StudentApp.Models;

namespace StudentApp.Data;

// IdentityDbContext<ApplicationUser> — AspNetUsers, AspNetRoles, AspNetUserRoles т.б. кестелерді қосады
public class AppDbContext : IdentityDbContext<ApplicationUser>
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }

    public DbSet<Student> Students => Set<Student>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder); // Identity кестелері үшін міндетті

        builder.Entity<ApplicationUser>(e =>
        {
            e.Property(u => u.FirstName).HasMaxLength(50).IsRequired();
            e.Property(u => u.LastName).HasMaxLength(50).IsRequired();
        });

        builder.Entity<Student>(e =>
        {
            e.HasIndex(s => s.SearchIndex);
            e.HasData(SeedStudents.All);
        });
    }

    // SearchIndex әрқашан өзекті болуы үшін сақтау алдында қайта есептеледі
    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        UpdateSearchIndex();
        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    public override Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        UpdateSearchIndex();
        return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
    }

    private void UpdateSearchIndex()
    {
        foreach (var entry in ChangeTracker.Entries<Student>()
                     .Where(e => e.State is EntityState.Added or EntityState.Modified))
        {
            var s = entry.Entity;
            s.SearchIndex = Student.BuildSearchIndex(s.FirstName, s.LastName, s.Specialty);
        }
    }
}
