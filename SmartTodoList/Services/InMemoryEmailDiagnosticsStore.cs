using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using SmartTodoList.Models;

namespace SmartTodoList.Services
{
    public class InMemoryEmailDiagnosticsStore : IEmailDiagnosticsStore
    {
        private readonly List<SentEmailLog> _logs = new();
        private readonly object _lock = new();
        private const int MaxLogsCount = 20;
        private const int MaxBodyLength = 10000;

        public void AddLog(SentEmailLog log)
        {
            if (log == null) return;

            lock (_lock)
            {
                // 1. Purge logs older than 1 hour (TTL)
                var cutoff = DateTime.UtcNow.AddHours(-1);
                _logs.RemoveAll(l => l.SentAt < cutoff);

                // 2. Extract reset link before redacting token
                var resetLinkMatch = Regex.Match(log.Body, @"https?://[^\s""'<>]+ResetPassword[^\s""'<>]*token=[^\s""'<>]+", RegexOptions.IgnoreCase);
                if (resetLinkMatch.Success)
                {
                    log.ExtractedResetLink = resetLinkMatch.Value;
                }

                // 3. Redact tokens from body and extracted reset link
                log.Body = RedactToken(log.Body);
                if (log.ExtractedResetLink != null)
                {
                    log.ExtractedResetLink = RedactToken(log.ExtractedResetLink);
                }

                // 4. Truncate giant bodies
                if (log.Body.Length > MaxBodyLength)
                {
                    log.Body = log.Body.Substring(0, MaxBodyLength) + "\n... [TRUNCATED DUE TO SIZE]";
                }

                // 5. Add to queue
                _logs.Add(log);

                // 6. Enforce capacity limit (keep latest)
                while (_logs.Count > MaxLogsCount)
                {
                    _logs.RemoveAt(0);
                }
            }
        }

        public List<SentEmailLog> GetLogs()
        {
            lock (_lock)
            {
                // Purge expired before returning
                var cutoff = DateTime.UtcNow.AddHours(-1);
                _logs.RemoveAll(l => l.SentAt < cutoff);

                // Return sorted descending (latest first)
                return _logs.OrderByDescending(l => l.SentAt).ToList();
            }
        }

        public void ClearLogs()
        {
            lock (_lock)
            {
                _logs.Clear();
            }
        }

        private string RedactToken(string input)
        {
            if (string.IsNullOrEmpty(input)) return input;
            // Regex replace token=xxxx with token=[REDACTED]
            return Regex.Replace(input, @"(token=)([^&""'\s>]+)", "$1[REDACTED]", RegexOptions.IgnoreCase);
        }
    }
}
