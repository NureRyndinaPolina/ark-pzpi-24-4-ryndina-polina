using DiveGuardLogistics.Server.Data;
using DiveGuardLogistics.Server.Models;
using DiveGuardLogistics.Server.Services;
using Microsoft.AspNetCore.Mvc;

namespace DiveGuardLogistics.Server.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class BusinessLogicController : ControllerBase
    {
        private readonly BusinessLogicService _logicService;
        private readonly DiveGuardDbContext _context;

        public BusinessLogicController(BusinessLogicService logicService, DiveGuardDbContext context)
        {
            _logicService = logicService;
            _context = context;
        }

        
        [HttpPost("recalculate-resource/{itemId}")]
        public async Task<IActionResult> RecalculateResource(int itemId)
        {
            var result = await _logicService.CalculateEquipmentResourceAsync(itemId);
            if (result == null)
                return NotFound(new { message = "Одиницю спорядження або її технічний паспорт не знайдено." });

            _context.AuditLogs.Add(new AuditLog
            {
                Action = "RECALCULATE_RESOURCE",
                Details = $"Виконано перерахунок індексу деградації для спорядження ID={itemId}"
            });
            await _context.SaveChangesAsync();

            return Ok(result);
        }

       
        [HttpGet("climate-analytics")]
        public async Task<IActionResult> GetClimateAnalytics([FromQuery] string? rackCode)
        {
            var analytics = await _logicService.GetClimateAnalyticsAsync(rackCode);
            return Ok(analytics);
        }

        
        [HttpPost("generate-checklist")]
        public async Task<IActionResult> GenerateChecklist([FromBody] ChecklistGenerationRequest request)
        {
            var draftJson = _logicService.GenerateChecklistDraftFromManual(request.ModelName, request.ManualText);

            _context.AuditLogs.Add(new AuditLog
            {
                Action = "GENERATE_CHECKLIST_DRAFT",
                Details = $"Згенеровано чернетку сервісного чекліста для моделі «{request.ModelName}»"
            });
            await _context.SaveChangesAsync();

            return Ok(new
            {
                message = "Чернетку сервісного чекліста сформовано. Потрібне затвердження сервісним інженером.",
                checklistDraftJson = draftJson
            });
        }

        
        [HttpGet("convert-units")]
        public IActionResult ConvertUnits([FromQuery] double value, [FromQuery] string type)
        {
            return Ok(_logicService.ConvertUnits(value, type));
        }
    }

    public class ChecklistGenerationRequest
    {
        public string ModelName { get; set; } = string.Empty;
        public string ManualText { get; set; } = string.Empty;
    }
}
