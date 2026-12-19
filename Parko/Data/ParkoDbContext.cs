using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Parko.Models;

namespace Parko.Data
{
    public class ParkoDbContext : IdentityDbContext<ApplicationUser>
    {
        public ParkoDbContext(DbContextOptions<ParkoDbContext> options) : base(options) { }
        
        public DbSet<Client> Clients => Set<Client>();
        public DbSet<VipCarRecord> VipCarRecords => Set<VipCarRecord>();
        public DbSet<VipPoint> VipPoints => Set<VipPoint>();
        public DbSet<ParkingSpace> ParkingSpaces => Set<ParkingSpace>();
        public DbSet<Car> Cars => Set<Car>();
        public DbSet<CashRegisterShift> CashRegisterShifts => Set<CashRegisterShift>();
        public DbSet<CashRegisterPayment> CashRegisterPayments => Set<CashRegisterPayment>();

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            var utcDateTimeConverter = new ValueConverter<DateTime, DateTime>(
                value => value.Kind == DateTimeKind.Local
                    ? value.ToUniversalTime()
                    : DateTime.SpecifyKind(value, DateTimeKind.Utc),
                value => DateTime.SpecifyKind(value, DateTimeKind.Utc));

            foreach (var entityType in new[] { typeof(Car), typeof(CashRegisterShift), typeof(CashRegisterPayment) })
            {
                foreach (var property in modelBuilder.Entity(entityType).Metadata.GetProperties()
                    .Where(property => (Nullable.GetUnderlyingType(property.ClrType) ?? property.ClrType) == typeof(DateTime)))
                {
                    property.SetValueConverter(utcDateTimeConverter);
                }
            }
            
            
            for (var spaceId = 1; spaceId <= 100; spaceId++)
            {
                modelBuilder.Entity<ParkingSpace>().HasData(new ParkingSpace { Id = spaceId });
            }
            
           
            modelBuilder.Entity<Client>().HasOne(c => c.VipPoint).WithOne().HasForeignKey<VipPoint>(p => p.ClientId);
            modelBuilder.Entity<VipCarRecord>().HasIndex(v => v.Vehicle).IsUnique();
            modelBuilder.Entity<Car>().Property(c => c.Price).HasColumnType("decimal(8,2)");
            modelBuilder.Entity<CashRegisterShift>().Property(shift => shift.Total).HasColumnType("decimal(12,2)");
            modelBuilder.Entity<CashRegisterPayment>().Property(payment => payment.Amount).HasColumnType("decimal(8,2)");
            modelBuilder.Entity<VipPoint>().Property(point => point.Plan)
                .HasDefaultValue(VipSubscriptionPlan.Vip40)
                .HasSentinel(VipSubscriptionPlan.Vip40);
            modelBuilder.Entity<CashRegisterPayment>().Property(payment => payment.Vehicle).HasMaxLength(12);
            modelBuilder.Entity<CashRegisterPayment>().Property(payment => payment.Model).HasMaxLength(100);
            modelBuilder.Entity<CashRegisterPayment>().Property(payment => payment.UserName).HasMaxLength(256);
            modelBuilder.Entity<CashRegisterPayment>().Property(payment => payment.PaymentMethod)
                .HasMaxLength(16)
                .HasDefaultValue("CASH");
            modelBuilder.Entity<Car>().Property(car => car.PaymentRequestMethod).HasMaxLength(8);
             modelBuilder.Entity<Car>().Property(car => car.PaymentConfirmedAt).HasColumnName("PaymentCompletedAt");
            modelBuilder.Entity<CashRegisterPayment>()
                .HasOne(payment => payment.CashRegisterShift)
                .WithMany(shift => shift.Payments)
                .HasForeignKey(payment => payment.CashRegisterShiftId)
                .OnDelete(DeleteBehavior.Restrict);
            modelBuilder.Entity<CashRegisterPayment>()
                .HasIndex(payment => new { payment.CashRegisterShiftId, payment.PaidAt });
            modelBuilder.Entity<CashRegisterShift>()
                .HasIndex(shift => shift.ClosedAt)
                .IsUnique()
                .HasFilter("[ClosedAt] IS NULL");
            modelBuilder.Entity<CashRegisterShift>().HasData(new CashRegisterShift
            {
                Id = 1,
                StartedAt = new DateTime(2026, 11, 22)
            });
            modelBuilder.Entity<ParkingSpace>()
                .ToTable(table => table.HasCheckConstraint(
                    "CK_ParkingSpaces_Id_Range", "[Id] >= 1 AND [Id] <= 100"));
            modelBuilder.Entity<VipPoint>()
                .ToTable(table =>
                {
                    table.HasCheckConstraint(
                        "CK_VipPoints_Points_Range", "[Points] >= 0 AND [Points] <= 80");
                    table.HasCheckConstraint(
                        "CK_VipPoints_AddedPoints_NonNegative", "[AddedPoints] >= 0");
                    table.HasCheckConstraint(
                        "CK_VipPoints_Plan_Allowed", "[Plan] IN (40, 60, 80)");
                });
            modelBuilder.Entity<VipCarRecord>()
                .ToTable(table => table.HasCheckConstraint(
                    "CK_VipCarRecords_Year_Range", "[Year] >= 1950 AND [Year] <= 2100"));
            modelBuilder.Entity<Client>()
                .ToTable(table =>
                {
                    table.HasCheckConstraint(
                        "CK_Clients_Phone_Length",
                        "DATALENGTH([Phone]) >= 2 AND DATALENGTH([Phone]) <= 32");
                    table.HasCheckConstraint(
                        "CK_Clients_Email_Length",
                        "DATALENGTH([Email]) >= 2 AND DATALENGTH([Email]) <= 508");
                });
            modelBuilder.Entity<Car>()
                .ToTable(table =>
                {
                    table.HasCheckConstraint(
                        "CK_Cars_Vehicle_Length",
                        "DATALENGTH([Vehicle]) >= 8 AND DATALENGTH([Vehicle]) <= 24");
                    table.HasCheckConstraint(
                        "CK_Cars_Model_Length",
                        "DATALENGTH([Model]) >= 2 AND DATALENGTH([Model]) <= 100");
                    table.HasCheckConstraint(
                        "CK_Cars_Price_NonNegative",
                        "[Price] IS NULL OR [Price] >= 0");
                });
            modelBuilder.Entity<VipCarRecord>()
                .ToTable(table => table.HasCheckConstraint(
                    "CK_VipCarRecords_Vehicle_Length",
                    "DATALENGTH([Vehicle]) >= 8 AND DATALENGTH([Vehicle]) <= 24"));
            
            modelBuilder.Entity<Car>().HasOne(c => c.Owner).WithMany()
                .HasForeignKey(c => c.OwnerUserId)
                .OnDelete(DeleteBehavior.SetNull);
            
            
            modelBuilder.Entity<Car>().HasIndex(c => c.Vehicle).IsUnique().HasFilter("[ReleaseTime] IS NULL");
            modelBuilder.Entity<Car>().HasIndex(c => c.ParkingSpaceId).IsUnique().HasFilter("[ReleaseTime] IS NULL");
        }
    }
}
