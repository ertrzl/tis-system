using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Tis.Application.Interfaces.Services;
using Tis.Persistence.Contexts;

namespace Tis.Tests.Helpers;

// Hər test üçün təzə, yaddaşda yaşayan SQLite bazası. Eyni bağlantı üzərində bir neçə "sorğu konteksti" yaratmaq olur:
// hər biri fərqli istifadəçi (universitet) kimi görünür, beləliklə universitet süzgəci real şəkildə sınanır.
public sealed class TestDatabase : IDisposable
{
    private readonly SqliteConnection _connection = new("DataSource=:memory:");
    private readonly DbContextOptions<TisDbContext> _options;

    public TestDatabase()
    {
        _connection.Open();
        _options = new DbContextOptionsBuilder<TisDbContext>().UseSqlite(_connection).Options;

        using var setup = Create(new FakeCurrentUser());
        setup.Database.EnsureCreated();
    }

    public TisDbContext Create(ICurrentUser user) => new(_options, user);

    // Heç kim daxil olmayıb (TenantId = 0): hazırlıq işləri üçün. Süzgəc bütün qeydləri gizlədir, ona görə
    // yazarkən TenantId açıq verilir, oxuyarkən IgnoreQueryFilters işlədilir.
    public TisDbContext CreateAnonymous() => Create(new FakeCurrentUser());

    public void Dispose() => _connection.Dispose();
}
