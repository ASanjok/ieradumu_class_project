using Application.Interfaces;
using class_project_ieradumi;
using Microsoft.AspNetCore.Mvc;
using shared_object_ieradumi;

namespace API.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class ScheduleController : ControllerBase
    {
        private readonly IScheduleRepository _scheduleRepository;
        private readonly IHabitScheduleRepository _habitScheduleRepository;
        private readonly IHabitRepository _habitRepository;

        public ScheduleController(
            IScheduleRepository scheduleRepository,
            IHabitScheduleRepository habitScheduleRepository,
            IHabitRepository habitRepository)
        {
            _scheduleRepository = scheduleRepository;
            _habitScheduleRepository = habitScheduleRepository;
            _habitRepository = habitRepository;
        }

        // GET: api/Schedule/user/{userId}
        [HttpGet("user/{userId}")]
        public async Task<ActionResult<SharedSchedule.FullScheduleData>> GetSchedule(string userId)
        {
            if (string.IsNullOrWhiteSpace(userId))
                return BadRequest("Не указан ID пользователя.");

            var schedule = await _scheduleRepository.GetScheduleByUserIdAsync(userId);

            if (schedule is null)
            {
                return NotFound("Расписание для пользователя не найдено.");
            }

            SharedSchedule.FullScheduleData sharedschedule = new SharedSchedule.FullScheduleData
            {
                ID = schedule.ID,
                UserID = schedule.UserID,
                Archived = schedule.Archived,
                ScheduleCreationDate = schedule.ScheduleCreationDate,
                ScheduleLastChangeDate = schedule.ScheduleLastChangeDate,
                HabitSchedules = schedule.HabitSchedules?
                    .Select(hs => new SharedHabitSchedule.FullHabitScheduleData
                    {
                        ID = hs.ID,
                        ScheduleID = hs.ScheduleID,
                        HabitID = hs.HabitID,
                        DayOfWeek = hs.DayOfWeek,
                        ScheduledTime = hs.ScheduledTime,
                        CreatedAt = hs.CreatedAt,
                        DeletedAt = hs.DeletedAt,
                        IsActive = hs.IsActive
                    })
                    .ToList() ?? new List<SharedHabitSchedule.FullHabitScheduleData>()
            };

            return Ok(sharedschedule);
        }

        // POST: api/Schedule
        [HttpPost]
        public async Task<ActionResult<SharedSchedule.FullScheduleData>> CreateSchedule([FromBody] SharedSchedule.FullScheduleData request)
        {
            System.Diagnostics.Debug.WriteLine("api/schedule controller 1");
            if (request is null)
                return BadRequest("Тело запроса не может быть пустым.");
            System.Diagnostics.Debug.WriteLine("api/schedule controller 2");

            if (string.IsNullOrWhiteSpace(request.UserID))
                return BadRequest("Не указан ID пользователя (UserID).");
            System.Diagnostics.Debug.WriteLine("api/schedule controller 3");

            var schedule = new Schedule
            {
                ID = string.IsNullOrWhiteSpace(request.ID)
                    ? "schedule_ID_" + Guid.NewGuid().ToString("N")[..8]
                    : request.ID,
                UserID = request.UserID,
                Archived = request.Archived,
                ScheduleCreationDate = DateTime.Now,
                ScheduleLastChangeDate = DateTime.Now,
                HabitSchedules = null
            };
            System.Diagnostics.Debug.WriteLine("api/schedule controller 4");

            bool created = await _scheduleRepository.SetScheduleAsync(schedule);
            System.Diagnostics.Debug.WriteLine("api/schedule controller 5");
            if (!created)
            {
                System.Diagnostics.Debug.WriteLine("api/schedule controller 6");
                return Conflict("Не удалось создать расписание.");
            }
            System.Diagnostics.Debug.WriteLine("api/schedule controller 7");
            SharedSchedule.FullScheduleData sharedschedule = new SharedSchedule.FullScheduleData
            {
                ID = schedule.ID,
                UserID = schedule.UserID,
                Archived = schedule.Archived,
                ScheduleCreationDate = schedule.ScheduleCreationDate,
                ScheduleLastChangeDate = schedule.ScheduleLastChangeDate,
            };
            System.Diagnostics.Debug.WriteLine("api/schedule controller 8");

            return Ok(sharedschedule);
        }

        // POST: api/Schedule/{scheduleId}/items
        [HttpPost("{scheduleId}/items")]
        public async Task<ActionResult<List<SharedHabitSchedule.FullHabitScheduleData>>> AddHabitScheduleItems(
    string scheduleId,
    [FromBody] List<SharedHabitSchedule.FullHabitScheduleData> request)
        {
            System.Diagnostics.Debug.WriteLine("api/Schedule/{scheduleId}/items 1");
            if (string.IsNullOrWhiteSpace(scheduleId))
                return BadRequest("Не указан ID расписания.");
            System.Diagnostics.Debug.WriteLine("api/Schedule/{scheduleId}/items 2");

            if (request is null || request.Count == 0)
                return BadRequest("Список привычек для расписания не может быть пустым.");
            System.Diagnostics.Debug.WriteLine("api/Schedule/{scheduleId}/items 3");

            var schedule = await _scheduleRepository.GetScheduleByScheduleIdAsync(scheduleId);
            System.Diagnostics.Debug.WriteLine("api/Schedule/{scheduleId}/items 4");
            if (schedule is null)
                return NotFound("Расписание с таким ID не найдено.");
            System.Diagnostics.Debug.WriteLine("api/Schedule/{scheduleId}/items 5");

            var existingIds = schedule.HabitSchedules?.Select(hs => hs.ID).ToHashSet() ?? new HashSet<string>();
            var createdItems = new List<SharedHabitSchedule.FullHabitScheduleData>();

            foreach (var reqItem in request)
            {
                if (reqItem is null || string.IsNullOrWhiteSpace(reqItem.HabitID))
                    return BadRequest("Не указан ID привычки (HabitID).");

                if (string.IsNullOrWhiteSpace(reqItem.DayOfWeek))
                    return BadRequest("Не указан день недели (DayOfWeek).");

                var habit = await _habitRepository.GetHabitAsync(reqItem.HabitID);
                if (habit is null)
                    return NotFound($"Привычка с ID '{reqItem.HabitID}' не найдена.");

                // Если передан ID, который уже есть в расписании — пропускаем, чтобы не упасть на трекинге EF Core
                if (!string.IsNullOrWhiteSpace(reqItem.ID) && existingIds.Contains(reqItem.ID))
                    continue;

                var newId = string.IsNullOrWhiteSpace(reqItem.ID)
                    ? "item_ID_" + Guid.NewGuid().ToString("N")[..8]
                    : reqItem.ID;

                var item = new HabitSchedule
                {
                    ID = newId,
                    ScheduleID = scheduleId,
                    HabitID = reqItem.HabitID,
                    DayOfWeek = reqItem.DayOfWeek,
                    ScheduledTime = reqItem.ScheduledTime,
                    CreatedAt = DateTime.Now,
                    DeletedAt = null
                };

                bool added = await _habitScheduleRepository.SetHabitScheduleAsync(item);
                if (!added)
                {
                    return BadRequest("Не удалось добавить элемент в расписание.");
                }

                existingIds.Add(item.ID);
                createdItems.Add(new SharedHabitSchedule.FullHabitScheduleData
                {
                    ID = item.ID,
                    ScheduleID = item.ScheduleID,
                    HabitID = item.HabitID,
                    DayOfWeek = item.DayOfWeek,
                    ScheduledTime = item.ScheduledTime,
                    CreatedAt = item.CreatedAt,
                    DeletedAt = item.DeletedAt,
                    IsActive = item.IsActive
                });
            }

            System.Diagnostics.Debug.WriteLine("api/Schedule/{scheduleId}/items 10");
            schedule.ScheduleLastChangeDate = DateTime.Now;
            await _scheduleRepository.UpdateScheduleAsync(schedule);
            System.Diagnostics.Debug.WriteLine("api/Schedule/{scheduleId}/items 13");

            return Ok(createdItems);
        }

        // DELETE: api/Schedule/items/{habitScheduleId}
        [HttpDelete("items/{habitScheduleId}")]
        public async Task<ActionResult> SoftDeleteHabitScheduleItem(string habitScheduleId)
        {
            if (string.IsNullOrWhiteSpace(habitScheduleId))
                return BadRequest("Не указан ID элемента расписания.");

            bool deleted = await _habitScheduleRepository.SoftDeleteHabitScheduleAsync(habitScheduleId);
            if (!deleted)
            {
                return NotFound("Элемент расписания с таким ID не найден.");
            }

            return NoContent();
        }
    }
}