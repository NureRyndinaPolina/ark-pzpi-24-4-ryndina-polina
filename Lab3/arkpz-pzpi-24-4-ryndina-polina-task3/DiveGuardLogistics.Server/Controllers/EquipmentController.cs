using DiveGuardLogistics.Server.Data;
using DiveGuardLogistics.Server.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace DiveGuardLogistics.Server.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class EquipmentController : ControllerBase
    {
        private readonly DiveGuardDbContext _context;

        public EquipmentController(DiveGuardDbContext context)
        {
            _context = context;
        }

        [HttpGet("passports")]
        public async Task<ActionResult<IEnumerable<EquipmentPassport>>> GetPassports()
        {
            return await _context.EquipmentPassports.ToListAsync();
        }

        [HttpPost("passports")]
        public async Task<ActionResult<EquipmentPassport>> CreatePassport(EquipmentPassport passport)
        {
            _context.EquipmentPassports.Add(passport);
            await _context.SaveChangesAsync();
            return Ok(passport);
        }

        [HttpGet("items")]
        public async Task<ActionResult<IEnumerable<EquipmentItem>>> GetItems()
        {
            return await _context.EquipmentItems
                .Include(i => i.Passport)
                .ToListAsync();
        }

        [HttpPost("items")]
        public async Task<ActionResult<EquipmentItem>> CreateItem(EquipmentItem item)
        {
            _context.EquipmentItems.Add(item);
            await _context.SaveChangesAsync();
            return Ok(item);
        }

        // Перевірка статусу придатності одиниці спорядження за ідентифікатором NFC-мітки
        [HttpGet("nfc/{nfcUid}")]
        public async Task<IActionResult> CheckByNfc(string nfcUid)
        {
            var item = await _context.EquipmentItems
                .Include(i => i.Passport)
                .FirstOrDefaultAsync(i => i.NfcTagUid == nfcUid);

            if (item == null)
                return NotFound(new { message = "Спорядження з вказаною NFC-міткою не знайдено." });

            bool isExpired = item.NextMaintenanceDateUtc < DateTime.UtcNow;
            bool isCycleLimitExceeded = item.Passport != null && item.CurrentDiveCycles >= item.Passport.MaxDiveCycles;

            if (isExpired || isCycleLimitExceeded)
            {
                item.Status = "Blocked";
                await _context.SaveChangesAsync();
            }

            return Ok(new
            {
                item.Id,
                item.SerialNumber,
                item.NfcTagUid,
                Model = item.Passport?.ModelName,
                item.Status,
                IsReadyForDive = item.Status == "Available" && !isExpired && !isCycleLimitExceeded,
                item.CurrentDiveCycles,
                item.DegradationIndex,
                item.NextMaintenanceDateUtc
            });
        }
    }
}
