using Blazor_web_app_ieradumi.Components.Pages;
using class_project_ieradumi;
using shared_object_ieradumi;
using System.Diagnostics;

namespace Blazor_web_app_ieradumi.Services
{
    public class DataService
    {
        private readonly HttpClient _httpClient;
        public string? CurrentUserId { get; private set; }

        // Данные тестового пользователя по умолчанию
        private const string DefaultUsername = "user";
        private const string DefaultPassword = "password";

        public DataService(HttpClient httpClient)
        {
            _httpClient = httpClient;
        }

        public async Task<string> EnsureLoggedInAsync()
        {
            if (!string.IsNullOrEmpty(CurrentUserId))
                return CurrentUserId;

            HttpResponseMessage response;
            try
            {
                response = await _httpClient.PostAsJsonAsync("api/User/login", new
                {
                    username = DefaultUsername,
                    password = DefaultPassword
                });
            }
            catch (Exception ex)
            {
                // Сработает, если API вообще не запущен или нет соединения
                throw new Exception($"Не удалось подключиться к серверу API: {ex.Message}");
            }

            if (!response.IsSuccessStatusCode)
            {
                // Читаем текст ошибки, который вернул ваш контроллер (например, 401 Unauthorized или 400 BadRequest)
                var serverError = await response.Content.ReadAsStringAsync();
                throw new Exception($"Ошибка авторизации ({(int)response.StatusCode} {response.ReasonPhrase}): {serverError}");
            }

            var result = await response.Content.ReadFromJsonAsync<LoginResponseDto>();
            if (result == null || string.IsNullOrEmpty(result.Id))
            {
                throw new Exception("Сервер подтвердил вход, но не вернул ID пользователя.");
            }

            CurrentUserId = result.Id;
            return CurrentUserId;
        }

        // --- USER ---
        public async Task<User?> GetCurrentUserAsync()
        {
            var userId = await EnsureLoggedInAsync();
            return await _httpClient.GetFromJsonAsync<User>($"api/User/{userId}");
        }

        public async Task UpdateUserAsync(User user)
        {
            await _httpClient.PutAsJsonAsync($"api/User/{user.ID}", new
            {
                username = user.Username,
                email = user.Email,
                password = user.Password,
                archived = user.Archived
            });
        }

        // --- HABITS ---
        public async Task<List<Habit>> GetHabitsAsync()
        {
            var userId = await EnsureLoggedInAsync();
            return await _httpClient.GetFromJsonAsync<List<Habit>>($"api/Habit/user/{userId}")
                   ?? new List<Habit>();
        }

        public async Task CreateHabitAsync(string name, string description)
        {
            var userId = await EnsureLoggedInAsync();
            var habit = new Habit
            {
                ID = Guid.NewGuid().ToString(),
                HabitName = name,
                HabitDescription = description,
                AuthorID = userId,
                Archived = false,
                HabitCreationDate = DateTime.UtcNow,
                HabitLastChangeDate = DateTime.UtcNow
            };
            await _httpClient.PostAsJsonAsync("api/Habit", habit);
        }

        public async Task ToggleArchiveHabitAsync(Habit habit)
        {
            await _httpClient.PutAsJsonAsync($"api/Habit/{habit.ID}", new
            {
                habitName = habit.HabitName,
                habitDescription = habit.HabitDescription,
                authorID = habit.AuthorID,
                archived = !habit.Archived
            });
        }

        public async Task DeleteHabitAsync(string habitId)
        {
            await _httpClient.DeleteAsync($"api/Habit/{habitId}");
        }

        // --- SCHEDULE ---
        public async Task<Schedule?> GetScheduleAsync()
        {
            var userId = await EnsureLoggedInAsync();
            var response = await _httpClient.GetAsync($"api/Schedule/user/{userId}");
            if (response.IsSuccessStatusCode)
            {
                return await response.Content.ReadFromJsonAsync<Schedule>();
            }

            // Если расписания еще нет — создаем
            var newSchedule = new Schedule
            {
                ID = "schedule_ID_" + Guid.NewGuid().ToString("N")[..8],
                UserID = userId,
                Archived = false,
                ScheduleCreationDate = DateTime.UtcNow,
                ScheduleLastChangeDate = DateTime.UtcNow
            };
            var postResp = await _httpClient.PostAsJsonAsync("api/Schedule", newSchedule);
            return await postResp.Content.ReadFromJsonAsync<Schedule>();
        }

        public async Task AddScheduleItemAsync(string scheduleId, string habitId, string dayOfWeek, TimeSpan time)
        {
            var item = new SharedHabitSchedule.FullHabitScheduleData
            {
                ID = Guid.NewGuid().ToString(),
                ScheduleID = scheduleId,
                HabitID = habitId,
                DayOfWeek = dayOfWeek,
                ScheduledTime = time,
                CreatedAt = DateTime.UtcNow,
            };

            // Оборачиваем item в список, так как API ждет List<FullHabitScheduleData>
            var payload = new List<SharedHabitSchedule.FullHabitScheduleData> { item };

            var response = await _httpClient.PostAsJsonAsync($"api/Schedule/{scheduleId}/items", payload);
            if (!response.IsSuccessStatusCode)
            {
                var responseBody = await response.Content.ReadAsStringAsync();
                throw new Exception($"Ошибка API ({(int)response.StatusCode}): {responseBody}");
            }
        }

        public async Task DeleteScheduleItemAsync(string habitScheduleId)
        {
            await _httpClient.DeleteAsync($"api/Schedule/items/{habitScheduleId}");
        }

        // --- COMPLETION RECORDS ---
        public async Task<List<CompletionRecord>> GetCompletionsByDateAsync(DateTime date)
        {
            var userId = await EnsureLoggedInAsync();
            string isoDate = Uri.EscapeDataString(date.ToString("O"));
            return await _httpClient.GetFromJsonAsync<List<CompletionRecord>>(
                $"api/CompletionRecord/user/{userId}?date={isoDate}") ?? new List<CompletionRecord>();
        }

        public async Task MarkCompletedAsync(string habitId, DateTime completionDate, bool inTime, Dictionary<string, TimeOnly> scheduleTime)
        {
            var userId = await EnsureLoggedInAsync();
            var record = new SharedCompletionRecord.FullCompletionRecordData
            {
                ID = "completion_record_ID_" + Guid.NewGuid().ToString("N")[..8],
                HabitID = habitId,
                UserID = userId,
                CompletionDate = completionDate,
                InTime = inTime,
                HasTheRecordBeenUsed = false,
                ScheduleTime = scheduleTime
            };

            var response = await _httpClient.PostAsJsonAsync("api/CompletionRecord", record);
            if (!response.IsSuccessStatusCode)
            {
                var error = await response.Content.ReadAsStringAsync();
                throw new Exception($"Ошибка API ({(int)response.StatusCode}): {error}");
            }
        }

        public async Task DeleteCompletionAsync(string recordId)
        {
            await _httpClient.DeleteAsync($"api/CompletionRecord/{recordId}");
        }

        private class LoginResponseDto
        {
            public string Id { get; set; } = string.Empty;
        }
    }
}
