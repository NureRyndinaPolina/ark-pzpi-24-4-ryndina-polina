using System.Text;
using System.Text.Json;
using DiveGuardLogistics.Server.Data;
using DiveGuardLogistics.Server.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace DiveGuardLogistics.Server.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class AdminController : ControllerBase
    {
        private readonly DiveGuardDbContext _context;

        public AdminController(DiveGuardDbContext context)
        {
            _context = context;
        }

      
        [HttpPut("users/{userId}/role")]
        public async Task<IActionResult> UpdateUserRoleAndStatus(int userId, [FromQuery] string newRole, [FromQuery] bool isActive = true)
        {
            var allowedRoles = new[] { "Admin", "Engineer", "Storekeeper" };
            if (!allowedRoles.Contains(newRole))
                return BadRequest(new { message = "Неприпустима роль. Дозволені: Admin, Engineer, Storekeeper." });

            var user = await _context.Users.FindAsync(userId);
            if (user == null)
                return NotFound(new { message = "Користувача не знайдено." });

            string oldRole = user.Role;
            user.Role = newRole;
            user.IsActive = isActive;

            _context.AuditLogs.Add(new AuditLog
            {
                UserId = userId,
                Action = "UPDATE_USER_ACCESS",
                Details = $"Змінено роль користувача {user.Email}: {oldRole} -> {newRole}, Active={isActive}"
            });

            await _context.SaveChangesAsync();
            return Ok(new { message = "Права доступу користувача оновлено.", user });
        }


        [HttpGet("audit-logs")]
        public async Task<ActionResult<IEnumerable<AuditLog>>> GetAuditLogs([FromQuery] int limit = 50)
        {
            return await _context.AuditLogs
                .OrderByDescending(l => l.TimestampUtc)
                .Take(limit)
                .ToListAsync();
        }

       
        [HttpGet("settings")]
        public async Task<ActionResult<IEnumerable<SystemSetting>>> GetSystemSettings()
        {
            return await _context.SystemSettings.ToListAsync();
        }

        [HttpPost("settings")]
        public async Task<IActionResult> UpsertSystemSetting([FromBody] SystemSetting setting)
        {
            var existing = await _context.SystemSettings.FirstOrDefaultAsync(s => s.Key == setting.Key);
            if (existing == null)
            {
                _context.SystemSettings.Add(setting);
            }
            else
            {
                existing.Value = setting.Value;
                existing.Description = setting.Description;
            }

            _context.AuditLogs.Add(new AuditLog
            {
                Action = "UPDATE_SYSTEM_SETTING",
                Details = $"Оновлено системний параметр «{setting.Key}» = «{setting.Value}»"
            });

            await _context.SaveChangesAsync();
            return Ok(new { message = "Системний параметр збережено.", setting });
        }

       
        [HttpGet("export-data")]
        public async Task<IActionResult> ExportSystemData()
        {
            var exportPayload = new
            {
                ExportedAtUtc = DateTime.UtcNow,
                UsersCount = await _context.Users.CountAsync(),
                Passports = await _context.EquipmentPassports.ToListAsync(),
                Items = await _context.EquipmentItems.ToListAsync(),
                MaintenanceRecords = await _context.MaintenanceRecords.ToListAsync(),
                IssueActs = await _context.IssueActs.ToListAsync(),
                Settings = await _context.SystemSettings.ToListAsync()
            };

            _context.AuditLogs.Add(new AuditLog
            {
                Action = "EXPORT_SYSTEM_DATA",
                Details = "Виконано повний експорт даних системи у формат JSON"
            });
            await _context.SaveChangesAsync();

            var jsonOptions = new JsonSerializerOptions
            {
                WriteIndented = true,
                ReferenceHandler = System.Text.Json.Serialization.ReferenceHandler.IgnoreCycles
            };

            var jsonBytes = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(exportPayload, jsonOptions));

            return File(jsonBytes, "application/json", $"diveguard_backup_{DateTime.UtcNow:yyyyMMdd_HHmm}.json");
        }

        
        [HttpPost("backup-database")]
        public async Task<IActionResult> CreateDatabaseBackup()
        {
            string backupFolder = Path.Combine(Directory.GetCurrentDirectory(), "Backups");
            Directory.CreateDirectory(backupFolder);

            string fileName = $"DiveGuardLogisticsDb_{DateTime.UtcNow:yyyyMMdd_HHmmss}.bak";
            string fullPath = Path.Combine(backupFolder, fileName);

            string sql = $"BACKUP DATABASE [DiveGuardLogisticsDb] TO DISK = '{fullPath}' WITH INIT";
            await _context.Database.ExecuteSqlRawAsync(sql);

            _context.AuditLogs.Add(new AuditLog
            {
                Action = "DATABASE_BACKUP",
                Details = $"Створено резервну копію БД: {fileName}"
            });
            await _context.SaveChangesAsync();

            return Ok(new { message = "Резервну копію бази даних успішно створено.", backupFile = fileName });
        }
    }
}
