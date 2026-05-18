using System.Collections.Generic;
using SmartTodoList.Models;

namespace SmartTodoList.Services
{
    public interface IEmailDiagnosticsStore
    {
        void AddLog(SentEmailLog log);
        List<SentEmailLog> GetLogs();
        void ClearLogs();
    }
}
