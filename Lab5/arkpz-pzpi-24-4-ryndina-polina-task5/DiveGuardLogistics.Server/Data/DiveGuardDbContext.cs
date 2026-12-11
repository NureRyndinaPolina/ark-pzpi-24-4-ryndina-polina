using DiveGuardLogistics.Server.Models;
using Microsoft.EntityFrameworkCore;

namespace DiveGuardLogistics.Server.Data
{
    public class DiveGuardDbContext : DbContext
    {
        public DiveGuardDbContext(DbContextOptions<DiveGuardDbContext> options) : base(options)
        {
        }

        public DbSet<User> Users => Set<User>();
        public DbSet<EquipmentPassport> EquipmentPassports => Set<EquipmentPassport>();
        public DbSet<EquipmentItem> EquipmentItems => Set<EquipmentItem>();
        public DbSet<EquipmentKit> EquipmentKits => Set<EquipmentKit>();
        public DbSet<KitItem> KitItems => Set<KitItem>();
        public DbSet<MaintenanceRecord> MaintenanceRecords => Set<MaintenanceRecord>();
        public DbSet<IssueAct> IssueActs => Set<IssueAct>();
        public DbSet<TelemetryLog> TelemetryLogs => Set<TelemetryLog>();
        public DbSet<AuditLog> AuditLogs => Set<AuditLog>();
        public DbSet<SystemSetting> SystemSettings => Set<SystemSetting>();

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            modelBuilder.Entity<User>()
                .HasIndex(u => u.Email)
                .IsUnique();

            modelBuilder.Entity<EquipmentItem>()
                .HasIndex(e => e.SerialNumber)
                .IsUnique();

            modelBuilder.Entity<EquipmentItem>()
                .HasIndex(e => e.NfcTagUid)
                .IsUnique();

            
            modelBuilder.Entity<MaintenanceRecord>()
                .HasOne(m => m.Engineer)
                .WithMany(u => u.MaintenanceRecords)
                .HasForeignKey(m => m.EngineerId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<IssueAct>()
                .HasOne(a => a.Storekeeper)
                .WithMany(u => u.IssueActs)
                .HasForeignKey(a => a.StorekeeperId)
                .OnDelete(DeleteBehavior.Restrict);
        }
    }
}
