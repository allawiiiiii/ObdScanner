using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace ObdScanner.Api.Data;

public class ObdDbContext(DbContextOptions<ObdDbContext> options) : DbContext(options)
{
    public DbSet<Vehicle> Vehicles => Set<Vehicle>();
    public DbSet<Session> Sessions => Set<Session>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Vehicle>()
            .HasIndex(vehicle => vehicle.RegistrationNumber)
            .IsUnique();

        // Session.Id is the primary key by convention. That is the unique key
        // that stops the same session from being saved twice.
        modelBuilder.Entity<Session>()
            .HasOne<Vehicle>()
            .WithMany()
            .HasForeignKey(session => session.VehicleId);

        modelBuilder.Entity<Measurement>()
            .ToTable("Measurements")
            .HasKey(measurement => new { measurement.SessionId, measurement.SequenceNumber });
    }

    /// <summary>True if saving failed because a row with the same unique key already exists.</summary>
    public static bool IsDuplicate(DbUpdateException exception) =>
        exception.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation };
}
