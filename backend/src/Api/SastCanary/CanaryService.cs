// Test only (reusable-workflows#327): the sinks for the cross-file cases in CanaryController.cs. Do not merge.
using System.Diagnostics;
using Microsoft.EntityFrameworkCore;

namespace Api.SastCanary;

public class CanaryDbContext(DbContextOptions<CanaryDbContext> options) : DbContext(options)
{
    public DbSet<CanaryItem> Items => Set<CanaryItem>();
}

public record CanaryItem(int Id, string Name);

public class CanaryService(CanaryDbContext db)
{
    public object FindByName(string name) =>
        db.Items.FromSqlRaw("SELECT * FROM Items WHERE Name = '" + name + "'").ToList();

    public object Run(string arg) => Process.Start("sh", "-c " + arg)!.Id;
}
