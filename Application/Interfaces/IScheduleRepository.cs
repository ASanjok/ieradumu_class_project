using System;
using System.Collections.Generic;
using System.Text;

namespace Application.Interfaces
{
    public interface IScheduleRepository
    {
        Task<Schedule> GetScheduleByUserIdAsync(string userid);
        Task<Schedule> GetScheduleByScheduleIdAsync(string scheduleid);
        Task<bool> SetScheduleAsync(Schedule schedule);
        Task<bool> UpdateScheduleAsync(Schedule schedule);
    }
}
