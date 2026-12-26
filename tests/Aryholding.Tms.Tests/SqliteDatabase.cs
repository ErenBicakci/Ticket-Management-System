using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace Aryholding.Tms.Tests;

/// <summary>
/// An in-memory SQLite database that lives as long as this object. It runs the real
/// repositories, query filters and transactions without a PostgreSQL server.
/// </summary>
public sealed class SqliteDatabase<TContext> : IDisposable where TContext : DbContext
{
    private readonly SqliteConnection _connection = new("DataSource=:memory:");

    public SqliteDatabase()
    {
        _connection.Open();
        using var context = CreateContext();
        context.Database.EnsureCreated();
    }

    public TContext CreateContext()
    {
        var options = new DbContextOptionsBuilder<TContext>().UseSqlite(_connection).Options;
        return (TContext)Activator.CreateInstance(typeof(TContext), options)!;
    }

    public void Dispose() => _connection.Dispose();
}
