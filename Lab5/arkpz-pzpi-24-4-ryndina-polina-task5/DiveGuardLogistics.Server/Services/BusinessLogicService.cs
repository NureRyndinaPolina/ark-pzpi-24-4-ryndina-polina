using System.Text.Json;
using DiveGuardLogistics.Server.Data;
using DiveGuardLogistics.Server.Models;
using Microsoft.EntityFrameworkCore;

namespace DiveGuardLogistics.Server.Services
{
    public class BusinessLogicService
    {
        private readonly DiveGuardDbContext _context;

        public BusinessLogicService(DiveGuardDbContext context)
        {
            _context = context;
        }

        public async Task<object?> CalculateEquipmentResourceAsync(int equipmentItemId)
        {
            var item = await _context.EquipmentItems
                .Include(i => i.Passport)
                .FirstOrDefaultAsync(i => i.Id == equipmentItemId);

            if (item == null || item.Passport == null) return null;

            
            var recentAlertsCount = await _context.TelemetryLogs
                .CountAsync(t => t.IsAlertTriggered && t.RecordedAtUtc >= DateTime.UtcNow.AddDays(-30));

            double cycleWearPercent = (double)item.CurrentDiveCycles / item.Passport.MaxDiveCycles * 100.0;
            double totalDays = item.Passport.MaintenanceIntervalDays;
            double daysPassed = (DateTime.UtcNow - item.LastMaintenanceDateUtc).TotalDays;
            double timeWearPercent = Math.Max(0, (daysPassed / totalDays) * 100.0);

          
            double climatePenalty = recentAlertsCount * 1.5;

           
            double calculatedDegradation = Math.Min(100.0,
                Math.Round(cycleWearPercent * 0.50 + timeWearPercent * 0.35 + climatePenalty, 2));

            item.DegradationIndex = calculatedDegradation;

           
            int remainingCycles = Math.Max(0,
                (int)Math.Round(item.Passport.MaxDiveCycles * (1.0 - calculatedDegradation / 100.0)));

            if (calculatedDegradation >= 95.0 || item.NextMaintenanceDateUtc < DateTime.UtcNow)
            {
                item.Status = "Blocked";
            }

            await _context.SaveChangesAsync();

            return new
            {
                item.Id,
                item.SerialNumber,
                Model = item.Passport.ModelName,
                item.Status,
                CycleWearPercent = Math.Round(cycleWearPercent, 2),
                TimeWearPercent = Math.Round(timeWearPercent, 2),
                ClimateAlertsLast30Days = recentAlertsCount,
                DegradationIndex = calculatedDegradation,
                EstimatedRemainingDiveCycles = remainingCycles
            };
        }

       
        public async Task<object> GetClimateAnalyticsAsync(string? rackCode = null)
        {
            var query = _context.TelemetryLogs.AsQueryable();
            if (!string.IsNullOrWhiteSpace(rackCode))
            {
                query = query.Where(t => t.RackCode == rackCode);
            }

            var logs = await query.ToListAsync();
            if (!logs.Any())
            {
                return new { message = "Дані телеметрії за вказаним фільтром відсутні." };
            }

            int totalCount = logs.Count;
            int alertCount = logs.Count(l => l.IsAlertTriggered);

            return new
            {
                RackCode = rackCode ?? "Усі стелажі",
                TotalMeasurements = totalCount,
                AlertMeasurements = alertCount,
                ViolationRatePercent = Math.Round((double)alertCount / totalCount * 100.0, 2),
                TemperatureC = new
                {
                    Min = Math.Round(logs.Min(l => l.TemperatureC), 2),
                    Max = Math.Round(logs.Max(l => l.TemperatureC), 2),
                    Avg = Math.Round(logs.Average(l => l.TemperatureC), 2)
                },
                HumidityPercent = new
                {
                    Min = Math.Round(logs.Min(l => l.HumidityPercent), 2),
                    Max = Math.Round(logs.Max(l => l.HumidityPercent), 2),
                    Avg = Math.Round(logs.Average(l => l.HumidityPercent), 2)
                }
            };
        }

        
        public string GenerateChecklistDraftFromManual(string modelName, string manualExcerpt)
        {
            var steps = new List<object>
            {
                new { step = 1, title = "Візуальний огляд корпусу та шлангів на наявність мікротріщин", required = true },
                new { step = 2, title = "Перевірка цілісності еластомерних ущільнювачів (O-ring)", required = true }
            };

            string lowerText = manualExcerpt.ToLowerInvariant();
            if (lowerText.Contains("тиск") || lowerText.Contains("pressure") || lowerText.Contains("бар"))
            {
                steps.Add(new { step = steps.Count + 1, title = "Контрольний замір проміжного та робочого тиску редуктора", required = true });
            }
            if (lowerText.Contains("мембран") || lowerText.Contains("diaphragm") || lowerText.Contains("клапан"))
            {
                steps.Add(new { step = steps.Count + 1, title = "Тестування герметичності клапана видиху та еластичності мембрани", required = true });
            }
            if (lowerText.Contains("акумулятор") || lowerText.Contains("battery") || lowerText.Contains("компресор"))
            {
                steps.Add(new { step = steps.Count + 1, title = "Діагностика ємності акумуляторного модуля та пускового струму", required = true });
            }

            var draft = new
            {
                status = "Draft",
                model = modelName,
                generatedAtUtc = DateTime.UtcNow,
                requiresEngineerApproval = true,
                checklistItems = steps
            };

            return JsonSerializer.Serialize(draft, new JsonSerializerOptions { WriteIndented = true });
        }

        
        public object ConvertUnits(double value, string unitType)
        {
            return unitType.ToLowerInvariant() switch
            {
                "bar_to_psi" => new { input = $"{value} bar", output = $"{Math.Round(value * 14.5038, 2)} PSI" },
                "psi_to_bar" => new { input = $"{value} PSI", output = $"{Math.Round(value / 14.5038, 2)} bar" },
                "c_to_f" => new { input = $"{value} °C", output = $"{Math.Round(value * 9.0 / 5.0 + 32.0, 2)} °F" },
                "f_to_c" => new { input = $"{value} °F", output = $"{Math.Round((value - 32.0) * 5.0 / 9.0, 2)} °C" },
                "m_to_ft" => new { input = $"{value} m", output = $"{Math.Round(value * 3.28084, 2)} ft" },
                "ft_to_m" => new { input = $"{value} ft", output = $"{Math.Round(value / 3.28084, 2)} m" },
                _ => new { error = "Непідтримуваний тип конвертації. Доступні: bar_to_psi, psi_to_bar, c_to_f, f_to_c, m_to_ft, ft_to_m." }
            };
        }
    }
}
