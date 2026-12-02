using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using StudentApp.Models;

namespace StudentApp.Data;

// IdentityDbContext<ApplicationUser> — AspNetUsers, AspNetRoles, AspNetUserRoles т.б. кестелерді қосады
public class AppDbContext : IdentityDbContext<ApplicationUser>
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }

    // PostgresAppDbContext үшін (миграциялары бөлек бумада сақталады)
    protected AppDbContext(DbContextOptions options) : base(options) { }

    public DbSet<Faculty> Faculties => Set<Faculty>();
    public DbSet<Specialty> Specialties => Set<Specialty>();
    public DbSet<StudyGroup> Groups => Set<StudyGroup>();
    public DbSet<Student> Students => Set<Student>();
    public DbSet<Teacher> Teachers => Set<Teacher>();
    public DbSet<Subject> Subjects => Set<Subject>();
    public DbSet<TeachingAssignment> TeachingAssignments => Set<TeachingAssignment>();
    public DbSet<Grade> Grades => Set<Grade>();
    public DbSet<AttendanceRecord> Attendance => Set<AttendanceRecord>();
    public DbSet<ScheduleEntry> ScheduleEntries => Set<ScheduleEntry>();
    public DbSet<Announcement> Announcements => Set<Announcement>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder); // Identity кестелері үшін міндетті

        builder.Entity<ApplicationUser>(e =>
        {
            e.Property(u => u.FirstName).HasMaxLength(50).IsRequired();
            e.Property(u => u.LastName).HasMaxLength(50).IsRequired();
        });

        builder.Entity<Faculty>(e =>
        {
            e.HasIndex(f => f.Name).IsUnique();
            e.HasData(SeedStudents.Faculties);
        });

        builder.Entity<Specialty>(e =>
        {
            e.HasIndex(s => s.Name).IsUnique();
            e.HasOne(s => s.Faculty).WithMany(f => f.Specialties)
             .HasForeignKey(s => s.FacultyId).OnDelete(DeleteBehavior.Restrict);
            e.HasData(SeedStudents.Specialties);
        });

        builder.Entity<StudyGroup>(e =>
        {
            e.ToTable("Groups");
            e.HasIndex(g => g.Name).IsUnique();
            e.HasOne(g => g.Specialty).WithMany(s => s.Groups)
             .HasForeignKey(g => g.SpecialtyId).OnDelete(DeleteBehavior.Restrict);
            e.HasData(SeedStudents.Groups);
        });

        builder.Entity<Student>(e =>
        {
            e.HasIndex(s => s.SearchIndex);
            e.HasIndex(s => s.Email).IsUnique();
            e.HasIndex(s => s.UserId).IsUnique();
            e.HasIndex(s => s.IsArchived);
            e.HasOne(s => s.Group).WithMany(g => g.Students)
             .HasForeignKey(s => s.GroupId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(s => s.User).WithMany()
             .HasForeignKey(s => s.UserId).OnDelete(DeleteBehavior.SetNull);
            e.HasData(SeedStudents.All);
        });

        builder.Entity<Teacher>(e =>
        {
            e.HasIndex(t => t.Email).IsUnique();
            e.HasIndex(t => t.UserId).IsUnique();
            e.HasOne(t => t.Faculty).WithMany(f => f.Teachers)
             .HasForeignKey(t => t.FacultyId).OnDelete(DeleteBehavior.SetNull);
            e.HasOne(t => t.User).WithMany()
             .HasForeignKey(t => t.UserId).OnDelete(DeleteBehavior.SetNull);
        });

        builder.Entity<TeachingAssignment>(e =>
        {
            e.HasIndex(a => new { a.SubjectId, a.GroupId, a.AcademicYear, a.Semester }).IsUnique();
            e.HasOne(a => a.Subject).WithMany().HasForeignKey(a => a.SubjectId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(a => a.Group).WithMany().HasForeignKey(a => a.GroupId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(a => a.Teacher).WithMany(t => t.Assignments).HasForeignKey(a => a.TeacherId).OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<Grade>(e =>
        {
            e.HasIndex(g => new { g.TeachingAssignmentId, g.StudentId }).IsUnique();
            e.HasOne(g => g.TeachingAssignment).WithMany(a => a.Grades).HasForeignKey(g => g.TeachingAssignmentId);
            e.HasOne(g => g.Student).WithMany(s => s.Grades).HasForeignKey(g => g.StudentId);
        });

        builder.Entity<AttendanceRecord>(e =>
        {
            e.HasIndex(a => new { a.TeachingAssignmentId, a.StudentId, a.Date }).IsUnique();
            e.HasOne(a => a.TeachingAssignment).WithMany(t => t.Attendance).HasForeignKey(a => a.TeachingAssignmentId);
            e.HasOne(a => a.Student).WithMany(s => s.Attendance).HasForeignKey(a => a.StudentId);
        });

        builder.Entity<ScheduleEntry>(e =>
        {
            e.HasIndex(s => new { s.DayOfWeek, s.Room });
            e.HasOne(s => s.TeachingAssignment).WithMany(a => a.ScheduleEntries).HasForeignKey(s => s.TeachingAssignmentId);
        });

        builder.Entity<Announcement>(e =>
        {
            e.HasIndex(a => a.CreatedAtUtc);
            e.HasOne(a => a.Faculty).WithMany().HasForeignKey(a => a.FacultyId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(a => a.Group).WithMany().HasForeignKey(a => a.GroupId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(a => a.Author).WithMany().HasForeignKey(a => a.AuthorId).OnDelete(DeleteBehavior.SetNull);
        });

        builder.Entity<AuditLog>(e =>
        {
            e.HasIndex(a => a.TimestampUtc);
            e.HasIndex(a => new { a.EntityType, a.EntityId });
            e.Property(a => a.UserName).HasMaxLength(256);
            e.Property(a => a.Action).HasMaxLength(20);
            e.Property(a => a.EntityType).HasMaxLength(100);
            e.Property(a => a.EntityId).HasMaxLength(100);
        });
    }

    // SearchIndex әрқашан өзекті болуы үшін сақтау алдында қайта есептеледі
    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        UpdateSearchIndexAsync(CancellationToken.None, sync: true).GetAwaiter().GetResult();
        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    public override async Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        await UpdateSearchIndexAsync(cancellationToken, sync: false);
        return await base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
    }

    private async Task UpdateSearchIndexAsync(CancellationToken ct, bool sync)
    {
        var changed = ChangeTracker.Entries<Student>()
            .Where(e => e.State is EntityState.Added or EntityState.Modified)
            .Select(e => e.Entity)
            .ToList();
        if (changed.Count == 0) return;

        var groupIds = changed.Select(s => s.GroupId).Distinct().ToList();
        var query = Groups.AsNoTracking().Where(g => groupIds.Contains(g.Id))
            .Select(g => new { g.Id, g.Name, Specialty = g.Specialty!.Name });
        var groups = sync ? query.ToList() : await query.ToListAsync(ct);
        var map = groups.ToDictionary(g => g.Id);

        foreach (var s in changed)
        {
            map.TryGetValue(s.GroupId, out var g);
            s.SearchIndex = Student.BuildSearchIndex(s.FirstName, s.LastName, g?.Specialty, g?.Name);
        }
    }

    /// <summary>Топ немесе мамандық атауы өзгергенде сол топтардағы студенттердің іздеу индексін жаңартады.</summary>
    public async Task RebuildSearchIndexAsync(IEnumerable<int> groupIds, CancellationToken ct = default)
    {
        var ids = groupIds.Distinct().ToList();
        var students = await Students.Where(s => ids.Contains(s.GroupId)).ToListAsync(ct);
        foreach (var s in students)
            Entry(s).State = EntityState.Modified; // UpdateSearchIndexAsync қайта есептейді
        await SaveChangesAsync(ct);
    }
}
