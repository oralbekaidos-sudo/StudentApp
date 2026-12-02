using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Diagnostics;
using StudentApp.Models;

namespace StudentApp.Data;

/// <summary>
/// Маңызды кестелердегі әр өзгерісті (кім, қашан, қай өріс, ескі → жаңа мән) AuditLogs кестесіне жазады.
/// Scoped: бір сұраныстың DbContext-іне бір данасы.
/// </summary>
public class AuditInterceptor : SaveChangesInterceptor
{
    private static readonly HashSet<Type> Audited = new()
    {
        typeof(Student), typeof(Grade), typeof(AttendanceRecord), typeof(Teacher), typeof(TeachingAssignment),
        typeof(ScheduleEntry), typeof(StudyGroup), typeof(Specialty), typeof(Faculty), typeof(Subject), typeof(Announcement)
    };

    // Журналда мағынасы жоқ, тек техникалық өрістер
    private static readonly HashSet<string> Ignored = new() { nameof(Student.SearchIndex), nameof(Grade.UpdatedAtUtc) };

    private readonly IHttpContextAccessor _http;
    private List<(EntityEntry Entry, AuditLog Log)> _pending = new();

    public AuditInterceptor(IHttpContextAccessor http) => _http = http;

    public override InterceptionResult<int> SavingChanges(DbContextEventData eventData, InterceptionResult<int> result)
    {
        Capture(eventData.Context);
        return result;
    }

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData eventData,
        InterceptionResult<int> result, CancellationToken cancellationToken = default)
    {
        Capture(eventData.Context);
        return ValueTask.FromResult(result);
    }

    public override int SavedChanges(SaveChangesCompletedEventData eventData, int result)
    {
        var ctx = eventData.Context;
        if (ctx is not null && Flush(ctx)) ctx.SaveChanges();
        return result;
    }

    public override async ValueTask<int> SavedChangesAsync(SaveChangesCompletedEventData eventData, int result,
        CancellationToken cancellationToken = default)
    {
        var ctx = eventData.Context;
        if (ctx is not null && Flush(ctx)) await ctx.SaveChangesAsync(cancellationToken);
        return result;
    }

    public override void SaveChangesFailed(DbContextErrorEventData eventData) => _pending.Clear();

    public override Task SaveChangesFailedAsync(DbContextErrorEventData eventData, CancellationToken cancellationToken = default)
    {
        _pending.Clear();
        return Task.CompletedTask;
    }

    private void Capture(DbContext? ctx)
    {
        if (ctx is null) return;
        var user = _http.HttpContext?.User?.Identity?.Name ?? "system";

        foreach (var entry in ctx.ChangeTracker.Entries())
        {
            if (!Audited.Contains(entry.Entity.GetType())) continue;
            if (entry.State is not (EntityState.Added or EntityState.Modified or EntityState.Deleted)) continue;

            var changes = new Dictionary<string, object?>();
            foreach (var p in entry.Properties)
            {
                var name = p.Metadata.Name;
                if (Ignored.Contains(name) || p.Metadata.IsPrimaryKey()) continue;
                switch (entry.State)
                {
                    case EntityState.Added:
                        if (p.CurrentValue is not null) changes[name] = p.CurrentValue;
                        break;
                    case EntityState.Deleted:
                        changes[name] = p.OriginalValue;
                        break;
                    case EntityState.Modified when p.IsModified && !Equals(p.OriginalValue, p.CurrentValue):
                        changes[name] = new { old = p.OriginalValue, @new = p.CurrentValue };
                        break;
                }
            }
            if (entry.State == EntityState.Modified && changes.Count == 0) continue;

            _pending.Add((entry, new AuditLog
            {
                UserName = user,
                Action = entry.State.ToString(),
                EntityType = entry.Entity.GetType().Name,
                Changes = JsonSerializer.Serialize(changes, new JsonSerializerOptions
                {
                    Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping // кириллица оқылатын болсын
                })
            }));
        }
    }

    /// <summary>Сақтаудан кейін: жаңа жазбалардың Id-і белгілі болды — журналды толтырып, қосамыз.</summary>
    private bool Flush(DbContext ctx)
    {
        if (_pending.Count == 0) return false;
        var batch = _pending;
        _pending = new(); // ішкі SaveChanges қайта шақырғанда қайталанбауы үшін
        foreach (var (entry, log) in batch)
        {
            var key = entry.Metadata.FindPrimaryKey();
            log.EntityId = key is null ? "" : string.Join(",", key.Properties.Select(p => entry.Property(p.Name).CurrentValue));
            ctx.Set<AuditLog>().Add(log);
        }
        return true;
    }
}
