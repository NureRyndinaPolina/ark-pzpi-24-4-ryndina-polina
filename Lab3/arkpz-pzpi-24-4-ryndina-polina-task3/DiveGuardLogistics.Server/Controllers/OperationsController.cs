using DiveGuardLogistics.Server.Data;
using DiveGuardLogistics.Server.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace DiveGuardLogistics.Server.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class OperationsController : ControllerBase
    {
        private readonly DiveGuardDbContext _context;

        public OperationsController(DiveGuardDbContext context)
        {
            _context = context;
        }

        // Оформлення акту видачі спорядження з алгоритмічною перевіркою придатності
        [HttpPost("issue")]
        public async Task<IActionResult> IssueEquipment([FromBody] IssueAct act)
        {
            var item = await _context.EquipmentItems
                .Include(i => i.Passport)
                .FirstOrDefaultAsync(i => i.Id == act.EquipmentItemId);

            if (item == null)
                return NotFound(new { message = "Одиницю спорядження не знайдено." });

            if (!act.PreTripChecklistPassed)
                return BadRequest(new { message = "Видачу заблоковано: не пройдено передвиїзний контрольний перелік." });

            if (item.NextMaintenanceDateUtc < DateTime.UtcNow ||
                (item.Passport != null && item.CurrentDiveCycles >= item.Passport.MaxDiveCycles) ||
                item.Status == "Blocked" || item.Status == "Issued")
            {
                item.Status = "Blocked";
                await _context.SaveChangesAsync();
                return BadRequest(new
                {
                    message = "БЛОКУВАННЯ ВИДАЧІ: сплив термін технічного огляду, вичерпано ресурс занурень або позиція вже видана.",
                    status = item.Status
                });
            }

            item.Status = "Issued";
            act.IssuedAtUtc = DateTime.UtcNow;
            act.ReturnedAtUtc = null;

            _context.IssueActs.Add(act);
            await _context.SaveChangesAsync();

            return Ok(new { message = "Акт видачі успішно сформовано.", actId = act.Id });
        }

        // Реєстрація повернення спорядження після виїзду
        [HttpPut("return/{actId}")]
        public async Task<IActionResult> ReturnEquipment(int actId, [FromQuery] int completedDives = 1)
        {
            var act = await _context.IssueActs
                .Include(a => a.EquipmentItem)
                .FirstOrDefaultAsync(a => a.Id == actId);

            if (act == null) return NotFound(new { message = "Акт видачі не знайдено." });
            if (act.ReturnedAtUtc != null) return BadRequest(new { message = "Спорядження за цим актом уже повернуто." });

            act.ReturnedAtUtc = DateTime.UtcNow;
            if (act.EquipmentItem != null)
            {
                act.EquipmentItem.CurrentDiveCycles += completedDives;
                act.EquipmentItem.DegradationIndex = Math.Round(act.EquipmentItem.DegradationIndex + completedDives * 0.2, 2);
                act.EquipmentItem.Status = "Available";
            }

            await _context.SaveChangesAsync();
            return Ok(new { message = "Повернення зареєстровано, лічильник циклів занурень оновлено." });
        }

        // Реєстрація технічного обслуговування та розблокування спорядження
        [HttpPost("maintenance")]
        public async Task<IActionResult> RecordMaintenance([FromBody] MaintenanceRecord record)
        {
            var item = await _context.EquipmentItems
                .Include(i => i.Passport)
                .FirstOrDefaultAsync(i => i.Id == record.EquipmentItemId);

            if (item == null) return NotFound(new { message = "Одиницю спорядження не знайдено." });

            record.PerformedAtUtc = DateTime.UtcNow;
            _context.MaintenanceRecords.Add(record);

            if (record.IsApproved)
            {
                int interval = item.Passport?.MaintenanceIntervalDays ?? 180;
                item.LastMaintenanceDateUtc = DateTime.UtcNow;
                item.NextMaintenanceDateUtc = DateTime.UtcNow.AddDays(interval);
                item.Status = "Available";
                item.DegradationIndex = Math.Max(0, Math.Round(item.DegradationIndex * 0.5, 2));
            }

            await _context.SaveChangesAsync();
            return Ok(new { message = "Запис технічного обслуговування збережено.", newStatus = item.Status });
        }

        
        [HttpPost("telemetry")]
        public async Task<IActionResult> PostTelemetry([FromBody] TelemetryLog log)
        {
            log.RecordedAtUtc = DateTime.UtcNow;
            // Перевірка виходу за допустимі межі зберігання (10..25 °C, 30..65 %)
            log.IsAlertTriggered = log.TemperatureC < 10.0 || log.TemperatureC > 25.0 ||
                                   log.HumidityPercent < 30.0 || log.HumidityPercent > 65.0;

            _context.TelemetryLogs.Add(log);

            if (log.IsAlertTriggered)
            {
                var storedItems = await _context.EquipmentItems
                    .Where(i => i.Status == "Available")
                    .ToListAsync();

                foreach (var item in storedItems)
                {
                    item.DegradationIndex = Math.Round(item.DegradationIndex + 0.15, 2);
                }
            }

            await _context.SaveChangesAsync();
            return Ok(new
            {
                message = log.IsAlertTriggered
                    ? "Зафіксовано відхилення мікроклімату! Індекс деградації спорядження перераховано."
                    : "Показники мікроклімату в межах норми.",
                log
            });
        }

        [HttpGet("telemetry")]
        public async Task<ActionResult<IEnumerable<TelemetryLog>>> GetTelemetry()
        {
            return await _context.TelemetryLogs
                .OrderByDescending(t => t.RecordedAtUtc)
                .Take(20)
                .ToListAsync();
        }
    }
}
