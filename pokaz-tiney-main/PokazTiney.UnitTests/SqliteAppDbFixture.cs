using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using PokazTiney.Api.Data;

namespace PokazTiney.UnitTests;

internal sealed class SqliteAppDbFixture : IAsyncDisposable
{
    private readonly SqliteConnection _connection;

    private SqliteAppDbFixture(SqliteConnection connection, AppDbContext db)
    {
        _connection = connection;
        Db = db;
    }

    public AppDbContext Db { get; }

    public static async Task<SqliteAppDbFixture> CreateAsync()
    {
        var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<AppDbContext>().UseSqlite(connection).Options;
        var db = new AppDbContext(options);
        await db.Database.EnsureCreatedAsync();
        return new SqliteAppDbFixture(connection, db);
    }

    public async ValueTask DisposeAsync()
    {
        await Db.DisposeAsync();
        await _connection.DisposeAsync();
    }
}
