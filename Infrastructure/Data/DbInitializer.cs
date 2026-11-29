using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using class_project_ieradumi;
using Microsoft.EntityFrameworkCore;

namespace Infrastructure.Data
{
    public static class DbInitializer
    {
        public static async Task SeedAsync(DBContext context, CancellationToken cancellationToken = default)
        {
            const string seedUserId = "user_ID_seed_001";

            // Проверяем, не добавлены ли уже стартовые данные
            bool alreadySeeded = await context.Users
                .AnyAsync(u => u.ID == seedUserId, cancellationToken);

            if (alreadySeeded)
            {
                return;
            }

            var seedCreatedDate = new DateTime(2026, 11, 1, 9, 0, 0);
            var seedUpdatedDate = new DateTime(2026, 11, 23, 8, 0, 0);

            // 1. Пользователь (1 шт.)
            var user = new User(
                ID: seedUserId,
                username: "user",
                email: "demo@example.com",
                password: "password",
                archived: false,
                user_creation_date: seedCreatedDate,
                user_last_change_date: seedUpdatedDate
            );
            context.Users.Add(user);

            // 2. Привычки пользователя (5 шт.)
            var habitDefinitions = new[]
            {
                ("habit_ID_seed_01", "Утренняя зарядка", "15 минут разминки после пробуждения"),
                ("habit_ID_seed_02", "Чтение книги", "Чтение минимум 20 страниц"),
                ("habit_ID_seed_03", "Вода по графику", "Выпить стакан воды в течение дня"),
                ("habit_ID_seed_04", "Практика языка", "Повторение слов и короткий диалог"),
                ("habit_ID_seed_05", "Вечерняя прогулка", "Прогулка на свежем воздухе без телефона")
            };

            var habits = habitDefinitions
                .Select(h => new Habit(
                    ID: h.Item1,
                    habit_name: h.Item2,
                    habit_description: h.Item3,
                    author_ID: user.ID,
                    archived: false,
                    habit_creation_date: seedCreatedDate,
                    habit_last_change_date: seedUpdatedDate
                ))
                .ToList();

            context.Habits.AddRange(habits);

            // 3. Расписание пользователя
            var schedule = new Schedule
            {
                ID = "schedule_ID_seed_001",
                UserID = user.ID,
                Archived = false,
                ScheduleCreationDate = seedCreatedDate,
                ScheduleLastChangeDate = seedUpdatedDate
            };
            context.Schedules.Add(schedule);

            var habitSchedules = new List<HabitSchedule>();
            int itemCounter = 1;

            HabitSchedule CreateHabitSchedule(string dayOfWeek, Habit habit, TimeSpan time) => new HabitSchedule
            {
                ID = $"item_ID_seed_{itemCounter++:D3}",
                ScheduleID = schedule.ID,
                HabitID = habit.ID,
                DayOfWeek = dayOfWeek,
                ScheduledTime = time,
                CreatedAt = seedCreatedDate,
                DeletedAt = null
            };

            // Понедельник: запланирована 1 привычка
            habitSchedules.Add(CreateHabitSchedule("Monday", habits[0], new TimeSpan(8, 0, 0)));

            // Вторник: ничего не запланировано

            // Среда–Воскресенье: по 4 привычки на разное время
            string[] daysWithFourHabits = { "Wednesday", "Thursday", "Friday", "Saturday", "Sunday" };
            var timeSlots = new[]
            {
                new TimeSpan(8, 0, 0),
                new TimeSpan(12, 30, 0),
                new TimeSpan(17, 0, 0),
                new TimeSpan(20, 30, 0)
            };

            foreach (var day in daysWithFourHabits)
            {
                for (int i = 0; i < 4; i++)
                {
                    habitSchedules.Add(CreateHabitSchedule(day, habits[i], timeSlots[i]));
                }
            }

            context.HabitSchedules.AddRange(habitSchedules);

            Dictionary<string, TimeOnly> GetScheduleMapForHabit(Habit habit) =>
                habitSchedules
                    .Where(hs => hs.HabitID == habit.ID && hs.IsActive)
                    .ToDictionary(
                        hs => hs.DayOfWeek,
                        hs => TimeOnly.FromTimeSpan(hs.ScheduledTime)
                    );

            // 4. Записи выполнения (CompletionRecord)
            var completions = new List<CompletionRecord>();
            int completionCounter = 1;

            // Понедельник, 23 ноября 2026 года: запланированная привычка выполнена
            var mondayHabit = habits[0];
            completions.Add(new CompletionRecord(
                HabitID: mondayHabit.ID,
                CompletionDate: new DateTime(2026, 11, 23, 7, 50, 0),
                UserID: user.ID,
                InTime: true,
                ID: $"completion_ID_seed_{completionCounter++:D3}",
                ScheduleTime: GetScheduleMapForHabit(mondayHabit)
            )
            {
                HasTheRecordBeenUsed = true
            });

            // Дни с 25 по 29 ноября 2026 года (Ср–Вс):
            // В каждый день запланировано 4 привычки (habits[0..3]):
            // - 1-я выполнена вовремя
            // - 2-я выполнена поздно
            // - 3-я и 4-я не выполнены (записей CompletionRecord за этот день нет)
            for (int day = 25; day <= 29; day++)
            {
                var date = new DateTime(2026, 11, day);

                var onTimeHabit = habits[0];
                var lateHabit = habits[1];

                completions.Add(new CompletionRecord(
                    HabitID: onTimeHabit.ID,
                    CompletionDate: date.Add(new TimeSpan(7, 45, 0)), // вовремя (до 08:00)
                    UserID: user.ID,
                    InTime: true,
                    ID: $"completion_ID_seed_{completionCounter++:D3}",
                    ScheduleTime: GetScheduleMapForHabit(onTimeHabit)
                )
                {
                    HasTheRecordBeenUsed = true
                });

                completions.Add(new CompletionRecord(
                    HabitID: lateHabit.ID,
                    CompletionDate: date.Add(new TimeSpan(14, 15, 0)), // поздно (после 12:30)
                    UserID: user.ID,
                    InTime: false,
                    ID: $"completion_ID_seed_{completionCounter++:D3}",
                    ScheduleTime: GetScheduleMapForHabit(lateHabit)
                )
                {
                    HasTheRecordBeenUsed = true
                });
            }

            context.CompletionRecords.AddRange(completions);

            await context.SaveChangesAsync(cancellationToken);
        }
    }
}