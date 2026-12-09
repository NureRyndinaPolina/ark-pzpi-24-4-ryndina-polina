using DiveGuardLogistics.Server.Models;

namespace DiveGuardLogistics.Server.Data
{
    public static class DbSeeder
    {
        public static void Seed(DiveGuardDbContext context)
        {
            if (context.Users.Any()) return;

            var admin = new User
            {
                Email = "admin@diveguard.ua",
                PasswordHash = "HASH_ADMIN_123",
                FullName = "Коваленко Олександр Ігорович",
                Role = "Admin"
            };
            var engineer = new User
            {
                Email = "engineer@diveguard.ua",
                PasswordHash = "HASH_ENG_123",
                FullName = "Мельник Ірина Сергіївна",
                Role = "Engineer"
            };
            var storekeeper = new User
            {
                Email = "store@diveguard.ua",
                PasswordHash = "HASH_STORE_123",
                FullName = "Бондаренко Тарас Васильович",
                Role = "Storekeeper"
            };
            context.Users.AddRange(admin, engineer, storekeeper);
            context.SaveChanges();

            var passport = new EquipmentPassport
            {
                ModelName = "Apeks XTX200 Regulator",
                Manufacturer = "Apeks Marine Equipment",
                Category = "Дихальний регулятор",
                MaxDiveCycles = 500,
                MaintenanceIntervalDays = 180,
                MinTempC = 10.0,
                MaxTempC = 25.0,
                MinHumidityPercent = 30.0,
                MaxHumidityPercent = 65.0
            };
            context.EquipmentPassports.Add(passport);
            context.SaveChanges();

            var validItem = new EquipmentItem
            {
                PassportId = passport.Id,
                SerialNumber = "APX-2026-001",
                NfcTagUid = "04A1B2C3D4E5F6",
                Status = "Available",
                CurrentDiveCycles = 42,
                DegradationIndex = 8.4,
                LastMaintenanceDateUtc = DateTime.UtcNow.AddDays(-30),
                NextMaintenanceDateUtc = DateTime.UtcNow.AddDays(150)
            };

            var expiredItem = new EquipmentItem
            {
                PassportId = passport.Id,
                SerialNumber = "APX-2025-099",
                NfcTagUid = "04FF9988776655",
                Status = "Available",
                CurrentDiveCycles = 490,
                DegradationIndex = 92.0,
                LastMaintenanceDateUtc = DateTime.UtcNow.AddDays(-200),
                NextMaintenanceDateUtc = DateTime.UtcNow.AddDays(-20) // Прострочене ТО
            };

            context.EquipmentItems.AddRange(validItem, expiredItem);
            context.SaveChanges();
        }
    }
}
