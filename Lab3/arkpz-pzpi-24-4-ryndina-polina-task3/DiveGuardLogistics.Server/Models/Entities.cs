using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace DiveGuardLogistics.Server.Models
{
    public class User
    {
        public int Id { get; set; }

        [Required, MaxLength(150)]
        public string Email { get; set; } = string.Empty;

        [Required, MaxLength(256)]
        public string PasswordHash { get; set; } = string.Empty;

        [Required, MaxLength(150)]
        public string FullName { get; set; } = string.Empty;

        [Required, MaxLength(50)]
        public string Role { get; set; } = "Storekeeper"; // Admin, Engineer, Storekeeper
        public bool IsActive { get; set; } = true;

        public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;

        public ICollection<MaintenanceRecord> MaintenanceRecords { get; set; } = new List<MaintenanceRecord>();
        public ICollection<IssueAct> IssueActs { get; set; } = new List<IssueAct>();
    }

    public class EquipmentPassport
    {
        public int Id { get; set; }

        [Required, MaxLength(150)]
        public string ModelName { get; set; } = string.Empty;

        [Required, MaxLength(100)]
        public string Manufacturer { get; set; } = string.Empty;

        [Required, MaxLength(80)]
        public string Category { get; set; } = string.Empty;

        public int MaxDiveCycles { get; set; }
        public int MaintenanceIntervalDays { get; set; }
        public double MinTempC { get; set; }
        public double MaxTempC { get; set; }
        public double MinHumidityPercent { get; set; }
        public double MaxHumidityPercent { get; set; }

        public ICollection<EquipmentItem> EquipmentItems { get; set; } = new List<EquipmentItem>();
    }

    public class EquipmentItem
    {
        public int Id { get; set; }

        public int PassportId { get; set; }
        public EquipmentPassport? Passport { get; set; }

        [Required, MaxLength(100)]
        public string SerialNumber { get; set; } = string.Empty;

        [Required, MaxLength(64)]
        public string NfcTagUid { get; set; } = string.Empty;

        [Required, MaxLength(30)]
        public string Status { get; set; } = "Available"; // Available, Issued, Blocked, InService

        public int CurrentDiveCycles { get; set; }
        public double DegradationIndex { get; set; }

        public DateTime LastMaintenanceDateUtc { get; set; } = DateTime.UtcNow;
        public DateTime NextMaintenanceDateUtc { get; set; } = DateTime.UtcNow.AddDays(180);

        public ICollection<KitItem> KitItems { get; set; } = new List<KitItem>();
        public ICollection<MaintenanceRecord> MaintenanceRecords { get; set; } = new List<MaintenanceRecord>();
        public ICollection<IssueAct> IssueActs { get; set; } = new List<IssueAct>();
    }

    public class EquipmentKit
    {
        public int Id { get; set; }

        [Required, MaxLength(120)]
        public string Name { get; set; } = string.Empty;

        [MaxLength(500)]
        public string? Description { get; set; }

        public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;

        public ICollection<KitItem> KitItems { get; set; } = new List<KitItem>();
    }

    public class KitItem
    {
        public int Id { get; set; }

        public int KitId { get; set; }
        public EquipmentKit? Kit { get; set; }

        public int EquipmentItemId { get; set; }
        public EquipmentItem? EquipmentItem { get; set; }
    }

    public class MaintenanceRecord
    {
        public int Id { get; set; }

        public int EquipmentItemId { get; set; }
        public EquipmentItem? EquipmentItem { get; set; }

        public int EngineerId { get; set; }
        public User? Engineer { get; set; }

        public DateTime PerformedAtUtc { get; set; } = DateTime.UtcNow;

        [Required]
        public string ChecklistJson { get; set; } = "{}";

        public bool IsApproved { get; set; }

        [MaxLength(500)]
        public string? Notes { get; set; }
    }

    public class IssueAct
    {
        public int Id { get; set; }

        public int EquipmentItemId { get; set; }
        public EquipmentItem? EquipmentItem { get; set; }

        public int StorekeeperId { get; set; }
        public User? Storekeeper { get; set; }

        [Required, MaxLength(150)]
        public string DiverName { get; set; } = string.Empty;

        public DateTime IssuedAtUtc { get; set; } = DateTime.UtcNow;
        public DateTime? ReturnedAtUtc { get; set; }

        public bool PreTripChecklistPassed { get; set; }

        [Required, MaxLength(256)]
        public string DigitalSignatureHash { get; set; } = string.Empty;
    }

    public class TelemetryLog
    {
        public int Id { get; set; }

        [Required, MaxLength(50)]
        public string RackCode { get; set; } = string.Empty;

        public double TemperatureC { get; set; }
        public double HumidityPercent { get; set; }
        public bool IsAlertTriggered { get; set; }
        public DateTime RecordedAtUtc { get; set; } = DateTime.UtcNow;
    }
    public class AuditLog
    {
        public int Id { get; set; }
        public int? UserId { get; set; }

        [Required, MaxLength(100)]
        public string Action { get; set; } = string.Empty;

        [MaxLength(500)]
        public string Details { get; set; } = string.Empty;

        public DateTime TimestampUtc { get; set; } = DateTime.UtcNow;
    }

    public class SystemSetting
    {
        public int Id { get; set; }

        [Required, MaxLength(100)]
        public string Key { get; set; } = string.Empty;

        [Required, MaxLength(250)]
        public string Value { get; set; } = string.Empty;

        [MaxLength(300)]
        public string Description { get; set; } = string.Empty;
    }
}
